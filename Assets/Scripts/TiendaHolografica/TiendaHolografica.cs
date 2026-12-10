using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tienda holográfica: la única interfaz de la tienda principal (la lógica está en TiendaTrabajo).
///
/// - La pantalla del ATM que hay junto a la tienda (campo 'maquina'; vacío = se busca sola) es el proyector:
///   al acercarte echa destellos y brilla como un holograma (la cara de CaraLedArana se sigue viendo).
/// - Al pulsar E (MesaTrabajo) el menú se despliega desde esa pantalla: empieza del tamaño de la pantalla
///   y crece, con un haz de luz, hasta su sitio. Al cerrar hace lo mismo al revés.
///   Si no hay ATM, sale del proyector del suelo como antes.
/// - Colores propios en amarillo ámbar (solo esta tienda; el resto del juego sigue con el TemaUINeon).
/// - Al jugar, el panel y las tarjetas toman el aspecto de los bloques de diálogo (radio de Botro) y
///   las tarjetas se colocan en rejilla centrada (4 objetos = 2 x 2). Se desactiva con 'estiloDialogo'.
/// - Panel "TIENDA HOLOGRÁFICA" con las monedas y una tarjeta por objeto: nombre, modelo 3D
///   girando con efecto holograma, nivel, precio y botón (COMPRAR / MEJORAR / SIN FONDOS / MÁX).
/// - Las compras las hace TiendaTrabajo (precios del Excel, guardado, eventos, panel de ritmo).
///
/// No hay que montar nada: se añade sola a la MesaTrabajo de la escena. Si queréis ajustar
/// valores y que se guarden, añadid el componente a mano en el objeto de la MesaTrabajo.
/// Los modelos que faltan (imán, martillo, botas, jetpack) salen como una forma provisional:
/// cuando los tengáis, arrastradlos a "Modelos".
/// </summary>
[DisallowMultipleComponent]
public class TiendaHolografica : MonoBehaviour
{
    [Header("Referencias (vacío = se buscan solas)")]
    public MesaTrabajo mesa;
    public TiendaTrabajo tienda;

    [Header("Panel en la escena (para editarlo a mano)")]
    [Tooltip(
        "El panel de la tienda ya creado en la escena. Se crea con " +
        "Tools > PiedrasIncr > Crear tienda holográfica en la escena, y luego se puede mover, " +
        "cambiar de tamaño, de color, de fuente... como cualquier menú. " +
        "Vacío = el panel se crea solo al darle a Play.")]
    public Canvas interfaz;

    [Header("Artículos")]
    [Tooltip("Desactivado: el Imán no sale en la tienda (su compra sigue en TiendaTrabajo por si se recupera).")]
    public bool mostrarIman = false;
    [Tooltip("Desactivado: el Martillo no sale en la tienda (su compra sigue en TiendaTrabajo por si se recupera).")]
    public bool mostrarMartillo = false;
    [Tooltip("El arma de pulso de aire sale en la tienda. Si el panel de la escena no tiene su tarjeta, se crea sola al darle a Play.")]
    public bool mostrarPulsoAire = true;

    [Header("Textos")]
    [Tooltip("Título grande arriba a la izquierda.")]
    public string titulo = "TIENDA HOLOGRÁFICA";
    [Tooltip("Nombre de la moneda (se usa en {moneda}).")]
    public string nombreMoneda = "MONEDAS";
    [Tooltip("Contador de arriba a la derecha. {moneda} = nombre de la moneda, {monedas} = las que tienes.")]
    public string plantillaMonedas = "{moneda}: {monedas}";
    [Tooltip("Ayuda de abajo del todo. {tecla} = la tecla de la tienda (la de MesaTrabajo, ahora Q).")]
    public string textoAyuda = "{tecla} / ESC  ·  CERRAR";
    [Tooltip("Texto del botón de cerrar (arriba a la derecha).")]
    public string textoBotonCerrar = "X";

    [Header("Textos - Nombres de los objetos")]
    public string nombreFusil = "Fusil de monedas";
    public string nombreTorbellino = "Torbellino";
    public string nombreIman = "Imán";
    public string nombreMartillo = "Martillo";
    public string nombreBotas = "Botas";
    public string nombreJetpack = "Jetpack";
    public string nombrePulsoAire = "Pulso de aire";

    [Header("Descripción (sale abajo al pasar el ratón por la tarjeta)")]
    public string descripcionFusil = "Dispara monedas lejos: paga construcciones a distancia";
    public string descripcionTorbellino = "Arrastra muchas piedras a la vez; cada nivel las desgasta más rápido";
    public string descripcionIman = "Atrae las monedas que hay cerca";
    public string descripcionMartillo = "Golpea las piedras para darles forma";
    public string descripcionBotas = "Más fuerza en cada patada y un poco más de velocidad";
    public string descripcionJetpack = "Vuela y sube a sitios altos";
    public string descripcionPulsoAire = "Empuja piedras de lejos y te lanza hacia atrás (dispara al suelo para saltar)";
    [Tooltip("Botones pequeños del Torbellino (solo salen si sus mejoras van por separado).")]
    public string nombreMejoraAlcance = "ALCANCE";
    public string nombreMejoraMovilidad = "MOVILIDAD";

    [Header("Textos - Precio y botón de cada objeto")]
    [Tooltip("Precio. {precio} = número de monedas, {moneda} = nombre de la moneda.")]
    public string plantillaPrecio = "{precio} {moneda}";
    [Tooltip("Precio cuando el siguiente nivel no cuesta nada.")]
    public string textoGratis = "GRATIS";
    [Tooltip("Botón para comprar algo que aún no tienes.")]
    public string textoBotonComprar = "COMPRAR";
    [Tooltip("Botón para subir de nivel algo que ya tienes.")]
    public string textoBotonMejorar = "MEJORAR";
    [Tooltip("Botón para mejorar el alcance del Imán.")]
    public string textoBotonMejorarAlcance = "MEJORAR ALCANCE";
    [Tooltip("Botón cuando no tienes monedas suficientes.")]
    public string textoBotonSinFondos = "SIN FONDOS";
    [Tooltip("Precio y botón de algo que solo tiene un nivel y ya está comprado.")]
    public string textoComprado = "COMPRADO";
    [Tooltip("Precio cuando ya está todo mejorado.")]
    public string textoNivelMaximo = "NIVEL MÁXIMO";
    [Tooltip("Botón cuando ya está todo mejorado.")]
    public string textoBotonMaximo = "MÁX";
    [Tooltip("Precio y botón cuando antes hay que comprar otra cosa.")]
    public string textoBloqueado = "BLOQUEADO";
    [Tooltip("Precio cuando el objeto no está en esta partida.")]
    public string textoNoDisponible = "NO DISPONIBLE";
    [Tooltip("Botón cuando el objeto no está en esta partida.")]
    public string textoBotonNoDisponible = "—";

    [Header("Modelos (vacío = el del juego o una forma provisional)")]
    public GameObject modeloFusil;
    public GameObject modeloTorbellino;
    public GameObject modeloIman;
    public GameObject modeloMartillo;
    public GameObject modeloBotas;
    public GameObject modeloJetpack;
    public GameObject modeloPulsoAire;

    [Header("Máquina ATM (de su pantalla sale el holograma)")]
    [Tooltip("La máquina ATM que hay junto a la tienda. Vacío = se busca sola por su nombre ('nombreMaquina').")]
    public Transform maquina;
    [Tooltip("Nombre del objeto de la máquina que se busca solo si el campo de arriba está vacío.")]
    public string nombreMaquina = "ATM";
    [Tooltip("El holograma sale de la máquina expendedora (más grande) en vez del ATM.")]
    public bool usarMaquinaExpendedora = true;
    [Tooltip("Nombre de la máquina expendedora en la escena.")]
    public string nombreMaquinaExpendedora = "VendingMachine";
    [Tooltip("Los colores del menú se toman de la pantalla LED de la máquina (CaraLedArana) en vez de los de abajo.")]
    public bool colorDeLaPantalla = true;
    [Tooltip("Si la máquina no es hermana de la tienda en la jerarquía, se busca la más cercana dentro de esta distancia (metros).")]
    [Min(0f)] public float distanciaBusquedaMaquina = 25f;
    [Tooltip("Objeto de la cara que CaraLedArana pone sobre la pantalla: marca exactamente dónde está la pantalla.")]
    public string nombrePantallaCara = "CaraLedQuad";

    [Header("Efectos en la pantalla del ATM")]
    [Tooltip("Brillo de holograma y destellos en la pantalla del ATM.")]
    public bool efectosPantalla = true;
    [Tooltip("Fuerza del brillo de holograma sobre la pantalla cuando te acercas (0 = nada). Suave para que se vea la cara.")]
    [Range(0f, 1f)] public float brilloPantallaCerca = 0.3f;
    [Tooltip("Destellos por segundo alrededor de la pantalla mientras estás cerca (para llamar la atención).")]
    [Min(0f)] public float destellosPorSegundo = 7f;
    [Tooltip("Tamaño de los destellos (1 = el alto de la pantalla).")]
    [Range(0.05f, 1f)] public float tamanoDestellos = 0.22f;
    [Tooltip("Haz de luz entre la pantalla y el menú mientras se despliega y se recoge.")]
    public bool hazAlAbrir = true;

    [Header("Colores de la tienda (amarillo)")]
    [Tooltip("Usa estos colores en esta tienda (panel, tarjetas, holograma y destellos). Desactivado = los del TemaUINeon.")]
    public bool coloresPropios = true;
    [Tooltip("Color principal: títulos, botones, esquinas, hologramas.")]
    public Color colorPrincipal = new Color(1f, 0.74f, 0.16f, 1f);
    [Tooltip("Textos y bordes.")]
    public Color colorClaro = new Color(1f, 0.9f, 0.62f, 1f);
    [Tooltip("Segundo tono: esquinas de las tarjetas, brillo de los textos, 'comprado'.")]
    public Color colorSecundario = new Color(0.96f, 0.5f, 0.08f, 1f);
    [Tooltip("Fondo de las placas.")]
    public Color colorPlaca = new Color(0.025f, 0.025f, 0.03f, 0.9f);
    [Tooltip("Sin fondos / aviso.")]
    public Color colorAlerta = new Color(0.95f, 0.18f, 0.15f, 1f);

    [Header("Aspecto (como los bloques de diálogo)")]
    [Tooltip("Al darle a Play: marco de los diálogos (placa, sombra, scanlines, borde neón y esquinas), LED en la cabecera " +
             "y el panel ajustado a las tarjetas. Desactivado = se ve tal cual está en la escena.")]
    public bool estiloDialogo = true;
    [Tooltip("Columnas de la rejilla de tarjetas. 0 = automático (4 objetos = 2 x 2; 5 o 6 = 3 por fila).")]
    [Range(0, 3)] public int columnasRejilla = 0;
    [Tooltip("Hueco entre tarjetas (unidades de Canvas a 1080p).")]
    public Vector2 huecoTarjetas = new Vector2(36f, 30f);
    [Tooltip("Margen entre las tarjetas y el borde del panel: izquierda/derecha (x) y abajo (y).")]
    public Vector2 margenPanel = new Vector2(56f, 64f);
    [Tooltip("Alto de la cabecera (título, monedas y X).")]
    public float altoCabecera = 118f;

    [Header("Proyector del suelo")]
    [Tooltip("Solo se crea si no hay pantalla de máquina: con pantalla, el holograma sale de ella y no hace falta.")]
    public bool crearProyector = true;
    [Tooltip("Desplazamiento desde el punto del suelo bajo la MesaTrabajo (metros, en el mundo).")]
    public Vector3 desplazamientoProyector = Vector3.zero;
    [Min(0.1f)] public float radioProyector = 0.55f;

    [Header("Tema")]
    [Tooltip("Usa los colores y la fuente del TemaUINeon (estilo del escáner de piedras) en vez de los de abajo.")]
    public bool usarTemaUINeon = true;

    [Header("Colores (si no se usa el tema)")]
    public Color colorHolograma = new Color(0.30f, 0.92f, 1f, 1f);
    public Color colorTexto = new Color(0.86f, 1f, 1f, 1f);
    public Color colorFondo = new Color(0.02f, 0.07f, 0.11f, 0.86f);
    public Color colorListo = new Color(0.45f, 1f, 0.72f, 1f);
    public Color colorAviso = new Color(1f, 0.32f, 0.36f, 1f);

    [Header("Sonidos (opcionales)")]
    public AudioClip sonidoAbrir;
    public AudioClip sonidoCerrar;
    public AudioClip sonidoComprar;
    public AudioClip sonidoError;
    [Range(0f, 1f)] public float volumen = 0.7f;

    // =====================================================
    // ESTADO
    // =====================================================

    private enum Estado { Cerrada, Abriendo, Abierta, Cerrando }
    private Estado estado = Estado.Cerrada;
    private float tEstado;
    private const float DuracionAbrir = 0.5f;
    private const float DuracionCerrar = 0.3f;

    private class Tarjeta
    {
        public string nombre;
        public TiendaTrabajo.Articulo principal;
        public TiendaTrabajo.Articulo? siguiente;     // p. ej. Imán -> Alcance del imán
        public TiendaTrabajo.Articulo[] extras;        // botones pequeños (Torbellino: alcance y movilidad)
        public string[] nombresExtras;

        public RectTransform raiz;
        public Vector2 posicionBase;
        public TextMeshProUGUI etiquetaNombre;
        public Image fondo;
        public Color colorFondoBase;
        public Image[] marco;
        public Color[] coloresMarco;
        public TextMeshProUGUI precio;
        public TextMeshProUGUI etiquetaBoton;
        public Image fondoBoton;
        public Button boton;
        public Image[] pips;
        public Button[] botonesExtra;
        public TextMeshProUGUI[] etiquetasExtra;
        public Image[] fondosExtra;
        public RawImage vista;
        public RectTransform franjaDescripcion; // se crea al pasar el ratón por primera vez

        public Transform modelo;
        public float giroExtra;
        public float destello;
        public float temblor;
        public Color colorDestello;
    }

    private readonly List<Tarjeta> tarjetas = new List<Tarjeta>();

    private Canvas lienzo;
    private RectTransform panel;
    private CanvasGroup grupoPanel;
    private RawImage barrido;
    private Image velo;
    private TextMeshProUGUI textoMonedas;
    private TextMeshProUGUI etiquetaAyuda;
    private TextMeshProUGUI etiquetaTitulo;
    private TextMeshProUGUI etiquetaCerrar;
    private AudioSource audioSource;

    // Cómo lo dejó arte en la escena: las animaciones vuelven siempre a esto.
    private Vector2 panelPosicionBase;
    private Vector3 panelEscalaBase = Vector3.one;
    private Color colorVeloBase;

    private Material materialHolo;
    private Camera camaraEstudio;
    private RenderTexture texturaEstudio;
    private Transform estudio;
    private int capaEstudio = -1;

    private Transform proyector;
    private Renderer[] anillos;
    private Renderer rayos;
    private Renderer haz;
    private float intensidadProyector;
    private MaterialPropertyBlock bloque;

