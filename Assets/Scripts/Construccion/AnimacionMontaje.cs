using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Animación de construcción: el edificio se monta pieza a pieza.
// Solo es visual: los renderers reales se ocultan mientras unas copias de sus
// trozos caen desde arriba hasta su sitio; al terminar se vuelven a mostrar.
// Los colliders y la lógica del edificio no se tocan.
public class AnimacionMontaje : MonoBehaviour
{
    [Tooltip("Segundos desde que empieza a caer la primera pieza hasta que encaja la última.")]
    public float duracionTotal = 0.5f;
    [Tooltip("Segundos que tarda cada pieza en caer y encajar.")]
    public float duracionPieza = 0.2f;
    [Tooltip("Metros desde los que cae cada pieza.")]
    public float alturaCaida = 2f;
    [Tooltip("Máximo de piezas en total (las islas sobrantes se agrupan).")]
    public int maxPiezas = 30;
    [Tooltip("Si la malla tiene menos trozos que esto, se corta por capas de abajo arriba.")]
    public int piezasMinimas = 6;
    [Tooltip("Inclinación inicial máxima de cada pieza (grados).")]
    public float giroInicialMaximo = 25f;
    [Tooltip("Efecto opcional (polvo, chispas...) que aparece al terminar el montaje.")]
    public GameObject efectoFinal;

    private struct Pieza
    {
        public GameObject objeto;
        public Mesh malla;
        public Vector3 posicionLocalFinal;
        public Quaternion giroInicial;
        public float alturaBase;
        public float retraso;
    }

    private readonly List<Pieza> piezas = new List<Pieza>();
    private readonly List<Renderer> renderersOcultos = new List<Renderer>();

    void Start()
    {
        if (!CrearPiezas())
        {
            // Nada que trocear: se usa el efecto de siempre.
            LimpiarPiezas();
            gameObject.AddComponent<EfectoBloop>();
            Destroy(this);
            return;
        }

        StartCoroutine(Montar());
    }

    // ------------------------------------------------------------------
    // Construcción de las piezas
    // ------------------------------------------------------------------

    private class Grupo
    {
        public MeshRenderer renderer;
        public Mesh malla;
        public int submalla;
        public List<List<int>> islas; // cada isla: lista de índices de triángulo (i0,i1,i2 seguidos)
    }

    bool CrearPiezas()
    {
        List<Grupo> grupos = new List<Grupo>();

        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Mesh m = mf.sharedMesh;
            // En el editor se puede leer cualquier malla; en la build solo las Read/Write.
            if (!m.isReadable && !Application.isEditor) continue;

            Vector3[] verts = m.vertices;
            for (int s = 0; s < m.subMeshCount && s < r.sharedMaterials.Length; s++)
            {
                int[] tris = m.GetTriangles(s);
                if (tris.Length == 0) continue;
                grupos.Add(new Grupo { renderer = r, malla = m, submalla = s, islas = BuscarIslas(verts, tris) });
            }
        }

        if (grupos.Count == 0) return false;

        int total = 0;
        foreach (Grupo g in grupos) total += g.islas.Count;

        // Muy pocos trozos (p. ej. la rampa, que es una sola malla): se corta por capas.
        if (total < piezasMinimas)
        {
            int capas = Mathf.Max(1, Mathf.CeilToInt((float)piezasMinimas / grupos.Count));
            foreach (Grupo g in grupos) g.islas = CortarPorCapas(g, capas);
        }

        // Demasiados trozos: se agrupan por altura dentro de cada malla.
        total = 0;
        foreach (Grupo g in grupos) total += g.islas.Count;
        if (total > maxPiezas)
        {
            int porGrupo = Mathf.Max(1, maxPiezas / grupos.Count);
            foreach (Grupo g in grupos)
                if (g.islas.Count > porGrupo) g.islas = AgruparPorAltura(g, porGrupo);
        }

        foreach (Grupo g in grupos)
            foreach (List<int> isla in g.islas)
                CrearPieza(g, isla);

        if (piezas.Count == 0) return false;

        // De abajo arriba: las piezas bajas caen primero.
        piezas.Sort((a, b) => a.alturaBase.CompareTo(b.alturaBase));
        float hueco = Mathf.Max(0f, duracionTotal - duracionPieza);
        for (int i = 0; i < piezas.Count; i++)
        {
            Pieza p = piezas[i];
            p.retraso = piezas.Count > 1 ? hueco * i / (piezas.Count - 1) : 0f;
            piezas[i] = p;
        }

        foreach (Grupo g in grupos)
        {
            if (renderersOcultos.Contains(g.renderer)) continue;
            renderersOcultos.Add(g.renderer);
            g.renderer.enabled = false;
        }

