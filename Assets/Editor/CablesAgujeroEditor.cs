using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > PiedrasIncr > Cables del Agujero
/// Tiende cables (tubos) por el suelo desde el agujero hasta el PayZone y hasta el cartel.
/// Cada ruta crea marcadores (Inicio / Curva / Fin) que puedes mover y luego pulsar "Regenerar".
/// Todo con Undo (Ctrl+Z).
/// </summary>
public class CablesAgujeroEditor : EditorWindow
{
    const string NombreRaiz = "Cables Agujero";
    const string CarpetaMateriales = "Assets/Materiales Cables";

    Transform agujero;
    List<Transform> destinos = new List<Transform>();

    float grosor = 0.035f;          // radio del cable
    int numCables = 3;
    float separacion = 0.09f;       // entre cables (centro a centro)
    float curvatura = 0.12f;        // fracción de la longitud
    float ondulacion = 0.04f;       // serpenteo de cada cable
    float subidaMax = 0.6f;         // escalón máximo que sigue el cable al recorrer el suelo
    float alturaEntrada = 0.35f;    // cuánto sube al llegar al destino
    Color[] colores = { new Color(0.85f, 0.1f, 0.08f), new Color(0.1f, 0.25f, 0.9f), new Color(0.95f, 0.8f, 0.05f) };

    [MenuItem("Tools/PiedrasIncr/Cables del Agujero")]
    static void Abrir()
    {
        var w = GetWindow<CablesAgujeroEditor>("Cables Agujero");
        w.AutoDetectar();
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Detecta el agujero (AgujeroSimple), el PayZone y el cartel (ContadorGasolinera). " +
            "Tras generar, mueve los marcadores Inicio/Curva/Fin de cada ruta y pulsa Regenerar.", MessageType.Info);

        if (GUILayout.Button("Autodetectar")) AutoDetectar();

        agujero = (Transform)EditorGUILayout.ObjectField("Agujero", agujero, typeof(Transform), true);
        EditorGUILayout.LabelField("Destinos");
        for (int i = 0; i < destinos.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            destinos[i] = (Transform)EditorGUILayout.ObjectField(destinos[i], typeof(Transform), true);
            if (GUILayout.Button("X", GUILayout.Width(22))) { destinos.RemoveAt(i); GUIUtility.ExitGUI(); }
            EditorGUILayout.EndHorizontal();
        }
        if (GUILayout.Button("+ Destino seleccionado") && Selection.activeTransform != null)
            destinos.Add(Selection.activeTransform);

        EditorGUILayout.Space();
        grosor = EditorGUILayout.FloatField("Radio cable", grosor);
        numCables = EditorGUILayout.IntSlider("Cables por ruta", numCables, 1, 3);
        separacion = EditorGUILayout.FloatField("Separación", separacion);
        curvatura = EditorGUILayout.Slider("Curvatura", curvatura, -0.5f, 0.5f);
        ondulacion = EditorGUILayout.FloatField("Ondulación", ondulacion);
        subidaMax = EditorGUILayout.FloatField("Escalón máx. suelo", subidaMax);
        alturaEntrada = EditorGUILayout.FloatField("Subida al entrar", alturaEntrada);
        for (int i = 0; i < 3; i++) colores[i] = EditorGUILayout.ColorField("Color " + (i + 1), colores[i]);