    // Máquina ATM y su pantalla (origen del holograma).
    private Renderer[] renderersMaquina;
    private Transform pantallaCara;               // el quad de la cara (CaraLedArana)
    private readonly Vector3[] esquinasPantalla = new Vector3[4]; // locales de pantallaCara: abajo-izq, arriba-izq, arriba-der, abajo-der
    private Vector3 normalPantalla;               // local de pantallaCara
    private float siguienteBusquedaCara;
    private Image ledCabecera;
    private HazHologramaUI hazUI;
    private readonly Vector2[] esquinasOrigen = new Vector2[4];
    private readonly Vector2[] esquinasPanel = new Vector2[4];
    private static readonly Vector3[] esquinasMundo = new Vector3[4];

    // Efectos sobre la pantalla del ATM.
    private Transform efectosPantallaRaiz;
    private Transform raizDestellos;   // en la raíz de la escena (sin la escala de la máquina)
    private Renderer brilloPantalla;
    private Renderer haloPantalla;
    private float intensidadPantalla;
    private float fogonazo;          // parpadeo fuerte al abrir/cerrar
    private float acumuladorDestellos;
    private Mesh mallaDestello;
    private Material materialPlano;
    private class Destello
    {
        public Transform t;
        public Renderer r;
        public float vida, duracion, tamano, giro, velocidadGiro;
        public Vector3 velocidad;
    }
    private readonly List<Destello> destellos = new List<Destello>();

    private TemaUINeon temaTienda;

    // Rejilla del estudio de modelos 3D (no cambia: la de las tarjetas en pantalla es otra, ver ColumnasUI).
    private const int Columnas = 3;
    private static readonly Vector2 TamPanel = new Vector2(1500f, 860f);
    private static readonly Vector2 TamTarjeta = new Vector2(440f, 330f);

    // =====================================================
    // INSTALACIÓN AUTOMÁTICA
    // =====================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        AnadirATodas();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        AnadirATodas();
    }

    private static void AnadirATodas()
    {
        foreach (MesaTrabajo m in FindObjectsByType<MesaTrabajo>(FindObjectsInactive.Include))
        {
            if (m != null && m.GetComponent<TiendaHolografica>() == null)
                m.gameObject.AddComponent<TiendaHolografica>();
        }
    }

    // =====================================================
    // CICLO DE VIDA
    // =====================================================

    private void Start()
    {
        AplicarTema();

        if (mesa == null) mesa = GetComponent<MesaTrabajo>();
        if (tienda == null)
            tienda = FindAnyObjectByType<TiendaTrabajo>(FindObjectsInactive.Include);

        bloque = new MaterialPropertyBlock();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerPause = true;

        Shader shader = Shader.Find("PiedrasIncr/HologramaTienda");
        if (shader == null) shader = Resources.Load<Shader>("HologramaTienda");
        if (shader != null)
        {
            materialHolo = new Material(shader) { name = "HologramaTienda (instancia)" };
            materialHolo.SetColor("_Color", colorHolograma);
        }
        else
        {
            Debug.LogWarning("TiendaHolografica: no encuentro el shader PiedrasIncr/HologramaTienda.", this);
        }

        DefinirTarjetas();
        BuscarMaquina();
        AjustarColoresAPantalla();
        if (crearProyector && maquina == null) CrearProyector();

        // Si el panel de la escena se quedó encendido al editarlo, que no tape el juego al empezar.
        if (interfaz != null) interfaz.gameObject.SetActive(false);
    }

    // =====================================================
    // PANTALLA DE LA MÁQUINA
    // =====================================================

    private void BuscarMaquina()
    {
        if (maquina == null && !string.IsNullOrEmpty(NombreMaquinaBuscada))
        {
            // 1) Hermana de la tienda en la jerarquía (la máquina de al lado).
            Transform padre = transform.parent;
            if (padre != null)
            {
                foreach (Transform hermano in padre)
                {
                    if (hermano != transform && EsMaquina(hermano)) { maquina = hermano; break; }
                }
            }

            // 2) La más cercana con ese nombre.
            if (maquina == null)
            {
                float mejor = distanciaBusquedaMaquina * distanciaBusquedaMaquina;
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                {
                    if (t == transform || !EsMaquina(t)) continue;
                    float d = (t.position - transform.position).sqrMagnitude;
                    if (d <= mejor) { mejor = d; maquina = t; }
                }
            }

            if (maquina == null)
                LogJuego.Info("TiendaHolografica: no encuentro la máquina '" + NombreMaquinaBuscada + "'; el holograma sale del proyector del suelo. " +
                          "Arrastrad el ATM al campo 'Maquina' para elegirla.", this);
        }

        renderersMaquina = maquina != null ? maquina.GetComponentsInChildren<Renderer>() : null;
    }

    private string NombreMaquinaBuscada => usarMaquinaExpendedora && !string.IsNullOrEmpty(nombreMaquinaExpendedora)
        ? nombreMaquinaExpendedora : nombreMaquina;

    private bool EsMaquina(Transform t)
    {
        string nombre = NombreMaquinaBuscada;
        return string.Equals(t.name, nombre, System.StringComparison.OrdinalIgnoreCase) ||
               t.name.StartsWith(nombre + " ", System.StringComparison.OrdinalIgnoreCase);
    }

    // El menú toma el color de la pantalla LED de la máquina: principal = el de la pantalla,
    // claro = más blanco, secundario = más oscuro. Se rehace el tema de la tienda con esos colores.
    private void AjustarColoresAPantalla()
    {
        if (!colorDeLaPantalla || maquina == null) return;
        CaraLedArana cara = maquina.GetComponentInChildren<CaraLedArana>(true);
        if (cara == null) return;

        Color c = cara.colorFondo;
        c.a = 1f;
        colorPrincipal = c;
        colorClaro = Color.Lerp(c, Color.white, 0.55f);
        Color oscuro = Color.Lerp(c, Color.black, 0.35f);
        oscuro.a = 1f;
        colorSecundario = oscuro;

        if (temaTienda != null) Destroy(temaTienda);
        temaTienda = null;

        // Lo que sale de esos colores (holograma de los objetos, estela, textos, botones) se rehace también.
        AplicarTema();
        if (materialHolo != null) materialHolo.SetColor("_Color", colorHolograma);
    }

    // Colores ámbar con los que quedó guardado el panel de la escena: se pasan a los de la pantalla.
    private static readonly Color[] AmbarGuardado =
    {
        new Color(1f, 0.74f, 0.16f), new Color(1f, 0.9f, 0.62f), new Color(0.96f, 0.5f, 0.08f)
    };

    // El quad de la cara lo crea CaraLedArana al empezar (puede ser después de este Start): se busca hasta encontrarlo.
    private void BuscarPantallaCara()
    {
        if (pantallaCara != null || maquina == null || Time.unscaledTime < siguienteBusquedaCara) return;
        siguienteBusquedaCara = Time.unscaledTime + 0.5f;

        Transform quad = BuscarTransform(maquina, nombrePantallaCara);
        MeshFilter filtro = quad != null ? quad.GetComponent<MeshFilter>() : null;
        Mesh malla = filtro != null ? filtro.sharedMesh : null;
        if (malla == null || !malla.isReadable || malla.vertexCount < 4) return;

        Vector3[] v = malla.vertices;
        for (int i = 0; i < 4; i++) esquinasPantalla[i] = v[i];
        Vector3[] n = malla.normals;
        normalPantalla = n != null && n.Length > 0 ? n[0].normalized
                       : Vector3.Cross(v[1] - v[0], v[3] - v[0]).normalized;
        pantallaCara = quad;

        if (efectosPantalla) CrearEfectosPantalla();
    }

    // Esquinas de la pantalla en el mundo (sin el quad de la cara: un rectángulo pequeño en el centro del ATM).
    private bool EsquinasPantallaMundo(Vector3[] salida)
    {
        if (pantallaCara != null)
        {
            for (int i = 0; i < 4; i++) salida[i] = pantallaCara.TransformPoint(esquinasPantalla[i]);
            return true;
        }
        if (maquina == null) return false;

        Vector3 centro = maquina.position;
        float radio = 0.3f;
        if (renderersMaquina != null && renderersMaquina.Length > 0)
        {
            bool hay = false;
            Bounds b = default;
            foreach (Renderer r in renderersMaquina)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!hay) { b = r.bounds; hay = true; }
                else b.Encapsulate(r.bounds);
            }
            if (hay) { centro = b.center; radio = b.extents.magnitude * 0.15f; }
        }
        Camera cam = Camera.main;
        Vector3 der = cam != null ? cam.transform.right : Vector3.right;
        Vector3 arr = cam != null ? cam.transform.up : Vector3.up;
        salida[0] = centro - der * radio - arr * radio * 0.75f;
        salida[1] = centro - der * radio + arr * radio * 0.75f;
        salida[2] = centro + der * radio + arr * radio * 0.75f;
        salida[3] = centro + der * radio - arr * radio * 0.75f;
        return true;
    }

    private void OnDestroy()
    {
        if (torbellinoEscuchado != null) torbellinoEscuchado.OnNivelCambiado -= AlCambiarNivelTorbellino;
        if (texturaEstudio != null) texturaEstudio.Release();
        if (estudio != null) Destroy(estudio.gameObject);
        if (lienzo != null) Destroy(lienzo.gameObject);
        if (efectosPantallaRaiz != null) Destroy(efectosPantallaRaiz.gameObject);
        if (raizDestellos != null) Destroy(raizDestellos.gameObject);
        if (temaTienda != null) Destroy(temaTienda);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Shader.SetGlobalFloat("_HoloTiempo", Time.unscaledTime);

        ActualizarProyector(dt);
        BuscarPantallaCara();
        ActualizarEfectosPantalla(dt);

        if (estado == Estado.Cerrada) return;

        tEstado += dt;
        AnimarPanel();
        AnimarTarjetas(dt);

        // LED de la cabecera, como el de la radio de Botro: parpadea mientras se abre y luego late suave.
        if (ledCabecera != null)
        {
            float encendido = estado == Estado.Abriendo
                ? (Mathf.Repeat(Time.unscaledTime * 6f, 1f) < 0.5f ? 1f : 0.25f)
                : 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 3f);
            ledCabecera.color = ConAlfa(ledCabecera.color, encendido);
        }

        if (barrido != null)
        {
            Rect uv = barrido.uvRect;
            uv.y = Mathf.Repeat(uv.y - dt * 0.15f, 1f);
            barrido.uvRect = uv;
        }
    }

    // =====================================================
    // ABRIR / CERRAR (lo llama MesaTrabajo)
    // =====================================================

    public bool EstaVisible => estado != Estado.Cerrada;

    public void Mostrar()
    {
        if (tienda != null) tienda.Iniciar();
        if (lienzo == null) EnlazarUI(interfaz != null ? interfaz : ConstruirUI());
        if (lienzo == null) return;
        if (estudio == null) ConstruirEstudio();

        lienzo.gameObject.SetActive(true);
        if (camaraEstudio != null)
        {
            // La otra tienda holográfica puede compartir la capa del estudio y quitársela a esta cámara.
            if (capaEstudio >= 0) camaraEstudio.cullingMask = 1 << capaEstudio;
            camaraEstudio.enabled = true;
        }
        estado = Estado.Abriendo;
        tEstado = 0f;
        fogonazo = 1f;
        RafagaDestellos(10);
        Refrescar();
        Sonar(sonidoAbrir);
    }

    public void Ocultar()
    {
        if (estado == Estado.Cerrada || estado == Estado.Cerrando) return;
        estado = Estado.Cerrando;
        tEstado = 0f;
        Sonar(sonidoCerrar);
    }

    private void Cerrar()
    {
        if (mesa != null && mesa.EstaTiendaAbierta()) mesa.CerrarTienda();
        else Ocultar();
    }

    private void Sonar(AudioClip clip)
    {
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, volumen);
    }

    // =====================================================
    // TARJETAS
    // =====================================================

    private void DefinirTarjetas()
    {
        tarjetas.Clear();
        tarjetas.Add(new Tarjeta { nombre = nombreFusil, principal = TiendaTrabajo.Articulo.Fusil });
        // Los botones sueltos de alcance y movilidad solo salen si el Torbellino NO usa el nivel unificado
        // (si no se encuentra el Torbellino, tampoco: sin él esas mejoras no se pueden comprar).
        HerramientaTorbellino torbellino = BuscarTorbellino();
        bool torbellinoUnificado = torbellino == null || torbellino.nivelesUnificados;
        tarjetas.Add(new Tarjeta
        {
            nombre = nombreTorbellino,
            principal = TiendaTrabajo.Articulo.Torbellino,
            extras = torbellinoUnificado ? null : new[] { TiendaTrabajo.Articulo.TorbellinoAlcance, TiendaTrabajo.Articulo.TorbellinoMovilidad },
            nombresExtras = torbellinoUnificado ? null : new[] { nombreMejoraAlcance, nombreMejoraMovilidad }
        });
        if (mostrarIman)
            tarjetas.Add(new Tarjeta { nombre = nombreIman, principal = TiendaTrabajo.Articulo.Iman, siguiente = TiendaTrabajo.Articulo.ImanAlcance });
        if (mostrarMartillo)
            tarjetas.Add(new Tarjeta { nombre = nombreMartillo, principal = TiendaTrabajo.Articulo.Martillo });
        tarjetas.Add(new Tarjeta { nombre = nombreBotas, principal = TiendaTrabajo.Articulo.Botas });
        tarjetas.Add(new Tarjeta { nombre = nombreJetpack, principal = TiendaTrabajo.Articulo.Jetpack });
        if (mostrarPulsoAire && (tienda == null || tienda.pulsoAireEnDemo))
            tarjetas.Add(new Tarjeta { nombre = nombrePulsoAire, principal = TiendaTrabajo.Articulo.PulsoAire });
    }

    private HerramientaTorbellino BuscarTorbellino()
    {
        if (tienda != null && tienda.herramientaTorbellino != null) return tienda.herramientaTorbellino;
        GestorEquipamiento equipo = tienda != null && tienda.gestorEquipamiento != null
            ? tienda.gestorEquipamiento : FindAnyObjectByType<GestorEquipamiento>();
        if (equipo != null && equipo.herramientaTorbellino != null) return equipo.herramientaTorbellino;
        return FindAnyObjectByType<HerramientaTorbellino>(FindObjectsInactive.Include);
    }

    // Artículo que compra el botón grande ahora mismo (el Imán pasa a "alcance" tras comprarlo).
    private TiendaTrabajo.Articulo ArticuloActual(Tarjeta t)
    {
        if (t.siguiente.HasValue && tienda != null && tienda.Consultar(t.principal).Maximo)
            return t.siguiente.Value;
        return t.principal;
    }

    // Nivel total de la tarjeta para los "pips" (Imán: comprar + 2 mejoras de alcance = 3).
    private void NivelTarjeta(Tarjeta t, out int nivel, out int maximo)
    {
        TiendaTrabajo.EstadoArticulo e = tienda.Consultar(t.principal);
        nivel = e.nivel;
        maximo = e.nivelMax;
        if (t.siguiente.HasValue)
        {
            TiendaTrabajo.EstadoArticulo s = tienda.Consultar(t.siguiente.Value);
            maximo += s.nivelMax - 1;
            if (e.Maximo) nivel += s.nivel - 1;
        }
    }

    private string Precio(int monedas)
    {
        return (plantillaPrecio ?? "").Replace("{precio}", monedas.ToString()).Replace("{moneda}", nombreMoneda);
    }

    private string DescripcionArticulo(TiendaTrabajo.Articulo a)
    {
        switch (a)
        {
            case TiendaTrabajo.Articulo.Fusil: return descripcionFusil;
            case TiendaTrabajo.Articulo.Torbellino: return descripcionTorbellino;
            case TiendaTrabajo.Articulo.Iman: return descripcionIman;
            case TiendaTrabajo.Articulo.Martillo: return descripcionMartillo;
            case TiendaTrabajo.Articulo.Botas: return descripcionBotas;
            case TiendaTrabajo.Articulo.Jetpack: return descripcionJetpack;
            case TiendaTrabajo.Articulo.PulsoAire: return descripcionPulsoAire;
            default: return null;
        }
    }

    // Al pasar el ratón por una tarjeta, la línea de ayuda de abajo dice para qué sirve.
    private Color colorAyudaBase;
    private bool colorAyudaGuardado;

    private void MostrarDescripcion(Tarjeta t, bool mostrar)
    {
        if (etiquetaAyuda == null) return;
        if (!colorAyudaGuardado) { colorAyudaBase = etiquetaAyuda.color; colorAyudaGuardado = true; }
        string descripcion = mostrar ? DescripcionArticulo(t.principal) : null;
        bool hay = !string.IsNullOrEmpty(descripcion);
        FranjaDescripcion(t, hay ? descripcion : null);
        PonerTexto(etiquetaAyuda, hay ? (t.nombre ?? "").ToUpperInvariant() + "  ·  " + descripcion : TextoAyudaFinal);
        etiquetaAyuda.color = hay ? ConAlfa(colorAyudaBase, 1f) : colorAyudaBase;
    }

    // Franja dentro de la tarjeta, sobre la parte de abajo de la imagen del objeto, con lo que hace.
    private void FranjaDescripcion(Tarjeta t, string descripcion)
    {
        if (t.raiz == null) return;
        if (string.IsNullOrEmpty(descripcion))
        {
            if (t.franjaDescripcion != null) t.franjaDescripcion.gameObject.SetActive(false);
            return;
        }

        if (t.franjaDescripcion == null)
        {
            RectTransform zona = t.vista != null ? t.vista.rectTransform : null;
            float ancho = Mathf.Max(220f, (zona != null ? zona.sizeDelta.x : 260f) + 60f);
            Vector2 centro = zona != null ? zona.anchoredPosition - new Vector2(0f, zona.sizeDelta.y * 0.5f - 30f) : new Vector2(0f, -10f);

            Image fondo = Crear<Image>("Descripcion", t.raiz);
            fondo.raycastTarget = false;
            TemaUINeon tema = TemaTienda;
            Color placa = tema != null ? tema.colorPlaca : new Color(0.05f, 0.04f, 0.02f, 0.9f);
            fondo.color = ConAlfa(placa, 0.93f);
            RectTransform rt = fondo.rectTransform;
            if (zona != null) { rt.anchorMin = zona.anchorMin; rt.anchorMax = zona.anchorMax; }
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centro;
            rt.sizeDelta = new Vector2(ancho, 58f);

            TextMeshProUGUI texto = Crear<TextMeshProUGUI>("Texto", rt);
            texto.raycastTarget = false;
            if (t.etiquetaNombre != null)
            {
                texto.font = t.etiquetaNombre.font;
                texto.fontSharedMaterial = t.etiquetaNombre.fontSharedMaterial;
            }
            texto.fontSize = 15f;
            texto.alignment = TextAlignmentOptions.Center;
            texto.textWrappingMode = TextWrappingModes.Normal;
            texto.color = tema != null ? tema.colorNeonAlto : colorTexto;
            RectTransform rtTexto = texto.rectTransform;
            rtTexto.anchorMin = Vector2.zero; rtTexto.anchorMax = Vector2.one;
            rtTexto.offsetMin = new Vector2(8f, 4f); rtTexto.offsetMax = new Vector2(-8f, -4f);

            t.franjaDescripcion = rt;
        }

        TextMeshProUGUI etiqueta = t.franjaDescripcion.GetComponentInChildren<TextMeshProUGUI>(true);
        if (etiqueta != null) etiqueta.text = SinTildes.Quitar(descripcion.ToUpperInvariant());
        t.franjaDescripcion.SetAsLastSibling();
        t.franjaDescripcion.gameObject.SetActive(true);
    }

    private string NombreArticulo(TiendaTrabajo.Articulo a)
    {
        switch (a)
        {
            case TiendaTrabajo.Articulo.Fusil: return nombreFusil;
            case TiendaTrabajo.Articulo.Torbellino: return nombreTorbellino;
            case TiendaTrabajo.Articulo.Iman: return nombreIman;
            case TiendaTrabajo.Articulo.Martillo: return nombreMartillo;
            case TiendaTrabajo.Articulo.Botas: return nombreBotas;
            case TiendaTrabajo.Articulo.Jetpack: return nombreJetpack;
            case TiendaTrabajo.Articulo.PulsoAire: return nombrePulsoAire;
            default: return a.ToString();
        }
    }

    // Nombre del objeto de cada tarjeta en la jerarquía. Así la encuentra el script: no lo cambiéis.
    private static string NombreTarjeta(TiendaTrabajo.Articulo a) => "Tarjeta_" + a;

    // Pone los textos fijos del Inspector (título, ayuda, X y nombres de las tarjetas) en el panel.
    // Solo toca lo que ha cambiado (así no se ensucia la escena sin motivo).
    private void AplicarTextosFijos(Transform raiz)
    {
        if (raiz == null) return;
        PonerTexto(Buscar<TextMeshProUGUI>(raiz, "Titulo"), titulo);
        PonerTexto(Buscar<TextMeshProUGUI>(raiz, "Ayuda"), TextoAyudaFinal);
        Button cerrar = Buscar<Button>(raiz, "Cerrar");
        if (cerrar != null) PonerTexto(cerrar.GetComponentInChildren<TextMeshProUGUI>(true), textoBotonCerrar);

        foreach (TiendaTrabajo.Articulo a in System.Enum.GetValues(typeof(TiendaTrabajo.Articulo)))
        {
            Transform tarjeta = BuscarTransform(raiz, NombreTarjeta(a));
            if (tarjeta != null) PonerTexto(Buscar<TextMeshProUGUI>(tarjeta, "Nombre"), (NombreArticulo(a) ?? "").ToUpperInvariant());
        }
    }

    // La ayuda con la tecla de verdad de la tienda. El texto antiguo guardado en la escena ("E / ESC...")
    // también se corrige: la tienda se abre y se cierra con la tecla de MesaTrabajo, no con la E.
    private string TextoAyudaFinal
    {
        get
        {
            MesaTrabajo m = mesa != null ? mesa : GetComponent<MesaTrabajo>();
            string tecla = m != null ? m.teclaInteractuar.ToString().ToUpperInvariant() : "Q";
            string texto = textoAyuda ?? "";
            if (texto.StartsWith("E /")) texto = "{tecla}" + texto.Substring(1);
            return texto.Replace("{tecla}", tecla);
        }
    }

    /// <summary>Centro de la pantalla del ATM en el mundo (null si no hay ATM). Lo usa MesaTrabajo para la distancia.</summary>
    public Vector3? CentroPantallaMundo
    {
        get
        {
            if (!EsquinasPantallaMundo(esquinasMundo)) return null;
            return (esquinasMundo[0] + esquinasMundo[2]) * 0.5f;
        }
    }

    internal static void PonerTexto(TMP_Text destino, string texto)
    {
        if (destino == null) return;
        texto = texto ?? "";
        if (destino.text == texto) return;
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.Undo.RecordObject(destino, "Cambiar texto de la tienda");
#endif
        destino.text = texto;
    }

