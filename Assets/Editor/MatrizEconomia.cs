using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > PiedrasIncr > Matriz de economía.
/// Todos los precios del juego en una sola tabla (filas = lo que se compra, columnas = niveles) y las monedas
/// que da cada piedra según su % de desgaste. Cada casilla se edita aquí y se guarda en su sitio de verdad:
///  · EconomiaDemo (el "Excel", Resources/EconomiaDemo.asset): armas, herramientas, cintas, paredes, botas...
///  · Componentes de la escena: Generador de Arañas, Fisionador, Tienda de Edificios, Procesadora, artículos del inventario...
///  · Agujeros (AgujeroSimple): tramos de pureza → monedas.
/// Solo se enseña lo que se puede comprar en la demo actual (Martillo, Imán, alcance/movilidad sueltos del
/// Torbellino, objetos desactivados... se ocultan); el botón "Fuera de la demo" los vuelve a enseñar en gris.
/// Se puede deshacer con Ctrl+Z. Los cambios de escena hay que guardarlos (Ctrl+S).
/// </summary>
public class MatrizEconomia : EditorWindow
{
    private const string RutaEconomia = "Assets/Scripts/Economia/Resources/EconomiaDemo.asset";

    // ---------- Modelo ----------

    private class Fila
    {
        public string nombre;
        public string grupo;
        public string origen;               // texto de la etiqueta de origen
        public Color colorOrigen;
        public UnityEngine.Object objeto;   // lo que se selecciona al pulsar el nombre
        public bool esferas;                // paga con Esferas Perfectas, no con monedas
        public string nota;

        public Func<int> niveles;
        public Func<int, int> leer;               // nivel (1..) → precio
        public Action<int, int> escribir;         // null = solo lectura
        public Func<int, string> vinculo;         // != null → la casilla viene de otra fila (texto del aviso)
        public Action<int> cambiarNiveles;        // null = número de niveles fijo
        public PrecioMejora excel;                // fila de EconomiaDemo (controles de fórmula)
        public string fueraDemo;                  // != null → no se puede comprar en la demo actual (motivo)
    }

    private readonly List<Fila> filas = new List<Fila>();
    private readonly List<AgujeroSimple> agujeros = new List<AgujeroSimple>();
    private EconomiaDemo economia;

    private int pestana;
    private string busqueda = "";
    private bool mapaCalor = true;
    private bool verFormulas = true;
    private bool verFueraDemo;
    private Vector2 scroll;
    private int maxColumnas = 1;
    private int maxPrecio = 1;

    private static readonly string[] Pestanas = { "Precios por nivel", "Monedas por desgaste", "Progresión (orden previsto)" };

    private const float AnchoNombre = 230f;
    private const float AnchoOrigen = 96f;
    private const float AnchoCelda = 54f;
    private const float AnchoTotal = 70f;
    private const float AltoFila = 22f;

    private GUIStyle estiloCelda, estiloCabecera, estiloEtiqueta, estiloNombre, estiloGrupo, estiloPequeno, estiloCentrado;

    [MenuItem("Tools/PiedrasIncr/Matriz de economía (precios y monedas)")]
    public static void Abrir()
    {
        MatrizEconomia v = GetWindow<MatrizEconomia>("Matriz de economía");
        v.minSize = new Vector2(760f, 420f);
    }

    private void OnEnable()
    {
        Undo.undoRedoPerformed += Repaint;
        EditorApplication.hierarchyChanged += Recargar;
        EditorSceneManager.activeSceneChangedInEditMode += AlCambiarEscena;
        Recargar();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= Repaint;
        EditorApplication.hierarchyChanged -= Recargar;
        EditorSceneManager.activeSceneChangedInEditMode -= AlCambiarEscena;
    }

    private void AlCambiarEscena(UnityEngine.SceneManagement.Scene a, UnityEngine.SceneManagement.Scene b) => Recargar();
    private void OnFocus() => Recargar();

    // =====================================================
    // RECOGER TODO LO QUE TIENE PRECIO
    // =====================================================

    private void Recargar()
    {
        filas.Clear();
        agujeros.Clear();

        economia = AssetDatabase.LoadAssetAtPath<EconomiaDemo>(RutaEconomia);
        if (economia == null)
        {
            string[] guids = AssetDatabase.FindAssets("t:EconomiaDemo");
            if (guids.Length > 0) economia = AssetDatabase.LoadAssetAtPath<EconomiaDemo>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        if (economia != null && economia.precios != null)
            foreach (PrecioMejora p in economia.precios)
                if (p != null && !string.IsNullOrEmpty(p.id)) filas.Add(FilaExcel(p));

        // Si el Excel ya marca todos sus niveles, la fila del Excel basta (no se repite).
        foreach (ConstruccionConMonedas c in Buscar<ConstruccionConMonedas>())
            if (!ExcelMandaEnTodo(c)) filas.Add(FilaConstruccion(c));
        foreach (DesbloqueoProcesadoraMonedas d in Buscar<DesbloqueoProcesadoraMonedas>()) filas.Add(FilaProcesadora(d));
        foreach (ConstruccionAmetralladoraMonedas a in Buscar<ConstruccionAmetralladoraMonedas>())
            filas.Add(FilaTresNiveles(a, "Arma Lunar (" + a.name + ")", a.usarEconomiaDemo, ConstruccionAmetralladoraMonedas.IdEconomia,
                () => a.precioConstruccion, v => a.precioConstruccion = v, () => a.precioNivel2, v => a.precioNivel2 = v, () => a.precioNivel3, v => a.precioNivel3 = v));
        foreach (ConstruccionDianaBloopMonedas d in Buscar<ConstruccionDianaBloopMonedas>())
            filas.Add(FilaTresNiveles(d, "Lanzapiedras (" + d.name + ")", d.usarEconomiaDemo, ConstruccionDianaBloopMonedas.IdEconomia,
                () => d.precioConstruccion, v => d.precioConstruccion = v, () => d.precioNivel2, v => d.precioNivel2 = v, () => d.precioNivel3, v => d.precioNivel3 = v));
        foreach (InventarioEdificios inv in Buscar<InventarioEdificios>())
            if (inv.articulos != null)
                foreach (InventarioEdificios.Articulo art in inv.articulos)
                    if (art != null && !(inv.usarEconomiaDemo && InventarioEdificios.IdEconomia(art.tipo) != null && economia != null && economia.Tiene(InventarioEdificios.IdEconomia(art.tipo))))
                        filas.Add(FilaArticulo(inv, art));

        MarcarFueraDeDemo();
        OrdenarPorGrupos();

        agujeros.AddRange(Buscar<AgujeroSimple>());
        if (agujeros.Count == 0)
        {
            // Sin agujeros en la escena: el prefab.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab Hole"))
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (pf != null) agujeros.AddRange(pf.GetComponentsInChildren<AgujeroSimple>(true));
            }
        }
        Repaint();
    }