        EditorGUILayout.Space();
        if (GUILayout.Button("Generar / Regenerar (respeta marcadores)", GUILayout.Height(30))) Generar(false);
        if (GUILayout.Button("Generar recolocando marcadores")) Generar(true);
    }

    // ---------------------------------------------------------------- detección

    void AutoDetectar()
    {
        destinos.Clear();
        var ag = FindAnyObjectByType<AgujeroSimple>(FindObjectsInactive.Include);
        if (ag == null) { Debug.LogWarning("[Cables] No hay ningún AgujeroSimple en la escena."); return; }
        agujero = ag.transform;

        Transform pay = ag.modeloPayzone != null ? ag.modeloPayzone : null;
        if (pay == null) { var go = GameObject.Find(ag.nombrePayzone); if (go) pay = go.transform; }
        if (pay == null && ag.ranuraPayzone != null) pay = ag.ranuraPayzone;
        Transform cartel = ag.contadorFuelo != null ? ag.contadorFuelo.transform : null;

        if (pay) destinos.Add(SubirMientrasNoContenga(pay, agujero, cartel));
        if (cartel) destinos.Add(SubirMientrasNoContenga(cartel, agujero, pay));
        Repaint();
    }

    // Sube por la jerarquía para coger el objeto entero (poste, base...) sin englobar a los demás.
    static Transform SubirMientrasNoContenga(Transform t, params Transform[] otros)
    {
        while (t.parent != null)
        {
            bool contiene = false;
            foreach (var o in otros) if (o != null && o.IsChildOf(t.parent)) contiene = true;
            if (contiene) break;
            t = t.parent;
        }
        return t;
    }

    // ---------------------------------------------------------------- generación

    void Generar(bool recolocar)
    {
        if (agujero == null) { Debug.LogWarning("[Cables] Falta el agujero."); return; }
        Physics.SyncTransforms();

        var raiz = GameObject.Find(NombreRaiz);
        if (raiz == null)
        {
            raiz = new GameObject(NombreRaiz);
            Undo.RegisterCreatedObjectUndo(raiz, "Cables agujero");
        }

        var mats = new Material[3];
        for (int i = 0; i < 3; i++) mats[i] = MaterialCable(i);

        Bounds bAg = BoundsDe(agujero);
        float radioAgujero = Mathf.Min(bAg.extents.x, bAg.extents.z);
        Vector3 centro = agujero.position;

        var excluir = new HashSet<Transform> { agujero, raiz.transform };
        foreach (var d in destinos) if (d) excluir.Add(d);

        float alturaSuelo;
        if (!Suelo(centro + Vector3.up * subidaMax, centro.y - 5f, excluir, out alturaSuelo, out _))
            alturaSuelo = bAg.min.y;

        foreach (var destino in destinos)
        {
            if (destino == null) continue;
            string nombreRuta = "Ruta " + destino.name;
            Transform ruta = raiz.transform.Find(nombreRuta);
            if (ruta == null)
            {
                var go = new GameObject(nombreRuta);
                Undo.RegisterCreatedObjectUndo(go, "Cables agujero");
                Undo.SetTransformParent(go.transform, raiz.transform, "Cables agujero");
                ruta = go.transform;
            }

            // Puntos por defecto
            Bounds bD = BoundsBase(destino);
            Vector3 haciaDestino = Plano(bD.center - centro).normalized;
            Vector3 inicioDef = new Vector3(centro.x, alturaSuelo, centro.z) + haciaDestino * radioAgujero * 0.97f;
            Vector3 finDef = bD.ClosestPoint(new Vector3(centro.x, bD.min.y, centro.z));
            finDef.y = bD.min.y;
            Vector3 lado = Vector3.Cross(Vector3.up, Plano(finDef - inicioDef).normalized);
            Vector3 curvaDef = (inicioDef + finDef) * 0.5f + lado * curvatura * Plano(finDef - inicioDef).magnitude;

            Transform mInicio = Marcador(ruta, "Inicio", inicioDef, recolocar);
            Transform mCurva = Marcador(ruta, "Curva", curvaDef, recolocar);
            Transform mFin = Marcador(ruta, "Fin", finDef, recolocar);

            // Borrar cables viejos de esta ruta
            for (int c = ruta.childCount - 1; c >= 0; c--)
                if (ruta.GetChild(c).name.StartsWith("Cable")) Undo.DestroyObjectImmediate(ruta.GetChild(c).gameObject);

            Vector3 p0 = mInicio.position, p1 = mCurva.position, p2 = mFin.position;
            float longitud = Plano(p1 - p0).magnitude + Plano(p2 - p1).magnitude;
            int muestras = Mathf.Max(8, Mathf.CeilToInt(longitud / Mathf.Max(0.02f, grosor * 2f)));

            for (int k = 0; k < numCables; k++)
            {
                float offset = (k - (numCables - 1) * 0.5f) * separacion;
                var pts = TrazarCable(p0, p1, p2, muestras, offset, k, excluir, centro, destino, bD);
                if (pts.Count < 2) continue;

                var go = new GameObject("Cable " + (k + 1));
                Undo.RegisterCreatedObjectUndo(go, "Cables agujero");
                Undo.SetTransformParent(go.transform, ruta, "Cables agujero");
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                var mesh = Tubo(pts, grosor, 10, go.transform);
                mesh.name = nombreRuta + " Cable " + (k + 1);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[k % 3];
            }
        }

        EditorSceneManager.MarkSceneDirty(raiz.scene);
        Selection.activeGameObject = raiz;
        Debug.Log("[Cables] Cables generados en '" + NombreRaiz + "'. Mueve Inicio/Curva/Fin y pulsa Regenerar para ajustar.");
    }

    List<Vector3> TrazarCable(Vector3 p0, Vector3 p1, Vector3 p2, int n, float offset, int indice,
                              HashSet<Transform> excluir, Vector3 centroAgujero, Transform destino, Bounds bD)
    {
        var pts = new List<Vector3>();
        float alturaPrev = p0.y;
        float semilla = indice * 13.37f;

        // Inicio: el cable sale de dentro del agujero
        Vector3 dir0 = Plano(Bezier(p0, p1, p2, 0.02f) - p0).normalized;
        Vector3 lado0 = Vector3.Cross(Vector3.up, dir0);
        pts.Add(p0 + lado0 * offset - dir0 * grosor * 5f - Vector3.up * grosor * 6f);

        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            Vector3 b = Bezier(p0, p1, p2, t);
            Vector3 tan = Plano(BezierTangente(p0, p1, p2, t));
            if (tan.sqrMagnitude < 1e-6f) tan = Plano(p2 - p0);
            tan.Normalize();
            Vector3 lado = Vector3.Cross(Vector3.up, tan);

            // Serpenteo suave, nulo en los extremos para que lleguen juntos
            float extremos = Mathf.Sin(t * Mathf.PI);
            float onda = (Mathf.PerlinNoise(semilla, t * 6f) - 0.5f) * 2f * ondulacion * extremos;
            Vector3 xz = b + lado * (offset + onda);

            float h; Vector3 normal;
            if (Suelo(new Vector3(xz.x, alturaPrev + subidaMax, xz.z), alturaPrev - subidaMax * 4f, excluir, out h, out normal))
                alturaPrev = h;
            else
                h = alturaPrev;
            pts.Add(new Vector3(xz.x, h + grosor * 0.9f, xz.z));
        }

        // Suavizar alturas sin hundirse en el suelo
        for (int pasada = 0; pasada < 2; pasada++)
            for (int i = 2; i < pts.Count - 1; i++)
            {
                float media = (pts[i - 1].y + pts[i].y * 2f + pts[i + 1].y) * 0.25f;
                pts[i] = new Vector3(pts[i].x, Mathf.Max(media, pts[i].y - grosor * 0.3f), pts[i].z);
            }

        // Final: sube y se mete en el destino
        Vector3 ultimo = pts[pts.Count - 1];
        Vector3 haciaDentro = Plano(bD.center - ultimo).normalized;
        pts.Add(ultimo + Vector3.up * alturaEntrada * 0.5f + haciaDentro * grosor * 2f);
        pts.Add(ultimo + Vector3.up * alturaEntrada + haciaDentro * grosor * 5f);
        return pts;
    }

    // Raycast hacia abajo contra todo menos triggers, objetos con Rigidbody, agujero, destinos y cables.
    static bool Suelo(Vector3 desde, float minY, HashSet<Transform> excluir, out float altura, out Vector3 normal)
    {
        altura = 0; normal = Vector3.up;
        float dist = desde.y - minY;
        if (dist <= 0) return false;
        var hits = Physics.RaycastAll(desde, Vector3.down, dist, ~0, QueryTriggerInteraction.Ignore);
        float mejor = float.NegativeInfinity;
        foreach (var h in hits)
        {
            if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;
            bool fuera = false;
            foreach (var e in excluir) if (e != null && h.transform.IsChildOf(e)) { fuera = true; break; }
            if (fuera) continue;
            if (h.point.y > mejor) { mejor = h.point.y; normal = h.normal; }
        }
        if (float.IsNegativeInfinity(mejor)) return false;
        altura = mejor;
        return true;
    }

    // ---------------------------------------------------------------- utilidades

    static Transform Marcador(Transform ruta, string nombre, Vector3 pos, bool recolocar)
    {
        Transform m = ruta.Find(nombre);
        if (m == null)
        {
            var go = new GameObject(nombre);
            Undo.RegisterCreatedObjectUndo(go, "Cables agujero");
            Undo.SetTransformParent(go.transform, ruta, "Cables agujero");
            m = go.transform;
            m.position = pos;
            var icono = EditorGUIUtility.IconContent("sv_icon_dot3_pix16_gizmo").image as Texture2D;
            if (icono) EditorGUIUtility.SetIconForObject(go, icono);
        }
        else if (recolocar)
        {
            Undo.RecordObject(m, "Cables agujero");
            m.position = pos;
        }
        return m;
    }

    static Vector3 Plano(Vector3 v) { v.y = 0; return v; }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1 - t;
        return u * u * a + 2 * u * t * b + t * t * c;
    }

    static Vector3 BezierTangente(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        return 2 * (1 - t) * (b - a) + 2 * t * (c - b);
    }

    static Bounds BoundsDe(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
        return b;
    }

    // Bounds de la pieza que toca el suelo (p.ej. la base del poste del cartel).
    static Bounds BoundsBase(Transform t)
    {
        Renderer masBajo = null;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (masBajo == null || r.bounds.min.y < masBajo.bounds.min.y) masBajo = r;
        }
        return masBajo != null ? masBajo.bounds : BoundsDe(t);
    }

    Material MaterialCable(int i)
    {
        if (!AssetDatabase.IsValidFolder(CarpetaMateriales))
            AssetDatabase.CreateFolder("Assets", "Materiales Cables");
        string[] nombres = { "Cable Rojo", "Cable Azul", "Cable Amarillo" };
        string ruta = CarpetaMateriales + "/" + nombres[i] + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        Undo.RecordObject(mat, "Cables agujero");
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colores[i]);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", colores[i]);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.45f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Tubo con marcos de transporte paralelo (sin giros raros).
    static Mesh Tubo(List<Vector3> pts, float radio, int lados, Transform espacio)
    {
        int n = pts.Count;
        var verts = new List<Vector3>(n * (lados + 1));
        var norms = new List<Vector3>(n * (lados + 1));
        var uvs = new List<Vector2>(n * (lados + 1));
        var tris = new List<int>((n - 1) * lados * 6);

        Vector3 tanPrev = (pts[1] - pts[0]).normalized;
        Vector3 normal = Vector3.Cross(tanPrev, Mathf.Abs(Vector3.Dot(tanPrev, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up).normalized;
        float v = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 tan = i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1];
            tan.Normalize();
            normal = (Quaternion.FromToRotation(tanPrev, tan) * normal).normalized;
            tanPrev = tan;
            Vector3 binormal = Vector3.Cross(tan, normal);
            if (i > 0) v += Vector3.Distance(pts[i], pts[i - 1]);
            for (int s = 0; s <= lados; s++)
            {
                float a = s / (float)lados * Mathf.PI * 2f;
                Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                verts.Add(espacio.InverseTransformPoint(pts[i] + dir * radio));
                norms.Add(espacio.InverseTransformDirection(dir));
                uvs.Add(new Vector2(s / (float)lados, v));
            }
        }
        int fila = lados + 1;
        for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < lados; s++)
            {
                int a = i * fila + s, b = a + fila;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        var m = new Mesh();
        if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }
}
