using UnityEngine;

/// <summary>
/// Señala la palanca de salida de la cabina al aterrizar (la que abre la nave). En la demo no se veía
/// a qué había que tocar para salir.
///
///  - Corchetes de visor en ámbar alrededor del mango, que laten y se cierran sobre él.
///  - Flechas que bajan por el recorrido de la palanca, marcando hacia dónde hay que tirar.
///  - Placa al lado: "BAJA LA PALANCA" y cómo ("MANTEN CLIC IZQ. Y ARRASTRA HACIA ABAJO").
///  - Si no se ve en pantalla, una flecha en el borde hacia ella.
/// Se ve mientras la palanca está desbloqueada y sin bajar; al bajarla se apaga y se quita sola.
///
/// Lo añade CambioCamaraIntro a su palanca de salida al llegar. Para ajustarlo, añadid este componente
/// a la palanca y cambiad los valores (se usará ese).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PalancaTirador))]
public class IndicadorPalanca : MonoBehaviour
{
    [Tooltip("Mismo ámbar que el rombo de objetivo.")]
    public Color color = new Color(1f, 0.55f, 0.12f, 1f);
    [Tooltip("Segundos desde que se puede bajar hasta que aparece la ayuda.")]
    [Min(0f)] public float retraso = 0.6f;
    public string titulo = "BAJA LA PALANCA";
    public string detalle = "MANTEN CLIC IZQ. Y ARRASTRA HACIA ABAJO";
    [Tooltip("Tamaño de la ayuda (1 = el normal, a 1080p).")]
    [Min(0.3f)] public float escala = 1f;
    [Tooltip("Separación del borde de la pantalla para la flecha cuando no se ve la palanca (a 1080p).")]
    public float margenBorde = 70f;

    [Tooltip("El mango parpadea en blanco mientras haya que bajarlo.")]
    public bool resaltarMango = true;

    private readonly ResaltadoParpadeante resaltado = new ResaltadoParpadeante();
    private readonly GameObject[] objetoMango = new GameObject[1];
    private PalancaTirador palanca;
    private Renderer[] renders;
    private float alfa;
    private float desde = -1f;
    private GUIStyle estiloTitulo;
    private GUIStyle estiloDetalle;

    private void Awake()
    {
        palanca = GetComponent<PalancaTirador>();
        Transform mango = palanca.objetoTirador != null ? palanca.objetoTirador : transform;
        renders = mango.GetComponentsInChildren<Renderer>();
        objetoMango[0] = mango.gameObject;
    }

    private void LateUpdate()
    {
        if (resaltarMango && alfa > 0.001f) resaltado.Encender(objetoMango);
        else resaltado.Apagar();
        resaltado.Dibujar();
    }

    private void OnDisable()
    {
        resaltado.Apagar();
    }

    private bool Toca => palanca != null && !palanca.EstaBloqueada && !palanca.EstaActivada;

    private void Update()
    {
        bool toca = Toca;
        if (toca && desde < 0f) desde = Time.unscaledTime;
        bool mostrar = toca && Time.unscaledTime - desde >= retraso;
        alfa = Mathf.MoveTowards(alfa, mostrar ? 1f : 0f, Time.unscaledDeltaTime * 4f);

        // Ya bajada y apagada: no vuelve a hacer falta.
        if (palanca != null && palanca.EstaActivada && alfa <= 0f) Destroy(this);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || alfa <= 0.001f) return;
        Camera cam = Camera.main;
        TemaUINeon tema = TemaUINeon.Actual;
        if (cam == null || tema == null) return;

        float e = Screen.height / 1080f * escala;
        float a = alfa * alfa * (3f - 2f * alfa);
        Color oscuro = new Color(tema.colorPlaca.r, tema.colorPlaca.g, tema.colorPlaca.b, 0.92f);
        PrepararEstilos();

        if (!RectPantalla(cam, out Rect mango))
        {
            DibujarFueraDePantalla(cam, e, a, oscuro);
            return;
        }