    // ---------- Qué se puede comprar en la demo actual ----------

    /// <summary>
    /// Marca las filas que no se pueden comprar en la demo tal y como está ahora (se ocultan salvo con
    /// "Fuera de la demo"). Se calcula con la escena abierta, así que se actualiza sola si cambia la demo.
    /// </summary>
    private void MarcarFueraDeDemo()
    {
        foreach (Fila f in filas)
        {
            if (f.excel != null)
            {
                f.fueraDemo = MotivoFueraDeDemo(f.excel.id);
                switch (f.excel.id)
                {
                    case EconomiaDemo.Ids.Cinta: f.nota = Unir(f.nota, "= Rampa en la Tienda de Estructuras" + NotaUnidades()); break;
                    case EconomiaDemo.Ids.Pared: f.nota = Unir(f.nota, "= Pared en la Tienda de Estructuras" + NotaUnidades()); break;
                    case EconomiaDemo.Ids.Libre: f.nota = Unir(f.nota, "= Libre en la Tienda de Estructuras" + NotaUnidades()); break;
                    case EconomiaDemo.Ids.Procesadora: f.nota = Unir(f.nota, "= Procesadora en la Tienda de Estructuras" + NotaUnidades()); break;
                    case EconomiaDemo.Ids.Ventilador: f.nota = Unir(f.nota, "= Ventilador en la Tienda de Estructuras" + NotaUnidades()); break;
                    case EconomiaDemo.Ids.GeneradorAranas: f.nota = Unir(f.nota, "Reparar las ruinas (nivel 1) y mejorarlo"); break;
                    case EconomiaDemo.Ids.TiendaEdificios: f.nota = Unir(f.nota, "Reparar las ruinas (nivel 1) y mejorarla"); break;
                }
            }
            else if (f.objeto is Component c && c != null && !c.gameObject.activeInHierarchy)
            {
                f.fueraDemo = "Desactivado en la escena";
            }
        }
    }

    private static string MotivoFueraDeDemo(string id)
    {
        switch (id)
        {
            case EconomiaDemo.Ids.Martillo:
                return "Ya no se compra: el martillo está disponible desde el principio";

            case EconomiaDemo.Ids.Iman:
            case EconomiaDemo.Ids.ImanAlcance:
                foreach (TiendaHolografica t in Buscar<TiendaHolografica>())
                    if (t.mostrarIman && t.gameObject.activeInHierarchy) return null;
                return "La tienda no enseña el Imán (TiendaHolografica.mostrarIman)";

            case EconomiaDemo.Ids.TorbellinoAlcance:
            case EconomiaDemo.Ids.TorbellinoMovilidad:
                foreach (HerramientaTorbellino h in Buscar<HerramientaTorbellino>())
                    if (!h.nivelesUnificados) return null;
                return "El Torbellino usa nivel unificado: se mejora con su propia fila";

            case EconomiaDemo.Ids.Bot:
                foreach (GeneradorAranas g in Buscar<GeneradorAranas>())
                    if (g.gameObject.activeInHierarchy) return null;
                return "No hay Generador de Arañas activo en la escena";

            default:
                return null;
        }
    }

    // Cada nivel es una unidad comprada; con compras infinitas, pasado el último se repite su precio.
    private static string NotaUnidades()
    {
        foreach (InventarioEdificios inv in Buscar<InventarioEdificios>())
            if (inv.comprasInfinitas) return " (Nv = unidad; después del último, infinitas a ese precio)";
        return " (Nv = unidad; después del último, AGOTADO)";
    }

    private static string Unir(string a, string b) => string.IsNullOrEmpty(a) ? b : a + " · " + b;

    private static List<T> Buscar<T>() where T : Component
    {
        List<T> lista = new List<T>();
        foreach (T c in Resources.FindObjectsOfTypeAll<T>())
        {
            if (c == null || EditorUtility.IsPersistent(c)) continue;               // assets y prefabs fuera
            if (!c.gameObject.scene.IsValid() || c.hideFlags != HideFlags.None) continue;
            lista.Add(c);
        }
        lista.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return lista;
    }

    // ---------- Filas del Excel ----------

    private Fila FilaExcel(PrecioMejora p)
    {
        return new Fila
        {
            nombre = EconomiaDemo.NombreVisible(p.id),
            grupo = EsEstructura(p.id) ? GrupoEstructuras
                  : p.extra ? "Excel · compras extra (tienda)" : "Excel · progresión principal",
            origen = "EXCEL",
            colorOrigen = new Color(0.25f, 0.55f, 0.95f),
            objeto = economia,
            esferas = p.pagaCon == PagoMejora.EsferasPerfectas,
            excel = p,
            nota = p.primerNivelGratis ? "Nivel 1 gratis" : null,
            niveles = () => p.nivelesMax,
            leer = n => economia.Coste(p.id, n),
            escribir = (n, v) => CambiarEconomia(() =>
            {
                if (p.costesFijos == null || p.costesFijos.Length < p.nivelesMax)
                {
                    // De fórmula a precios fijos: se congelan los valores actuales y se cambia el tocado.
                    int[] fijos = new int[p.nivelesMax];
                    for (int i = 0; i < fijos.Length; i++) fijos[i] = economia.Coste(p.id, i + 1);
                    p.costesFijos = fijos;
                }
                p.costesFijos[n - 1] = Mathf.Max(0, v);
            }),
            cambiarNiveles = nuevo => CambiarEconomia(() =>
            {
                nuevo = Mathf.Max(1, nuevo);
                if (p.costesFijos != null && p.costesFijos.Length > 0)
                {
                    int[] fijos = new int[nuevo];
                    for (int i = 0; i < nuevo; i++)
                        fijos[i] = i < p.costesFijos.Length ? p.costesFijos[i]
                                 : (p.costesFijos.Length > 0 ? Mathf.RoundToInt(p.costesFijos[p.costesFijos.Length - 1] * Mathf.Max(1f, p.multiplicador)) : p.costeBase);
                    p.costesFijos = fijos;
                }
                p.nivelesMax = nuevo;
            })
        };
    }

