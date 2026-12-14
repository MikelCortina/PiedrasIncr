using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Crea una escena nueva (copia de Piedra.unity) con el mapa del dibujo:
///
///            [N1]
///   [L]  ─  [ C ]  ─  [ R ]   R = gasolinera + agujero (no se mueve) · Botro en el borde de R hacia C
///   [W2]     [BL]       [G]    G = generador (diana) · C, L, BL, N1, W2 = el resto de cosas
///
/// Cómo funciona (todo con las medidas reales de la escena):
///  1. Las islas son los objetos con la etiqueta "Floor". Los que se tocan forman una isla.
///  2. Lo que está encima de cada isla (estructuras, plantas pintadas, rocas...) se mueve con ella.
///  3. La isla de la gasolinera se queda donde está; las demás se colocan alrededor según el dibujo.
///     Si faltan islas, se duplica una (solo el suelo y la decoración, nunca máquinas ni scripts).
///  4. Botro va al borde de la isla de la gasolinera que mira a la isla central; el generador a su isla de abajo;
///     las máquinas que estaban en la isla de la gasolinera pasan a las islas de la izquierda.
///  5. Entre islas se crean puentes (con barandillas bajas para que no se caigan las piedras).
///  6. Se vuelve a hornear el NavMesh (bots) y se guarda la escena.
///
/// Tools > PiedrasIncr > Mapa nuevo (islas del dibujo)
/// </summary>
public class MapaIslasEditor : EditorWindow
{
    const string RutaOrigen = "Assets/Piedra.unity";
    const string RutaDestino = "Assets/MapaIslas.unity";
    const string EtiquetaSuelo = "Floor";

    // ---------------------------------------------------------------- Ajustes (ventana)

    float separacion = 14f;
    float anchoPuente = 7f;
    float grosorPuente = 1f;
    bool barandillas = true;
    float alturaBarandilla = 0.45f;
    bool igualarAlturas = true;
    int islasExtra = 2;
    float giroMapa = 0f;
    bool hornearNavMesh = true;
    bool anadirABuild = true;

    Vector2 scroll;
    string ultimoInforme = "";

