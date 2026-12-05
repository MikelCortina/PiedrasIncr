using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > PiedrasIncr > Simulador de partidas.
/// Simula muchas partidas con un perfil de jugador y enseña cuándo llega cada compra frente al Excel,
/// las esperas, el semáforo del diseño y la curva de monedas. Lee precios y orden de EconomiaDemo
/// (lo que se cambia en la Matriz de economía) y los premios del agujero de la escena abierta.
/// </summary>
public class VentanaSimuladorPartidas : EditorWindow
{
    // Semáforo (los mismos objetivos que el panel F7, hoja DISEÑO DEMO).
    private const float SegundosMaxPrimeraCompra = 60f;
    private const float MinutosMaxEspera = 2.5f;
    private const float MinutoMaxTorbellino = 5f;
    private const float MinutoMaxCinta = 10f;
    private const float MinutoMaxArmaLunar = 16f;
    private const int ComprasMinimas = 20;
    private const float DuracionObjetivo = 30f;
    private const float MargenDuracion = 5f;
    private const float DesvioVerde = 1.5f;
    private const float DesvioAmarillo = 2.5f;

    private static readonly Color Verde = new Color(0.35f, 0.8f, 0.4f);
    private static readonly Color Amarillo = new Color(0.95f, 0.8f, 0.25f);
    private static readonly Color Rojo = new Color(0.95f, 0.35f, 0.35f);

    private EconomiaDemo economia;
    private ConfigSimulador config;
    private SerializedObject so;
    private int partidas = 200;
    private int semilla = 1;
    private int perfilElegido = 1;
    private Vector2 scroll;
    private bool verSupuestos;

    private SimuladorPartidas.Estadistica estadistica;
    private string perfilSimulado;
    private readonly List<string> comparacion = new List<string>();
    private string mensaje = "";

    [MenuItem("Tools/PiedrasIncr/Simulador de partidas")]
    public static void Abrir()
    {
        GetWindow<VentanaSimuladorPartidas>("Simulador de partidas").Show();
    }

    private void OnEnable()
    {
        if (config == null)
        {
            config = CreateInstance<ConfigSimulador>();
            config.hideFlags = HideFlags.DontSave;
        }
        so = new SerializedObject(config);
        if (economia == null) economia = ProveedorEconomia.Actual;
        LeerAgujeroDeLaEscena(false);
    }

    private void OnDisable()
    {
        if (config != null) DestroyImmediate(config);
        config = null;
    }

    // =====================================================
    // INTERFAZ
    // =====================================================

    private void OnGUI()
    {
        if (config == null || so == null) OnEnable();
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.HelpBox(
            "Modelo simplificado del bucle: buscar piedra → patear o torbellino → agujero → monedas → comprar en el orden del Excel. " +
            "Precios y orden salen de EconomiaDemo; los premios del agujero, de la escena. " +
            "El perfil y los 'supuestos' son estimaciones hasta calibrarlos con la telemetría de partidas reales.",
            MessageType.Info);

        economia = (EconomiaDemo)EditorGUILayout.ObjectField("Economía", economia, typeof(EconomiaDemo), false);
        if (economia == null)
        {
            EditorGUILayout.HelpBox("Falta la EconomiaDemo.", MessageType.Error);
            EditorGUILayout.EndScrollView();
            return;
        }

        // ---------- Perfil ----------
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Jugador", EditorStyles.boldLabel);
        int nuevo = GUILayout.Toolbar(perfilElegido, new[] { "Lento", "Medio", "Experto" });
        if (nuevo != perfilElegido)
        {
            perfilElegido = nuevo;
            config.perfil = nuevo == 0 ? SimuladorPartidas.Perfil.Lento() :
                            nuevo == 1 ? SimuladorPartidas.Perfil.Medio() : SimuladorPartidas.Perfil.Experto();
            so.Update();
        }

        so.Update();
        SerializedProperty perfil = so.FindProperty("perfil");
        DibujarHijos(perfil);

        verSupuestos = EditorGUILayout.Foldout(verSupuestos, "Supuestos (partida, agujero, herramientas)", true);
        if (verSupuestos)
        {
            EditorGUI.indentLevel++;
            DibujarHijos(so.FindProperty("supuestos"));
            if (GUILayout.Button("Leer premios del agujero de la escena abierta")) LeerAgujeroDeLaEscena(true);
            EditorGUI.indentLevel--;
        }
        so.ApplyModifiedProperties();

        // ---------- Simular ----------
        EditorGUILayout.Space();
        partidas = EditorGUILayout.IntSlider(new GUIContent("Partidas", "Partidas a simular con este perfil (con azar distinto)."), partidas, 1, 1000);
        semilla = EditorGUILayout.IntField(new GUIContent("Semilla", "Misma semilla = mismos resultados."), semilla);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Simular", GUILayout.Height(28))) Simular();
        if (GUILayout.Button("Comparar los 3 perfiles", GUILayout.Height(28))) CompararPerfiles();
        GUI.enabled = estadistica != null;
        if (GUILayout.Button("Exportar CSV", GUILayout.Height(28))) Exportar();
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(mensaje)) EditorGUILayout.HelpBox(mensaje, MessageType.None);

