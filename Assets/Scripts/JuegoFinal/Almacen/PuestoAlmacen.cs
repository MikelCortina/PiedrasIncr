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
    [Tooltip("Qué cambia en cada nivel, en orden. El primero es la compra. Ej.: «2 por golpe», «de 2 a 3 por golpe».")]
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
        if (camara != null && !ArmaBase.HayMenuAbierto &&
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
            parpadeoHasta = Time.time + 0.6f;
            SonidoProcedural.Reproducir(SonidoProcedural.ClicVacio(), 0.5f);
            return false;
        }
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

        Rect panel = new Rect(Screen.width * 0.5f - 210f * e, Screen.height * 0.5f + 60f * e, 420f * e, 170f * e);
        AimAssistVisual.Rectangulo(panel, new Color(0.02f, 0.03f, 0.08f, 0.82f), 10f * e);

        string titulo = EconomiaDemo.NombreVisible(id).ToUpperInvariant() + (nivel > 0 && precio >= 0 ? " " + (nivel + 1) : "");
        Linea(panel, 10f * e, 40f * e, titulo, 28f * e, Color.white);
        Linea(panel, 50f * e, 34f * e, descripcion, 18f * e, new Color(0.8f, 0.85f, 0.95f));
        if (precio >= 0 && cambioPorNivel != null && nivel < cambioPorNivel.Length)
            Linea(panel, 84f * e, 30f * e, cambioPorNivel[nivel], 18f * e, new Color(0.5f, 0.95f, 1f));

        Color color = precio < 0 ? new Color(1f, 0.85f, 0.3f) : alcanza ? new Color(0.45f, 1f, 0.55f) : new Color(0.65f, 0.65f, 0.7f);
        if (Time.time < parpadeoHasta) color = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f ? new Color(1f, 0.2f, 0.2f) : Color.white;
        Linea(panel, 118f * e, 44f * e, precio < 0 ? "MAX" : precio.ToString("N0"), 32f * e, color);
    }

    private void Linea(Rect panel, float y, float alto, string texto, float tamano, Color color)
    {
        if (string.IsNullOrEmpty(texto)) return;
        estilo.fontSize = Mathf.RoundToInt(tamano);
        estilo.normal.textColor = color;
        GUI.Label(new Rect(panel.x + 12f, panel.y + y, panel.width - 24f, alto), texto, estilo);
    }
}
