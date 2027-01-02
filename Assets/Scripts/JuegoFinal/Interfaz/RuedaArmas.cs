using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rueda para elegir arma en el juego final: se mantiene Tab, se mueve el ratón hacia el arma y se suelta.
/// El juego no se para: se puede seguir andando, pero la cámara no gira y el clic no hace nada mientras está abierta.
/// Solo salen las manos y las armas que ya se tienen. La añade InventarioArmas.
/// </summary>
[RequireComponent(typeof(InventarioArmas))]
public class RuedaArmas : MonoBehaviour
{
    public const KeyCode Tecla = KeyCode.Tab;
    private const float Recorrido = 3f;      // cuánto hay que mover el ratón para llegar al borde
    private const float ZonaMuerta = 0.25f;  // parte del recorrido que aún no elige nada

    /// <summary>La miran la cámara y el clic de las armas.</summary>
    public static bool Abierta { get; private set; }

    /// <summary>Hay algo que elegir además de las manos (para la ayuda de teclas del casco).</summary>
    public static bool Disponible { get; private set; }

    private class Opcion
    {
        public string nombre;
        public KeyCode tecla;
        public int nivel; // 0 = no tiene
        public Color color;
        public bool enMano;
        public Action equipar;
    }

    private readonly List<Opcion> opciones = new List<Opcion>();
    private GestorEquipamiento equipo;
    private InventarioArmas inventario;
    private Vector2 puntero;
    private int elegida = -1;
    private GUIStyle estilo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() => Abierta = Disponible = false;

    private void Awake()
    {
        equipo = GetComponent<GestorEquipamiento>();
        inventario = GetComponent<InventarioArmas>();
    }

    private void OnDisable() => Abierta = Disponible = false;

    private void Update()
    {
        Disponible = HayArmas();
        if (!Disponible || !SePuede()) { Abierta = false; return; }

        bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt); // Alt+Tab es para cambiar de ventana
        if (!Abierta && !alt && Input.GetKeyDown(Tecla)) Abrir();
        if (!Abierta) return;