        if (comparacion.Count > 0)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Comparación de perfiles", EditorStyles.boldLabel);
            foreach (string linea in comparacion) EditorGUILayout.LabelField(linea, EditorStyles.wordWrappedLabel);
        }

        if (estadistica != null) DibujarResultados();

        EditorGUILayout.EndScrollView();
    }

    private static void DibujarHijos(SerializedProperty padre)
    {
        SerializedProperty fin = padre.GetEndProperty();
        SerializedProperty p = padre.Copy();
        bool entrar = true;
        while (p.NextVisible(entrar) && !SerializedProperty.EqualContents(p, fin))
        {
            entrar = false;
            EditorGUILayout.PropertyField(p, true);
        }
    }

    // =====================================================
    // ACCIONES
    // =====================================================

    private void Simular()
    {
        so.ApplyModifiedProperties();
        DateTime inicio = DateTime.Now;
        estadistica = SimuladorPartidas.SimularVarias(economia, config.perfil, config.supuestos, partidas, semilla);
        perfilSimulado = config.perfil.nombre;
        mensaje = partidas + " partidas simuladas en " + (DateTime.Now - inicio).TotalMilliseconds.ToString("0") + " ms.";
    }

    private void CompararPerfiles()
    {
        so.ApplyModifiedProperties();
        comparacion.Clear();
        foreach (SimuladorPartidas.Perfil p in new[] { SimuladorPartidas.Perfil.Lento(), SimuladorPartidas.Perfil.Medio(), SimuladorPartidas.Perfil.Experto() })
        {
            SimuladorPartidas.Estadistica est = SimuladorPartidas.SimularVarias(economia, p, config.supuestos, partidas, semilla);
            float fin = est.Percentil(r => r.minutoFinal, 0.5f);
            comparacion.Add(p.nombre + ":  terminan " + est.Terminadas + "/" + est.partidas.Count +
                            " · final (mediana) " + Min(fin) +
                            " · mayor espera " + Min(est.Percentil(r => r.mayorEspera, 0.5f)) +
                            " · Torbellino " + Min(est.Percentil(r => r.MinutoPrimera(EconomiaDemo.Ids.Torbellino), 0.5f)) +
                            " · compras " + est.Percentil(r => r.compras.Count, 0.5f).ToString("0"));
        }
        mensaje = "Comparados los 3 perfiles con los supuestos actuales (" + partidas + " partidas cada uno).";
    }

    private void LeerAgujeroDeLaEscena(bool avisar)
    {
        AgujeroSimple agujero = FindAnyObjectByType<AgujeroSimple>(FindObjectsInactive.Include);
        if (agujero == null)
        {
            if (avisar) mensaje = "No hay ningún AgujeroSimple en la escena abierta: se dejan los premios como están.";
            return;
        }
        SimuladorPartidas.Supuestos s = config.supuestos;
        s.umbralPerfecto = agujero.umbralPerfecto / 100f;
        s.premioPerfecto = agujero.premioPerfecto;
        s.umbralBueno = agujero.umbralBueno / 100f;
        s.premioBueno = agujero.premioBueno;
        s.umbralAceptable = agujero.umbralAceptable / 100f;
        s.premioAceptable = agujero.premioAceptable;
        s.premioMalo = agujero.premioMalo;
        so.Update();
        if (avisar) mensaje = "Premios leídos del agujero de la escena: ≥" + agujero.umbralPerfecto + " % → " + agujero.premioPerfecto +
                               ", ≥" + agujero.umbralBueno + " % → " + agujero.premioBueno +
                               ", ≥" + agujero.umbralAceptable + " % → " + agujero.premioAceptable + ".";
    }

    // =====================================================
    // RESULTADOS
    // =====================================================

    private void DibujarResultados()
    {
        SimuladorPartidas.Estadistica est = estadistica;
        SimuladorPartidas.Supuestos s = config.supuestos;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Resultado · perfil " + perfilSimulado + " · " + est.partidas.Count + " partidas", EditorStyles.boldLabel);

        float finP10 = est.Percentil(r => r.minutoFinal, 0.1f);
        float finP50 = est.Percentil(r => r.minutoFinal, 0.5f);
        float finP90 = est.Percentil(r => r.minutoFinal, 0.9f);
        EditorGUILayout.LabelField("Terminan (compran el misil): " + est.Terminadas + " de " + est.partidas.Count +
                                   " · final: " + Min(finP10) + " / " + Min(finP50) + " / " + Min(finP90) + " (rápidas / normal / lentas)");
        EditorGUILayout.LabelField("Piedras metidas (mediana): " + est.Percentil(r => r.piedrasMetidas, 0.5f).ToString("0") +
                                   " · esferas: " + est.Percentil(r => r.esferas, 0.5f).ToString("0") +
                                   " · monedas ganadas: " + est.Percentil(r => r.monedasGanadas, 0.5f).ToString("0") +
                                   " · minutos sin piedras: " + est.Percentil(r => r.minutosSinPiedras, 0.5f).ToString("0.0"));

        // ---------- Semáforo ----------
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Semáforo del diseño (mediana de las partidas)", EditorStyles.boldLabel);
        float primera = est.Percentil(r => r.compras.Count > 0 ? (r.compras[0].minuto - s.minutoFinIntro) * 60f : -1f, 0.5f);
        Regla("Primera compra ≤ " + SegundosMaxPrimeraCompra + " s de juego libre", primera >= 0f && primera <= SegundosMaxPrimeraCompra, primera.ToString("0") + " s");
        float espera = est.Percentil(r => r.mayorEspera, 0.5f);
        Regla("Ninguna espera > " + MinutosMaxEspera.ToString("0.0") + " min entre compras", espera <= MinutosMaxEspera,
              Min(espera) + " (antes de " + est.Mediana.pasoDeMayorEspera + " en la partida típica)");
        Regla("Torbellino ≤ min " + MinutoMaxTorbellino, Cumple(est, EconomiaDemo.Ids.Torbellino, MinutoMaxTorbellino), Min(est.Percentil(r => r.MinutoPrimera(EconomiaDemo.Ids.Torbellino), 0.5f)));
        Regla("Cinta ≤ min " + MinutoMaxCinta, Cumple(est, EconomiaDemo.Ids.Cinta, MinutoMaxCinta), Min(est.Percentil(r => r.MinutoPrimera(EconomiaDemo.Ids.Cinta), 0.5f)));
        Regla("Arma Lunar ≤ min " + MinutoMaxArmaLunar, Cumple(est, EconomiaDemo.Ids.ArmaLunar, MinutoMaxArmaLunar), Min(est.Percentil(r => r.MinutoPrimera(EconomiaDemo.Ids.ArmaLunar), 0.5f)));
        float compras = est.Percentil(r => r.compras.Count, 0.5f);
        Regla("≥ " + ComprasMinimas + " compras", compras >= ComprasMinimas, compras.ToString("0"));
        Regla("Duración " + DuracionObjetivo + " ± " + MargenDuracion + " min", finP50 >= 0f && Mathf.Abs(finP50 - DuracionObjetivo) <= MargenDuracion, Min(finP50));

        // ---------- Compras ----------
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Minuto de cada compra frente al Excel (rápidas / normal / lentas)", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("#", GUILayout.Width(24));
        GUILayout.Label("Compra", GUILayout.Width(150));
        GUILayout.Label("Coste", GUILayout.Width(50));
        GUILayout.Label("Excel", GUILayout.Width(50));
        GUILayout.Label("Rápidas", GUILayout.Width(60));
        GUILayout.Label("Normal", GUILayout.Width(60));
        GUILayout.Label("Lentas", GUILayout.Width(60));
        GUILayout.Label("Desvío", GUILayout.Width(60));
        GUILayout.Label("Partidas", GUILayout.Width(60));
        EditorGUILayout.EndHorizontal();

        List<PasoCompra> orden = economia.ordenCompras;
        for (int i = 0; orden != null && i < orden.Count; i++)
        {
            PasoCompra paso = orden[i];
            if (paso == null) continue;
            int hechas;
            float p10 = est.Percentil(paso.id, paso.nivel, 0.1f, out hechas);
            float p50 = est.Percentil(paso.id, paso.nivel, 0.5f, out hechas);
            float p90 = est.Percentil(paso.id, paso.nivel, 0.9f, out hechas);
            float desvio = p50 >= 0f ? p50 - paso.minutoPrevisto : float.NaN;
            int coste = economia.Tiene(paso.id) && paso.nivel <= economia.NivelesMax(paso.id) ? economia.Coste(paso.id, paso.nivel) : -1;

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label((i + 1).ToString(), GUILayout.Width(24));
            GUILayout.Label(EconomiaDemo.NombreVisible(paso.id) + " " + paso.nivel, GUILayout.Width(150));
            GUILayout.Label(coste >= 0 ? coste + (economia.PagaCon(paso.id) == PagoMejora.EsferasPerfectas ? " esf" : "") : "?", GUILayout.Width(50));
            GUILayout.Label(paso.minutoPrevisto.ToString("0.0"), GUILayout.Width(50));
            GUILayout.Label(Num(p10), GUILayout.Width(60));
            GUILayout.Label(Num(p50), GUILayout.Width(60));
            GUILayout.Label(Num(p90), GUILayout.Width(60));
            Color previo = GUI.color;
            if (!float.IsNaN(desvio))
            {
                float a = Mathf.Abs(desvio);
                GUI.color = a <= DesvioVerde ? Verde : a <= DesvioAmarillo ? Amarillo : Rojo;
                GUILayout.Label((desvio >= 0 ? "+" : "") + desvio.ToString("0.0"), GUILayout.Width(60));
            }
            else
            {
                GUI.color = Rojo;
                GUILayout.Label("nunca", GUILayout.Width(60));
            }
            GUI.color = previo;
            GUILayout.Label(hechas + "/" + est.partidas.Count, GUILayout.Width(60));
            EditorGUILayout.EndHorizontal();
        }

        // ---------- Gráfica ----------
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Partida típica: monedas en el bolsillo (línea) y ganadas por minuto (barras); marcas = compras", EditorStyles.boldLabel);
        Rect zona = GUILayoutUtility.GetRect(200f, 180f, GUILayout.ExpandWidth(true));
        DibujarGrafica(zona, est.Mediana);
    }

    private static bool Cumple(SimuladorPartidas.Estadistica est, string id, float maximo)
    {
        float m = est.Percentil(r => r.MinutoPrimera(id), 0.5f);
        return m >= 0f && m <= maximo;
    }

    private static void Regla(string nombre, bool bien, string detalle)
    {
        Color previo = GUI.color;
        GUI.color = bien ? Verde : Rojo;
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("●  " + nombre, GUILayout.Width(300));
        GUILayout.Label(detalle);
        EditorGUILayout.EndHorizontal();
        GUI.color = previo;
    }

    private static void DibujarGrafica(Rect zona, SimuladorPartidas.Resultado r)
    {
        EditorGUI.DrawRect(zona, new Color(0.12f, 0.12f, 0.14f));
        if (r == null || r.monedasPorMinuto.Count < 2) return;

        int minutos = r.monedasPorMinuto.Count;
        float maxSaldo = 1f, maxGanancia = 1f;
        for (int i = 0; i < minutos; i++)
        {
            maxSaldo = Mathf.Max(maxSaldo, r.monedasPorMinuto[i]);
            maxGanancia = Mathf.Max(maxGanancia, r.gananciaPorMinuto[i]);
        }

        Rect area = new Rect(zona.x + 36f, zona.y + 8f, zona.width - 44f, zona.height - 24f);
        float ancho = area.width / minutos;

        for (int i = 0; i < minutos; i++)
        {
            float h = area.height * r.gananciaPorMinuto[i] / maxGanancia;
            EditorGUI.DrawRect(new Rect(area.x + i * ancho + 1f, area.yMax - h, Mathf.Max(1f, ancho - 2f), h), new Color(0.3f, 0.5f, 0.9f, 0.45f));
        }

        Handles.color = new Color(0.95f, 0.8f, 0.3f);
        Vector3[] puntos = new Vector3[minutos];
        for (int i = 0; i < minutos; i++)
            puntos[i] = new Vector3(area.x + (i + 0.5f) * ancho, area.yMax - area.height * r.monedasPorMinuto[i] / maxSaldo, 0f);
        Handles.DrawAAPolyLine(2f, puntos);

        foreach (SimuladorPartidas.Compra c in r.compras)
        {
            float x = area.x + c.minuto * ancho;
            EditorGUI.DrawRect(new Rect(x, area.yMax - 6f, 1f, 6f), Color.white);
        }

        GUIStyle mini = EditorStyles.miniLabel;
        GUI.Label(new Rect(zona.x + 2f, area.y - 2f, 34f, 14f), maxSaldo.ToString("0"), mini);
        GUI.Label(new Rect(zona.x + 2f, area.yMax - 12f, 34f, 14f), "0", mini);
        for (int m = 0; m < minutos; m += 5)
            GUI.Label(new Rect(area.x + m * ancho, area.yMax + 2f, 30f, 14f), m.ToString(), mini);
    }

    // =====================================================
    // EXPORTAR
    // =====================================================

    private void Exportar()
    {
        if (estadistica == null) return;
        CultureInfo es = CultureInfo.GetCultureInfo("es-ES");
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Paso;Compra;Nivel;Coste;Minuto Excel;Rápidas (p10);Normal (p50);Lentas (p90);Desvío;Partidas que la hacen");
        List<PasoCompra> orden = economia.ordenCompras;
        for (int i = 0; orden != null && i < orden.Count; i++)
        {
            PasoCompra paso = orden[i];
            if (paso == null) continue;
            int hechas;
            float p10 = estadistica.Percentil(paso.id, paso.nivel, 0.1f, out hechas);
            float p50 = estadistica.Percentil(paso.id, paso.nivel, 0.5f, out hechas);
            float p90 = estadistica.Percentil(paso.id, paso.nivel, 0.9f, out hechas);
            int coste = economia.Tiene(paso.id) && paso.nivel <= economia.NivelesMax(paso.id) ? economia.Coste(paso.id, paso.nivel) : -1;
            sb.Append(i + 1).Append(';').Append(EconomiaDemo.NombreVisible(paso.id)).Append(';').Append(paso.nivel).Append(';')
              .Append(coste).Append(';').Append(paso.minutoPrevisto.ToString("0.0", es)).Append(';')
              .Append(Num(p10, es)).Append(';').Append(Num(p50, es)).Append(';').Append(Num(p90, es)).Append(';')
              .Append(p50 >= 0f ? (p50 - paso.minutoPrevisto).ToString("0.0", es) : "nunca").Append(';')
              .Append(hechas).Append('/').Append(estadistica.partidas.Count).AppendLine();
        }

        string carpeta = Path.Combine(Application.persistentDataPath, "PiedrasIncr", "Simulaciones");
        Directory.CreateDirectory(carpeta);
        string ruta = Path.Combine(carpeta, "simulacion_" + perfilSimulado + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv");
        File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true));
        mensaje = "Exportado: " + ruta;
        EditorUtility.RevealInFinder(ruta);
    }

    private static string Min(float minutos) { return minutos >= 0f ? minutos.ToString("0.0") + " min" : "nunca"; }
    private static string Num(float minutos) { return minutos >= 0f ? minutos.ToString("0.0") : "—"; }
    private static string Num(float minutos, CultureInfo c) { return minutos >= 0f ? minutos.ToString("0.0", c) : ""; }
}
