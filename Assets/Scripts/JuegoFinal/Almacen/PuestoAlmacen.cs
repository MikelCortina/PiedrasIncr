using UnityEngine;
using PiedrasIncr.Audio;

/// <summary>
/// Un hueco del almacén: herramienta de la pared o foto del corcho. Al mirarlo de cerca sale su etiqueta (nombre, qué
/// cambia y precio) y con clic se compra o se sube de nivel. No sabe qué vende: solo el id de EconomiaJuego.
/// Necesita un Collider para poder apuntarle.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PuestoAlmacen : MonoBehaviour
{
    [Tooltip("Id de EconomiaJuego: Mazo, Cadena, Laser, Torbellino, FusilMonedas, Botas, Jetpack, Refineria...")]
    public string id = "Mazo";
    [Tooltip("Una frase: qué hace.")]
    [TextArea] public string descripcion = "";
    [Tooltip("Vacío = se escribe solo con los números del juego. Para ponerlo a mano: un texto por nivel, el primero es la compra.")]
    public string[] cambioPorNivel;

    [Header("Aspecto")]
    [Tooltip("Lo que cuelga antes de comprarlo. Se esconde al comprar.")]
    public GameObject objeto;
    [Tooltip("La silueta que queda en la pared al llevárselo.")]
    public GameObject silueta;
    [Tooltip("Sello que sale al llegar al máximo.")]
    public GameObject selloMax;

    [Header("Uso")]
    [Min(0.5f)] public float distancia = 4f;
    [SoundName] public string sonidoCompra = "";

    private static PuestoAlmacen mirado;
    private static int frameMirado = -1;
    private static bool clicReservado;

    /// <summary>El clic actual empezó sobre un puesto: las armas no disparan.</summary>
    public static bool ClicReservado { get { Comprobar(); return clicReservado; } }

    private static Cartera cartera;
    private float parpadeoHasta;
    private float compradoEn = -999f;
    private GUIStyle estilo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { mirado = null; frameMirado = -1; clicReservado = false; cartera = null; }

    private void OnEnable()
    {
        MejorasJuego.OnNivelCambiado += AlCambiarNivel;
        ActualizarAspecto();
    }

    private void OnDisable() { MejorasJuego.OnNivelCambiado -= AlCambiarNivel; }
    private void Start() { ActualizarAspecto(); }
    private void AlCambiarNivel(string idCambiado, int nivel) { if (idCambiado == id) ActualizarAspecto(); }

    private void ActualizarAspecto()
    {
        int nivel = NivelesMejoras.Nivel(id);
        if (objeto != null) objeto.SetActive(nivel == 0);
        if (silueta != null) silueta.SetActive(nivel > 0);
        if (selloMax != null) selloMax.SetActive(nivel > 0 && MejorasJuego.AlMaximo(id));
    }

    // Una vez por frame, la pida quien la pida primero (un puesto o un arma).
    private static void Comprobar()
    {
        if (frameMirado == Time.frameCount) return;
        frameMirado = Time.frameCount;

        mirado = null;
        Camera camara = Camera.main;
        if (camara != null && !ArmaBase.HayMenuAbierto && !RuedaArmas.Abierta &&
            Physics.Raycast(camara.transform.position, camara.transform.forward, out RaycastHit golpe, 6f, ~0, QueryTriggerInteraction.Collide))
        {
            PuestoAlmacen puesto = golpe.collider.GetComponentInParent<PuestoAlmacen>();
            if (puesto != null && golpe.distance <= puesto.distancia) mirado = puesto;
        }

        if (Input.GetMouseButtonDown(0)) clicReservado = mirado != null;
        else if (!Input.GetMouseButton(0)) clicReservado = false;
    }

    private void Update()
    {
        Comprobar();
        if (mirado == this && Time.timeScale > 0f && Input.GetMouseButtonDown(0)) Comprar();
    }

    /// <summary>Intenta comprar o mejorar. Público para poder usarlo también desde un botón o una prueba.</summary>
    public bool Comprar()
    {
        if (MejorasJuego.AlMaximo(id)) return false;
        if (cartera == null) cartera = FindAnyObjectByType<Cartera>();
        if (!MejorasJuego.Comprar(id, cartera))
        {
            parpadeoHasta = Time.time + 0.9f;
            compradoEn = -999f;
            SonidoProcedural.Reproducir(SonidoProcedural.ClicVacio(), 0.5f);
            return false;
        }
        compradoEn = Time.time;
        parpadeoHasta = 0f;
        ActualizarAspecto(); // al comprar la primera vez el nivel puede vivir en otro script (botas, fusil...)
        if (!string.IsNullOrEmpty(sonidoCompra)) AudioManager.Play(sonidoCompra, transform.position);
        else SonidoProcedural.Reproducir(SonidoProcedural.Lista(), 0.6f);
        return true;
    }

    // ---------------------------------------------------------------- Etiqueta

    private void OnGUI()
    {
        if (mirado != this || Event.current.type != EventType.Repaint) return;

        float e = Screen.height / 1080f;
        if (estilo == null) estilo = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = false };
        if (AimAssistVisual.Instancia != null) estilo.font = AimAssistVisual.Instancia.FuentePanel;

        int nivel = NivelesMejoras.Nivel(id);
        int precio = MejorasJuego.PrecioSiguiente(id);
        if (cartera == null) cartera = FindAnyObjectByType<Cartera>();
        bool alcanza = precio >= 0 && cartera != null && cartera.PuedeGastar(precio);

        // A mano si alguien lo ha escrito en el puesto; si no, con los números del juego.
        string cambio = precio < 0 ? "" : cambioPorNivel != null && nivel < cambioPorNivel.Length ? cambioPorNivel[nivel] : CambiosMejora.Siguiente(id);
        bool rechazada = Time.time < parpadeoHasta;
        float altoTexto = string.IsNullOrEmpty(descripcion) ? 0f : 30f;
        float altoCambio = string.IsNullOrEmpty(cambio) ? 0f : 26f * cambio.Split('\n').Length + 6f;
        float altoPrecio = precio < 0 ? 74f : alcanza ? 48f : 74f;

        Rect panel = new Rect(Screen.width * 0.5f - 230f * e, Screen.height * 0.5f + 60f * e, 460f * e, (56f + altoTexto + altoCambio + altoPrecio) * e);
        // Sin dinero: sacudida corta. Comprado: borde verde que se apaga.
        if (rechazada) panel.x += Mathf.Sin(Time.time * 70f) * 7f * e * Mathf.Clamp01((parpadeoHasta - Time.time) / 0.3f);
        AimAssistVisual.Rectangulo(panel, new Color(0.02f, 0.03f, 0.08f, 0.82f), 10f * e);
        float brillo = 1f - Mathf.Clamp01((Time.time - compradoEn) / 0.7f);
        if (rechazada) AimAssistVisual.Borde(panel, ColorFalta, 3f * e, 10f * e);
        else if (brillo > 0f) AimAssistVisual.Borde(panel, new Color(0.45f, 1f, 0.55f, brillo), 4f * e, 10f * e);

        string titulo = EconomiaDemo.NombreVisible(id).ToUpperInvariant() + (nivel > 0 && precio >= 0 ? " " + (nivel + 1) : "");
        float y = 10f * e;
        Linea(panel, y, 40f * e, titulo, 28f * e, Color.white);
        y += 42f * e;
        Linea(panel, y, altoTexto * e, descripcion, 18f * e, new Color(0.8f, 0.85f, 0.95f));
        y += altoTexto * e;
        Linea(panel, y, altoCambio * e, cambio, 19f * e, new Color(0.5f, 0.95f, 1f));
        y += altoCambio * e;

        if (precio < 0) { Sello(panel, y, e); return; }
        Color color = alcanza ? new Color(0.45f, 1f, 0.55f) : new Color(0.65f, 0.65f, 0.7f);
        if (rechazada) color = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f ? ColorFalta : Color.white;
        Linea(panel, y, 44f * e, precio.ToString("N0"), 32f * e, color);
        if (!alcanza && cartera != null)
            Linea(panel, y + 42f * e, 26f * e, Idioma.F("TE FALTAN {0}", (precio - cartera.Monedas).ToString("N0")), 18f * e, rechazada ? ColorFalta : color);
    }

    private static readonly Color ColorFalta = new Color(1f, 0.25f, 0.2f);

    // Sello torcido de goma. Recién alcanzado el máximo cae desde grande.
    private void Sello(Rect panel, float y, float e)
    {
        float caida = 1f - Mathf.Clamp01((Time.time - compradoEn) / 0.25f);
        Color oro = new Color(1f, 0.85f, 0.3f, 1f - caida * 0.7f);
        Rect r = new Rect(panel.center.x - 70f * e, panel.y + y + 8f * e, 140f * e, 50f * e);
        Matrix4x4 antes = GUI.matrix;
        GUIUtility.RotateAroundPivot(-6f, r.center);
        GUIUtility.ScaleAroundPivot(Vector2.one * (1f + caida * 1.5f), r.center);
        AimAssistVisual.Borde(r, oro, 4f * e, 8f * e);
        Linea(r, 0f, r.height, "MAX", 34f * e, oro);
        GUI.matrix = antes;
    }

    private void Linea(Rect panel, float y, float alto, string texto, float tamano, Color color)
    {
        if (string.IsNullOrEmpty(texto)) return;
        estilo.fontSize = Mathf.RoundToInt(tamano);
        estilo.normal.textColor = color;
        GUI.Label(new Rect(panel.x + 12f, panel.y + y, panel.width - 24f, alto), texto, estilo);
    }
}