    [MenuItem("Tools/PiedrasIncr/Mapa nuevo (islas del dibujo)")]
    static void Abrir()
    {
        var w = GetWindow<MapaIslasEditor>("Mapa nuevo");
        w.minSize = new Vector2(380, 520);
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox(
            "Copia " + RutaOrigen + " en " + RutaDestino + " y recoloca las islas como en el dibujo:\n\n" +
            "            [N1]\n" +
            "  [L] ─ [ C ] ─ [ R ]\n" +
            "  [W2]  [BL]     [G]\n\n" +
            "R = gasolinera y agujero (no se mueve; Botro en su borde hacia C)\n" +
            "G = generador · C, L, BL, N1, W2 = el resto de cosas.\n" +
            "La escena original no se toca.", MessageType.Info);

        EditorGUILayout.LabelField("Distribución", EditorStyles.boldLabel);
        separacion = EditorGUILayout.Slider(new GUIContent("Hueco entre islas (m)", "Largo de los puentes que se ven."), separacion, 4f, 60f);
        islasExtra = EditorGUILayout.IntSlider(new GUIContent("Islas extra (N1, W2...)"), islasExtra, 0, 4);
        igualarAlturas = EditorGUILayout.Toggle(new GUIContent("Igualar alturas", "Todas las islas a la altura de la de la gasolinera. " +
                                                "Desactivado: cada una a su altura y los puentes hacen de rampa."), igualarAlturas);
        giroMapa = EditorGUILayout.Slider(new GUIContent("Girar el dibujo (°)", "0 = arriba del dibujo es +Z (norte) y la derecha +X."), giroMapa, -180f, 180f);

        EditorGUILayout.LabelField("Puentes", EditorStyles.boldLabel);
        anchoPuente = EditorGUILayout.Slider("Ancho (m)", anchoPuente, 2f, 20f);
        grosorPuente = EditorGUILayout.Slider("Grosor (m)", grosorPuente, 0.2f, 4f);
        barandillas = EditorGUILayout.Toggle("Barandillas bajas", barandillas);
        if (barandillas) alturaBarandilla = EditorGUILayout.Slider("Altura barandilla (m)", alturaBarandilla, 0.2f, 1.5f);

        EditorGUILayout.LabelField("Al terminar", EditorStyles.boldLabel);
        hornearNavMesh = EditorGUILayout.Toggle(new GUIContent("Hornear NavMesh (bots)"), hornearNavMesh);
        anadirABuild = EditorGUILayout.Toggle(new GUIContent("Añadir a Build Settings"), anadirABuild);

        EditorGUILayout.Space();
        if (GUILayout.Button("Analizar la escena abierta (no cambia nada)", GUILayout.Height(28)))
        {
            Analisis a = Analizar();
            ultimoInforme = a != null ? a.Informe() : "No se ha podido analizar.";
            Debug.Log("[MapaIslas] " + ultimoInforme);
        }
        if (GUILayout.Button("Crear escena " + System.IO.Path.GetFileNameWithoutExtension(RutaDestino), GUILayout.Height(40)))
            CrearEscena();

        if (!string.IsNullOrEmpty(ultimoInforme))
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Último informe", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(ultimoInforme, MessageType.None);
        }
        EditorGUILayout.EndScrollView();
    }

    // ---------------------------------------------------------------- Datos

    class Isla
    {
        public string rol = "?";
        public readonly List<GameObject> suelos = new List<GameObject>();
        public readonly List<Transform> contenido = new List<Transform>();
        public Bounds caja;
        public bool esCopia;
        public Vector3 destino;   // centro XZ de destino (y = altura de su superficie)
        public float superficie;  // y de la superficie (raycast)

        public Vector2 Mitad => new Vector2(caja.extents.x, caja.extents.z);
        public float Area => caja.size.x * caja.size.z;

        public void RecalcularCaja()
        {
            bool primero = true;
            foreach (GameObject s in suelos)
            {
                if (s == null) continue;
                foreach (Renderer r in s.GetComponentsInChildren<Renderer>())
                {
                    if (primero) { caja = r.bounds; primero = false; }
                    else caja.Encapsulate(r.bounds);
                }
            }
        }

        public bool ContieneXZ(Vector3 p, float margen)
        {
            return p.x >= caja.min.x - margen && p.x <= caja.max.x + margen &&
                   p.z >= caja.min.z - margen && p.z <= caja.max.z + margen;
        }

        public bool EsSuyo(Collider c)
        {
            if (c == null) return false;
            foreach (GameObject s in suelos)
                if (s != null && (c.transform == s.transform || c.transform.IsChildOf(s.transform))) return true;
            return false;
        }
    }

    class Analisis
    {
        public readonly List<Isla> islas = new List<Isla>();
        public Isla gasolinera, generador;
        public Transform agujero;
        public readonly List<Transform> grupoBotro = new List<Transform>();
        public Transform grupoGenerador;
        public readonly List<Transform> cosas = new List<Transform>();      // máquinas y estructuras sueltas
        public List<Transform> rampasViejas = new List<Transform>();
        public readonly List<Transform> cosasEnGasolinera = new List<Transform>(); // hay que llevarlas a otras islas
        public readonly List<string> avisos = new List<string>();

        public string Informe()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Islas encontradas (etiqueta Floor): " + islas.Count);
            foreach (Isla i in islas.OrderByDescending(i => i.Area))
                sb.AppendLine("  · " + i.rol + "  " + Mathf.RoundToInt(i.caja.size.x) + "×" + Mathf.RoundToInt(i.caja.size.z) +
                              " m en (" + Mathf.RoundToInt(i.caja.center.x) + ", " + Mathf.RoundToInt(i.caja.center.z) + ")  " +
                              i.suelos.Count + " suelos, " + i.contenido.Count + " cosas encima");
            sb.AppendLine("Agujero: " + (agujero != null ? agujero.name : "NO ENCONTRADO"));
            sb.AppendLine("Botro: " + (grupoBotro.Count > 0 ? string.Join(", ", grupoBotro.Select(t => t.name)) : "NO ENCONTRADO"));
            sb.AppendLine("Generador: " + (grupoGenerador != null ? grupoGenerador.name : "NO ENCONTRADO"));
            sb.AppendLine("Máquinas y estructuras: " + string.Join(", ", cosas.Select(t => t.name)));
            sb.AppendLine("De la isla de la gasolinera a otras islas: " + (cosasEnGasolinera.Count > 0 ? string.Join(", ", cosasEnGasolinera.Select(t => t.name)) : "ninguna"));
            sb.AppendLine("Rampas viejas: " + rampasViejas.Count);
            foreach (string a in avisos) sb.AppendLine("AVISO: " + a);
            return sb.ToString();
        }
    }

    // ---------------------------------------------------------------- Crear la escena

    void CrearEscena()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(RutaOrigen) == null)
        {
            EditorUtility.DisplayDialog("Mapa nuevo", "No encuentro " + RutaOrigen + ".", "Vale");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(RutaDestino) != null &&
            !EditorUtility.DisplayDialog("Mapa nuevo", RutaDestino + " ya existe. ¿La sustituyo por una copia nueva de " + RutaOrigen + "?", "Sustituir", "Cancelar"))
            return;

        AssetDatabase.DeleteAsset(RutaDestino);
        if (!AssetDatabase.CopyAsset(RutaOrigen, RutaDestino))
        {
            EditorUtility.DisplayDialog("Mapa nuevo", "No he podido copiar la escena.", "Vale");
            return;
        }

        var escena = EditorSceneManager.OpenScene(RutaDestino, OpenSceneMode.Single);
        try
        {
            EditorUtility.DisplayProgressBar("Mapa nuevo", "Buscando islas...", 0.1f);
            Analisis a = Analizar();
            if (a == null || a.gasolinera == null)
            {
                EditorUtility.ClearProgressBar();
                ultimoInforme = a != null ? a.Informe() : "";
                EditorUtility.DisplayDialog("Mapa nuevo", "No he encontrado la isla de la gasolinera (objetos con etiqueta Floor bajo el agujero). " +
                                            "Mira el informe en la ventana.", "Vale");
                return;
            }

            EditorUtility.DisplayProgressBar("Mapa nuevo", "Colocando islas...", 0.3f);
            List<Isla> colocadas = Distribuir(a);

            EditorUtility.DisplayProgressBar("Mapa nuevo", "Moviendo islas...", 0.45f);
            MoverIslas(colocadas, a.gasolinera);
            foreach (Transform r in a.rampasViejas) if (r != null) r.gameObject.SetActive(false);
            Physics.SyncTransforms();
            foreach (Isla i in colocadas) i.superficie = Superficie(i, i.caja.center);

            EditorUtility.DisplayProgressBar("Mapa nuevo", "Puentes...", 0.6f);
            Transform raizPuentes = new GameObject("MapaIslas_Puentes").transform;
            var bordesHaciaC = new Dictionary<Isla, Vector3>();
            foreach (var enlace in Enlaces(colocadas))
            {
                Vector3 bordeA, bordeB;
                CrearPuente(enlace.Item1, enlace.Item2, raizPuentes, out bordeA, out bordeB);
                if (enlace.Item1 == a.gasolinera) bordesHaciaC[enlace.Item2] = bordeA;
                if (enlace.Item2 == a.gasolinera) bordesHaciaC[enlace.Item1] = bordeB;
            }
            Physics.SyncTransforms();

            EditorUtility.DisplayProgressBar("Mapa nuevo", "Botro, generador y máquinas...", 0.75f);
            ColocarEspeciales(a, colocadas, bordesHaciaC);

            if (hornearNavMesh)
            {
                EditorUtility.DisplayProgressBar("Mapa nuevo", "NavMesh...", 0.9f);
                if (!HornearNavMesh()) a.avisos.Add("No he podido hornear el NavMesh solo: selecciona el objeto NavMesh y pulsa Bake.");
            }

            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
            if (anadirABuild) AnadirABuildSettings();

            ultimoInforme = a.Informe();
            Debug.Log("[MapaIslas] Escena creada: " + RutaDestino + "\n" + ultimoInforme);
            EditorUtility.ClearProgressBar();
            EditorUtility.DisplayDialog("Mapa nuevo", "Escena creada: " + RutaDestino + "\n\nEl informe está en la ventana y en la consola.", "Vale");
        }
        catch (Exception e)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Mapa nuevo", "Ha fallado algo al montar el mapa: " + e.Message + "\nLa escena original no se ha tocado.", "Vale");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ---------------------------------------------------------------- Análisis

    Analisis Analizar()
    {
        var a = new Analisis();

        // 1. Suelos: renderers con la etiqueta Floor (o en un objeto con ella), sin rampas.
        var suelos = new List<GameObject>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!TieneEtiquetaSuelo(r.transform)) continue;
            if (EsRampa(r.transform)) { a.rampasViejas.Add(RaizRampa(r.transform)); continue; }
            if (r.bounds.size.x < 8f || r.bounds.size.z < 8f) continue; // islitas y piezas pequeñas: van con la isla de debajo
            suelos.Add(r.gameObject);
        }
        // Rampas viejas aunque no tengan la etiqueta (se apagan: las sustituyen los puentes nuevos).
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.name.StartsWith("RampaTierra", StringComparison.OrdinalIgnoreCase)) a.rampasViejas.Add(RaizRampa(t));
        a.rampasViejas = a.rampasViejas.Where(t => t != null).Distinct().ToList();
        a.rampasViejas.RemoveAll(t => a.rampasViejas.Any(o => o != t && t.IsChildOf(o)));
        if (suelos.Count == 0) { a.avisos.Add("No hay ningún objeto con la etiqueta '" + EtiquetaSuelo + "'."); return a; }

        // 2. Agrupar suelos que se tocan (en planta y a alturas parecidas).
        int n = suelos.Count;
        int[] padre = Enumerable.Range(0, n).ToArray();
        Func<int, int> raiz = null;
        raiz = i => padre[i] == i ? i : (padre[i] = raiz(padre[i]));
        Bounds[] cajas = suelos.Select(s => s.GetComponent<Renderer>().bounds).ToArray();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                Bounds bi = cajas[i], bj = cajas[j];
                bi.Expand(new Vector3(1f, 6f, 1f));
                if (bi.Intersects(bj)) padre[raiz(i)] = raiz(j);
            }
        var grupos = new Dictionary<int, Isla>();
        for (int i = 0; i < n; i++)
        {
            int k = raiz(i);
            if (!grupos.TryGetValue(k, out Isla isla)) grupos[k] = isla = new Isla();
            isla.suelos.Add(suelos[i]);
        }
        a.islas.AddRange(grupos.Values);
        foreach (Isla i in a.islas) i.RecalcularCaja();

        // 3. Puntos clave.
        AgujeroSimple agujero = FindAnyObjectByType<AgujeroSimple>();
        if (agujero != null) a.agujero = agujero.transform;
        a.gasolinera = IslaDebajo(a, agujero != null ? agujero.transform.position : Vector3.zero, agujero == null);
        if (a.gasolinera != null) a.gasolinera.rol = "R gasolinera";

        var sueloSet = new HashSet<GameObject>(suelos);

        // Botro y lo que lleva alrededor (antena y cubos rotos, mangueras).
        foreach (GameObject raizEscena in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            string nombre = raizEscena.name;
            if (nombre.IndexOf("Botro", StringComparison.OrdinalIgnoreCase) >= 0 || nombre.StartsWith("Mangera", StringComparison.OrdinalIgnoreCase))
                if (!ContieneSuelo(raizEscena.transform, sueloSet)) a.grupoBotro.Add(raizEscena.transform);
        }

        // Generador (diana + su construcción).
        ConstruccionDianaBloopMonedas obraDiana = FindAnyObjectByType<ConstruccionDianaBloopMonedas>(FindObjectsInactive.Include);
        if (obraDiana != null) a.grupoGenerador = Grupo(obraDiana.transform, sueloSet, a);
        if (a.grupoGenerador != null)
        {
            Isla islaGen = IslaDebajo(a, CentroDe(a.grupoGenerador), false);
            if (islaGen != null && islaGen != a.gasolinera) { a.generador = islaGen; islaGen.rol = "G generador"; }
        }
        else a.avisos.Add("No encuentro el generador (ConstruccionDianaBloopMonedas).");

        // Máquinas y estructuras que habrá que llevar a las islas de la izquierda si están en la de la gasolinera.
        var tiposCosas = new List<Type>
        {
            typeof(ConstruccionMonedasBase), typeof(Fisionador), typeof(MaquinaErosion), typeof(MiniMaquinaErosion),
            typeof(GeneradorAranas), typeof(TiendaEdificiosTrigger), typeof(CargadorMisil)
        };
        var cosas = new HashSet<Transform>();
        foreach (Type tipo in tiposCosas)
            foreach (UnityEngine.Object o in FindObjectsByType(tipo, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform g = Grupo(((Component)o).transform, sueloSet, a);
                if (g != null) cosas.Add(g);
            }
        foreach (GameObject raizEscena in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (raizEscena.name.StartsWith("TerminalCompraBots"))
                cosas.Add(raizEscena.transform);
        cosas.Remove(a.grupoGenerador);
        foreach (Transform b in a.grupoBotro) cosas.Remove(b);
        // Lo que forma parte de la gasolinera (agujero, payzone...) no se mueve.
        cosas.RemoveWhere(c => c == null || (a.agujero != null && a.agujero.IsChildOf(c)));
        a.cosas.AddRange(cosas.Where(c => !cosas.Any(o => o != c && c.IsChildOf(o))));

        // 4. Lo que está encima de cada isla (sin lo especial).
        var especiales = new HashSet<Transform>(a.grupoBotro);
        if (a.grupoGenerador != null) especiales.Add(a.grupoGenerador);
        foreach (Transform c in a.cosas) especiales.Add(c);
        foreach (Transform r in a.rampasViejas) especiales.Add(r);
        foreach (GameObject raizEscena in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            Repartir(raizEscena.transform, a, sueloSet, especiales);

        // Lo especial que está en otra isla viaja con ella; lo que está en la de la gasolinera se reubica después.
        if (a.generador != null && a.grupoGenerador != null) a.generador.contenido.Add(a.grupoGenerador);
        foreach (Transform cosa in a.cosas)
        {
            Isla isla = IslaDebajo(a, CentroDe(cosa), false);
            bool encima = isla != null && isla.ContieneXZ(CentroDe(cosa), 3f);
            if (encima && isla != a.gasolinera) isla.contenido.Add(cosa);
            else if (encima) a.cosasEnGasolinera.Add(cosa);
        }

        int otras = 1;
        foreach (Isla i in a.islas.Where(i => i.rol == "?").OrderByDescending(i => i.Area)) i.rol = "isla " + otras++;
        return a;
    }

    // Baja por la jerarquía hasta nodos que caben en una isla, y los asigna a la isla de debajo.
    void Repartir(Transform t, Analisis a, HashSet<GameObject> suelos, HashSet<Transform> especiales)
    {
        if (t == null || especiales.Contains(t) || Excluido(t)) return;
        if (suelos.Contains(t.gameObject))
        {
            for (int i = 0; i < t.childCount; i++) Repartir(t.GetChild(i), a, suelos, especiales);
            return;
        }

        bool contieneEspecial = especiales.Any(e => e != null && e != t && e.IsChildOf(t));
        bool contieneSuelo = ContieneSuelo(t, suelos);
        Bounds caja;
        bool tieneCaja = CajaDe(t, out caja);
        bool muyGrande = tieneCaja && Mathf.Max(caja.size.x, caja.size.z) > 40f && t.childCount > 0;
        if (contieneSuelo || contieneEspecial || muyGrande)
        {
            for (int i = 0; i < t.childCount; i++) Repartir(t.GetChild(i), a, suelos, especiales);
            return;
        }

        Vector3 p = tieneCaja ? caja.center : t.position;
        float abajo = tieneCaja ? caja.min.y : t.position.y;
        float islaMayor = a.islas.Count > 0 ? a.islas.Max(i => Mathf.Max(i.caja.size.x, i.caja.size.z)) : 0f;
        if (tieneCaja && Mathf.Max(caja.size.x, caja.size.z) > islaMayor * 1.5f) return; // agua, cielo, fondos...
        Isla mejor = null;
        float mejorDist = float.MaxValue;
        foreach (Isla i in a.islas)
        {
            if (!i.ContieneXZ(p, 3f)) continue;
            if (abajo < i.caja.min.y - 6f || abajo > i.caja.max.y + 80f) continue;
            float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(i.caja.center.x, i.caja.center.z));
            if (d < mejorDist) { mejorDist = d; mejor = i; }
        }
        if (mejor != null) mejor.contenido.Add(t);
    }

    static bool TieneEtiquetaSuelo(Transform t)
    {
        try { return t.CompareTag(EtiquetaSuelo); }
        catch { return false; }
    }

    static bool EsRampa(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (p.name.StartsWith("RampaTierra", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static Transform RaizRampa(Transform t)
    {
        Transform r = t;
        for (Transform p = t; p != null; p = p.parent)
            if (p.name.StartsWith("RampaTierra", StringComparison.OrdinalIgnoreCase)) r = p;
        return r;
    }

    static bool ContieneSuelo(Transform t, HashSet<GameObject> suelos)
    {
        foreach (GameObject s in suelos) if (s.transform == t || s.transform.IsChildOf(t)) return true;
        return false;
    }

    // Cámaras, UI, luces, gestores y el jugador no se mueven nunca.
    static readonly string[] NombresFijos =
    {
        "Player", "Canvas", "EventSystem", "Gestor", "Controlador", "Sistema", "Guion", "Cielo", "NavMesh", "Audio",
        "Spline", "Preview", "Camara", "CamerasYRenders", "Global Volume", "Directional Light", "PiedrasOptionsMenu",
        "TiendaHolograficaUI", "MeteoritoManager", "CinturonManager", "Particulas Ambientales", "MarcasSuelo", "ControlMeteoritoInicial",
        "PuntoImpactoMeteorito", "PuntoSalidaMeteorito", "PuntoInicioCamara", "PuntoFinalCamara", "Fase1", "Fase2", "Fase3", "Asteroides"
    };

    static bool Excluido(Transform t)
    {
        foreach (string n in NombresFijos) if (t.name.StartsWith(n, StringComparison.OrdinalIgnoreCase)) return true;
        if (t.GetComponent<Camera>() != null || t.GetComponent<Canvas>() != null || t.GetComponent<Light>() != null) return true;
        if (t.GetComponent<CharacterController>() != null) return true;
        return false;
    }

    // Sube desde un componente hasta el objeto más alto que se puede mover entero (sin suelos ni la gasolinera dentro).
    Transform Grupo(Transform t, HashSet<GameObject> suelos, Analisis a)
    {
        if (t == null) return null;
        Transform mejor = t;
        for (Transform p = t.parent; p != null; p = p.parent)
        {
            if (ContieneSuelo(p, suelos) || Excluido(p)) break;
            if (a.agujero != null && a.agujero.IsChildOf(p)) break;
            if (CajaDe(p, out Bounds caja) && Mathf.Max(caja.size.x, caja.size.z) > 60f) break;
            mejor = p;
        }
        return mejor;
    }

    static bool CajaDe(Transform t, out Bounds caja)
    {
        caja = new Bounds(t.position, Vector3.zero);
        bool hay = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!hay) { caja = r.bounds; hay = true; }
            else caja.Encapsulate(r.bounds);
        }
        return hay;
    }

    static Vector3 CentroDe(Transform t)
    {
        return CajaDe(t, out Bounds c) ? c.center : t.position;
    }

    Isla IslaDebajo(Analisis a, Vector3 p, bool laMasGrande)
    {
        if (laMasGrande || a.islas.Count == 0) return a.islas.OrderByDescending(i => i.Area).FirstOrDefault();
        Isla mejor = null;
        float mejorD = float.MaxValue;
        foreach (Isla i in a.islas)
        {
            Vector3 c = i.caja.ClosestPoint(new Vector3(p.x, i.caja.center.y, p.z));
            float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(p.x, p.z));
            if (d < mejorD || (Mathf.Approximately(d, mejorD) && mejor != null && i.Area < mejor.Area)) { mejorD = d; mejor = i; }
        }
        return mejor;
    }

    // ---------------------------------------------------------------- Distribución (el dibujo)

    // Direcciones del dibujo en el mundo (con el giro elegido).
    Vector3 Derecha => Quaternion.Euler(0f, giroMapa, 0f) * Vector3.right;
    Vector3 Arriba => Quaternion.Euler(0f, giroMapa, 0f) * Vector3.forward;

    float MitadEn(Isla i, Vector3 dir)
    {
        // Media anchura de la caja de la isla en la dirección pedida (en planta).
        return Mathf.Abs(dir.x) * i.caja.extents.x + Mathf.Abs(dir.z) * i.caja.extents.z;
    }

    List<Isla> Distribuir(Analisis a)
    {
        Isla R = a.gasolinera;
        var libres = a.islas.Where(i => i != R && i != a.generador).OrderByDescending(i => i.Area).ToList();
        Func<string, Isla> tomar = rol =>
        {
            Isla i;
            if (libres.Count > 0) { i = libres[0]; libres.RemoveAt(0); }
            else
            {
                Isla modelo = a.islas.Where(x => x != R && x != a.generador && !x.esCopia).OrderByDescending(x => x.Area).FirstOrDefault() ?? R;
                i = Duplicar(modelo, a);
            }
            i.rol = rol;
            return i;
        };

        Isla G = a.generador ?? tomar("G generador");
        Isla C = tomar("C central");
        Isla L = tomar("L izquierda");
        Isla BL = tomar("BL abajo-izquierda");
        var extras = new List<Isla>();
        for (int k = 0; k < islasExtra; k++) extras.Add(tomar(k == 0 ? "N1 arriba" : k == 1 ? "W2 oeste" : "extra " + (k + 1)));
        // Las islas que sobran también se usan: van más al oeste.
        while (libres.Count > 0) extras.Add(tomar("extra " + (extras.Count + 1)));

        Vector3 der = Derecha, arr = Arriba;
        var colocadas = new List<Isla> { R };
        R.destino = R.caja.center;

        Action<Isla, Isla, Vector3, float> alLado = (isla, desde, dir, desplazamientoLateral) =>
        {
            Vector3 lateral = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 d = desde.destino + dir * (MitadEn(desde, dir) + separacion + MitadEn(isla, dir)) + lateral * desplazamientoLateral;
            isla.destino = new Vector3(d.x, 0f, d.z);
            // Si pisa otra ya colocada, se aleja en la misma dirección.
            for (int intento = 0; intento < 40 && colocadas.Any(o => SeSolapan(o, isla, separacion * 0.5f)); intento++)
                isla.destino += dir * 5f;
            colocadas.Add(isla);
        };

        alLado(C, R, -der, 0f);
        alLado(G, R, -arr, 0f);
        alLado(L, C, -der, -MitadEn(C, arr) * 0.3f);   // un poco más arriba en el dibujo
        alLado(BL, C, -arr, MitadEn(C, der) * 0.25f);  // un poco a la izquierda
        Isla ultimaOeste = L;
        for (int k = 0; k < extras.Count; k++)
        {
            if (k == 0) alLado(extras[k], C, arr, 0f);
            else if (k == 1) alLado(extras[k], BL, -der, 0f);
            else { alLado(extras[k], ultimaOeste, -der, 0f); ultimaOeste = extras[k]; }
        }
        return colocadas;
    }

    bool SeSolapan(Isla a, Isla b, float margen)
    {
        if (a == b) return false;
        Vector3 pa = a == null ? Vector3.zero : a.destino, pb = b.destino;
        return Mathf.Abs(pa.x - pb.x) < a.caja.extents.x + b.caja.extents.x + margen &&
               Mathf.Abs(pa.z - pb.z) < a.caja.extents.z + b.caja.extents.z + margen;
    }

    // Enlaces del dibujo (cada uno lleva puente).
    List<Tuple<Isla, Isla>> Enlaces(List<Isla> c)
    {
        Isla R = c[0];
        Isla Por(string rol) => c.FirstOrDefault(i => i.rol.StartsWith(rol));
        var l = new List<Tuple<Isla, Isla>>();
        void Add(Isla x, Isla y) { if (x != null && y != null && x != y) l.Add(Tuple.Create(x, y)); }
        Isla C = Por("C "), G = Por("G "), L = Por("L "), BL = Por("BL "), N1 = Por("N1"), W2 = Por("W2");
        Add(R, C); Add(R, G); Add(C, L); Add(C, BL); Add(C, N1); Add(BL, W2);
        Isla anterior = L;
        foreach (Isla e in c.Where(i => i.rol.StartsWith("extra")))
        {
            Add(anterior, e);
            anterior = e;
        }
        return l;
    }

    // Copia solo el suelo y la decoración (nada con scripts) de una isla.
    Isla Duplicar(Isla modelo, Analisis a)
    {
        var copia = new Isla { esCopia = true };
        var raiz = new GameObject("MapaIslas_Copia de " + modelo.rol).transform;
        foreach (GameObject s in modelo.suelos)
        {
            GameObject g = Instantiate(s, s.transform.position, s.transform.rotation, raiz);
            g.transform.localScale = s.transform.lossyScale;
            g.name = s.name;
            QuitarScripts(g);
            copia.suelos.Add(g);
        }
        foreach (Transform t in modelo.contenido)
        {
            if (t == null || t.GetComponentsInChildren<MonoBehaviour>(true).Length > 0) continue; // solo decoración
            GameObject g = Instantiate(t.gameObject, t.position, t.rotation, raiz);
            g.transform.localScale = t.lossyScale;
            g.name = t.name;
            copia.contenido.Add(g.transform);
        }
        copia.RecalcularCaja();
        a.islas.Add(copia);
        return copia;
    }

    static void QuitarScripts(GameObject g)
    {
        // Dos pasadas: algunos scripts dependen de otros (RequireComponent) y hay que quitar primero los que dependen.
        for (int pasada = 0; pasada < 2; pasada++)
            foreach (MonoBehaviour m in g.GetComponentsInChildren<MonoBehaviour>(true))
            {
                try { DestroyImmediate(m); }
                catch { }
            }
    }

    // ---------------------------------------------------------------- Mover

    void MoverIslas(List<Isla> islas, Isla referencia)
    {
        Physics.SyncTransforms();
        float alturaRef = Superficie(referencia, referencia.caja.center);

        // Primero se calcula dónde acaba cada cosa y luego se coloca de padres a hijos: así, si una isla es hija
        // de otra en la jerarquía, cada una termina en su sitio.
        var destinos = new Dictionary<Transform, Vector3>();
        foreach (Isla i in islas)
        {
            float sup = Superficie(i, i.caja.center);
            float dy = igualarAlturas ? alturaRef - sup : 0f;
            Vector3 delta = new Vector3(i.destino.x - i.caja.center.x, dy, i.destino.z - i.caja.center.z);
            foreach (Transform t in i.suelos.Where(x => x != null).Select(x => x.transform).Concat(i.contenido.Where(x => x != null)))
                if (!destinos.ContainsKey(t)) destinos[t] = t.position + delta;
            i.caja.center += delta;
        }

        foreach (var par in destinos.OrderBy(d => Profundidad(d.Key)))
            if (par.Key != null && (par.Key.position - par.Value).sqrMagnitude > 0.000001f) par.Key.position = par.Value;
    }

    static int Profundidad(Transform t)
    {
        int n = 0;
        for (Transform p = t.parent; p != null; p = p.parent) n++;
        return n;
    }

    // Altura de la superficie de la isla en un punto (raycast hacia abajo contra sus suelos).
    float Superficie(Isla i, Vector3 punto)
    {
        Vector3 desde = new Vector3(punto.x, i.caja.max.y + 50f, punto.z);
        RaycastHit[] golpes = Physics.RaycastAll(desde, Vector3.down, i.caja.size.y + 200f, ~0, QueryTriggerInteraction.Ignore);
        float mejor = float.NegativeInfinity;
        foreach (RaycastHit h in golpes)
            if (i.EsSuyo(h.collider) && h.point.y > mejor) mejor = h.point.y;
        return float.IsNegativeInfinity(mejor) ? i.caja.max.y : mejor;
    }

    bool EncimaDe(Isla i, Vector3 punto)
    {
        Vector3 desde = new Vector3(punto.x, i.caja.max.y + 50f, punto.z);
        foreach (RaycastHit h in Physics.RaycastAll(desde, Vector3.down, i.caja.size.y + 200f, ~0, QueryTriggerInteraction.Ignore))
            if (i.EsSuyo(h.collider)) return true;
        // Sin collider: se usa la caja.
        return i.suelos.All(s => s.GetComponentInChildren<Collider>() == null) && i.ContieneXZ(punto, 0f);
    }

    // Último punto de la isla 'a' yendo de su centro hacia 'b'.
    Vector3 Borde(Isla a, Isla b)
    {
        Vector3 desde = a.caja.center, hacia = b.caja.center;
        desde.y = hacia.y = 0f;
        Vector3 dir = (hacia - desde).normalized;
        float largo = Vector3.Distance(desde, hacia);
        Vector3 ultimo = desde;
        for (float t = 0f; t <= largo; t += 0.5f)
        {
            Vector3 p = desde + dir * t;
            if (EncimaDe(a, p)) ultimo = p;
            else if (t > 2f && Vector3.Distance(p, ultimo) > 3f) break;
        }
        ultimo.y = Superficie(a, ultimo);
        return ultimo;
    }

    // ---------------------------------------------------------------- Puentes

    void CrearPuente(Isla a, Isla b, Transform raiz, out Vector3 bordeA, out Vector3 bordeB)
    {
        bordeA = Borde(a, b);
        bordeB = Borde(b, a);
        Vector3 plano = bordeB - bordeA;
        plano.y = 0f;
        Vector3 dir = plano.sqrMagnitude > 0.01f ? plano.normalized : (b.caja.center - a.caja.center).normalized;

        // Entra un poco en cada isla para que no quede ningún hueco.
        float solape = 3f;
        Vector3 ini = bordeA - dir * solape;
        Vector3 fin = bordeB + dir * solape;
        ini.y = bordeA.y;
        fin.y = bordeB.y;
        Vector3 eje = fin - ini;
        float largo = eje.magnitude;
        if (largo < 0.5f) return;

        Material material = MaterialDe(a);
        int capa = a.suelos.Count > 0 ? a.suelos[0].layer : 0;

        var puente = new GameObject("Puente " + a.rol.Split(' ')[0] + "-" + b.rol.Split(' ')[0]).transform;
        puente.SetParent(raiz, false);
        puente.position = (ini + fin) * 0.5f;
        puente.rotation = Quaternion.LookRotation(eje.normalized, Vector3.up);

        Transform tablero = Caja("Tablero", puente, new Vector3(anchoPuente, grosorPuente, largo),
                                 new Vector3(0f, -grosorPuente * 0.5f, 0f), material, capa, true);
        if (barandillas)
        {
            float lado = anchoPuente * 0.5f - 0.15f;
            // Las barandillas no llegan a las islas, para no estorbar al subir.
            float largoBarandilla = Mathf.Max(0.5f, largo - solape * 2f);
            Caja("Barandilla izquierda", puente, new Vector3(0.3f, alturaBarandilla, largoBarandilla),
                 new Vector3(-lado, alturaBarandilla * 0.5f, 0f), material, capa, false);
            Caja("Barandilla derecha", puente, new Vector3(0.3f, alturaBarandilla, largoBarandilla),
                 new Vector3(lado, alturaBarandilla * 0.5f, 0f), material, capa, false);
        }
    }

    Transform Caja(string nombre, Transform padre, Vector3 tam, Vector3 local, Material m, int capa, bool suelo)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = nombre;
        g.transform.SetParent(padre, false);
        g.transform.localPosition = local;
        g.transform.localRotation = Quaternion.identity;
        g.transform.localScale = tam;
        g.layer = capa;
        if (suelo) { try { g.tag = EtiquetaSuelo; } catch { } }
        if (m != null) g.GetComponent<MeshRenderer>().sharedMaterial = m;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.NavigationStatic | StaticEditorFlags.BatchingStatic);
        return g.transform;
    }

    static Material MaterialDe(Isla i)
    {
        foreach (GameObject s in i.suelos)
        {
            Renderer r = s != null ? s.GetComponentInChildren<Renderer>() : null;
            if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
        }
        return null;
    }

    // ---------------------------------------------------------------- Botro, generador y máquinas

    void ColocarEspeciales(Analisis a, List<Isla> islas, Dictionary<Isla, Vector3> bordesR)
    {
        Isla R = a.gasolinera;
        Isla C = islas.FirstOrDefault(i => i.rol.StartsWith("C "));
        Isla G = islas.FirstOrDefault(i => i.rol.StartsWith("G "));
        var ocupado = new List<Bounds>();

        // Botro: en el borde de la gasolinera que da a la isla central, a un lado del puente.
        if (a.grupoBotro.Count > 0 && C != null && bordesR.TryGetValue(C, out Vector3 borde))
        {
            Vector3 haciaDentro = R.caja.center - borde;
            haciaDentro.y = 0f;
            haciaDentro.Normalize();
            Vector3 lateral = Vector3.Cross(Vector3.up, haciaDentro);
            Vector3 sitio = borde + haciaDentro * 5f + lateral * (anchoPuente * 0.5f + 4f);
            if (!EncimaDe(R, sitio)) sitio = borde + haciaDentro * 6f;
            Transform principal = a.grupoBotro.FirstOrDefault(t => t.name.StartsWith("Botro")) ?? a.grupoBotro[0];
            MoverGrupo(a.grupoBotro, principal, R, sitio);
            foreach (Transform t in a.grupoBotro) if (CajaDe(t, out Bounds cb)) ocupado.Add(cb);
        }
        else if (a.grupoBotro.Count == 0) a.avisos.Add("No encuentro a Botro: se queda donde estaba.");

        // Generador: en el centro de su isla (si no ha venido ya con ella).
        if (a.grupoGenerador != null && G != null && a.generador == null)
            MoverGrupo(new List<Transform> { a.grupoGenerador }, a.grupoGenerador, G, G.caja.center);
        if (a.grupoGenerador != null && CajaDe(a.grupoGenerador, out Bounds cg)) ocupado.Add(cg);

        // Lo que ya está en otras islas ocupa su sitio.
        foreach (Isla isla in islas)
            foreach (Transform t in isla.contenido)
                if (t != null && a.cosas.Contains(t) && CajaDe(t, out Bounds cb2)) ocupado.Add(cb2);

        // Máquinas que estaban en la isla de la gasolinera: a las islas de la izquierda.
        var destinos = islas.Where(i => i != R && i != G).ToList();
        if (destinos.Count == 0) return;
        int turno = 0;
        foreach (Transform cosa in a.cosasEnGasolinera)
        {
            if (cosa == null) continue;
            Bounds caja;
            bool tieneCaja = CajaDe(cosa, out caja);
            float radio = tieneCaja ? Mathf.Max(caja.extents.x, caja.extents.z) + 2f : 4f;
            bool colocado = false;
            for (int k = 0; k < destinos.Count && !colocado; k++)
            {
                Isla isla = destinos[(turno + k) % destinos.Count];
                if (BuscarSitio(isla, radio, ocupado, out Vector3 sitio))
                {
                    MoverGrupo(new List<Transform> { cosa }, cosa, isla, sitio);
                    if (CajaDe(cosa, out Bounds nueva)) ocupado.Add(nueva);
                    colocado = true;
                }
            }
            if (!colocado) a.avisos.Add("No he encontrado sitio para " + cosa.name + ": se queda donde estaba.");
            turno++;
        }
    }

    bool BuscarSitio(Isla isla, float radio, List<Bounds> ocupado, out Vector3 sitio)
    {
        Vector3 c = isla.caja.center;
        var candidatos = new List<Vector3>();
        float paso = Mathf.Max(3f, radio);
        for (float x = isla.caja.min.x + radio; x <= isla.caja.max.x - radio; x += paso)
            for (float z = isla.caja.min.z + radio; z <= isla.caja.max.z - radio; z += paso)
                candidatos.Add(new Vector3(x, c.y, z));
        if (candidatos.Count == 0) candidatos.Add(c);

        foreach (Vector3 p in candidatos.OrderBy(p => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z))))
        {
            // Todo el hueco tiene que estar sobre la isla y lejos de lo ya colocado.
            bool vale = EncimaDe(isla, p) &&
                        EncimaDe(isla, p + Vector3.right * radio) && EncimaDe(isla, p - Vector3.right * radio) &&
                        EncimaDe(isla, p + Vector3.forward * radio) && EncimaDe(isla, p - Vector3.forward * radio);
            if (!vale) continue;
            var hueco = new Bounds(new Vector3(p.x, 0f, p.z), new Vector3(radio * 2f, 1f, radio * 2f));
            if (ocupado.Any(o => new Bounds(new Vector3(o.center.x, 0f, o.center.z), new Vector3(o.size.x, 1f, o.size.z)).Intersects(hueco))) continue;
            sitio = p;
            return true;
        }
        sitio = c;
        return false;
    }

    // Mueve un grupo para que 'principal' quede apoyado en la isla en 'sitio' (el resto conserva su posición relativa).
    void MoverGrupo(List<Transform> grupo, Transform principal, Isla isla, Vector3 sitio)
    {
        Bounds caja;
        bool tieneCaja = CajaDe(principal, out caja);
        Vector3 centro = tieneCaja ? caja.center : principal.position;
        float abajo = tieneCaja ? caja.min.y : principal.position.y;
        float y = Superficie(isla, sitio);
        Vector3 delta = new Vector3(sitio.x - centro.x, y - abajo, sitio.z - centro.z);
        foreach (Transform t in grupo)
            if (t != null && !grupo.Any(o => o != t && o != null && t.IsChildOf(o))) t.position += delta;
        Physics.SyncTransforms();
    }

    // ---------------------------------------------------------------- NavMesh y Build Settings

    static bool HornearNavMesh()
    {
        try
        {
            Type tipoSurface = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation");
            Type tipoGestor = Type.GetType("Unity.AI.Navigation.Editor.NavMeshAssetManager, Unity.AI.Navigation.Editor");
            if (tipoSurface == null || tipoGestor == null) return false;

            UnityEngine.Object[] superficies = FindObjectsByType(tipoSurface, FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (superficies.Length == 0) return false;

            // Datos nuevos: así no se toca el NavMesh guardado de la escena original.
            PropertyInfo datos = tipoSurface.GetProperty("navMeshData", BindingFlags.Instance | BindingFlags.Public);
            if (datos != null) foreach (UnityEngine.Object s in superficies) datos.SetValue(s, null);

            const BindingFlags todo = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            object gestor = tipoGestor.GetProperty("instance", todo)?.GetValue(null);
            MethodInfo hornear = tipoGestor.GetMethod("StartBakingSurfaces", todo);
            if (gestor == null || hornear == null) return false;
            hornear.Invoke(gestor, new object[] { superficies });
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[MapaIslas] NavMesh: " + e.Message);
            return false;
        }
    }

    static void AnadirABuildSettings()
    {
        var escenas = EditorBuildSettings.scenes.ToList();
        if (escenas.Any(e => e.path == RutaDestino)) return;
        escenas.Add(new EditorBuildSettingsScene(RutaDestino, true));
        EditorBuildSettings.scenes = escenas.ToArray();
    }
}