        // Corchetes que laten alrededor del mango (mínimo un tamaño para que se vea aunque esté lejos).
        float minimo = 46f * e;
        if (mango.width < minimo) mango = new Rect(mango.center.x - minimo * 0.5f, mango.y, minimo, mango.height);
        if (mango.height < minimo) mango = new Rect(mango.x, mango.center.y - minimo * 0.5f, mango.width, minimo);
        float latido = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f));
        float sep = (6f + 10f * latido) * e;
        Rect marco = new Rect(mango.x - sep, mango.y - sep, mango.width + sep * 2f, mango.height + sep * 2f);
        Corchetes(marco, 22f * e, 6f * e, EstiloNeonIMGUI.ConAlfa(oscuro, oscuro.a * a));
        Corchetes(marco, 20f * e, 3f * e, EstiloNeonIMGUI.ConAlfa(color, a));

        // Flechas por el recorrido de la palanca (de donde está a donde tiene que llegar).
        if (palanca.ObtenerRecorridoMundo(out Vector3 inicio, out Vector3 fin))
        {
            Vector3 p0 = cam.WorldToScreenPoint(inicio), p1 = cam.WorldToScreenPoint(fin);
            if (p0.z > 0f && p1.z > 0f)
            {
                Vector2 g0 = new Vector2(p0.x, Screen.height - p0.y), g1 = new Vector2(p1.x, Screen.height - p1.y);
                Vector2 d = g1 - g0;
                // Si el recorrido se ve muy corto, se alarga en pantalla para que las flechas se lean.
                if (d.magnitude < 70f * e) d = (d.sqrMagnitude > 0.01f ? d.normalized : Vector2.up) * 70f * e;
                Vector2 dir = d.normalized;
                Vector2 desdeFlechas = new Vector2(marco.center.x, marco.yMax + 10f * e);
                if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y)) desdeFlechas = marco.center + dir * (marco.width * 0.5f + 10f * e);
                for (int i = 0; i < 3; i++)
                {
                    float t = Mathf.Repeat(Time.unscaledTime * 0.9f + i / 3f, 1f);
                    float aFlecha = Mathf.Sin(t * Mathf.PI) * a;
                    Vector2 punta = desdeFlechas + d * (0.25f + t * 0.9f);
                    Flecha(punta, dir, 16f * e, 6f * e, EstiloNeonIMGUI.ConAlfa(oscuro, oscuro.a * aFlecha));
                    Flecha(punta, dir, 16f * e, 3.5f * e, EstiloNeonIMGUI.ConAlfa(color, aFlecha));
                }
            }
        }

        // Placa al lado (a la derecha; si no cabe, a la izquierda).
        estiloTitulo.fontSize = Mathf.Max(8, Mathf.RoundToInt(26f * e));
        estiloDetalle.fontSize = Mathf.Max(8, Mathf.RoundToInt(15f * e));
        float ancho = Mathf.Max(estiloTitulo.CalcSize(new GUIContent(titulo)).x, estiloDetalle.CalcSize(new GUIContent(detalle)).x) + 36f * e;
        float alto = 70f * e;
        float x = marco.xMax + 24f * e;
        if (x + ancho > Screen.width - 10f * e) x = marco.x - 24f * e - ancho;
        float y = Mathf.Clamp(marco.center.y - alto * 0.5f, 10f * e, Screen.height - alto - 10f * e);
        Rect placa = new Rect(Mathf.Max(10f * e, x), y, ancho, alto);

        EstiloNeonIMGUI.Rectangulo(placa, EstiloNeonIMGUI.ConAlfa(oscuro, oscuro.a * a), 6f * e);
        EstiloNeonIMGUI.BordeNeon(placa, EstiloNeonIMGUI.ConAlfa(color, (0.6f + 0.4f * latido) * a), e, 6f * e);
        EstiloNeonIMGUI.EsquinasHUD(placa, EstiloNeonIMGUI.ConAlfa(color, a), e);
        EstiloNeonIMGUI.TextoNeon(estiloTitulo, new Rect(placa.x, placa.y + 8f * e, placa.width, 32f * e), titulo, 26f * e,
                                  TextAnchor.MiddleCenter, EstiloNeonIMGUI.ConAlfa(Color.Lerp(color, Color.white, 0.25f), a), 0.5f);
        EstiloNeonIMGUI.TextoNeon(estiloDetalle, new Rect(placa.x, placa.y + 42f * e, placa.width, 20f * e), detalle, 15f * e,
                                  TextAnchor.MiddleCenter, EstiloNeonIMGUI.ConAlfa(tema.colorNeon, 0.9f * a), 0.2f);
    }

    // Caja en pantalla del mango (null si queda detrás o fuera).
    private bool RectPantalla(Camera cam, out Rect r)
    {
        r = new Rect();
        bool hay = false;
        Bounds b = new Bounds(transform.position, Vector3.one * 0.1f);
        foreach (Renderer rend in renders)
        {
            if (rend == null || !rend.enabled) continue;
            if (!hay) { b = rend.bounds; hay = true; }
            else b.Encapsulate(rend.bounds);
        }

        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 esquina = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 p = cam.WorldToScreenPoint(esquina);
            if (p.z <= 0f) return false;
            float gy = Screen.height - p.y;
            xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
            yMin = Mathf.Min(yMin, gy); yMax = Mathf.Max(yMax, gy);
        }
        r = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        Vector2 c = r.center;
        return c.x >= 0f && c.x <= Screen.width && c.y >= 0f && c.y <= Screen.height;
    }

    private void DibujarFueraDePantalla(Camera cam, float e, float a, Color oscuro)
    {
        Vector3 objetivo = transform.position;
        Vector3 p = cam.WorldToScreenPoint(objetivo);
        Vector2 mitad = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 d;
        if (p.z > 0f) d = new Vector2(p.x, Screen.height - p.y) - mitad;
        else
        {
            Vector3 local = cam.transform.InverseTransformPoint(objetivo);
            d = new Vector2(local.x, -local.y);
        }
        Vector2 dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.up;
        float margen = margenBorde * e;
        float t = Mathf.Min((mitad.x - margen) / Mathf.Max(Mathf.Abs(dir.x), 0.0001f), (mitad.y - margen) / Mathf.Max(Mathf.Abs(dir.y), 0.0001f));
        Vector2 punta = mitad + dir * t;
        float bote = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 10f * e;
        Flecha(punta + dir * bote, dir, 26f * e, 8f * e, EstiloNeonIMGUI.ConAlfa(oscuro, oscuro.a * a));
        Flecha(punta + dir * bote, dir, 26f * e, 4.5f * e, EstiloNeonIMGUI.ConAlfa(color, a));

        estiloTitulo.fontSize = Mathf.Max(8, Mathf.RoundToInt(22f * e));
        Vector2 c = punta - dir * 60f * e;
        Rect etiqueta = new Rect(c.x - 150f * e, c.y - 16f * e, 300f * e, 32f * e);
        EstiloNeonIMGUI.TextoNeon(estiloTitulo, etiqueta, "PALANCA", 22f * e, TextAnchor.MiddleCenter, EstiloNeonIMGUI.ConAlfa(color, a), 0.5f);
    }

    private void PrepararEstilos()
    {
        Font fuente = TemaUINeon.FuenteHUD();
        if (estiloTitulo != null && estiloTitulo.font == fuente) return;
        estiloTitulo = new GUIStyle { font = fuente, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
        estiloTitulo.normal.textColor = Color.white;
        estiloDetalle = new GUIStyle { font = fuente, clipping = TextClipping.Overflow };
        estiloDetalle.normal.textColor = Color.white;
    }

    // Corchetes en "L" en las cuatro esquinas.
    private static void Corchetes(Rect r, float largo, float grosor, Color c)
    {
        EstiloNeonIMGUI.Rectangulo(new Rect(r.x, r.y, largo, grosor), c, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(r.x, r.y, grosor, largo), c, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(r.xMax - largo, r.y, largo, grosor), c, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(r.xMax - grosor, r.y, grosor, largo), c, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(r.x, r.yMax - grosor, largo, grosor), c, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(r.x, r.yMax - largo, grosor, largo), c, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(r.xMax - largo, r.yMax - grosor, largo, grosor), c, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(r.xMax - grosor, r.yMax - largo, grosor, largo), c, 0f);
    }

    // Flecha ">" con la punta en 'punta', apuntando en 'dir' (coordenadas de GUI).
    private static void Flecha(Vector2 punta, Vector2 dir, float largo, float grosor, Color c)
    {
        if (c.a <= 0.002f) return;
        float angulo = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Matrix4x4 matriz = GUI.matrix;
        Rect brazo = new Rect(punta.x - largo, punta.y - grosor * 0.5f, largo, grosor);
        foreach (float abertura in new[] { 40f, -40f })
        {
            GUI.matrix = matriz;
            GUIUtility.RotateAroundPivot(angulo + abertura, punta);
            EstiloNeonIMGUI.Rectangulo(brazo, c, grosor * 0.5f);
        }
        GUI.matrix = matriz;
    }
}