        return true;
    }

    // Triángulos conectados (compartiendo posición de vértice) forman una isla.
    static List<List<int>> BuscarIslas(Vector3[] verts, int[] tris)
    {
        // Se sueldan vértices con la misma posición (las mallas planas los duplican).
        Dictionary<Vector3Int, int> soldados = new Dictionary<Vector3Int, int>();
        int[] idSoldado = new int[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 v = verts[i] * 10000f;
            Vector3Int clave = new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
            if (!soldados.TryGetValue(clave, out int id)) { id = soldados.Count; soldados.Add(clave, id); }
            idSoldado[i] = id;
        }

        int[] padre = new int[soldados.Count];
        for (int i = 0; i < padre.Length; i++) padre[i] = i;

        int Raiz(int x)
        {
            while (padre[x] != x) { padre[x] = padre[padre[x]]; x = padre[x]; }
            return x;
        }

        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = Raiz(idSoldado[tris[t]]);
            int b = Raiz(idSoldado[tris[t + 1]]);
            int c = Raiz(idSoldado[tris[t + 2]]);
            padre[b] = a;
            padre[Raiz(c)] = Raiz(a);
        }

        Dictionary<int, List<int>> porRaiz = new Dictionary<int, List<int>>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            int r = Raiz(idSoldado[tris[t]]);
            if (!porRaiz.TryGetValue(r, out List<int> lista)) { lista = new List<int>(); porRaiz.Add(r, lista); }
            lista.Add(tris[t]); lista.Add(tris[t + 1]); lista.Add(tris[t + 2]);
        }

        return new List<List<int>>(porRaiz.Values);
    }

    // Altura en mundo del centro de un triángulo.
    float AlturaTriangulo(Grupo g, Vector3[] verts, List<int> tris, int t)
    {
        Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) / 3f;
        return g.renderer.transform.TransformPoint(c).y;
    }

    List<List<int>> CortarPorCapas(Grupo g, int capas)
    {
        Vector3[] verts = g.malla.vertices;
        List<int> todos = new List<int>();
        foreach (List<int> isla in g.islas) todos.AddRange(isla);

        float min = float.MaxValue, max = float.MinValue;
        for (int t = 0; t < todos.Count; t += 3)
        {
            float y = AlturaTriangulo(g, verts, todos, t);
            if (y < min) min = y;
            if (y > max) max = y;
        }

        List<List<int>> resultado = new List<List<int>>();
        for (int i = 0; i < capas; i++) resultado.Add(new List<int>());

        float alto = Mathf.Max(0.0001f, max - min);
        for (int t = 0; t < todos.Count; t += 3)
        {
            int capa = Mathf.Clamp((int)((AlturaTriangulo(g, verts, todos, t) - min) / alto * capas), 0, capas - 1);
            resultado[capa].Add(todos[t]); resultado[capa].Add(todos[t + 1]); resultado[capa].Add(todos[t + 2]);
        }

        resultado.RemoveAll(l => l.Count == 0);
        return resultado;
    }

    List<List<int>> AgruparPorAltura(Grupo g, int cantidad)
    {
        Vector3[] verts = g.malla.vertices;
        List<KeyValuePair<float, List<int>>> ordenadas = new List<KeyValuePair<float, List<int>>>();
        foreach (List<int> isla in g.islas)
        {
            float minY = float.MaxValue;
            for (int t = 0; t < isla.Count; t += 3) minY = Mathf.Min(minY, AlturaTriangulo(g, verts, isla, t));
            ordenadas.Add(new KeyValuePair<float, List<int>>(minY, isla));
        }
        ordenadas.Sort((a, b) => a.Key.CompareTo(b.Key));

        List<List<int>> resultado = new List<List<int>>();
        for (int i = 0; i < cantidad; i++) resultado.Add(new List<int>());
        for (int i = 0; i < ordenadas.Count; i++)
            resultado[i * cantidad / ordenadas.Count].AddRange(ordenadas[i].Value);

        resultado.RemoveAll(l => l.Count == 0);
        return resultado;
    }

    void CrearPieza(Grupo g, List<int> tris)
    {
        Mesh origen = g.malla;
        Vector3[] verts = origen.vertices;
        Vector3[] normales = origen.normals;
        Vector4[] tangentes = origen.tangents;
        Vector2[] uv = origen.uv;
        Vector2[] uv2 = origen.uv2;
        Color[] colores = origen.colors;

        // Vértices usados por la pieza, con el pivote en su centro.
        Dictionary<int, int> mapa = new Dictionary<int, int>();
        List<int> usados = new List<int>();
        Vector3 centro = Vector3.zero;
        foreach (int i in tris)
        {
            if (mapa.ContainsKey(i)) continue;
            mapa.Add(i, usados.Count);
            usados.Add(i);
            centro += verts[i];
        }
        centro /= usados.Count;

        Vector3[] nv = new Vector3[usados.Count];
        for (int k = 0; k < usados.Count; k++) nv[k] = verts[usados[k]] - centro;

        int[] nt = new int[tris.Count];
        for (int k = 0; k < tris.Count; k++) nt[k] = mapa[tris[k]];

        Mesh m = new Mesh { name = origen.name + "_pieza" };
        if (nv.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = nv;
        if (normales.Length == verts.Length) m.normals = Elegir(normales, usados);
        if (tangentes.Length == verts.Length) m.tangents = Elegir(tangentes, usados);
        if (uv.Length == verts.Length) m.uv = Elegir(uv, usados);
        if (uv2.Length == verts.Length) m.uv2 = Elegir(uv2, usados);
        if (colores.Length == verts.Length) m.colors = Elegir(colores, usados);
        m.triangles = nt;
        if (normales.Length != verts.Length) m.RecalculateNormals();
        m.RecalculateBounds();

        GameObject go = new GameObject("PiezaMontaje");
        go.transform.SetParent(g.renderer.transform, false);
        go.transform.localPosition = centro;
        go.AddComponent<MeshFilter>().sharedMesh = m;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = g.renderer.sharedMaterials[g.submalla];
        mr.shadowCastingMode = g.renderer.shadowCastingMode;
        mr.receiveShadows = g.renderer.receiveShadows;
        go.layer = g.renderer.gameObject.layer;

        // Mismos colores que el original (VariacionAlbedo usa property blocks por material).
        MaterialPropertyBlock bloque = new MaterialPropertyBlock();
        g.renderer.GetPropertyBlock(bloque, g.submalla);
        mr.SetPropertyBlock(bloque, 0);
        mr.enabled = false;

        float alturaBase = float.MaxValue;
        foreach (int i in usados) alturaBase = Mathf.Min(alturaBase, g.renderer.transform.TransformPoint(verts[i]).y);

        piezas.Add(new Pieza
        {
            objeto = go,
            malla = m,
            posicionLocalFinal = centro,
            giroInicial = Quaternion.Euler(Random.Range(-giroInicialMaximo, giroInicialMaximo), Random.Range(-giroInicialMaximo, giroInicialMaximo), Random.Range(-giroInicialMaximo, giroInicialMaximo)),
            alturaBase = alturaBase
        });
    }

    static T[] Elegir<T>(T[] origen, List<int> indices)
    {
        T[] r = new T[indices.Count];
        for (int k = 0; k < indices.Count; k++) r[k] = origen[indices[k]];
        return r;
    }

    // ------------------------------------------------------------------
    // Animación
    // ------------------------------------------------------------------

    IEnumerator Montar()
    {
        float tiempo = 0f;
        float fin = duracionTotal;
        foreach (Pieza p in piezas) fin = Mathf.Max(fin, p.retraso + duracionPieza);

        while (tiempo < fin)
        {
            tiempo += Time.deltaTime;
            foreach (Pieza p in piezas) ColocarPieza(p, tiempo);
            yield return null;
        }

        Terminar();
    }

    void ColocarPieza(Pieza p, float tiempo)
    {
        if (p.objeto == null) return;

        float t = Mathf.Clamp01((tiempo - p.retraso) / Mathf.Max(0.0001f, duracionPieza));
        MeshRenderer mr = p.objeto.GetComponent<MeshRenderer>();
        mr.enabled = t > 0f;
        if (t <= 0f) return;

        float caida = 1f - Mathf.Pow(1f - t, 3f); // ease out cubic
        Transform tr = p.objeto.transform;
        Vector3 destino = tr.parent.TransformPoint(p.posicionLocalFinal);
        tr.position = destino + Vector3.up * alturaCaida * (1f - caida);
        tr.localRotation = Quaternion.SlerpUnclamped(p.giroInicial, Quaternion.identity, caida);
        tr.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, EaseOutBack(t));
    }

    static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    void Terminar()
    {
        Bounds limites = new Bounds(transform.position, Vector3.zero);
        bool hayLimites = false;

        foreach (Renderer r in renderersOcultos)
        {
            if (r == null) continue;
            r.enabled = true;
            if (hayLimites) limites.Encapsulate(r.bounds); else { limites = r.bounds; hayLimites = true; }
        }

        renderersOcultos.Clear();
        LimpiarPiezas();

        if (efectoFinal != null)
        {
            Vector3 punto = new Vector3(limites.center.x, limites.min.y, limites.center.z);
            Instantiate(efectoFinal, punto, Quaternion.identity);
        }

        Destroy(this);
    }

    void LimpiarPiezas()
    {
        foreach (Pieza p in piezas)
        {
            if (p.objeto != null) Destroy(p.objeto);
            if (p.malla != null) Destroy(p.malla);
        }
        piezas.Clear();
    }

    void OnDestroy()
    {
        // Si se destruye a medias (o se quita el componente), que el edificio no quede invisible.
        foreach (Renderer r in renderersOcultos) if (r != null) r.enabled = true;
        LimpiarPiezas();
    }
}
