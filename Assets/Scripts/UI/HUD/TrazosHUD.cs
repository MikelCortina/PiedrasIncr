using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dibujo vectorial sencillo para el HUD del casco (uGUI): líneas con borde suave y halo, y polígonos rellenos.
/// Las coordenadas van en el espacio local del RectTransform (origen en su pivote).
/// Lo crea y lo rellena HUDCasco; no hay que montarlo a mano.
/// </summary>
[AddComponentMenu("")]
[RequireComponent(typeof(CanvasRenderer))]
public class TrazosHUD : MaskableGraphic
{
    private struct Trazo
    {
        public Vector2[] puntos;
        public float grosor;
        public float suavizado;
        public Color color;
        public bool cerrado;
    }

    private struct Relleno
    {
        public Vector2[] puntos;
        public Color color;
    }

    private readonly List<Trazo> trazos = new List<Trazo>();
    private readonly List<Relleno> rellenos = new List<Relleno>();

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    public void Limpiar()
    {
        trazos.Clear();
        rellenos.Clear();
        SetVerticesDirty();
    }

    /// <summary>Línea (abierta o cerrada). 'halo' > 0 añade detrás la misma línea más gruesa y tenue.</summary>
    public void Linea(Vector2[] puntos, float grosor, Color c, bool cerrado = false, float halo = 0f)
    {
        if (puntos == null || puntos.Length < 2) return;
        if (halo > 0f)
            trazos.Add(new Trazo { puntos = puntos, grosor = grosor, suavizado = halo, color = new Color(c.r, c.g, c.b, c.a * 0.28f), cerrado = cerrado });
        trazos.Add(new Trazo { puntos = puntos, grosor = grosor, suavizado = 1.2f, color = c, cerrado = cerrado });
        SetVerticesDirty();
    }

    /// <summary>Polígono convexo relleno.</summary>
    public void Poligono(Vector2[] puntos, Color c)
    {
        if (puntos == null || puntos.Length < 3) return;
        rellenos.Add(new Relleno { puntos = puntos, color = c });
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        foreach (Relleno r in rellenos)
        {
            int b = vh.currentVertCount;
            Color32 c = r.color * color;
            foreach (Vector2 p in r.puntos) vh.AddVert(p, c, Vector2.zero);
            for (int i = 1; i < r.puntos.Length - 1; i++) vh.AddTriangle(b, b + i, b + i + 1);
        }

        foreach (Trazo t in trazos) Tira(vh, t);
    }

    // Cada punto lleva 4 vértices a lo ancho: borde exterior transparente, núcleo opaco, borde exterior transparente.
    private void Tira(VertexHelper vh, Trazo t)
    {
        Vector2[] p = t.puntos;
        int n = p.Length;
        int segmentos = t.cerrado ? n : n - 1;
        float mitad = t.grosor * 0.5f;
        float[] desplazamientos = { -(mitad + t.suavizado), -mitad, mitad, mitad + t.suavizado };
        float[] alfas = { 0f, 1f, 1f, 0f };

        int b = vh.currentVertCount;
        for (int i = 0; i < n; i++)
        {
            Vector2 previo = i > 0 ? p[i] - p[i - 1] : (t.cerrado ? p[0] - p[n - 1] : p[1] - p[0]);
            Vector2 siguiente = i < n - 1 ? p[i + 1] - p[i] : (t.cerrado ? p[0] - p[n - 1] : p[n - 1] - p[n - 2]);
            Vector2 d1 = previo.sqrMagnitude > 1e-8f ? previo.normalized : siguiente.normalized;
            Vector2 d2 = siguiente.sqrMagnitude > 1e-8f ? siguiente.normalized : d1;
            Vector2 n1 = new Vector2(-d1.y, d1.x);
            Vector2 n2 = new Vector2(-d2.y, d2.x);
            Vector2 m = n1 + n2;
            m = m.sqrMagnitude > 1e-6f ? m.normalized : n1;
            float k = 1f / Mathf.Max(0.3f, Vector2.Dot(m, n1)); // inglete, limitado en ángulos muy cerrados

            for (int j = 0; j < 4; j++)
            {
                Color c = t.color * color;
                c.a *= alfas[j];
                vh.AddVert(p[i] + m * desplazamientos[j] * k, c, Vector2.zero);
            }
        }

        for (int s = 0; s < segmentos; s++)
        {
            int a = b + s * 4;
            int c = b + ((s + 1) % n) * 4;
            for (int j = 0; j < 3; j++)
            {
                vh.AddTriangle(a + j, a + j + 1, c + j + 1);
                vh.AddTriangle(c + j + 1, c + j, a + j);
            }
        }
    }
}