    private const string GrupoEstructuras = "Estructuras (construir, reparar y mejorar)";

    // Orden de los grupos en la tabla (los que no estén aquí van al final, en el orden en que salen).
    private static readonly string[] OrdenGrupos =
    {
        "Excel · progresión principal",
        GrupoEstructuras,
        "Excel · compras extra (tienda)",
        "Edificios con monedas (escena)",
        "Inventario de construcción (precio por unidad)"
    };

    // Junta las filas de cada grupo (las del Excel y las de la escena del mismo grupo, seguidas).
    private void OrdenarPorGrupos()
    {
        List<Fila> ordenadas = new List<Fila>();
        foreach (string g in OrdenGrupos)
            foreach (Fila f in filas)
                if (f.grupo == g) ordenadas.Add(f);
        foreach (Fila f in filas)
            if (!ordenadas.Contains(f)) ordenadas.Add(f);
        filas.Clear();
        filas.AddRange(ordenadas);
    }

    private bool ExcelMandaEnTodo(ConstruccionConMonedas c)
    {
        if (c.niveles == null || c.niveles.Count == 0) return false;
        for (int n = 1; n <= c.niveles.Count; n++)
            if (!ExcelManda(c.idEconomia, n)) return false;
        return true;
    }

    // Nombre con el que se reconoce cada edificio de la escena.
    private static string NombreConstruccion(ConstruccionConMonedas c)
    {
        switch (c.tipo)
        {
            case ConstruccionConMonedas.Tipo.GeneradorAranas: return "Tienda de arañas (reparar y mejorar)";
            case ConstruccionConMonedas.Tipo.TiendaEdificios: return "Mesa de crafteo de estructuras (reparar y mejorar)";
            case ConstruccionConMonedas.Tipo.Fisionador: return "Fisionador (reparar y mejorar)";
            default: return c.nombre;
        }
    }

    // Lo que se construye en la Tienda de Estructuras o se repara con monedas: van juntos en la matriz.
    private static bool EsEstructura(string id)
    {
        switch (id)
        {
            case EconomiaDemo.Ids.Bot:
            case EconomiaDemo.Ids.Cinta:
            case EconomiaDemo.Ids.Pared:
            case EconomiaDemo.Ids.Libre:
            case EconomiaDemo.Ids.Procesadora:
            case EconomiaDemo.Ids.Ventilador:
            case EconomiaDemo.Ids.GeneradorAranas:
            case EconomiaDemo.Ids.TiendaEdificios:
            case EconomiaDemo.Ids.Fisionador:
            case EconomiaDemo.Ids.Lanzapiedras:
            case EconomiaDemo.Ids.ArmaLunar:
                return true;
            default:
                return false;
        }
    }

    private void CambiarEconomia(Action cambio)
    {
        Undo.RecordObject(economia, "Matriz de economía");
        cambio();
        EditorUtility.SetDirty(economia);
    }

    // ---------- Filas de la escena ----------

    private Fila FilaConstruccion(ConstruccionConMonedas c)
    {
        Fila f = FilaEscena(c, NombreConstruccion(c), GrupoEstructuras);
        f.niveles = () => c.niveles != null ? c.niveles.Count : 0;
        f.vinculo = n => ExcelManda(c.idEconomia, n) ? "Este nivel lo marca el Excel ('" + c.idEconomia + "'). Cámbialo en su fila." : null;
        f.leer = n =>
        {
            int respaldo = Mathf.Max(1, c.niveles[n - 1].precio);
            if (!ExcelManda(c.idEconomia, n)) return respaldo;
            int delExcel = economia.Coste(c.idEconomia, n);
            return delExcel > 0 ? delExcel : respaldo;
        };
        f.escribir = (n, v) => CambiarEscena(c, () => c.niveles[n - 1].precio = Mathf.Max(1, v));
        f.cambiarNiveles = nuevo => CambiarEscena(c, () =>
        {
            nuevo = Mathf.Max(1, nuevo);
            while (c.niveles.Count > nuevo) c.niveles.RemoveAt(c.niveles.Count - 1);
            while (c.niveles.Count < nuevo)
            {
                int ultimo = c.niveles.Count > 0 ? c.niveles[c.niveles.Count - 1].precio : 20;
                c.niveles.Add(new ConstruccionConMonedas.Nivel { precio = ultimo * 2 });
            }
        });
        if (c.tipo == ConstruccionConMonedas.Tipo.GeneradorAranas && c.aranasExtraPorNivel > 0)
            f.nota = "+" + c.aranasExtraPorNivel + " arañas por nivel";
        return f;
    }

    private Fila FilaProcesadora(DesbloqueoProcesadoraMonedas d)
    {
        Fila f = FilaEscena(d, "Procesadora fija (construir y mejorar)", GrupoEstructuras);
        f.nota = "Objeto '" + d.name + "' de la escena";
        f.niveles = () => 3;
        f.leer = n => n == 1 ? d.monedasNecesarias : n == 2 ? d.precioNivel2 : d.precioNivel3;
        f.escribir = (n, v) => CambiarEscena(d, () =>
        {
            v = Mathf.Max(1, v);
            if (n == 1) d.monedasNecesarias = v; else if (n == 2) d.precioNivel2 = v; else d.precioNivel3 = v;
        });
        return f;
    }