        puntero += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) / Recorrido;
        puntero = Vector2.ClampMagnitude(puntero, 1f);
        if (puntero.magnitude > ZonaMuerta) elegida = MasCercana(puntero);

        if (Input.GetKey(Tecla)) return;
        Abierta = false;
        if (elegida >= 0 && !opciones[elegida].enMano) opciones[elegida].equipar();
    }

    private bool HayArmas()
    {
        if (equipo.ArmaLanzadoraDesbloqueada() || equipo.TorbellinoDesbloqueado()) return true;
        foreach (ArmaBase arma in inventario.Armas) if (arma.Desbloqueada) return true;
        return false;
    }

    private bool SePuede() => Time.timeScale > 0f && !ArmaBase.HayMenuAbierto && !SecuenciaIntro.CamaraOcupada &&
        (equipo.agarreLanzamiento == null || !equipo.agarreLanzamiento.EstaSosteniendoPiedra());

    private void Abrir()
    {
        GestorEquipamiento.TipoEquipamiento tipo = equipo.ObtenerEquipamientoActual();
        Color neon = TemaUINeon.Actual.colorNeon;

        opciones.Clear();
        opciones.Add(new Opcion { nombre = "MANOS", tecla = KeyCode.Alpha1, color = neon, equipar = equipo.GuardarTodo,
            enMano = tipo == GestorEquipamiento.TipoEquipamiento.ManosVacias });
        foreach (ArmaBase arma in inventario.Armas)
        {
            if (!arma.Desbloqueada) continue;
            ArmaBase esta = arma;
            opciones.Add(new Opcion { nombre = arma.nombre, tecla = arma.tecla, nivel = arma.Nivel, color = arma.color,
                enMano = equipo.ArmaActual == arma, equipar = () => equipo.EquiparArma(esta) });
        }
        if (equipo.ArmaLanzadoraDesbloqueada())
            opciones.Add(new Opcion { nombre = "FUSIL DE MONEDAS", tecla = equipo.teclaArmaLanzadora, color = new Color(1f, 0.8f, 0.25f),
                nivel = NivelesMejoras.Nivel(EconomiaDemo.Ids.FusilMonedas), equipar = equipo.EquiparFusil,
                enMano = tipo == GestorEquipamiento.TipoEquipamiento.ArmaLanzadora });
        if (equipo.TorbellinoDesbloqueado())
            opciones.Add(new Opcion { nombre = "TORBELLINO", tecla = equipo.teclaTorbellino, color = new Color(0.5f, 0.9f, 1f),
                nivel = NivelesMejoras.Nivel(EconomiaDemo.Ids.Torbellino), equipar = equipo.EquiparTorbellino,
                enMano = tipo == GestorEquipamiento.TipoEquipamiento.Torbellino });

        opciones.Sort((a, b) => a.tecla.CompareTo(b.tecla));
        puntero = Vector2.zero;
        elegida = -1;
        Abierta = true;
    }

    // La primera arriba y las demás en el sentido de las agujas del reloj (y hacia arriba).
    private Vector2 Direccion(int i)
    {
        float angulo = Mathf.PI * 2f * i / opciones.Count;
        return new Vector2(Mathf.Sin(angulo), Mathf.Cos(angulo));
    }

    private int MasCercana(Vector2 hacia)
    {
        int mejor = 0;
        for (int i = 1; i < opciones.Count; i++)
            if (Vector2.Dot(hacia, Direccion(i)) > Vector2.Dot(hacia, Direccion(mejor))) mejor = i;
        return mejor;
    }

    // ---------------------------------------------------------------- Dibujo

    private void OnGUI()
    {
        if (!Abierta || Event.current.type != EventType.Repaint) return;
        GUI.depth = -500;
        float e = Screen.height / 1080f;
        TemaUINeon tema = TemaUINeon.Actual;
        Font fuente = TemaUINeon.FuenteHUD();
        if (estilo == null || estilo.font != fuente)
        {
            estilo = new GUIStyle { font = fuente, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            estilo.normal.textColor = Color.white;
        }

        EstiloNeonIMGUI.Rectangulo(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.35f), 0f);
        Vector2 centro = new Vector2(Screen.width, Screen.height) * 0.5f;

        for (int i = 0; i < opciones.Count; i++)
        {
            Opcion o = opciones[i];
            Vector2 d = Direccion(i);
            bool marcada = i == elegida;
            Vector2 tamano = new Vector2(226f, 74f) * (marcada ? 1.1f : 1f) * e;
            Rect r = new Rect(centro + new Vector2(d.x * 400f, -d.y * 290f) * e - tamano * 0.5f, tamano);

            EstiloNeonIMGUI.Rectangulo(r, tema.colorPlaca, 5f * e);
            if (marcada) EstiloNeonIMGUI.Rectangulo(r, EstiloNeonIMGUI.ConAlfa(o.color, 0.3f), 5f * e);
            EstiloNeonIMGUI.BordeNeon(r, EstiloNeonIMGUI.ConAlfa(o.color, marcada ? 1f : 0.5f), e, 5f * e);
            if (o.enMano) EstiloNeonIMGUI.EsquinasHUD(r, tema.colorNeonAlto, e);
            Texto(new Rect(r.x, r.y + 10f * e, r.width, 30f * e), Idioma.T(o.nombre), 19f * e, marcada ? Color.white : tema.colorNeon);
            string pie = "[" + (o.tecla - KeyCode.Alpha0) + "]" + (o.nivel > 0 ? "   " + Idioma.F("NIVEL {0}", o.nivel) : "");
            Texto(new Rect(r.x, r.y + 42f * e, r.width, 22f * e), pie, 15f * e, EstiloNeonIMGUI.ConAlfa(tema.colorNeon, 0.7f));
        }

        // El punto enseña hacia dónde vas.
        Vector2 punto = centro + new Vector2(puntero.x, -puntero.y) * 90f * e;
        EstiloNeonIMGUI.Rectangulo(new Rect(punto.x - 7f * e, punto.y - 7f * e, 14f * e, 14f * e), tema.colorNeonAlto, 7f * e);
        if (elegida < 0) Texto(new Rect(centro.x - 200f * e, centro.y + 26f * e, 400f * e, 24f * e), Idioma.T("MUEVE EL RATÓN Y SUELTA"), 15f * e, tema.colorNeon);
    }

    private void Texto(Rect r, string texto, float tamano, Color color) =>
        EstiloNeonIMGUI.TextoNeon(estilo, r, texto, tamano, TextAnchor.MiddleCenter, color, 0.4f);
}
