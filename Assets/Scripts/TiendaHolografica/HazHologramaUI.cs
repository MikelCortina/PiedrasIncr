using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Haz de luz de holograma en uGUI: une un cuadrilátero de origen (la pantalla del ATM vista en el lienzo)
/// con otro de destino (el menú mientras se despliega). Lo crea y lo mueve TiendaHolografica; no hay que montarlo.
/// Las esquinas van en el espacio local del padre: abajo-izq, arriba-izq, arriba-der, abajo-der.
/// </summary>
[AddComponentMenu("")]
[RequireComponent(typeof(CanvasRenderer))]
public class HazHologramaUI : MaskableGraphic
{
    public Color colorHaz = new Color(1f, 0.74f, 0.16f, 1f);
    [Range(0f, 1f)] public float intensidad;

    private readonly Vector2[] origen = new Vector2[4];
    private readonly Vector2[] destino = new Vector2[4];
    private bool hayDatos;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    /// <summary>Pone las esquinas y la fuerza del haz (0 = apagado).</summary>
    public void Poner(Vector2[] esquinasOrigen, Vector2[] esquinasDestino, float fuerza)
    {
        hayDatos = esquinasOrigen != null && esquinasDestino != null && esquinasOrigen.Length >= 4 && esquinasDestino.Length >= 4;
        if (hayDatos)
        {
            for (int i = 0; i < 4; i++)
            {
                origen[i] = esquinasOrigen[i];
                destino[i] = esquinasDestino[i];
            }
        }
        float nueva = hayDatos ? Mathf.Clamp01(fuerza) : 0f;
        if (nueva <= 0.001f && intensidad <= 0.001f) return; // ya estaba apagado
        intensidad = nueva;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!hayDatos || intensidad <= 0.001f) return;

        Color cerca = colorHaz; cerca.a = intensidad * 0.55f;
        Color lejos = colorHaz; lejos.a = intensidad * 0.06f;
        Color brillo = colorHaz; brillo.a = intensidad * 0.5f;

        // Las cuatro caras del haz: de cada lado de la pantalla al mismo lado del menú.
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            Cuadrilatero(vh, origen[i], origen[j], destino[j], destino[i], cerca, cerca, lejos, lejos);
        }

        // La pantalla se ilumina mientras proyecta.
        Cuadrilatero(vh, origen[0], origen[1], origen[2], origen[3], brillo, brillo, brillo, brillo);
    }

    private void Cuadrilatero(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
    {
        int n = vh.currentVertCount;
        vh.AddVert(a, (Color32)(ca * color), Vector2.zero);
        vh.AddVert(b, (Color32)(cb * color), Vector2.zero);
        vh.AddVert(c, (Color32)(cc * color), Vector2.zero);
        vh.AddVert(d, (Color32)(cd * color), Vector2.zero);
        vh.AddTriangle(n, n + 1, n + 2);
        vh.AddTriangle(n + 2, n + 3, n);
    }
}