    private Fila FilaTresNiveles(Component c, string nombre, bool usaExcel, string id,
                                 Func<int> l1, Action<int> e1, Func<int> l2, Action<int> e2, Func<int> l3, Action<int> e3)
    {
        Fila f = FilaEscena(c, nombre, "Edificios con monedas (escena)");
        f.niveles = () => 3;
        if (usaExcel && economia != null && economia.Tiene(id))
        {
            f.vinculo = n => "Usa el Excel ('" + id + "'): cámbialo en su fila, o desmarca 'Usar Economia Demo' en el componente.";
            f.leer = n => n <= economia.NivelesMax(id) ? economia.Coste(id, n) : 0;
            f.nota = "Precios del Excel";
        }
        else
        {
            f.leer = n => n == 1 ? l1() : n == 2 ? l2() : l3();
            f.escribir = (n, v) => CambiarEscena(c, () => { v = Mathf.Max(1, v); if (n == 1) e1(v); else if (n == 2) e2(v); else e3(v); });
        }
        return f;
    }

    private Fila FilaArticulo(InventarioEdificios inv, InventarioEdificios.Articulo art)
    {
        Fila f = FilaEscena(inv, "Construir: " + art.tipo, "Inventario de construcción (precio por unidad)");
        f.niveles = () => 1;
        f.leer = n => art.precioMonedas;
        f.escribir = (n, v) => CambiarEscena(inv, () => art.precioMonedas = Mathf.Max(1, v));
        f.nota = "máx. " + art.maximoEnMochila + " en la mochila";
        return f;
    }

    private Fila FilaEscena(Component c, string nombre, string grupo)
    {
        return new Fila
        {
            nombre = nombre,
            grupo = grupo,
            origen = "ESCENA",
            colorOrigen = new Color(0.95f, 0.6f, 0.2f),
            objeto = c
        };
    }

    private bool ExcelManda(string id, int nivel)
    {
        if (string.IsNullOrEmpty(id) || economia == null) return false;
        PrecioMejora p = economia.BuscarPrecio(id);
        return p != null && nivel >= 1 && nivel <= p.nivelesMax && economia.Coste(id, nivel) > 0;
    }

    private static void CambiarEscena(Component c, Action cambio)
    {
        Undo.RecordObject(c, "Matriz de economía");
        cambio();
        EditorUtility.SetDirty(c);
        if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        if (c.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
    }

    // =====================================================
    // DIBUJO
    // =====================================================

    private void PrepararEstilos()
    {
        if (estiloCelda != null) return;
        estiloCelda = new GUIStyle(EditorStyles.textField) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        estiloCelda.normal.background = null; estiloCelda.focused.background = null; estiloCelda.hover.background = null;
        estiloCabecera = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
        estiloEtiqueta = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
        estiloEtiqueta.normal.textColor = Color.white;
        estiloNombre = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
        estiloGrupo = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
        estiloPequeno = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        estiloCentrado = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
    }

    private void OnGUI()
    {
        PrepararEstilos();

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            pestana = GUILayout.Toolbar(pestana, Pestanas, EditorStyles.toolbarButton, GUILayout.Width(520f));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refrescar", EditorStyles.toolbarButton, GUILayout.Width(70f))) Recargar();
        }

        if (economia == null)
            EditorGUILayout.HelpBox("No encuentro EconomiaDemo (" + RutaEconomia + "). Solo se ven los precios de la escena.", MessageType.Warning);

        switch (pestana)
        {
            case 0: DibujarPrecios(); break;
            case 1: DibujarDesgaste(); break;
            case 2: DibujarProgresion(); break;
        }
    }

    // ---------- Pestaña 1: matriz de precios ----------