#if UNITY_EDITOR
    // Al cambiar un texto en el Inspector:
    // - sin Play, se ve al momento en el panel de la escena (si lo habéis creado con Tools);
    // - jugando, la tienda abierta se actualiza al momento.
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall -= AplicarTextosDesdeInspector;
        UnityEditor.EditorApplication.delayCall += AplicarTextosDesdeInspector;
    }

    private void AplicarTextosDesdeInspector()
    {
        if (this == null || UnityEditor.EditorUtility.IsPersistent(this)) return;

        if (!Application.isPlaying)
        {
            if (interfaz != null) AplicarTextosFijos(interfaz.transform);
            return;
        }

        if (lienzo == null) return;
        AplicarTextosFijos(lienzo.transform);
        foreach (Tarjeta t in tarjetas)
        {
            t.nombre = NombreArticulo(t.principal);
            if (t.nombresExtras != null && t.nombresExtras.Length == 2)
            {
                t.nombresExtras[0] = nombreMejoraAlcance;
                t.nombresExtras[1] = nombreMejoraMovilidad;
            }
        }
        Refrescar();
    }
#endif

    private void Refrescar()
    {
        if (tienda == null || lienzo == null) return;

        int monedas = tienda.MonedasDisponibles;
        if (textoMonedas != null)
            textoMonedas.text = (plantillaMonedas ?? "").Replace("{moneda}", nombreMoneda).Replace("{monedas}", monedas.ToString());

        foreach (Tarjeta t in tarjetas)
        {
            TiendaTrabajo.Articulo actual = ArticuloActual(t);
            TiendaTrabajo.EstadoArticulo e = tienda.Consultar(actual);

            int nivel, maximo;
            NivelTarjeta(t, out nivel, out maximo);
            bool todoComprado = nivel >= maximo;

            // Pips de nivel.
            for (int i = 0; i < t.pips.Length; i++)
            {
                if (t.pips[i] == null) continue;
                bool visible = i < maximo && maximo > 1;
                t.pips[i].gameObject.SetActive(visible);
                if (visible) t.pips[i].color = i < nivel ? colorHolograma : ConAlfa(colorHolograma, 0.18f);
            }

            string precio;
            string boton;
            Color colorBoton;
            bool activo;
            bool sinFondos = false;

            if (e.noDisponible)
            {
                precio = textoNoDisponible; boton = textoBotonNoDisponible; colorBoton = ConAlfa(colorTexto, 0.35f); activo = false;
            }
            else if (todoComprado)
            {
                precio = maximo > 1 ? textoNivelMaximo : textoComprado;
                boton = maximo > 1 ? textoBotonMaximo : textoComprado;
                colorBoton = colorListo; activo = false;
            }
            else if (e.requisitoPendiente)
            {
                // Si es por el orden de las primeras compras, dice qué hay que comprar antes.
                TiendaTrabajo.Articulo? antes = tienda.CompraAnteriorPendiente(actual);
                precio = antes.HasValue ? "Primero: " + NombreArticulo(antes.Value) : textoBloqueado;
                boton = textoBloqueado; colorBoton = ConAlfa(colorTexto, 0.35f); activo = false;
            }
            else
            {
                precio = e.gratis ? textoGratis : Precio(e.precio);
                sinFondos = e.precio > monedas;
                if (sinFondos) { boton = textoBotonSinFondos; colorBoton = colorAviso; }
                else { boton = nivel == 0 ? textoBotonComprar : (actual == TiendaTrabajo.Articulo.ImanAlcance ? textoBotonMejorarAlcance : textoBotonMejorar); colorBoton = colorHolograma; }
                activo = true;
            }

            if (t.precio != null)
            {
                t.precio.text = precio;
                t.precio.color = todoComprado ? colorListo : colorTexto;
            }
            if (t.etiquetaBoton != null)
            {
                t.etiquetaBoton.text = boton;
                t.etiquetaBoton.color = activo && !sinFondos ? colorFondoOpaco : colorBoton;
            }
            if (t.fondoBoton != null)
                t.fondoBoton.color = activo && !sinFondos ? ConAlfa(colorBoton, 0.85f) : ConAlfa(colorBoton, 0.12f);
            if (t.boton != null) t.boton.interactable = activo;

            // Botones pequeños (Torbellino).
            if (t.extras != null)
            {
                for (int i = 0; i < t.extras.Length; i++)
                {
                    TiendaTrabajo.EstadoArticulo x = tienda.Consultar(t.extras[i]);
                    string texto;
                    bool puede = false;
                    Color c = colorHolograma;
                    if (x.requisitoPendiente || x.noDisponible) { texto = t.nombresExtras[i] + "\n" + textoBloqueado; c = ConAlfa(colorTexto, 0.35f); }
                    else if (x.Maximo) { texto = t.nombresExtras[i] + "\n" + textoBotonMaximo; c = colorListo; }
                    else
                    {
                        texto = t.nombresExtras[i] + " " + (x.nivel + 1) + "/" + x.nivelMax + "\n" + Precio(x.precio);
                        puede = true;
                        if (x.precio > monedas) c = colorAviso;
                    }
                    if (t.etiquetasExtra[i] != null)
                    {
                        t.etiquetasExtra[i].text = texto;
                        t.etiquetasExtra[i].color = c;
                    }
                    if (t.fondosExtra[i] != null) t.fondosExtra[i].color = ConAlfa(c, puede ? 0.16f : 0.07f);
                    t.botonesExtra[i].interactable = puede;
                }
            }
        }
    }

    private Color colorFondoOpaco => new Color(colorFondo.r, colorFondo.g, colorFondo.b, 1f);

    private void AlPulsar(Tarjeta t, TiendaTrabajo.Articulo articulo)
    {
        if (tienda == null) return;
        TiendaTrabajo.EstadoArticulo e = tienda.Consultar(articulo);
        if (!e.SePuedeComprar) return;

        if (e.precio > tienda.MonedasDisponibles)
        {
            t.temblor = 1f;
            t.destello = 1f;
            t.colorDestello = colorAviso;
            Sonar(sonidoError);
            return;
        }

        if (tienda.Comprar(articulo))
        {
            t.destello = 1f;
            t.colorDestello = colorListo;
            t.giroExtra = 720f;
            Sonar(sonidoComprar);
        }
        else
        {
            t.temblor = 1f;
            Sonar(sonidoError);
        }
        Refrescar();
    }

    // =====================================================
    // ANIMACIONES
    // =====================================================

    private void AnimarPanel()
    {
        if (panel == null) return;

        float k;
        if (estado == Estado.Abriendo)
        {
            k = Mathf.Clamp01(tEstado / DuracionAbrir);
            if (k >= 1f) estado = Estado.Abierta;
        }
        else if (estado == Estado.Cerrando)
        {
            k = 1f - Mathf.Clamp01(tEstado / DuracionCerrar);
            if (k <= 0f)
            {
                estado = Estado.Cerrada;
                lienzo.gameObject.SetActive(false);
                if (camaraEstudio != null) camaraEstudio.enabled = false;
                fogonazo = Mathf.Max(fogonazo, 0.8f); // el holograma "vuelve" a la pantalla
                return;
            }
        }
        else
        {
            k = 1f;
        }

        // Se despliega desde la pantalla del ATM: empieza con el tamaño que la pantalla ocupa en la vista
        // y crece hasta su sitio (al cerrar, lo mismo al revés).
        bool desdePantalla = OrigenEnLienzo(esquinasOrigen, out Vector2 centroOrigen, out Vector2 tamOrigen);
        if (!desdePantalla)
        {
            centroOrigen = PuntoProyectorEnLienzo();
            tamOrigen = new Vector2(60f, 8f);
        }

        Vector2 tamPanel = Vector2.Scale(panel.sizeDelta, panelEscalaBase);
        Vector2 escalaInicio = new Vector2(Mathf.Max(0.004f, tamOrigen.x / Mathf.Max(1f, tamPanel.x)),
                                           Mathf.Max(0.004f, tamOrigen.y / Mathf.Max(1f, tamPanel.y)));
        float avance = TemaUINeon.EaseOutCubico(k);
        float crecer = EaseOutBack(k);
        panel.anchoredPosition = Vector2.LerpUnclamped(centroOrigen, panelPosicionBase, avance);
        panel.localScale = new Vector3(Mathf.LerpUnclamped(escalaInicio.x, 1f, crecer) * panelEscalaBase.x,
                                       Mathf.LerpUnclamped(escalaInicio.y, 1f, crecer) * panelEscalaBase.y,
                                       panelEscalaBase.z);

        // Parpadeo de holograma al encenderse/apagarse y un leve temblor de señal.
        float parpadeo = k < 1f ? (Mathf.PerlinNoise(Time.unscaledTime * 40f, 0f) > 0.35f ? 1f : 0.35f) : 1f;
        float senal = 0.96f + 0.04f * Mathf.Sin(Time.unscaledTime * 31f) * Mathf.Sin(Time.unscaledTime * 7.7f);
        grupoPanel.alpha = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(k * 1.6f)) * parpadeo * senal;
        if (velo != null) velo.color = ConAlfa(colorVeloBase, colorVeloBase.a * k);
        grupoPanel.interactable = estado == Estado.Abierta;
        grupoPanel.blocksRaycasts = estado != Estado.Cerrando;

        ActualizarHaz(desdePantalla, k);
    }

    // Esquinas de la pantalla del ATM en el lienzo (las 4, para el haz) y su caja (centro y tamaño).
    private bool OrigenEnLienzo(Vector2[] esquinas, out Vector2 centro, out Vector2 tam)
    {
        centro = Vector2.zero;
        tam = Vector2.zero;
        Camera cam = Camera.main;
        RectTransform padre = panel != null ? panel.parent as RectTransform : null;
        if (cam == null || padre == null || !EsquinasPantallaMundo(esquinasMundo)) return false;

        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = cam.WorldToScreenPoint(esquinasMundo[i]);
            if (p.z <= 0f) return false; // la pantalla está detrás de la cámara
            RectTransformUtility.ScreenPointToLocalPointInRectangle(padre, p, null, out Vector2 local);
            esquinas[i] = local;
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        centro = (min + max) * 0.5f;
        tam = max - min;
        return true;
    }

    // Haz de luz entre la pantalla y el menú mientras se despliega o se recoge; con el menú abierto se apaga.
    private void ActualizarHaz(bool desdePantalla, float k)
    {
        if (!hazAlAbrir || !desdePantalla || panel == null)
        {
            if (hazUI != null) hazUI.Poner(null, null, 0f);
            return;
        }
        if (hazUI == null) CrearHaz();
        if (hazUI == null) return;

        RectTransform padre = (RectTransform)panel.parent;
        panel.GetWorldCorners(esquinasMundo);
        for (int i = 0; i < 4; i++) esquinasPanel[i] = padre.InverseTransformPoint(esquinasMundo[i]);

        float fuerza = estado == Estado.Abierta ? 0f : Mathf.Pow(1f - k, 0.6f) * 0.6f + Mathf.Sin(k * Mathf.PI) * 0.25f;
        hazUI.colorHaz = colorHolograma;
        hazUI.Poner(esquinasOrigen, esquinasPanel, fuerza);
    }

    private void CrearHaz()
    {
        RectTransform padre = panel.parent as RectTransform;
        if (padre == null) return;
        GameObject go = new GameObject("HazHolograma", typeof(RectTransform), typeof(CanvasRenderer), typeof(HazHologramaUI));
        go.layer = padre.gameObject.layer;
        go.transform.SetParent(padre, false);
        Estirar((RectTransform)go.transform);
        go.transform.SetSiblingIndex(panel.GetSiblingIndex()); // detrás del panel, delante del velo
        hazUI = go.GetComponent<HazHologramaUI>();
        hazUI.raycastTarget = false;
    }

    private void AnimarTarjetas(float dt)
    {
        for (int i = 0; i < tarjetas.Count; i++)
        {
            Tarjeta t = tarjetas[i];
            if (t.modelo != null)
            {
                float velocidad = 35f + t.giroExtra * 2.5f;
                t.modelo.Rotate(0f, velocidad * dt, 0f, Space.Self);
                // Vuelve a su tamaño tras el "bloop" de subir de nivel.
                t.modelo.localScale = Vector3.Lerp(t.modelo.localScale, Vector3.one, dt * 10f);
                t.giroExtra = Mathf.MoveTowards(t.giroExtra, 0f, dt * 600f);
            }

            if (t.temblor > 0f)
            {
                t.temblor = Mathf.MoveTowards(t.temblor, 0f, dt * 3f);
                float desplazamiento = Mathf.Sin(Time.unscaledTime * 60f) * 10f * t.temblor;
                t.raiz.anchoredPosition = t.posicionBase + new Vector2(desplazamiento, 0f);
            }

            // Destello al comprar: parte del color que tenga en la escena y vuelve a él.
            t.destello = Mathf.MoveTowards(t.destello, 0f, dt * 2f);
            for (int j = 0; j < t.marco.Length; j++)
            {
                Color baseMarco = t.coloresMarco[j];
                t.marco[j].color = Color.Lerp(baseMarco, ConAlfa(t.colorDestello, baseMarco.a), t.destello);
            }
            if (t.fondo != null)
                t.fondo.color = Color.Lerp(t.colorFondoBase, ConAlfa(t.colorDestello, 0.35f), t.destello * 0.6f);
        }
    }

    internal static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private Vector2 PuntoProyectorEnLienzo()
    {
        Camera cam = Camera.main;
        if (cam == null || lienzo == null) return new Vector2(0f, -400f);
        Vector3 mundo = proyector != null ? proyector.position + Vector3.up * 0.8f : transform.position;
        Vector3 pantalla = cam.WorldToScreenPoint(mundo);
        if (pantalla.z <= 0f) return new Vector2(0f, -400f);

        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)lienzo.transform, pantalla, null, out local);
        return local;
    }

    // =====================================================
    // CONSTRUCCIÓN DE LA INTERFAZ
    // =====================================================

    // Crea todo el panel, sin conectar los botones (eso lo hace EnlazarUI).
    // Se usa al darle a Play si no hay panel en la escena, y desde
    // Tools > PiedrasIncr > Crear tienda holográfica en la escena.
    private Canvas ConstruirUI()
    {
        GameObject go = new GameObject("TiendaHolograficaUI", typeof(RectTransform));
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 500;
        CanvasScaler escalador = go.AddComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        // Velo oscuro detrás.
        Image veloNuevo = Crear<Image>("Velo", go.transform);
        Estirar(veloNuevo.rectTransform);
        veloNuevo.color = new Color(0f, 0.02f, 0.04f, 0.45f);
        veloNuevo.raycastTarget = true;

        // Panel.
        RectTransform panelNuevo = Crear<RectTransform>("Panel", go.transform);
        panelNuevo.sizeDelta = TamPanel;
        panelNuevo.gameObject.AddComponent<CanvasGroup>();

        Image fondo = Crear<Image>("Fondo", panelNuevo);
        Estirar(fondo.rectTransform);
        fondo.color = colorFondo;

        // Las líneas se dibujan con una textura que se crea al darle a Play
        // (si arte pone otra textura en la escena, se usa esa).
        RawImage lineas = Crear<RawImage>("LineasBarrido", panelNuevo);
        Estirar(lineas.rectTransform);
        if (Application.isPlaying) lineas.texture = TexturaLineas();
        lineas.uvRect = new Rect(0f, 0f, 1f, TamPanel.y / 4f);
        lineas.color = ConAlfa(colorHolograma, 0.07f);
        lineas.raycastTarget = false;

        Marco(panelNuevo, TamPanel, 3f, ConAlfa(colorHolograma, 0.9f));
        Marco(panelNuevo, TamPanel + new Vector2(18f, 18f), 9f, ConAlfa(colorHolograma, 0.08f)); // halo
        Esquinas(panelNuevo, TamPanel, 34f, 5f, colorHolograma, 12f);

        // Cabecera.
        TextMeshProUGUI tituloTexto = Texto("Titulo", panelNuevo, titulo, 46f, colorHolograma, TextAlignmentOptions.Left, FontStyles.Bold);
        Colocar(tituloTexto.rectTransform, new Vector2(-TamPanel.x * 0.5f + 60f, TamPanel.y * 0.5f - 60f), new Vector2(900f, 70f), new Vector2(0f, 0.5f));
        tituloTexto.characterSpacing = 6f;

        TextMeshProUGUI monedas = Texto("Monedas", panelNuevo, "", 36f, colorTexto, TextAlignmentOptions.Right, FontStyles.Bold);
        Colocar(monedas.rectTransform, new Vector2(TamPanel.x * 0.5f - 140f, TamPanel.y * 0.5f - 60f), new Vector2(600f, 60f), new Vector2(1f, 0.5f));

        Boton("Cerrar", panelNuevo, new Vector2(TamPanel.x * 0.5f - 70f, TamPanel.y * 0.5f - 60f), new Vector2(64f, 64f), textoBotonCerrar, 38f, out Image fondoCerrar, out TextMeshProUGUI _);
        fondoCerrar.color = ConAlfa(colorHolograma, 0.85f);

        Image linea = Crear<Image>("LineaCabecera", panelNuevo);
        Colocar(linea.rectTransform, new Vector2(0f, TamPanel.y * 0.5f - 108f), new Vector2(TamPanel.x - 120f, 2f), new Vector2(0.5f, 0.5f));
        linea.color = ConAlfa(colorHolograma, 0.6f);

        TextMeshProUGUI ayuda = Texto("Ayuda", panelNuevo, TextoAyudaFinal, 18f, ConAlfa(colorHolograma, 0.6f), TextAlignmentOptions.Center, FontStyles.Normal);
        Colocar(ayuda.rectTransform, new Vector2(0f, -TamPanel.y * 0.5f + 26f), new Vector2(600f, 30f), new Vector2(0.5f, 0.5f));
        ayuda.characterSpacing = 4f;

        for (int i = 0; i < tarjetas.Count; i++) ConstruirTarjeta(tarjetas[i], i, panelNuevo);

        return c;
    }

    // Columnas de la rejilla de tarjetas en pantalla: 4 objetos = 2 x 2, 5 o 6 = 3 por fila.
    private int ColumnasUI(int cantidad)
    {
        if (columnasRejilla > 0) return Mathf.Max(1, Mathf.Min(columnasRejilla, cantidad));
        if (cantidad <= 2 || cantidad == 4) return Mathf.Max(1, Mathf.Min(2, cantidad));
        return 3;
    }

    // Rejilla centrada; la última fila, si tiene menos tarjetas, también va centrada.
    private static Vector2 PosicionEnRejilla(int indice, int cantidad, int columnas, Vector2 paso, Vector2 centro)
    {
        int filas = Mathf.Max(1, Mathf.CeilToInt(cantidad / (float)columnas));
        int fila = indice / columnas, col = indice % columnas;
        int enFila = Mathf.Min(columnas, cantidad - fila * columnas);
        return centro + new Vector2((col - (enFila - 1) * 0.5f) * paso.x, -(fila - (filas - 1) * 0.5f) * paso.y);
    }

    private Vector2 PosicionTarjeta(int indice)
    {
        Vector2 paso = TamTarjeta + huecoTarjetas;
        return PosicionEnRejilla(indice, tarjetas.Count, ColumnasUI(tarjetas.Count), paso, new Vector2(0f, -40f));
    }

    private void ConstruirTarjeta(Tarjeta t, int indice, RectTransform padre)
    {
        RectTransform raiz = Crear<RectTransform>(NombreTarjeta(t.principal), padre);
        Colocar(raiz, PosicionTarjeta(indice), TamTarjeta, new Vector2(0.5f, 0.5f));

        Image fondo = Crear<Image>("Fondo", raiz);
        Estirar(fondo.rectTransform);
        fondo.color = ConAlfa(colorFondo, 0.55f);
        Marco(raiz, TamTarjeta, 2f, ConAlfa(colorHolograma, 0.85f));

        float arriba = TamTarjeta.y * 0.5f;
        TextMeshProUGUI nombre = Texto("Nombre", raiz, (t.nombre ?? "").ToUpperInvariant(), 26f, colorTexto, TextAlignmentOptions.Center, FontStyles.Bold);
        Colocar(nombre.rectTransform, new Vector2(0f, arriba - 26f), new Vector2(TamTarjeta.x - 20f, 40f), new Vector2(0.5f, 0.5f));
        nombre.characterSpacing = 3f;

        // Vista 3D (celda de la textura del estudio, se pone al darle a Play).
        RawImage vista = Crear<RawImage>("Vista", raiz);
        Colocar(vista.rectTransform, new Vector2(0f, arriba - 128f), new Vector2(260f, 150f), new Vector2(0.5f, 0.5f));
        vista.raycastTarget = false;
        vista.color = Application.isPlaying ? Color.white : ConAlfa(colorHolograma, 0.08f);
        Esquinas(vista.rectTransform, new Vector2(260f, 150f), 14f, 2f, ConAlfa(colorHolograma, 0.6f), 4f);

        // Pips de nivel.
        for (int i = 0; i < 5; i++)
        {
            Image pip = Crear<Image>("Nivel" + (i + 1), raiz);
            Colocar(pip.rectTransform, new Vector2((i - 2f) * 30f, arriba - 214f), new Vector2(24f, 6f), new Vector2(0.5f, 0.5f));
            pip.color = i == 0 ? colorHolograma : ConAlfa(colorHolograma, 0.18f);
        }

        // Precio y botón: el texto de ejemplo cambia solo al darle a Play.
        TextMeshProUGUI precio = Texto("Precio", raiz, Precio(100), 26f, colorTexto, TextAlignmentOptions.Center, FontStyles.Bold);
        Colocar(precio.rectTransform, new Vector2(0f, arriba - 244f), new Vector2(TamTarjeta.x - 20f, 36f), new Vector2(0.5f, 0.5f));

        float yBoton = -TamTarjeta.y * 0.5f + 36f;
        if (t.extras == null)
        {
            Boton("Comprar", raiz, new Vector2(0f, yBoton), new Vector2(300f, 50f), textoBotonComprar, 22f, out Image _, out TextMeshProUGUI _);
        }
        else
        {
            Boton("Comprar", raiz, new Vector2(-110f, yBoton), new Vector2(190f, 50f), textoBotonComprar, 22f, out Image _, out TextMeshProUGUI _);
            for (int i = 0; i < t.extras.Length; i++)
            {
                string ejemplo = (t.nombresExtras != null && i < t.nombresExtras.Length ? t.nombresExtras[i] : "") + " 2/3\n" + Precio(100);
                Boton("Extra" + i, raiz, new Vector2(52f + i * 116f, yBoton), new Vector2(108f, 50f), ejemplo, 13f, out Image fondoExtra, out TextMeshProUGUI etiquetaExtra);
                fondoExtra.color = ConAlfa(colorHolograma, 0.16f);
                etiquetaExtra.color = colorHolograma;
            }
        }
    }

    // =====================================================
    // ENLAZAR EL PANEL (el de la escena o el recién creado)
    // Busca cada pieza por su nombre en la jerarquía y conecta los botones.
    // Arte puede mover, cambiar de tamaño o de color lo que quiera;
    // lo único que no hay que cambiar son los NOMBRES de los objetos.
    // =====================================================

    private void EnlazarUI(Canvas c)
    {
        if (c == null) return;

        Transform raiz = c.transform;
        RectTransform panelEncontrado = Buscar<RectTransform>(raiz, "Panel");
        if (panelEncontrado == null)
        {
            Debug.LogWarning("TiendaHolografica: el panel de la escena no tiene un objeto llamado 'Panel'. Uso el panel por defecto.", c);
            if (c != interfaz) return;
            interfaz = null;
            EnlazarUI(ConstruirUI());
            return;
        }

        lienzo = c;
        panel = panelEncontrado;
        velo = Buscar<Image>(raiz, "Velo");
        grupoPanel = panel.GetComponent<CanvasGroup>();
        if (grupoPanel == null) grupoPanel = panel.gameObject.AddComponent<CanvasGroup>();

        barrido = Buscar<RawImage>(panel, "LineasBarrido");
        if (barrido != null && barrido.texture == null) barrido.texture = TexturaLineas();

        etiquetaTitulo = Buscar<TextMeshProUGUI>(panel, "Titulo");
        textoMonedas = Buscar<TextMeshProUGUI>(panel, "Monedas");
        etiquetaAyuda = Buscar<TextMeshProUGUI>(panel, "Ayuda");
        etiquetaCerrar = null;
        Button cerrar = Buscar<Button>(panel, "Cerrar");
        if (cerrar != null)
        {
            cerrar.onClick.AddListener(Cerrar);
            etiquetaCerrar = cerrar.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        panelPosicionBase = panel.anchoredPosition;
        panelEscalaBase = panel.localScale;
        colorVeloBase = velo != null ? velo.color : Color.clear;

        // Tarjetas: las que no estén en el panel se crean (así un objeto nuevo, como el Pulso de aire,
        // sale sin rehacer el panel); si aun así no se puede, no salen. Las que sobren se esconden.
        for (int i = tarjetas.Count - 1; i >= 0; i--)
        {
            if (!EnlazarTarjeta(tarjetas[i]))
            {
                // Copia de una tarjeta que ya esté en la escena (mismo aspecto que las demás); si no hay, se crea de cero.
                if (!CopiarTarjetaDeLaEscena(tarjetas[i], i))
                    ConstruirTarjeta(tarjetas[i], i, panel);
                if (EnlazarTarjeta(tarjetas[i])) continue;
                Transform creada = BuscarTransform(panel, NombreTarjeta(tarjetas[i].principal));
                if (creada != null) Destroy(creada.gameObject);

                Debug.LogWarning("TiendaHolografica: no encuentro '" + NombreTarjeta(tarjetas[i].principal) + "' en el panel; esa tarjeta no saldrá.", c);
                tarjetas.RemoveAt(i);
            }
        }
        foreach (TiendaTrabajo.Articulo a in System.Enum.GetValues(typeof(TiendaTrabajo.Articulo)))
        {
            if (tarjetas.Exists(t => t.principal == a)) continue;
            Transform sobrante = BuscarTransform(panel, NombreTarjeta(a));
            if (sobrante != null) sobrante.gameObject.SetActive(false);
        }

        AplicarTextosFijos(raiz);
        AplicarBrilloTexto(raiz);
        if (estiloDialogo) EstiloDialogo();

        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        c.gameObject.SetActive(false);
    }

    // =====================================================
    // ESTILO DE LOS BLOQUES DE DIÁLOGO (solo jugando; la escena no se toca)
    // - Panel y tarjetas con el marco de la radio de Botro: sombra, placa violeta, scanlines,
    //   borde neón con halo y esquinas de visor (MarcoNeonUI, el mismo dibujo en uGUI).
    // - LED en la cabecera, junto al título, como el de la radio.
    // - Tarjetas en rejilla centrada (4 = 2 x 2) y el panel ajustado a ellas, para que queden enmarcadas.
    // =====================================================

    private void EstiloDialogo()
    {
        if (panel == null || tarjetas.Count == 0) return;
        TemaUINeon tema = TemaTienda;
        if (coloresPropios) RecolorearPanel();

        // --- Medidas: rejilla de tarjetas y panel ajustado a ella ---
        Vector2 tamTarjeta = tarjetas[0].raiz.sizeDelta;
        int columnas = ColumnasUI(tarjetas.Count);
        int filas = Mathf.CeilToInt(tarjetas.Count / (float)columnas);
        Vector2 paso = tamTarjeta + huecoTarjetas;
        Vector2 rejilla = new Vector2(columnas * tamTarjeta.x + (columnas - 1) * huecoTarjetas.x,
                                      filas * tamTarjeta.y + (filas - 1) * huecoTarjetas.y);

        Vector2 tam = new Vector2(Mathf.Max(rejilla.x + 2f * margenPanel.x, 820f), altoCabecera + rejilla.y + margenPanel.y + 18f);
        panel.sizeDelta = tam;
        float arriba = tam.y * 0.5f, abajo = -tam.y * 0.5f, izq = -tam.x * 0.5f, der = tam.x * 0.5f;

        Vector2 centroRejilla = new Vector2(0f, arriba - altoCabecera - 18f - rejilla.y * 0.5f);
        for (int i = 0; i < tarjetas.Count; i++)
        {
            Tarjeta t = tarjetas[i];
            t.raiz.anchorMin = t.raiz.anchorMax = new Vector2(0.5f, 0.5f);
            t.raiz.pivot = new Vector2(0.5f, 0.5f);
            t.raiz.anchoredPosition = PosicionEnRejilla(i, tarjetas.Count, columnas, paso, centroRejilla);
            t.posicionBase = t.raiz.anchoredPosition;
        }

        // --- Panel: fuera el fondo, las líneas móviles y el marco antiguo (estaba hecho para el tamaño viejo) ---
        foreach (Transform hijo in panel)
        {
            if (hijo.name == "Borde" || hijo.name == "Esquina") hijo.gameObject.SetActive(false);
        }
        Image fondoPanel = Buscar<Image>(panel, "Fondo");
        if (fondoPanel != null && fondoPanel.transform.parent == panel) fondoPanel.color = ConAlfa(fondoPanel.color, 0f);
        if (barrido != null) { barrido.gameObject.SetActive(false); barrido = null; }

        MarcoNeonUI marcoPanel = CrearMarcoDialogo(panel, "MarcoDialogo", tema);
        marcoPanel.usarColorEsquinasPropio = true;
        marcoPanel.colorEsquinas = tema.colorNeonAlto; // las de la radio de Botro
        marcoPanel.Refrescar();

        // --- Cabecera: LED + título a la izquierda, monedas y X a la derecha, línea debajo ---
        float yCabecera = arriba - altoCabecera * 0.5f;
        if (etiquetaTitulo != null)
        {
            Colocar(etiquetaTitulo.rectTransform, new Vector2(izq + 66f, yCabecera), new Vector2(Mathf.Max(200f, tam.x * 0.55f), 64f), new Vector2(0f, 0.5f));
            etiquetaTitulo.alignment = TextAlignmentOptions.Left;
            etiquetaTitulo.color = tema.colorNeonAlto;
            etiquetaTitulo.fontSize = Mathf.Min(etiquetaTitulo.fontSize, 38f);
        }

        ledCabecera = Crear<Image>("LedCabecera", panel);
        Colocar(ledCabecera.rectTransform, new Vector2(izq + 44f, yCabecera), new Vector2(12f, 12f), new Vector2(0.5f, 0.5f));
        ledCabecera.color = tema.colorNeonAlto;
        ledCabecera.raycastTarget = false;

        Button cerrar = Buscar<Button>(panel, "Cerrar");
        if (cerrar != null)
            ((RectTransform)cerrar.transform).anchoredPosition = new Vector2(der - 52f, yCabecera);
        if (textoMonedas != null)
        {
            Colocar(textoMonedas.rectTransform, new Vector2(der - 104f, yCabecera), new Vector2(Mathf.Max(200f, tam.x * 0.4f), 56f), new Vector2(1f, 0.5f));
            textoMonedas.alignment = TextAlignmentOptions.Right;
            textoMonedas.color = tema.colorNeon;
            textoMonedas.fontSize = Mathf.Min(textoMonedas.fontSize, 30f);
        }

        Image linea = Buscar<Image>(panel, "LineaCabecera");
        if (linea != null)
        {
            Colocar(linea.rectTransform, new Vector2(0f, arriba - altoCabecera), new Vector2(tam.x - 2f * margenPanel.x, 1.5f), new Vector2(0.5f, 0.5f));
            linea.color = ConAlfa(tema.colorNeon, 0.35f);
        }

        // Ayuda abajo a la derecha y tenue, como el "[G] OMITIR" de los diálogos.
        if (etiquetaAyuda != null)
        {
            Colocar(etiquetaAyuda.rectTransform, new Vector2(der - margenPanel.x, abajo + margenPanel.y * 0.5f - 4f), new Vector2(tam.x - 2f * margenPanel.x, 26f), new Vector2(1f, 0.5f));
            etiquetaAyuda.alignment = TextAlignmentOptions.Right;
            etiquetaAyuda.color = ConAlfa(tema.colorNeon, 0.45f);
        }

        // --- Tarjetas: cada una es un bloque de diálogo pequeño ---
        foreach (Tarjeta t in tarjetas)
        {
            if (t.fondo != null)
            {
                t.fondo.color = ConAlfa(t.fondo.color, 0f);
                t.colorFondoBase = t.fondo.color;
            }

            // El borde nítido son los "Borde" de la tarjeta (los usa el destello al comprar): lavanda como los diálogos.
            for (int j = 0; j < t.marco.Length; j++)
            {
                t.marco[j].color = ConAlfa(tema.colorNeon, tema.alfaBorde);
                t.coloresMarco[j] = t.marco[j].color;
            }

            MarcoNeonUI marco = CrearMarcoDialogo(t.raiz, "MarcoDialogo", tema);
            marco.borde = false; // ya lo dibujan los "Borde"
            marco.Refrescar();

            if (t.etiquetaNombre != null) t.etiquetaNombre.color = tema.colorNeonAlto;
        }
    }

    // Marco de los bloques de diálogo detrás de todo el contenido de 'padre'.
    private static MarcoNeonUI CrearMarcoDialogo(RectTransform padre, string nombre, TemaUINeon tema)
    {
        Transform existente = padre.Find(nombre);
        MarcoNeonUI marco = existente != null ? existente.GetComponent<MarcoNeonUI>() : null;
        if (marco == null)
        {
            GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(CanvasRenderer), typeof(MarcoNeonUI));
            go.layer = padre.gameObject.layer;
            go.transform.SetParent(padre, false);
            marco = go.GetComponent<MarcoNeonUI>();
        }
        marco.temaPropio = tema;
        RectTransform r = (RectTransform)marco.transform;
        r.SetAsFirstSibling();
        Estirar(r);
        marco.raycastTarget = false;
        return marco;
    }

    // El panel de la escena se creó con los colores de entonces (violeta del tema o cian): cada color
    // que coincide con uno de esos pasa a su equivalente amarillo, conservando su transparencia.
    private void RecolorearPanel()
    {
        TemaUINeon general = TemaUINeon.Actual;
        Color[] viejos =
        {
            general.colorNeonAlto, general.colorNeon, general.colorNeonMedio, general.colorPlaca, general.colorNeonListo,
            new Color(0.30f, 0.92f, 1f), new Color(0.86f, 1f, 1f), new Color(0.45f, 1f, 0.72f), new Color(0.02f, 0.07f, 0.11f),
            AmbarGuardado[0], AmbarGuardado[1], AmbarGuardado[2]
        };
        Color[] nuevos =
        {
            colorPrincipal, colorClaro, colorSecundario, colorPlaca, colorClaro,
            colorPrincipal, colorClaro, colorSecundario, colorPlaca,
            colorPrincipal, colorClaro, colorSecundario
        };

        foreach (Graphic g in lienzo.GetComponentsInChildren<Graphic>(true))
        {
            if (g is RawImage) continue; // vistas 3D y líneas: van con su propia textura
            Color c = g.color;
            for (int i = 0; i < viejos.Length; i++)
            {
                if (Mathf.Abs(c.r - viejos[i].r) + Mathf.Abs(c.g - viejos[i].g) + Mathf.Abs(c.b - viejos[i].b) > 0.12f) continue;
                g.color = ConAlfa(nuevos[i], c.a);
                break;
            }
        }
    }

    // Duplica una tarjeta sencilla de la escena (sin botones extra) para un objeto nuevo de la tienda.
    private bool CopiarTarjetaDeLaEscena(Tarjeta t, int indice)
    {
        if (panel == null) return false;
        Transform plantilla = null;
        foreach (Tarjeta otra in tarjetas)
        {
            if (otra == t || otra.extras != null) continue;
            plantilla = BuscarTransform(panel, NombreTarjeta(otra.principal));
            if (plantilla != null) break;
        }
        if (plantilla == null) return false;

        GameObject copia = Instantiate(plantilla.gameObject, plantilla.parent);
        copia.name = NombreTarjeta(t.principal);
        copia.SetActive(true);
        RectTransform rt = copia.GetComponent<RectTransform>();
        if (rt != null) rt.anchoredPosition = PosicionTarjeta(indice);
        return true;
    }

    private bool EnlazarTarjeta(Tarjeta t)
    {
        t.raiz = Buscar<RectTransform>(panel, NombreTarjeta(t.principal));
        if (t.raiz == null) return false;

        t.posicionBase = t.raiz.anchoredPosition;
        t.colorDestello = colorListo;

        t.fondo = Buscar<Image>(t.raiz, "Fondo");
        t.colorFondoBase = t.fondo != null ? t.fondo.color : Color.clear;

        // Marco = los "Borde" que cuelgan directamente de la tarjeta.
        List<Image> bordes = new List<Image>();
        foreach (Transform hijo in t.raiz)
        {
            Image img = hijo.name == "Borde" ? hijo.GetComponent<Image>() : null;
            if (img != null) bordes.Add(img);
        }
        t.marco = bordes.ToArray();
        t.coloresMarco = new Color[t.marco.Length];
        for (int i = 0; i < t.marco.Length; i++) t.coloresMarco[i] = t.marco[i].color;

        t.etiquetaNombre = Buscar<TextMeshProUGUI>(t.raiz, "Nombre");
        t.vista = Buscar<RawImage>(t.raiz, "Vista");
        if (t.vista != null) t.vista.color = Color.white;

        t.pips = new Image[5];
        for (int i = 0; i < t.pips.Length; i++) t.pips[i] = Buscar<Image>(t.raiz, "Nivel" + (i + 1));

        t.precio = Buscar<TextMeshProUGUI>(t.raiz, "Precio");

        t.boton = Buscar<Button>(t.raiz, "Comprar");
        t.fondoBoton = t.boton != null ? t.boton.GetComponent<Image>() : null;
        t.etiquetaBoton = t.boton != null ? t.boton.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        if (t.boton != null) t.boton.onClick.AddListener(() => AlPulsar(t, ArticuloActual(t)));

        EventTrigger disparador = t.raiz.GetComponent<EventTrigger>();
        if (disparador == null) disparador = t.raiz.gameObject.AddComponent<EventTrigger>();
        EventTrigger.Entry entrar = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entrar.callback.AddListener(_ => MostrarDescripcion(t, true));
        EventTrigger.Entry salir = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        salir.callback.AddListener(_ => MostrarDescripcion(t, false));
        disparador.triggers.Add(entrar);
        disparador.triggers.Add(salir);

        // Botones pequeños (Torbellino). Si falta alguno en el panel, no se usan.
        Button[] extrasEncontrados = new Button[2];
        for (int i = 0; i < extrasEncontrados.Length; i++) extrasEncontrados[i] = Buscar<Button>(t.raiz, "Extra" + i);

        bool extrasCompletos = t.extras != null;
        if (t.extras != null)
            for (int i = 0; i < t.extras.Length; i++)
                if (i >= extrasEncontrados.Length || extrasEncontrados[i] == null) extrasCompletos = false;

        if (!extrasCompletos)
        {
            t.extras = null;
            t.nombresExtras = null;
            bool habiaExtras = false;
            foreach (Button b in extrasEncontrados)
                if (b != null) { b.gameObject.SetActive(false); habiaExtras = true; }

            // El botón grande estaba estrecho y a un lado para dejar sitio a los pequeños: centrado y ancho.
            if (habiaExtras && t.boton != null)
            {
                RectTransform r = (RectTransform)t.boton.transform;
                ReajustarBoton(r, new Vector2(0f, r.anchoredPosition.y), new Vector2(AnchoBotonComprar, r.sizeDelta.y));
            }
            return true;
        }

        t.botonesExtra = new Button[t.extras.Length];
        t.etiquetasExtra = new TextMeshProUGUI[t.extras.Length];
        t.fondosExtra = new Image[t.extras.Length];
        for (int i = 0; i < t.extras.Length; i++)
        {
            TiendaTrabajo.Articulo articulo = t.extras[i];
            t.botonesExtra[i] = extrasEncontrados[i];
            t.fondosExtra[i] = extrasEncontrados[i].GetComponent<Image>();
            t.etiquetasExtra[i] = extrasEncontrados[i].GetComponentInChildren<TextMeshProUGUI>(true);
            t.botonesExtra[i].gameObject.SetActive(true);
            t.botonesExtra[i].onClick.AddListener(() => AlPulsar(t, articulo));
        }
        return true;
    }

    // Ancho del botón COMPRAR cuando va solo en la tarjeta (el mismo que crea ConstruirTarjeta).
    private const float AnchoBotonComprar = 300f;

    // Mueve y cambia de tamaño un botón creado con Boton(), recolocando su marco (los 4 "Borde").
    private static void ReajustarBoton(RectTransform boton, Vector2 posicion, Vector2 tamano)
    {
        boton.anchoredPosition = posicion;
        boton.sizeDelta = tamano;
        foreach (Transform hijo in boton)
        {
            if (hijo.name != "Borde") continue;
            RectTransform b = (RectTransform)hijo;
            Vector2 p = b.anchoredPosition;
            bool horizontal = b.sizeDelta.x > b.sizeDelta.y;
            if (horizontal)
            {
                float grosor = b.sizeDelta.y;
                b.anchoredPosition = new Vector2(0f, Mathf.Sign(p.y) * tamano.y * 0.5f);
                b.sizeDelta = new Vector2(tamano.x + grosor, grosor);
            }
            else
            {
                float grosor = b.sizeDelta.x;
                b.anchoredPosition = new Vector2(Mathf.Sign(p.x) * tamano.x * 0.5f, 0f);
                b.sizeDelta = new Vector2(grosor, tamano.y + grosor);
            }
        }
    }

    // El brillo neón de los textos es un material que se crea al jugar (no se puede guardar en la
    // escena). Se pone solo a los textos que siguen con el material normal de su fuente.
    private void AplicarBrilloTexto(Transform raiz)
    {
        if (!usarTemaUINeon && !coloresPropios) return;
        TemaUINeon tema = TemaTienda;
        Material brillo = tema.MaterialTexto;
        if (brillo == null) return;
        Material brilloGeneral = TemaUINeon.Actual.MaterialTexto;

        foreach (TextMeshProUGUI texto in raiz.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (texto.font != tema.fuenteTMP) continue;
            // Con el material normal de la fuente o con el brillo violeta del resto del juego: el brillo de esta tienda.
            if (texto.fontSharedMaterial == texto.font.material || texto.fontSharedMaterial == brilloGeneral)
                texto.fontSharedMaterial = brillo;
        }
    }

    // Tema de esta tienda: una copia del TemaUINeon (misma fuente y medidas) con los colores amarillos.
    // Solo existe jugando y solo la usa esta tienda: el resto del juego no cambia.
    private TemaUINeon TemaTienda
    {
        get
        {
            if (!coloresPropios) return TemaUINeon.Actual;
            if (temaTienda != null) return temaTienda;

            temaTienda = Instantiate(TemaUINeon.Actual);
            temaTienda.name = "TemaTiendaHolografica";
            temaTienda.hideFlags = HideFlags.DontSave;
            temaTienda.colorPlaca = colorPlaca;
            temaTienda.colorNeon = colorClaro;
            temaTienda.colorNeonAlto = colorPrincipal;
            temaTienda.colorNeonMedio = colorSecundario;
            temaTienda.colorNeonListo = colorClaro;
            temaTienda.colorNeonBajo = colorAlerta;
            temaTienda.colorRellenoBoton = ConAlfa(colorPrincipal, 0.12f);
            return temaTienda;
        }
    }

    // Busca por nombre en toda la jerarquía (primero lo más cercano a la raíz).
    internal static Transform BuscarTransform(Transform raiz, string nombre)
    {
        if (raiz == null) return null;
        Queue<Transform> pendientes = new Queue<Transform>();
        pendientes.Enqueue(raiz);
        while (pendientes.Count > 0)
        {
            Transform actual = pendientes.Dequeue();
            foreach (Transform hijo in actual)
            {
                if (hijo.name == nombre || hijo.name.Trim() == nombre) return hijo; // sin fallar por un espacio de más en el nombre
                pendientes.Enqueue(hijo);
            }
        }
        return null;
    }

    internal static T Buscar<T>(Transform raiz, string nombre) where T : Component
    {
        Transform encontrado = BuscarTransform(raiz, nombre);
        return encontrado != null ? encontrado.GetComponent<T>() : null;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Lo usa Tools > PiedrasIncr > Crear tienda holográfica en la escena: crea el panel
    /// como objetos normales de la escena para poder editarlo a mano (sin darle a Play).
    /// </summary>
    public Canvas CrearInterfazEnEditor()
    {
        // Los colores del tema se usan para crear el panel, sin cambiar los del Inspector.
        Color[] guardados = { colorHolograma, colorTexto, colorFondo, colorListo, colorAviso };
        TiendaTrabajo tiendaGuardada = tienda;
        AplicarTema();
        if (tienda == null) tienda = FindAnyObjectByType<TiendaTrabajo>(FindObjectsInactive.Include);
        DefinirTarjetas();

        Canvas c = ConstruirUI();

        tienda = tiendaGuardada;

        colorHolograma = guardados[0];
        colorTexto = guardados[1];
        colorFondo = guardados[2];
        colorListo = guardados[3];
        colorAviso = guardados[4];
        tarjetas.Clear();
        return c;
    }
#endif

    // ----- utilidades de UI -----

    internal static T Crear<T>(string nombre, Transform padre) where T : Component
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        return typeof(T) == typeof(RectTransform) ? go.GetComponent<T>() : go.AddComponent<T>();
    }

    internal static void Estirar(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    internal static void Colocar(RectTransform r, Vector2 posicion, Vector2 tamano, Vector2 pivote)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = pivote;
        r.sizeDelta = tamano;
        r.anchoredPosition = posicion;
    }

    // Toma los colores y la fuente del tema común (los mismos del panel de escaneo de piedras).
    private void AplicarTema()
    {
        if (coloresPropios)
        {
            colorHolograma = colorPrincipal;
            colorTexto = colorClaro;
            colorFondo = colorPlaca;
            colorListo = colorSecundario;
            colorAviso = colorAlerta;
            return;
        }
        if (!usarTemaUINeon) return;

        TemaUINeon tema = TemaUINeon.Actual;
        colorHolograma = tema.colorNeonAlto;
        colorTexto = tema.colorNeon;
        colorFondo = tema.colorPlaca;
        colorListo = tema.colorNeonMedio;
        colorAviso = tema.colorNeonBajo;
    }

    private TextMeshProUGUI Texto(string nombre, Transform padre, string texto, float tamano, Color color, TextAlignmentOptions alineacion, FontStyles estilo)
    {
        TextMeshProUGUI t = Crear<TextMeshProUGUI>(nombre, padre);
        if (usarTemaUINeon)
        {
            TemaUINeon tema = TemaTienda;
            if (tema.fuenteTMP != null) t.font = tema.fuenteTMP;
            // El brillo es un material que solo existe jugando: no se guarda en la escena.
            if (Application.isPlaying && tema.MaterialTexto != null) t.fontSharedMaterial = tema.MaterialTexto;
        }
        t.text = texto;
        t.fontSize = tamano;
        t.color = color;
        t.alignment = alineacion;
        t.fontStyle = estilo;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    private Button Boton(string nombre, Transform padre, Vector2 posicion, Vector2 tamano, string texto, float tamanoTexto,
                         out Image fondo, out TextMeshProUGUI etiqueta)
    {
        fondo = Crear<Image>(nombre, padre);
        Colocar(fondo.rectTransform, posicion, tamano, new Vector2(0.5f, 0.5f));
        fondo.color = ConAlfa(colorHolograma, 0.85f);
        Marco(fondo.rectTransform, tamano, 2f, colorHolograma);

        Button b = fondo.gameObject.AddComponent<Button>();
        b.targetGraphic = fondo;
        ColorBlock colores = b.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colores.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colores.disabledColor = new Color(1f, 1f, 1f, 0.6f);
        colores.colorMultiplier = 1.4f;
        b.colors = colores;

        etiqueta = Texto("Texto", fondo.transform, texto, tamanoTexto, colorFondoOpaco, TextAlignmentOptions.Center, FontStyles.Bold);
        Estirar(etiqueta.rectTransform);
        etiqueta.textWrappingMode = TextWrappingModes.Normal;
        etiqueta.characterSpacing = 2f;
        return b;
    }

    // Marco de 4 líneas alrededor de un rectángulo centrado en su padre.
    internal static Image[] Marco(RectTransform padre, Vector2 tamano, float grosor, Color color)
    {
        Image[] lados = new Image[4];
        Vector2[] pos =
        {
            new Vector2(0f, tamano.y * 0.5f), new Vector2(0f, -tamano.y * 0.5f),
            new Vector2(-tamano.x * 0.5f, 0f), new Vector2(tamano.x * 0.5f, 0f)
        };
        Vector2[] tam =
        {
            new Vector2(tamano.x + grosor, grosor), new Vector2(tamano.x + grosor, grosor),
            new Vector2(grosor, tamano.y + grosor), new Vector2(grosor, tamano.y + grosor)
        };
        for (int i = 0; i < 4; i++)
        {
            lados[i] = Crear<Image>("Borde", padre);
            Colocar(lados[i].rectTransform, pos[i], tam[i], new Vector2(0.5f, 0.5f));
            lados[i].color = color;
            lados[i].raycastTarget = false;
        }
        return lados;
    }

    // Esquinas en "L" por fuera, como un visor.
    internal static void Esquinas(RectTransform padre, Vector2 tamano, float largo, float grosor, Color color, float separacion)
    {
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Vector2 esquina = new Vector2(sx * (tamano.x * 0.5f + separacion), sy * (tamano.y * 0.5f + separacion));
                Image h = Crear<Image>("Esquina", padre);
                Colocar(h.rectTransform, esquina + new Vector2(-sx * largo * 0.5f, 0f), new Vector2(largo, grosor), new Vector2(0.5f, 0.5f));
                h.color = color;
                h.raycastTarget = false;
                Image v = Crear<Image>("Esquina", padre);
                Colocar(v.rectTransform, esquina + new Vector2(0f, -sy * largo * 0.5f), new Vector2(grosor, largo), new Vector2(0.5f, 0.5f));
                v.color = color;
                v.raycastTarget = false;
            }
        }
    }

    internal static Texture2D TexturaLineas()
    {
        Texture2D t = new Texture2D(1, 4, TextureFormat.RGBA32, false);
        t.SetPixels(new[] { Color.white, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.4f) });
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Point;
        t.Apply();
        return t;
    }

    internal static Color ConAlfa(Color c, float a)
    {
        c.a = a;
        return c;
    }

    // =====================================================
    // ESTUDIO DE PREVISUALIZACIÓN (modelos 3D holográficos)
    // Una sola cámara ortográfica, lejos de todo, dibuja los 6 modelos en una textura
    // (rejilla 3x2) y cada tarjeta enseña su celda.
    // =====================================================

    private void ConstruirEstudio()
    {
        capaEstudio = BuscarCapaLibre();

        estudio = new GameObject("TiendaHolografica_Estudio").transform;
        estudio.position = new Vector3(0f, -4000f, 0f);

        texturaEstudio = new RenderTexture(1200, 600, 16, RenderTextureFormat.ARGB32) { name = "TiendaHolograficaVistas" };
        texturaEstudio.Create();

        GameObject goCamara = new GameObject("CamaraEstudio");
        goCamara.transform.SetParent(estudio, false);
        goCamara.transform.localPosition = new Vector3(0f, 0f, -10f);
        camaraEstudio = goCamara.AddComponent<Camera>();
        camaraEstudio.orthographic = true;
        camaraEstudio.orthographicSize = 0.75f; // rejilla de 3 x 2 celdas de 1 x 0,75
        camaraEstudio.aspect = 2f;
        camaraEstudio.nearClipPlane = 0.1f;
        camaraEstudio.farClipPlane = 20f;
        camaraEstudio.clearFlags = CameraClearFlags.SolidColor;
        camaraEstudio.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camaraEstudio.targetTexture = texturaEstudio;
        camaraEstudio.allowHDR = false; // sin HDR para conservar el fondo transparente
        camaraEstudio.allowMSAA = false;
        camaraEstudio.enabled = false;
        if (capaEstudio >= 0)
        {
            camaraEstudio.cullingMask = 1 << capaEstudio;
            // Que el resto de cámaras no vean el estudio.
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsInactive.Include))
                if (c != camaraEstudio) c.cullingMask &= ~(1 << capaEstudio);
        }

        for (int i = 0; i < tarjetas.Count; i++)
        {
            Tarjeta t = tarjetas[i];
            int col = i % Columnas, fila = i / Columnas;
            Vector3 centroCelda = new Vector3((col - 1f) * 1f, (0.5f - fila) * 0.75f, 0f);

            // Celda inclinada hacia la cámara y, dentro, un plato giratorio.
            Transform pivote = new GameObject("Vista_" + t.nombre).transform;
            pivote.SetParent(estudio, false);
            pivote.localPosition = centroCelda;
            pivote.localRotation = Quaternion.Euler(-18f, 0f, 0f);

            Transform giro = new GameObject("Giro").transform;
            giro.SetParent(pivote, false);

            t.modelo = giro;
            RellenarModelo(t);

            if (t.vista != null)
            {
                t.vista.texture = texturaEstudio;
                t.vista.uvRect = new Rect(col / 3f, (1 - fila) / 2f, 1f / 3f, 0.5f);
            }
        }
    }

    // Crea (o rehace) la copia holográfica de una tarjeta dentro de su plato giratorio.
    // El Torbellino se ve más grande cuanto mayor es su nivel (de 0,8 a 1,15 veces el tamaño de la celda).
    private void RellenarModelo(Tarjeta t)
    {
        if (t.modelo == null) return;
        for (int i = t.modelo.childCount - 1; i >= 0; i--)
            Destroy(t.modelo.GetChild(i).gameObject);

        GameObject copia = CrearModelo(t);
        if (copia == null) return;

        float tamano = 0.62f;
        if (t.principal == TiendaTrabajo.Articulo.Torbellino && tienda != null && tienda.herramientaTorbellino != null)
            tamano *= Mathf.Lerp(0.8f, 1.15f, (tienda.herramientaTorbellino.NivelCapacidad - 1) / 4f);

        Ajustar(copia.transform, t.modelo, tamano);
        AplicarCapa(copia, capaEstudio);
    }

    // Al subir de nivel el Torbellino, su holograma se rehace (un frame después, cuando el modelo
    // del juego ya ha cambiado de fase) y hace un "bloop".
    private bool rehacerTorbellino;
    private int framePeticion;
    private HerramientaTorbellino torbellinoEscuchado;

    private void EscucharTorbellino()
    {
        HerramientaTorbellino h = tienda != null ? tienda.herramientaTorbellino : null;
        if (h == torbellinoEscuchado) return;
        if (torbellinoEscuchado != null) torbellinoEscuchado.OnNivelCambiado -= AlCambiarNivelTorbellino;
        torbellinoEscuchado = h;
        if (h != null) h.OnNivelCambiado += AlCambiarNivelTorbellino;
    }

    private void AlCambiarNivelTorbellino(int nivel)
    {
        rehacerTorbellino = true;
        framePeticion = Time.frameCount;
    }

    private void LateUpdate()
    {
        EscucharTorbellino();
        if (!rehacerTorbellino || estudio == null) return;
        if (Time.frameCount <= framePeticion) return; // deja pasar un frame para que cambien las mallas
        rehacerTorbellino = false;

        foreach (Tarjeta t in tarjetas)
        {
            if (t.principal != TiendaTrabajo.Articulo.Torbellino) continue;
            RellenarModelo(t);
            if (t.modelo != null) t.modelo.localScale = Vector3.one * 1.25f;
        }
    }

    internal static int BuscarCapaLibre()
    {
        for (int i = 31; i >= 8; i--)
            if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
        return -1;
    }

    internal static void AplicarCapa(GameObject go, int capa)
    {
        if (capa < 0) return;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = capa;
    }

    private GameObject CrearModelo(Tarjeta t)
    {
        GameObject fuente = null;
        GestorEquipamiento equipo = tienda != null ? tienda.gestorEquipamiento : null;
        if (equipo == null) equipo = FindAnyObjectByType<GestorEquipamiento>();

        switch (t.principal)
        {
            // Se copia el modelo de la herramienta (no el objeto del script, que puede ser la cámara):
            // así da igual que esté guardada (modelo desactivado) y solo cuentan las piezas de su fase.
            case TiendaTrabajo.Articulo.Fusil:
                fuente = modeloFusil != null ? modeloFusil : (equipo != null && equipo.armaLanzadora != null
                    ? (equipo.armaLanzadora.modeloArma != null ? equipo.armaLanzadora.modeloArma : equipo.armaLanzadora.gameObject) : null);
                break;
            case TiendaTrabajo.Articulo.Torbellino:
                fuente = modeloTorbellino != null ? modeloTorbellino : (equipo != null && equipo.herramientaTorbellino != null
                    ? (equipo.herramientaTorbellino.modeloHerramienta != null ? equipo.herramientaTorbellino.modeloHerramienta : equipo.herramientaTorbellino.gameObject) : null);
                break;
            case TiendaTrabajo.Articulo.Iman: fuente = modeloIman; break;
            case TiendaTrabajo.Articulo.Martillo: fuente = modeloMartillo; break;
            case TiendaTrabajo.Articulo.Botas: fuente = modeloBotas; break;
            case TiendaTrabajo.Articulo.Jetpack: fuente = modeloJetpack; break;
            case TiendaTrabajo.Articulo.PulsoAire:
                fuente = modeloPulsoAire != null ? modeloPulsoAire : (equipo != null && equipo.herramientaPulsoAire != null
                    ? equipo.herramientaPulsoAire.modeloHerramienta : null);
                break;
        }

        GameObject copia = fuente != null ? CopiarMallas(fuente) : null;
        if (copia == null) copia = FormaProvisional(t.principal);
        return copia;
    }

    // Copia solo las mallas visibles (las de la fase actual); si no hay ninguna, todas.
    private GameObject CopiarMallas(GameObject fuente)
    {
        return CopiarMallas(fuente, true) ?? CopiarMallas(fuente, false);
    }

    // Copia solo las mallas (sin scripts ni colliders) y les pone el material holográfico.
    private GameObject CopiarMallas(GameObject fuente, bool soloVisibles)
    {
        GameObject raiz = new GameObject("Copia_" + fuente.name);
        Matrix4x4 aLocal = fuente.transform.worldToLocalMatrix;
        int piezas = 0;

        foreach (MeshFilter mf in fuente.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;
            if (soloVisibles && (!VisibleDentroDe(mf.transform, fuente.transform) || !mf.GetComponent<MeshRenderer>().enabled)) continue;
            Pieza(raiz.transform, mf.sharedMesh, aLocal * mf.transform.localToWorldMatrix);
            piezas++;
        }
        foreach (SkinnedMeshRenderer smr in fuente.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            if (soloVisibles && (!smr.enabled || !VisibleDentroDe(smr.transform, fuente.transform))) continue;
            Mesh horneada = new Mesh();
            smr.BakeMesh(horneada);
            Pieza(raiz.transform, horneada, aLocal * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one));
            piezas++;
        }

        if (piezas == 0)
        {
            Destroy(raiz);
            return null;
        }
        return raiz;
    }

    // Activo respecto a la raíz copiada (la raíz puede estar desactivada si la herramienta no está equipada).
    internal static bool VisibleDentroDe(Transform t, Transform raiz)
    {
        for (Transform actual = t; actual != null && actual != raiz; actual = actual.parent)
            if (!actual.gameObject.activeSelf) return false;
        return true;
    }

    private void Pieza(Transform padre, Mesh malla, Matrix4x4 m)
    {
        GameObject go = new GameObject("Pieza");
        go.transform.SetParent(padre, false);
        go.transform.localPosition = m.GetColumn(3);
        go.transform.localRotation = m.rotation;
        go.transform.localScale = m.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = materialHolo;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // Formas provisionales hechas con primitivas hasta que haya modelos.
    private GameObject FormaProvisional(TiendaTrabajo.Articulo articulo)
    {
        GameObject raiz = new GameObject("Provisional_" + articulo);
        switch (articulo)
        {
            case TiendaTrabajo.Articulo.Iman: // herradura
                Primitiva(raiz, PrimitiveType.Cube, new Vector3(-0.22f, 0.12f, 0f), new Vector3(0.16f, 0.5f, 0.16f));
                Primitiva(raiz, PrimitiveType.Cube, new Vector3(0.22f, 0.12f, 0f), new Vector3(0.16f, 0.5f, 0.16f));
                Primitiva(raiz, PrimitiveType.Cylinder, new Vector3(0f, -0.13f, 0f), new Vector3(0.6f, 0.08f, 0.16f), new Vector3(90f, 0f, 0f));
                Primitiva(raiz, PrimitiveType.Cube, new Vector3(-0.22f, 0.42f, 0f), new Vector3(0.17f, 0.12f, 0.17f));
                Primitiva(raiz, PrimitiveType.Cube, new Vector3(0.22f, 0.42f, 0f), new Vector3(0.17f, 0.12f, 0.17f));
                break;
            case TiendaTrabajo.Articulo.Martillo:
                Primitiva(raiz, PrimitiveType.Cylinder, new Vector3(0f, -0.1f, 0f), new Vector3(0.07f, 0.35f, 0.07f));
                Primitiva(raiz, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(0.45f, 0.17f, 0.17f));
                break;
            case TiendaTrabajo.Articulo.Botas:
                for (int lado = -1; lado <= 1; lado += 2)
                {
                    Primitiva(raiz, PrimitiveType.Cube, new Vector3(lado * 0.15f, 0.12f, 0f), new Vector3(0.2f, 0.38f, 0.2f));
                    Primitiva(raiz, PrimitiveType.Cube, new Vector3(lado * 0.15f, -0.1f, 0.1f), new Vector3(0.21f, 0.12f, 0.42f));
                }
                break;
            case TiendaTrabajo.Articulo.Jetpack:
                Primitiva(raiz, PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.48f, 0.16f));
                for (int lado = -1; lado <= 1; lado += 2)
                {
                    Primitiva(raiz, PrimitiveType.Capsule, new Vector3(lado * 0.22f, 0.02f, -0.06f), new Vector3(0.16f, 0.28f, 0.16f));
                    Primitiva(raiz, PrimitiveType.Cylinder, new Vector3(lado * 0.22f, -0.31f, -0.06f), new Vector3(0.1f, 0.05f, 0.1f));
                }
                break;
            case TiendaTrabajo.Articulo.PulsoAire: // cañón de aire con aro en la boca
                Primitiva(raiz, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.1f), new Vector3(0.17f, 0.3f, 0.17f), new Vector3(90f, 0f, 0f));
                Primitiva(raiz, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.42f), new Vector3(0.3f, 0.03f, 0.3f), new Vector3(90f, 0f, 0f));
                Primitiva(raiz, PrimitiveType.Sphere, new Vector3(0f, 0f, -0.25f), new Vector3(0.3f, 0.3f, 0.36f));
                Primitiva(raiz, PrimitiveType.Cube, new Vector3(0f, -0.2f, -0.12f), new Vector3(0.09f, 0.24f, 0.11f));
                break;
            default:
                Primitiva(raiz, PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.4f, new Vector3(20f, 30f, 0f));
                break;
        }
        return raiz;
    }

    private void Primitiva(GameObject padre, PrimitiveType tipo, Vector3 posicion, Vector3 escala, Vector3? rotacion = null)
    {
        GameObject p = GameObject.CreatePrimitive(tipo);
        Collider col = p.GetComponent<Collider>();
        if (col != null) Destroy(col);
        p.transform.SetParent(padre.transform, false);
        p.transform.localPosition = posicion;
        p.transform.localScale = escala;
        if (rotacion.HasValue) p.transform.localRotation = Quaternion.Euler(rotacion.Value);
        Renderer r = p.GetComponent<Renderer>();
        r.sharedMaterial = materialHolo;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Centra el modelo en su celda y lo escala para que quepa.
    internal static void Ajustar(Transform modelo, Transform pivote, float tamanoMaximo)
    {
        modelo.position = Vector3.zero;
        modelo.rotation = Quaternion.identity;
        modelo.localScale = Vector3.one;

        Renderer[] rs = modelo.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        float mayor = Mathf.Max(b.size.x, b.size.y, b.size.z);
        float escala = mayor > 0.0001f ? tamanoMaximo / mayor : 1f;

        GameObject centro = new GameObject("Centro");
        centro.transform.SetParent(pivote, false);
        modelo.SetParent(centro.transform, false);
        modelo.localPosition = -b.center;
        modelo.localRotation = Quaternion.identity;
        modelo.localScale = Vector3.one;
        centro.transform.localScale = Vector3.one * escala;
    }

    // =====================================================
    // EFECTOS EN LA PANTALLA DEL ATM
    // - Brillo de holograma (líneas y banda que sube) por encima de la cara, suave para que se siga viendo.
    // - Halo alrededor de la pantalla que late.
    // - Destellos en estrella que saltan de los bordes cuando estás cerca (y una ráfaga al abrir).
    // Todo cuelga del quad de la cara, así que sigue a la máquina.
    // =====================================================

    private const int MaxDestellos = 24;

    private void CrearEfectosPantalla()
    {
        if (materialHolo == null || pantallaCara == null || efectosPantallaRaiz != null) return;

        efectosPantallaRaiz = new GameObject("EfectosPantallaATM").transform;
        efectosPantallaRaiz.SetParent(pantallaCara, false);

        Vector3 centro = (esquinasPantalla[0] + esquinasPantalla[2]) * 0.5f;
        float tamLocal = Mathf.Max((esquinasPantalla[1] - esquinasPantalla[0]).magnitude, (esquinasPantalla[3] - esquinasPantalla[0]).magnitude);
        Vector3 delante = normalPantalla * tamLocal * 0.01f;
        float altoMundo = Mathf.Max(0.0001f, (pantallaCara.TransformPoint(esquinasPantalla[1]) - pantallaCara.TransformPoint(esquinasPantalla[0])).magnitude);

        // Brillo encima de la cara: el holograma con sus líneas, unas 16 a lo alto de la pantalla.
        Material matBrillo = new Material(materialHolo) { name = "BrilloPantallaATM" };
        matBrillo.SetFloat("_Plano", 0f);
        matBrillo.SetFloat("_Intensidad", 1.3f);
        matBrillo.SetFloat("_Banda", 0.7f);
        matBrillo.SetFloat("_Lineas", 16f / altoMundo);

        Mesh mBrillo = new Mesh { name = "BrilloPantallaATM" };
        mBrillo.vertices = new[] { esquinasPantalla[0] + delante, esquinasPantalla[1] + delante, esquinasPantalla[2] + delante, esquinasPantalla[3] + delante };
        mBrillo.normals = new[] { normalPantalla, normalPantalla, normalPantalla, normalPantalla };
        mBrillo.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        mBrillo.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mBrillo.RecalculateBounds();
        brilloPantalla = ObjetoEfecto("Brillo", mBrillo, matBrillo);

        // Halo: un marco que se difumina hacia fuera.
        materialPlano = new Material(materialHolo) { name = "PlanoPantallaATM" };
        materialPlano.SetFloat("_Plano", 1f);
        materialPlano.SetFloat("_Intensidad", 2f);

        Vector3[] v = new Vector3[8];
        Color[] c = new Color[8];
        for (int i = 0; i < 4; i++)
        {
            v[i] = esquinasPantalla[i] + delante * 0.5f;
            v[i + 4] = centro + (esquinasPantalla[i] - centro) * 1.16f + delante * 0.5f;
            c[i] = new Color(1f, 1f, 1f, 0.9f);
            c[i + 4] = new Color(1f, 1f, 1f, 0f);
        }
        List<int> tri = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            tri.AddRange(new[] { i, i + 4, j + 4, i, j + 4, j });
        }
        Mesh mHalo = new Mesh { name = "HaloPantallaATM" };
        mHalo.vertices = v;
        mHalo.colors = c;
        mHalo.SetTriangles(tri, 0);
        mHalo.normals = new[] { normalPantalla, normalPantalla, normalPantalla, normalPantalla, normalPantalla, normalPantalla, normalPantalla, normalPantalla };
        mHalo.RecalculateBounds();
        haloPantalla = ObjetoEfecto("Halo", mHalo, materialPlano);

        mallaDestello = MallaEstrella();
        raizDestellos = new GameObject("DestellosPantallaATM").transform;
        Alfa(brilloPantalla, 0f);
        Alfa(haloPantalla, 0f);
    }

    private Renderer ObjetoEfecto(string nombre, Mesh malla, Material material)
    {
        GameObject go = new GameObject(nombre);
        go.layer = pantallaCara.gameObject.layer;
        go.transform.SetParent(efectosPantallaRaiz, false);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    // Estrella de 4 puntas: centro opaco y puntas que se desvanecen.
    private static Mesh MallaEstrella()
    {
        const int puntas = 8;
        Vector3[] v = new Vector3[puntas + 1];
        Color[] c = new Color[puntas + 1];
        v[0] = Vector3.zero;
        c[0] = Color.white;
        for (int i = 0; i < puntas; i++)
        {
            float a = i * Mathf.PI * 2f / puntas;
            float r = i % 2 == 0 ? 0.5f : 0.09f;
            v[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
            c[i + 1] = new Color(1f, 1f, 1f, i % 2 == 0 ? 0f : 0.7f);
        }
        int[] tri = new int[puntas * 3];
        for (int i = 0; i < puntas; i++)
        {
            tri[i * 3] = 0;
            tri[i * 3 + 1] = i + 1;
            tri[i * 3 + 2] = (i + 1) % puntas + 1;
        }
        Mesh m = new Mesh { name = "Destello" };
        m.vertices = v;
        m.colors = c;
        m.triangles = tri;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private void ActualizarEfectosPantalla(float dt)
    {
        if (efectosPantallaRaiz == null) return;

        bool disponible = MesaTrabajo.TiendaDisponible;
        // Los destellos llaman la atención en toda la zona de la tienda; para abrir hay que acercarse más (MesaTrabajo).
        bool cerca = mesa != null && (mesa.JugadorEnZona || mesa.JugadorCerca);
        bool abierta = estado != Estado.Cerrada;

        float objetivo = abierta || (disponible && cerca) ? 1f : 0f;
        intensidadPantalla = Mathf.MoveTowards(intensidadPantalla, objetivo, dt * 3f);
        fogonazo = Mathf.MoveTowards(fogonazo, 0f, dt * 2.2f);

        float t = Time.unscaledTime;
        float parpadeo = fogonazo > 0.01f ? (Mathf.PerlinNoise(t * 35f, 3f) > 0.4f ? 1f : 0.3f) : 1f;
        float baseBrillo = abierta ? Mathf.Max(brilloPantallaCerca, 0.45f) : brilloPantallaCerca;
        Alfa(brilloPantalla, Mathf.Clamp01(baseBrillo * intensidadPantalla * (0.85f + 0.15f * Mathf.Sin(t * 5f)) + fogonazo * 0.9f * parpadeo));
        Alfa(haloPantalla, Mathf.Clamp01(intensidadPantalla * (0.35f + 0.25f * Mathf.Sin(t * 3.2f)) + fogonazo * 0.8f * parpadeo));

        // Destellos que llaman la atención mientras estás cerca (con el menú cerrado).
        if (disponible && cerca && !abierta && destellosPorSegundo > 0f)
        {
            acumuladorDestellos += dt * destellosPorSegundo * intensidadPantalla;
            while (acumuladorDestellos >= 1f)
            {
                acumuladorDestellos -= 1f;
                SoltarDestello(false);
            }
        }
        else
        {
            acumuladorDestellos = 0f;
        }

        Camera cam = Camera.main;
        foreach (Destello d in destellos)
        {
            if (!d.t.gameObject.activeSelf) continue;
            d.vida += dt;
            float x = d.vida / d.duracion;
            if (x >= 1f)
            {
                d.t.gameObject.SetActive(false);
                continue;
            }
            d.t.position += d.velocidad * dt;
            d.velocidad *= Mathf.Max(0f, 1f - dt * 1.5f);
            d.giro += d.velocidadGiro * dt;
            float tam = d.tamano * Mathf.Pow(Mathf.Sin(x * Mathf.PI), 0.7f) * (0.8f + 0.2f * Mathf.Sin(t * 30f + d.giro));
            d.t.localScale = Vector3.one * Mathf.Max(0.0001f, tam);
            if (cam != null) d.t.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, d.giro);
            Alfa(d.r, 1f - x * 0.4f);
        }
    }

    private void RafagaDestellos(int cantidad)
    {
        for (int i = 0; i < cantidad; i++) SoltarDestello(true);
    }

    private void SoltarDestello(bool rafaga)
    {
        if (efectosPantallaRaiz == null || pantallaCara == null || mallaDestello == null || raizDestellos == null) return;

        Destello d = destellos.Find(x => !x.t.gameObject.activeSelf);
        if (d == null)
        {
            if (destellos.Count >= MaxDestellos) return;
            GameObject go = new GameObject("Destello");
            go.layer = pantallaCara.gameObject.layer;
            go.transform.SetParent(raizDestellos, false);
            go.AddComponent<MeshFilter>().sharedMesh = mallaDestello;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = materialPlano;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            d = new Destello { t = go.transform, r = mr };
            destellos.Add(d);
        }

        Vector3 abajoIzq = pantallaCara.TransformPoint(esquinasPantalla[0]);
        Vector3 arriba = pantallaCara.TransformPoint(esquinasPantalla[1]) - abajoIzq;
        Vector3 derecha = pantallaCara.TransformPoint(esquinasPantalla[3]) - abajoIzq;
        Vector3 normalMundo = pantallaCara.TransformDirection(normalPantalla).normalized;
        float alto = arriba.magnitude;
        Vector3 centro = abajoIzq + (arriba + derecha) * 0.5f;

        // Un punto del borde de la pantalla, a veces un poco por fuera.
        float p = Random.value * 4f;
        Vector2 uv = p < 1f ? new Vector2(p, 0f) : p < 2f ? new Vector2(1f, p - 1f) : p < 3f ? new Vector2(3f - p, 1f) : new Vector2(0f, 4f - p);
        Vector2 fuera = uv - new Vector2(0.5f, 0.5f);
        uv += fuera.normalized * Random.Range(-0.04f, 0.22f);

        Vector3 pos = abajoIzq + derecha * uv.x + arriba * uv.y + normalMundo * alto * Random.Range(0.02f, 0.12f);
        Vector3 dir = (pos - centro).normalized;
        float fuerza = rafaga ? 2.2f : 1f;
        d.velocidad = (dir * Random.Range(0.15f, 0.45f) + normalMundo * Random.Range(0.1f, 0.35f)) * alto * fuerza;
        d.tamano = tamanoDestellos * alto * Random.Range(0.6f, 1.25f) * (rafaga ? 1.3f : 1f);
        d.duracion = Random.Range(0.45f, 0.95f);
        d.vida = 0f;
        d.giro = Random.Range(0f, 90f);
        d.velocidadGiro = Random.Range(-120f, 120f);
        d.t.position = pos;
        d.t.localScale = Vector3.one * 0.0001f;
        d.t.gameObject.SetActive(true);

        d.r.GetPropertyBlock(bloque);
        bloque.SetColor("_Color", Random.value < 0.7f ? colorHolograma : colorTexto);
        d.r.SetPropertyBlock(bloque);
    }

    // =====================================================
    // PROYECTOR DEL SUELO
    // =====================================================

    private void CrearProyector()
    {
        if (materialHolo == null) return;

        Vector3 punto = transform.position;
        Collider propio = GetComponent<Collider>();
        if (propio != null) punto = propio.bounds.center;

        RaycastHit hit;
        if (Physics.Raycast(punto + Vector3.up * 0.5f, Vector3.down, out hit, 20f, ~0, QueryTriggerInteraction.Ignore))
            punto = hit.point;
        else if (propio != null)
            punto = new Vector3(punto.x, propio.bounds.min.y, punto.z);

        proyector = new GameObject("ProyectorTiendaHolografica").transform;
        proyector.position = punto + desplazamientoProyector + Vector3.up * 0.01f;

        float r = radioProyector;

        // Base: disco oscuro.
        GameObject disco = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Collider colDisco = disco.GetComponent<Collider>();
        if (colDisco != null) Destroy(colDisco);
        disco.name = "Base";
        disco.transform.SetParent(proyector, false);
        disco.transform.localScale = new Vector3(r * 2f, 0.025f, r * 2f);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        if (lit != null)
        {
            Material mBase = new Material(lit);
            mBase.color = new Color(0.06f, 0.08f, 0.1f, 1f);
            disco.GetComponent<Renderer>().sharedMaterial = mBase;
        }

        Material plano = new Material(materialHolo);
        plano.SetFloat("_Plano", 1f);
        plano.SetFloat("_Intensidad", 2f);

        anillos = new Renderer[3];
        anillos[0] = ObjetoMalla("Anillo1", Corona(r * 0.55f, r * 0.68f, 64, 1f, 1f), plano, 0.04f);
        anillos[1] = ObjetoMalla("Anillo2", Corona(r * 0.8f, r * 0.86f, 64, 1f, 1f), plano, 0.04f);
        anillos[2] = ObjetoMalla("Anillo3", Corona(r * 0.95f, r * 1.0f, 64, 1f, 1f), plano, 0.04f);
        rayos = ObjetoMalla("Rayos", Rayos(r * 1.05f, r * 2.6f, 36), plano, 0.03f);
        haz = ObjetoMalla("Haz", Cono(r * 0.9f, r * 0.35f, 1.7f, 48), plano, 0.05f);
    }

    private Renderer ObjetoMalla(string nombre, Mesh malla, Material material, float altura)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(proyector, false);
        go.transform.localPosition = new Vector3(0f, altura, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return mr;
    }

    private void ActualizarProyector(float dt)
    {
        if (proyector == null) return;

        bool cerca = mesa != null && mesa.JugadorCerca;
        float objetivo = estado != Estado.Cerrada ? 1f : (cerca ? 0.55f : 0f);
        intensidadProyector = Mathf.MoveTowards(intensidadProyector, objetivo, dt * 2.5f);
        float t = Time.unscaledTime;

        for (int i = 0; i < anillos.Length; i++)
        {
            float pulso = 0.45f + 0.35f * Mathf.Sin(t * 2.2f - i * 0.9f);
            Alfa(anillos[i], Mathf.Clamp01(pulso + intensidadProyector * 0.5f));
            anillos[i].transform.localRotation = Quaternion.Euler(0f, t * (i % 2 == 0 ? 20f : -14f), 0f);
        }

        Alfa(rayos, intensidadProyector * (0.75f + 0.25f * Mathf.Sin(t * 5f)));
        rayos.transform.localRotation = Quaternion.Euler(0f, t * (8f + 30f * intensidadProyector), 0f);
        float escalaRayos = Mathf.Lerp(0.6f, 1f, intensidadProyector);
        rayos.transform.localScale = new Vector3(escalaRayos, 1f, escalaRayos);

        Alfa(haz, Mathf.Clamp01(intensidadProyector * 2f - 1f) * 0.5f);
    }

    private void Alfa(Renderer r, float a)
    {
        if (r == null) return;
        r.enabled = a > 0.003f;
        r.GetPropertyBlock(bloque);
        bloque.SetFloat("_Alpha", a);
        r.SetPropertyBlock(bloque);
    }

    // ----- mallas procedurales -----

    internal static Mesh Corona(float interior, float exterior, int segmentos, float alfaDentro, float alfaFuera)
    {
        Vector3[] v = new Vector3[segmentos * 2 + 2];
        Color[] c = new Color[v.Length];
        int[] tri = new int[segmentos * 6];
        for (int i = 0; i <= segmentos; i++)
        {
            float a = i * Mathf.PI * 2f / segmentos;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v[i * 2] = d * interior;
            v[i * 2 + 1] = d * exterior;
            c[i * 2] = new Color(1f, 1f, 1f, alfaDentro);
            c[i * 2 + 1] = new Color(1f, 1f, 1f, alfaFuera);
            if (i < segmentos)
            {
                int k = i * 6, b = i * 2;
                tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2;
                tri[k + 3] = b + 1; tri[k + 4] = b + 3; tri[k + 5] = b + 2;
            }
        }
        Mesh m = new Mesh { name = "Corona" };
        m.vertices = v; m.colors = c; m.triangles = tri;
        m.RecalculateNormals();
        return m;
    }

    // Rayos en abanico sobre el suelo: cuñas que se desvanecen hacia fuera.
    internal static Mesh Rayos(float interior, float exterior, int cantidad)
    {
        List<Vector3> v = new List<Vector3>();
        List<Color> c = new List<Color>();
        List<int> tri = new List<int>();
        float ancho = Mathf.PI * 2f / cantidad * 0.42f;
        for (int i = 0; i < cantidad; i++)
        {
            float a = i * Mathf.PI * 2f / cantidad;
            int b = v.Count;
            v.Add(new Vector3(Mathf.Cos(a - ancho * 0.5f), 0f, Mathf.Sin(a - ancho * 0.5f)) * interior);
            v.Add(new Vector3(Mathf.Cos(a + ancho * 0.5f), 0f, Mathf.Sin(a + ancho * 0.5f)) * interior);
            v.Add(new Vector3(Mathf.Cos(a - ancho), 0f, Mathf.Sin(a - ancho)) * exterior);
            v.Add(new Vector3(Mathf.Cos(a + ancho), 0f, Mathf.Sin(a + ancho)) * exterior);
            c.Add(new Color(1f, 1f, 1f, 0.9f)); c.Add(new Color(1f, 1f, 1f, 0.9f));
            c.Add(new Color(1f, 1f, 1f, 0f)); c.Add(new Color(1f, 1f, 1f, 0f));
            tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
        }
        Mesh m = new Mesh { name = "Rayos" };
        m.SetVertices(v); m.SetColors(c); m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        return m;
    }

    // Haz de luz: cono abierto que se desvanece hacia arriba.
    internal static Mesh Cono(float radioAbajo, float radioArriba, float alto, int segmentos)
    {
        Vector3[] v = new Vector3[(segmentos + 1) * 2];
        Color[] c = new Color[v.Length];
        int[] tri = new int[segmentos * 6];
        for (int i = 0; i <= segmentos; i++)
        {
            float a = i * Mathf.PI * 2f / segmentos;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v[i * 2] = d * radioAbajo;
            v[i * 2 + 1] = d * radioArriba + Vector3.up * alto;
            c[i * 2] = new Color(1f, 1f, 1f, 0.55f);
            c[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
            if (i < segmentos)
            {
                int k = i * 6, b = i * 2;
                tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2;
                tri[k + 3] = b + 1; tri[k + 4] = b + 3; tri[k + 5] = b + 2;
            }
        }
        Mesh m = new Mesh { name = "Haz" };
        m.vertices = v; m.colors = c; m.triangles = tri;
        m.RecalculateNormals();
        return m;
    }
}