    private void DibujarPrecios()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            busqueda = GUILayout.TextField(busqueda, EditorStyles.toolbarSearchField, GUILayout.Width(220f));
            mapaCalor = GUILayout.Toggle(mapaCalor, "Mapa de calor", EditorStyles.toolbarButton, GUILayout.Width(95f));
            verFormulas = GUILayout.Toggle(verFormulas, "Fórmulas del Excel", EditorStyles.toolbarButton, GUILayout.Width(120f));
            int ocultas = 0;
            foreach (Fila f in filas) if (f.fueraDemo != null) ocultas++;
            verFueraDemo = GUILayout.Toggle(verFueraDemo,
                new GUIContent("Fuera de la demo (" + ocultas + ")", "Enseña también lo que hoy no se puede comprar en la demo (en gris)."),
                EditorStyles.toolbarButton, GUILayout.Width(130f));
            GUILayout.FlexibleSpace();
            if (economia != null && GUILayout.Button("Seleccionar EconomiaDemo", EditorStyles.toolbarButton)) Selection.activeObject = economia;
        }

        // Escala del mapa de calor y número de columnas.
        maxColumnas = 1; maxPrecio = 1;
        foreach (Fila f in filas)
        {
            if (f.fueraDemo != null && !verFueraDemo) continue;
            int n = f.niveles();
            maxColumnas = Mathf.Max(maxColumnas, n);
            if (f.fueraDemo != null) continue; // no estira el mapa de calor
            if (!f.esferas) for (int i = 1; i <= n; i++) maxPrecio = Mathf.Max(maxPrecio, f.leer(i));
        }

        DibujarLeyenda();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DibujarCabecera();

        string grupoActual = null;
        foreach (Fila f in filas)
        {
            if (f.fueraDemo != null && !verFueraDemo) continue;
            if (!string.IsNullOrEmpty(busqueda) && f.nombre.IndexOf(busqueda, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (f.grupo != grupoActual)
            {
                grupoActual = f.grupo;
                GUILayout.Space(8f);
                EditorGUILayout.LabelField(grupoActual, estiloGrupo);
            }
            DibujarFila(f);
        }

        GUILayout.Space(10f);
        DibujarResumen();
        EditorGUILayout.EndScrollView();
    }

    private void DibujarLeyenda()
    {
        Rect r = GUILayoutUtility.GetRect(10f, 20f, GUILayout.ExpandWidth(true));
        r.x += 6f;
        GUI.Label(new Rect(r.x, r.y, 70f, r.height), "Barato", EditorStyles.miniLabel);
        Rect barra = new Rect(r.x + 44f, r.y + 5f, 180f, 10f);
        for (int i = 0; i < 60; i++)
            EditorGUI.DrawRect(new Rect(barra.x + i * 3f, barra.y, 3f, barra.height), ColorCalor(i / 59f));
        GUI.Label(new Rect(barra.xMax + 4f, r.y, 260f, r.height), "Caro (máx. " + maxPrecio + " monedas)", EditorStyles.miniLabel);
        float x = barra.xMax + 150f;
        Chip(new Rect(x, r.y + 2f, 52f, 16f), "EXCEL", new Color(0.25f, 0.55f, 0.95f)); x += 56f;
        Chip(new Rect(x, r.y + 2f, 58f, 16f), "ESCENA", new Color(0.95f, 0.6f, 0.2f)); x += 62f;
        Chip(new Rect(x, r.y + 2f, 70f, 16f), "◆ ESFERAS", new Color(0.62f, 0.35f, 0.9f)); x += 74f;
        Chip(new Rect(x, r.y + 2f, 84f, 16f), "→ DEL EXCEL", new Color(0.35f, 0.35f, 0.4f));
    }

    private void DibujarCabecera()
    {
        Rect r = GUILayoutUtility.GetRect(AnchoNombre + AnchoOrigen + maxColumnas * AnchoCelda + AnchoTotal + 70f, AltoFila);
        EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.25f));
        float x = r.x + 4f;
        GUI.Label(new Rect(x, r.y, AnchoNombre, r.height), "Elemento", EditorStyles.boldLabel); x += AnchoNombre;
        GUI.Label(new Rect(x, r.y, AnchoOrigen, r.height), "Origen", estiloCabecera); x += AnchoOrigen;
        for (int i = 1; i <= maxColumnas; i++, x += AnchoCelda)
            GUI.Label(new Rect(x, r.y, AnchoCelda, r.height), "Nv " + i, estiloCabecera);
        GUI.Label(new Rect(x, r.y, AnchoTotal, r.height), "Total", estiloCabecera); x += AnchoTotal;
        GUI.Label(new Rect(x, r.y, 70f, r.height), "Niveles", estiloCabecera);
    }

    private void DibujarFila(Fila f)
    {
        int n = f.niveles();
        bool conFormula = verFormulas && f.excel != null;
        Rect r = GUILayoutUtility.GetRect(AnchoNombre + AnchoOrigen + maxColumnas * AnchoCelda + AnchoTotal + 70f, conFormula ? AltoFila + 18f : AltoFila);
        if (Event.current.type == EventType.Repaint)
            EditorGUI.DrawRect(new Rect(r.x, r.y + r.height - 1f, r.width, 1f), new Color(0f, 0f, 0f, 0.2f));

        Rect fila = new Rect(r.x, r.y, r.width, AltoFila);
        float x = fila.x + 4f;

        // Nombre (selecciona el objeto) y nota.
        GUIContent contenido = new GUIContent(f.nombre, "Clic: seleccionar " + (f.objeto != null ? f.objeto.name : ""));
        if (GUI.Button(new Rect(x, fila.y + 1f, AnchoNombre - 8f, AltoFila - 2f), contenido, estiloNombre) && f.objeto != null)
        {
            Selection.activeObject = f.objeto;
            EditorGUIUtility.PingObject(f.objeto);
        }
        x += AnchoNombre;

        Chip(new Rect(x + 8f, fila.y + 3f, AnchoOrigen - 16f, AltoFila - 6f), f.esferas ? "◆ " + f.origen : f.origen,
             f.esferas ? new Color(0.62f, 0.35f, 0.9f) : f.colorOrigen);
        x += AnchoOrigen;

        int total = 0;
        for (int nivel = 1; nivel <= maxColumnas; nivel++, x += AnchoCelda)
        {
            Rect celda = new Rect(x + 2f, fila.y + 2f, AnchoCelda - 4f, AltoFila - 4f);
            if (nivel > n)
            {
                EditorGUI.DrawRect(celda, new Color(0f, 0f, 0f, 0.08f));
                continue;
            }
            int valor = f.leer(nivel);
            total += valor;
            DibujarCelda(f, nivel, valor, celda);
        }

        GUI.Label(new Rect(x, fila.y, AnchoTotal, AltoFila), total + (f.esferas ? " ◆" : ""), estiloCentrado);
        x += AnchoTotal;

        if (f.cambiarNiveles != null)
        {
            if (GUI.Button(new Rect(x + 4f, fila.y + 2f, 22f, AltoFila - 4f), new GUIContent("−", "Quitar el último nivel")) && n > 1) f.cambiarNiveles(n - 1);
            GUI.Label(new Rect(x + 26f, fila.y, 18f, AltoFila), n.ToString(), estiloCentrado);
            if (GUI.Button(new Rect(x + 44f, fila.y + 2f, 22f, AltoFila - 4f), new GUIContent("+", "Añadir un nivel"))) f.cambiarNiveles(n + 1);
        }

        // Segunda línea: fórmula del Excel (base × mult^(N-1)) o precios fijos.
        if (conFormula) DibujarFormula(f.excel, new Rect(r.x + 4f, r.y + AltoFila - 2f, r.width, 18f));
        string nota = f.fueraDemo != null ? "FUERA DE LA DEMO: " + f.fueraDemo : f.nota;
        if (!string.IsNullOrEmpty(nota))
            GUI.Label(new Rect(x + 72f, fila.y, 420f, AltoFila), nota, f.fueraDemo != null ? EditorStyles.miniLabel : EditorStyles.centeredGreyMiniLabel);

        // Lo que no está en la demo se ve apagado (se puede seguir editando).
        if (f.fueraDemo != null && Event.current.type == EventType.Repaint)
            EditorGUI.DrawRect(new Rect(r.x, r.y, x + 70f - r.x, r.height), new Color(0.13f, 0.13f, 0.15f, 0.6f));
    }

    private void DibujarCelda(Fila f, int nivel, int valor, Rect celda)
    {
        string vinculo = f.vinculo != null ? f.vinculo(nivel) : null;
        bool soloLectura = f.escribir == null || vinculo != null;

        Color fondo = f.esferas ? new Color(0.5f, 0.3f, 0.75f)
                    : valor <= 0 ? new Color(0.3f, 0.6f, 0.35f)
                    : mapaCalor ? ColorCalor(Mathf.Log(valor + 1f) / Mathf.Log(maxPrecio + 1f))
                    : new Color(0.3f, 0.3f, 0.3f);
        if (soloLectura) fondo = Color.Lerp(fondo, new Color(0.3f, 0.3f, 0.35f), 0.55f);
        EditorGUI.DrawRect(celda, fondo);

        Color texto = Luminancia(fondo) > 0.55f ? Color.black : Color.white;
        estiloCelda.normal.textColor = estiloCelda.focused.textColor = estiloCelda.hover.textColor = texto;

        if (soloLectura)
        {
            string tooltip = vinculo ?? "Solo lectura";
            GUI.Label(celda, new GUIContent(valor <= 0 ? "GRATIS" : (vinculo != null ? "→" : "") + valor, tooltip), estiloCelda);
            return;
        }

        if (valor <= 0 && !f.esferas)
        {
            // Gratis: se puede escribir encima igual.
            GUI.Label(celda, new GUIContent("", "Gratis (0)"), estiloCelda);
        }
        EditorGUI.BeginChangeCheck();
        int nuevo = EditorGUI.DelayedIntField(celda, valor, estiloCelda);
        if (EditorGUI.EndChangeCheck() && nuevo != valor) f.escribir(nivel, nuevo);
    }

    private void DibujarFormula(PrecioMejora p, Rect r)
    {
        bool fijos = p.costesFijos != null && p.costesFijos.Length > 0;
        float x = r.x + 14f;
        if (!fijos)
        {
            GUI.Label(new Rect(x, r.y, 50f, r.height), "Fórmula:", EditorStyles.miniLabel); x += 50f;
            EditorGUI.BeginChangeCheck();
            GUI.Label(new Rect(x, r.y, 30f, r.height), "base", EditorStyles.miniLabel); x += 30f;
            int b = EditorGUI.DelayedIntField(new Rect(x, r.y + 1f, 44f, r.height - 2f), p.costeBase, EditorStyles.miniTextField); x += 50f;
            GUI.Label(new Rect(x, r.y, 14f, r.height), "×", EditorStyles.miniLabel); x += 14f;
            float m = EditorGUI.DelayedFloatField(new Rect(x, r.y + 1f, 40f, r.height - 2f), p.multiplicador, EditorStyles.miniTextField); x += 44f;
            GUI.Label(new Rect(x, r.y, 70f, r.height), "^(nivel−1)", EditorStyles.miniLabel); x += 70f;
            if (EditorGUI.EndChangeCheck()) CambiarEconomia(() => { p.costeBase = Mathf.Max(0, b); p.multiplicador = Mathf.Max(0.01f, m); });

            bool gratis = GUI.Toggle(new Rect(x, r.y, 120f, r.height), p.primerNivelGratis, "Nivel 1 gratis", EditorStyles.miniLabel);
            if (gratis != p.primerNivelGratis) CambiarEconomia(() => p.primerNivelGratis = gratis);
            x += 110f;
            GUI.Label(new Rect(x, r.y, 300f, r.height), "(edita una casilla para pasar a precios fijos)", EditorStyles.centeredGreyMiniLabel);
        }
        else
        {
            GUI.Label(new Rect(x, r.y, 230f, r.height), "Precios fijos por nivel (no usa la fórmula)", EditorStyles.miniLabel); x += 236f;
            if (GUI.Button(new Rect(x, r.y + 1f, 150f, r.height - 2f), "Volver a la fórmula", EditorStyles.miniButton))
                CambiarEconomia(() => p.costesFijos = new int[0]);
        }
    }

    private void DibujarResumen()
    {
        int principal = 0, extra = 0, escena = 0, esferas = 0;
        foreach (Fila f in filas)
        {
            if (f.fueraDemo != null) continue; // el resumen es solo de la demo
            int t = 0;
            for (int i = 1; i <= f.niveles(); i++) t += f.leer(i);
            if (f.esferas) { esferas += t; continue; }
            if (f.vinculo != null && f.escribir == null) continue; // ya contado en su fila del Excel
            if (f.excel != null) { if (f.excel.extra) extra += t; else principal += t; }
            else escena += t;
        }
        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
        {
            Bloque("Progresión principal (Excel)", principal + " monedas");
            Bloque("Compras extra (Excel)", extra + " monedas");
            Bloque("Edificios / inventario (escena)", escena + " monedas");
            Bloque("Esferas Perfectas", esferas + " ◆");
        }
    }

    private void Bloque(string titulo, string valor)
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(150f)))
        {
            EditorGUILayout.LabelField(titulo, EditorStyles.miniLabel);
            EditorGUILayout.LabelField(valor, estiloGrupo);
        }
    }

    // ---------- Pestaña 2: monedas por desgaste ----------

    private void DibujarDesgaste()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (agujeros.Count == 0)
            EditorGUILayout.HelpBox("No hay ningún AgujeroSimple en la escena abierta ni el prefab Hole.", MessageType.Info);

        foreach (AgujeroSimple a in agujeros)
        {
            if (a == null) continue;
            bool esPrefab = EditorUtility.IsPersistent(a);
            GUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(a.name + (esPrefab ? "  (prefab)" : ""), estiloNombre)) { Selection.activeObject = a; EditorGUIUtility.PingObject(a); }
                    GUILayout.FlexibleSpace();
                    bool dar = GUILayout.Toggle(a.darMonedasPorTramos, "Da monedas al tragar piedras");
                    if (dar != a.darMonedasPorTramos) CambiarAgujero(a, () => a.darMonedasPorTramos = dar);
                }

                DibujarBarraDesgaste(a);

                // Tramos: el de más arriba se mira primero.
                EditorGUILayout.LabelField("Tramos (se mira de arriba abajo: el primero que se cumple da las monedas)", EditorStyles.miniBoldLabel);
                Tramo(a, "Perfecta", a.umbralPerfecto, a.premioPerfecto, (u, p) => { a.umbralPerfecto = u; a.premioPerfecto = p; });
                Tramo(a, "Buena", a.umbralBueno, a.premioBueno, (u, p) => { a.umbralBueno = u; a.premioBueno = p; });
                Tramo(a, "Aceptable", a.umbralAceptable, a.premioAceptable, (u, p) => { a.umbralAceptable = u; a.premioAceptable = p; });
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Resto (por debajo)", GUILayout.Width(150f));
                    GUILayout.Space(position.width * 0.35f + 8f);
                    int m = EditorGUILayout.DelayedIntField(a.premioMalo, GUILayout.Width(60f));
                    GUILayout.Label("monedas");
                    if (m != a.premioMalo) CambiarAgujero(a, () => a.premioMalo = Mathf.Max(0, m));
                }

                if (!(a.umbralPerfecto >= a.umbralBueno && a.umbralBueno >= a.umbralAceptable))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.HelpBox("Los umbrales no van de mayor a menor: algún tramo nunca se alcanza (mira la barra).", MessageType.Warning);
                        if (GUILayout.Button("Ordenar", GUILayout.Width(80f), GUILayout.Height(38f))) OrdenarTramos(a);
                    }
                }

                DibujarTablaDesgaste(a);
            }
        }

        if (economia != null)
        {
            GUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Otros premios por piedra (EconomiaDemo)", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                int bonus = EditorGUILayout.IntField(new GUIContent("Bonus esfera perfecta", "Monedas extra al hacer una esfera perfecta."), economia.bonusEsferaPerfecta);
                float gas = EditorGUILayout.FloatField(new GUIContent("Gasolina máx. por piedra", "Fracción del tanque con desgaste 100 %."), economia.gasolinaMaxPorPiedra);
                float k = EditorGUILayout.Slider(new GUIContent("Curva de gasolina (k)", "Gasolina = máx × desgaste^k"), economia.curvaK, 0.2f, 6f);
                if (EditorGUI.EndChangeCheck()) CambiarEconomia(() => { economia.bonusEsferaPerfecta = Mathf.Max(0, bonus); economia.gasolinaMaxPorPiedra = Mathf.Max(0f, gas); economia.curvaK = k; });

                Rect r = GUILayoutUtility.GetRect(10f, 40f, GUILayout.ExpandWidth(true));
                r.xMin += 4f; r.xMax -= 4f;
                EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.25f));
                for (int i = 0; i <= 100; i++)
                {
                    float v = Mathf.Pow(i / 100f, economia.curvaK);
                    float w = r.width / 101f;
                    EditorGUI.DrawRect(new Rect(r.x + i * w, r.yMax - v * r.height, Mathf.Ceil(w), v * r.height), new Color(0.95f, 0.75f, 0.2f, 0.9f));
                }
                GUI.Label(new Rect(r.x + 4f, r.y, 300f, 16f), "Gasolina según desgaste (0 % → 100 %)", EditorStyles.whiteMiniLabel);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void Tramo(AgujeroSimple a, string nombre, float umbral, int premio, Action<float, int> asignar)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(nombre + " desde", GUILayout.Width(150f));
            float u = EditorGUILayout.Slider(umbral, 0f, 100f, GUILayout.Width(position.width * 0.35f));
            GUILayout.Label("%", GUILayout.Width(14f));
            int p = EditorGUILayout.DelayedIntField(premio, GUILayout.Width(60f));
            GUILayout.Label("monedas");
            if (!Mathf.Approximately(u, umbral) || p != premio) CambiarAgujero(a, () => asignar(Mathf.Round(u), Mathf.Max(0, p)));
        }
    }

    private static int MonedasCon(AgujeroSimple a, float pureza)
    {
        // Igual que AgujeroSimple.CalcularRecompensa.
        if (pureza >= a.umbralPerfecto) return a.premioPerfecto;
        if (pureza >= a.umbralBueno) return a.premioBueno;
        if (pureza >= a.umbralAceptable) return a.premioAceptable;
        return a.premioMalo;
    }

    private void DibujarBarraDesgaste(AgujeroSimple a)
    {
        int max = Mathf.Max(1, Mathf.Max(a.premioPerfecto, a.premioBueno, a.premioAceptable, a.premioMalo));
        Rect r = GUILayoutUtility.GetRect(10f, 46f, GUILayout.ExpandWidth(true));
        r.xMin += 4f; r.xMax -= 4f;
        Rect barra = new Rect(r.x, r.y + 4f, r.width, 26f);
        float w = barra.width / 101f;

        int inicio = 0;
        for (int i = 0; i <= 101; i++)
        {
            bool corte = i == 101 || MonedasCon(a, i) != MonedasCon(a, inicio);
            if (!corte) continue;
            int m = MonedasCon(a, inicio);
            Color c = !a.darMonedasPorTramos ? new Color(0.3f, 0.3f, 0.3f) : m <= 0 ? new Color(0.25f, 0.25f, 0.28f) : ColorCalor(m / (float)max);
            Rect seg = new Rect(barra.x + inicio * w, barra.y, (i - inicio) * w, barra.height);
            EditorGUI.DrawRect(seg, c);
            EditorGUI.DrawRect(new Rect(seg.x, seg.y, 1f, seg.height), new Color(0f, 0f, 0f, 0.5f));
            GUIStyle s = new GUIStyle(estiloCentrado); s.normal.textColor = Luminancia(c) > 0.55f ? Color.black : Color.white;
            if (seg.width > 26f) GUI.Label(seg, m + " mon.", s);
            inicio = i;
        }
        for (int p = 0; p <= 100; p += 10)
            GUI.Label(new Rect(barra.x + p * w - 14f, barra.yMax, 28f, 14f), p + "%", EditorStyles.centeredGreyMiniLabel);
    }

    private void DibujarTablaDesgaste(AgujeroSimple a)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("Desgaste →", EditorStyles.miniBoldLabel, GUILayout.Width(70f));
            for (int p = 0; p <= 100; p += 10)
                GUILayout.Label(p + "%: " + MonedasCon(a, p), EditorStyles.miniLabel, GUILayout.Width(50f));
        }
    }

    private void OrdenarTramos(AgujeroSimple a)
    {
        CambiarAgujero(a, () =>
        {
            var t = new List<KeyValuePair<float, int>>
            {
                new KeyValuePair<float, int>(a.umbralPerfecto, a.premioPerfecto),
                new KeyValuePair<float, int>(a.umbralBueno, a.premioBueno),
                new KeyValuePair<float, int>(a.umbralAceptable, a.premioAceptable)
            };
            t.Sort((x, y) => y.Key.CompareTo(x.Key));
            a.umbralPerfecto = t[0].Key; a.premioPerfecto = t[0].Value;
            a.umbralBueno = t[1].Key; a.premioBueno = t[1].Value;
            a.umbralAceptable = t[2].Key; a.premioAceptable = t[2].Value;
        });
    }

    private static void CambiarAgujero(AgujeroSimple a, Action cambio)
    {
        Undo.RecordObject(a, "Matriz de economía");
        cambio();
        EditorUtility.SetDirty(a);
        if (!EditorUtility.IsPersistent(a))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(a)) PrefabUtility.RecordPrefabInstancePropertyModifications(a);
            EditorSceneManager.MarkSceneDirty(a.gameObject.scene);
        }
    }

    // ---------- Pestaña 3: progresión prevista ----------

    private void DibujarProgresion()
    {
        if (economia == null || economia.ordenCompras == null || economia.ordenCompras.Count == 0)
        {
            EditorGUILayout.HelpBox("EconomiaDemo no tiene orden de compras previsto.", MessageType.Info);
            return;
        }

        EditorGUILayout.HelpBox("Orden de compras previsto (hoja PROGRESION del Excel) con los precios actuales: " +
                                "cuánto cuesta cada paso, lo acumulado y las monedas por minuto que hacen falta para llegar a tiempo.", MessageType.None);

        int acumulado = 0;
        int maxPaso = 1;
        foreach (PasoCompra p in economia.ordenCompras)
            if (p != null && economia.Tiene(p.id) && economia.PagaCon(p.id) == PagoMejora.Monedas && p.nivel <= economia.NivelesMax(p.id))
                maxPaso = Mathf.Max(maxPaso, economia.Coste(p.id, p.nivel));

        scroll = EditorGUILayout.BeginScrollView(scroll);
        Rect cab = GUILayoutUtility.GetRect(10f, AltoFila, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(cab, new Color(0f, 0f, 0f, 0.25f));
        GUI.Label(new Rect(cab.x + 4f, cab.y, 60f, cab.height), "Minuto", EditorStyles.boldLabel);
        GUI.Label(new Rect(cab.x + 64f, cab.y, 200f, cab.height), "Compra", EditorStyles.boldLabel);
        GUI.Label(new Rect(cab.x + 264f, cab.y, 70f, cab.height), "Precio", estiloCabecera);
        GUI.Label(new Rect(cab.x + 334f, cab.y, 80f, cab.height), "Acumulado", estiloCabecera);
        GUI.Label(new Rect(cab.x + 414f, cab.y, 90f, cab.height), "Monedas/min", estiloCabecera);

        float minutoAnterior = 0f;
        foreach (PasoCompra p in economia.ordenCompras)
        {
            if (p == null) continue;
            bool valido = economia.Tiene(p.id) && p.nivel >= 1 && p.nivel <= economia.NivelesMax(p.id);
            bool esferas = valido && economia.PagaCon(p.id) == PagoMejora.EsferasPerfectas;
            int coste = valido ? economia.Coste(p.id, p.nivel) : 0;
            if (valido && !esferas) acumulado += coste;

            Rect r = GUILayoutUtility.GetRect(10f, AltoFila, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(r.x + 4f, r.y, 60f, r.height), p.minutoPrevisto.ToString("0.0"));
            GUI.Label(new Rect(r.x + 64f, r.y, 200f, r.height), EconomiaDemo.NombreVisible(p.id) + "  Nv " + p.nivel, estiloNombre);

            Rect celda = new Rect(r.x + 266f, r.y + 2f, 66f, r.height - 4f);
            Color fondo = !valido ? new Color(0.6f, 0.15f, 0.15f) : esferas ? new Color(0.5f, 0.3f, 0.75f)
                        : coste <= 0 ? new Color(0.3f, 0.6f, 0.35f) : ColorCalor(Mathf.Log(coste + 1f) / Mathf.Log(maxPaso + 1f));
            EditorGUI.DrawRect(celda, fondo);
            GUIStyle s = new GUIStyle(estiloCentrado); s.normal.textColor = Luminancia(fondo) > 0.55f ? Color.black : Color.white;
            GUI.Label(celda, !valido ? "¿?" : coste <= 0 ? "GRATIS" : coste + (esferas ? " ◆" : ""), s);

            GUI.Label(new Rect(r.x + 334f, r.y, 80f, r.height), acumulado.ToString(), estiloCentrado);
            float minutos = Mathf.Max(0.1f, p.minutoPrevisto - minutoAnterior);
            GUI.Label(new Rect(r.x + 414f, r.y, 90f, r.height), esferas ? "-" : (coste / minutos).ToString("0.0"), estiloCentrado);

            // Barra del acumulado.
            Rect barra = new Rect(r.x + 510f, r.y + 6f, Mathf.Max(0f, r.width - 520f), r.height - 12f);
            EditorGUI.DrawRect(barra, new Color(0f, 0f, 0f, 0.2f));
            float total = Mathf.Max(1f, TotalProgresion());
            EditorGUI.DrawRect(new Rect(barra.x, barra.y, barra.width * acumulado / total, barra.height), new Color(0.95f, 0.75f, 0.2f, 0.85f));
            minutoAnterior = p.minutoPrevisto;
        }
        EditorGUILayout.EndScrollView();
    }

    private int TotalProgresion()
    {
        int t = 0;
        foreach (PasoCompra p in economia.ordenCompras)
            if (p != null && economia.Tiene(p.id) && p.nivel >= 1 && p.nivel <= economia.NivelesMax(p.id) && economia.PagaCon(p.id) == PagoMejora.Monedas)
                t += economia.Coste(p.id, p.nivel);
        return t;
    }

    // ---------- Utilidades visuales ----------

    private static Color ColorCalor(float t)
    {
        t = Mathf.Clamp01(t);
        Color verde = new Color(0.27f, 0.7f, 0.4f), amarillo = new Color(0.97f, 0.82f, 0.25f), rojo = new Color(0.9f, 0.3f, 0.25f);
        return t < 0.5f ? Color.Lerp(verde, amarillo, t * 2f) : Color.Lerp(amarillo, rojo, (t - 0.5f) * 2f);
    }

    private static float Luminancia(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

    private void Chip(Rect r, string texto, Color color)
    {
        EditorGUI.DrawRect(r, color);
        GUI.Label(r, texto, estiloEtiqueta);
    }
}
