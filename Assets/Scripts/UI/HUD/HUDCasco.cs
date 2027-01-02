using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// HUD del casco del astronauta: un holograma proyectado en el visor.
///
///  - Dos barras laterales con una muesca en el centro (como el boceto del HUD).
///  - Barra derecha: en el hueco de la muesca, las monedas que llevas (con un pequeño "+N" al ganar).
///  - Barra izquierda: simétrica. Con "Mostrar Inventario" se abre un hueco con el holograma 3D de lo que
///    tienes en la mano (fusil, moneda, torbellino, martillo o piedra) y su nombre.
///  - Abajo a la derecha: los controles de la herramienta que llevas y, debajo, con qué tecla se equipa cada una.
///
/// Todo se dibuja en una textura y se pone en pantalla con el shader "PiedrasIncr/HUDCasco": pecera suave,
/// aberración cromática leve, líneas de escaneo, una banda de luz y, hacia los bordes, desenfoque y transparencia.
/// Colores y fuente: los del TemaUINeon (lavanda), como los diálogos de Botro.
///
/// Se oculta durante la intro y con los menús abiertos (tiendas, pausa). Otros scripts pueden ocultarlo con
/// HUDCasco.Ocultar(this) / HUDCasco.Mostrar(this).
/// No hay que montar nada: se crea solo en las escenas de juego (las que tienen GestorEquipamiento o Cartera).
/// Para ajustarlo, añadid un HUDCasco a cualquier objeto de la escena y se usará ese en vez del automático.
/// </summary>
[DisallowMultipleComponent]
public class HUDCasco : MonoBehaviour
{
    [Header("Cuándo se ve")]
    [Tooltip("Se oculta con las tiendas y menús abiertos (y con el juego en pausa).")]
    public bool ocultarEnMenus = true;
    [Tooltip("No aparece hasta que termina la intro (cuando el jugador toma el control).")]
    public bool esperarFinIntro = true;
    [Tooltip("Velocidad de aparición / desaparición.")]
    [Min(0.1f)] public float velocidadFundido = 4f;
    [Range(0f, 1f)] public float opacidad = 0.92f;

    [Header("Tamaño")]
    [Tooltip("Tamaño de todo el HUD (líneas, iconos, textos y márgenes). 1 = el original.")]
    [Range(0.5f, 2.5f)] public float escalaHUD = 1.3f;

    [Header("Forma de las barras (unidades a 1080p)")]
    [Tooltip("Distancia de las barras al borde de la pantalla.")]
    public float margenLateral = 38f;
    [Tooltip("Cuánto entra la muesca del centro hacia dentro.")]
    public float profundidadMuesca = 64f;
    [Tooltip("Alto de las barras (fracción de media pantalla: 0,82 = casi de arriba abajo).")]
    [Range(0.3f, 0.97f)] public float altoBarras = 0.9f;
    [Tooltip("Dónde empieza la diagonal de la muesca (fracción de media pantalla).")]
    [Range(0.1f, 0.8f)] public float muescaExterior = 0.36f;
    [Tooltip("Dónde termina la diagonal, ya en el tramo interior (fracción de media pantalla).")]
    [Range(0.05f, 0.6f)] public float muescaInterior = 0.19f;
    public float grosorLinea = 2.8f;
    [Tooltip("Ancho del resplandor alrededor de las líneas.")]
    public float halo = 8f;

    [Header("Monedas (barra derecha)")]
    public float tamanoTextoMonedas = 54f;
    [Tooltip("Color propio de las monedas, distinto del lavanda del resto del HUD para que destaquen.")]
    public Color colorMonedas = new Color(1f, 0.78f, 0.16f, 1f);
    [Tooltip("Color del destello al ganar monedas (y del \"+N\").")]
    public Color colorDestelloMonedas = new Color(1f, 0.97f, 0.72f, 1f);
    [Tooltip("Placa oscura detrás del número para que se lea sobre cualquier fondo.")]
    public bool placaMonedas = true;
    [Tooltip("Contorno oscuro de los números (0 = sin contorno).")]
    [Range(0f, 0.5f)] public float contornoMonedas = 0.22f;
    [Tooltip("Oculta el texto 'Monedas: X' que ya había en pantalla (ContadorMonedasUI).")]
    public bool ocultarContadorAntiguo = true;

    [Header("Inventario (barra izquierda)")]
    [Tooltip("Abre un hueco en la barra izquierda con el holograma 3D de lo que llevas en la mano.")]
    public bool mostrarInventario = false;
    public float tamanoHueco = 104f;
    [Tooltip("Opcional: imagen para cuando llevas las manos vacías (p. ej. Assets/HUD/Mano.png). Vacío = solo el texto.")]
    public Texture iconoManosVacias;
    [Tooltip("Grados por segundo que gira el holograma del hueco.")]
    public float velocidadGiroModelo = 45f;

    [Header("Controles (abajo a la derecha)")]
    public bool mostrarControles = true;
    [Tooltip("Debajo de los controles, con qué tecla se equipa (o se guarda) cada herramienta.")]
    public bool mostrarTeclasEquipar = true;
    public float tamanoTextoControles = 21f;
    [Tooltip("Los controles solo se ven mientras se mantiene la tecla del escáner (la misma que enseña el desgaste de las piedras, " +
             "la de AimAssistVisual). Desactivado = siempre a la vista.")]
    public bool soloAlMantenerEscaner = true;
    [Tooltip("Tecla que se usa si en la escena no hay AimAssistVisual.")]
    public KeyCode teclaMostrarControles = KeyCode.E;

    [Header("Objetivos (arriba a la izquierda)")]
    [Tooltip("Lista de objetivos activos de ObjetivosDemo, junto a la barra izquierda.")]
    public bool mostrarObjetivos = true;
    public float tamanoTextoObjetivos = 19f;

    [Header("Avisos (arriba, en el centro)")]
    [Tooltip("Segundos que se ve cada aviso (objetivo cumplido, versión completa...).")]
    [Min(0.5f)] public float duracionAviso = 3.5f;
    public float tamanoTextoAviso = 30f;

    [Header("Efecto holograma del casco")]
    [Tooltip("Efecto pecera (distorsión del visor). 0 = plano.")]
    [Range(0f, 0.3f)] public float pecera = 0.06f;
    [Tooltip("Separación de colores en los bordes (solo en la zona que se difumina).")]
    [Range(0f, 0.02f)] public float aberracion = 0.0015f;
    [Tooltip("Desde dónde empieza a difuminarse hacia el borde (0 = centro, 1 = borde).")]
    [Range(0f, 1.5f)] public float inicioDifuminado = 0.72f;
    [Tooltip("Opacidad que queda en el mismo borde.")]
    [Range(0f, 1f)] public float alfaEnBorde = 0.45f;
    [Tooltip("Desenfoque en el borde (píxeles). 0 = nada: las letras se leen nítidas (el borde solo se vuelve más transparente).")]
    [Range(0f, 6f)] public float desenfoqueBorde = 0f;
    [Tooltip("Halo borroso alrededor de las letras (el del TemaUINeon). Desactivado = letras nítidas.")]
    public bool haloEnLetras = false;
    [Range(0f, 0.5f)] public float lineas = 0.12f;
    [Range(0f, 1f)] public float banda = 0.2f;
    [Tooltip("Pequeños cortes de señal de vez en cuando (0 = nunca).")]
    [Min(0f)] public float cortesPorMinuto = 2f;

    // ---------------------------------------------------------------- Ocultar desde otros scripts

    private static readonly HashSet<object> ocultadores = new HashSet<object>();

    /// <summary>Oculta el HUD hasta que el mismo 'quien' llame a Mostrar.</summary>
    public static void Ocultar(object quien) { if (quien != null) ocultadores.Add(quien); }
    public static void Mostrar(object quien) { if (quien != null) ocultadores.Remove(quien); }

    public static HUDCasco Instancia { get; private set; }

    private struct AvisoPendiente
    {
        public string titulo;
        public string detalle;
        public bool celebrar; // objetivo cumplido: sonido y destello
    }

    private static readonly Queue<AvisoPendiente> avisos = new Queue<AvisoPendiente>();

    /// <summary>Aviso que aparece arriba en el centro y se desvanece (p. ej. "OBJETIVO CUMPLIDO" + la recompensa).</summary>
    public static void Aviso(string titulo, string detalle = null)
    {
        Aviso(titulo, detalle, false);
    }

    /// <summary>Igual, y con 'celebrar' suena un acorde y el aviso destella (objetivo cumplido).</summary>
    public static void Aviso(string titulo, string detalle, bool celebrar)
    {
        if (avisos.Count >= 6) avisos.Dequeue(); // que no se acumulen sin fin
        avisos.Enqueue(new AvisoPendiente { titulo = titulo, detalle = detalle, celebrar = celebrar });
    }

    [Header("Sonido al cumplir un objetivo")]
    [Tooltip("Vacío = un acorde corto generado.")]
    public AudioClip sonidoObjetivo;
    [Range(0f, 1f)] public float volumenObjetivo = 0.45f;

    private AudioSource fuenteAvisos;
    private static AudioClip acordeGenerado;
    private float destelloAviso;

    private void SonarObjetivo()
    {
        if (fuenteAvisos == null)
        {
            fuenteAvisos = gameObject.AddComponent<AudioSource>();
            fuenteAvisos.playOnAwake = false;
            fuenteAvisos.spatialBlend = 0f;
            fuenteAvisos.ignoreListenerPause = true;
        }
        AudioClip clip = sonidoObjetivo != null ? sonidoObjetivo : AcordeObjetivo();
        if (clip != null) fuenteAvisos.PlayOneShot(clip, volumenObjetivo);
    }

    // Tres notas que suben (do-mi-sol), con un poco de brillo de sintetizador.
    private static AudioClip AcordeObjetivo()
    {
        if (acordeGenerado != null) return acordeGenerado;
        const int frecuencia = 44100;
        float[] notas = { 523.25f, 659.25f, 783.99f, 1046.5f };
        float paso = 0.075f, duracionNota = 0.45f;
        int muestras = Mathf.CeilToInt((paso * (notas.Length - 1) + duracionNota) * frecuencia);
        float[] datos = new float[muestras];
        for (int n = 0; n < notas.Length; n++)
        {
            int inicio = Mathf.RoundToInt(n * paso * frecuencia);
            int largo = Mathf.RoundToInt(duracionNota * frecuencia);
            for (int i = 0; i < largo && inicio + i < muestras; i++)
            {
                float t = i / (float)frecuencia;
                float envolvente = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t * 7f);
                float onda = Mathf.Sin(2f * Mathf.PI * notas[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notas[n] * t);
                datos[inicio + i] += onda * envolvente * 0.22f;
            }
        }
        acordeGenerado = AudioClip.Create("AcordeObjetivo", muestras, 1, frecuencia, false);
        acordeGenerado.SetData(datos, 0);
        return acordeGenerado;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        ocultadores.Clear();
        avisos.Clear();
        Instancia = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Arrancar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        CrearSiHaceFalta();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo) => CrearSiHaceFalta();

    private static void CrearSiHaceFalta()
    {
        if (FindAnyObjectByType<HUDCasco>(FindObjectsInactive.Include) != null) return;
        // Solo en escenas de juego (el menú principal no tiene jugador).
        if (FindAnyObjectByType<GestorEquipamiento>() == null && FindAnyObjectByType<Cartera>() == null) return;
        new GameObject("HUDCasco").AddComponent<HUDCasco>();
    }

    // ---------------------------------------------------------------- Estado

    private TemaUINeon tema;
    private int capa = 5;

    // Dibujo del HUD en textura y su composición en pantalla.
    private Camera camaraHUD;
    private RenderTexture texturaHUD;
    private RectTransform raizHUD;
    private CanvasScaler escalador;
    private float escalaAnterior = -1f;
    private float textoMonedasAnterior = -1f;
    private Canvas lienzoPantalla;
    private RawImage imagenPantalla;
    private Material materialPantalla;

    // Contenido.
    private TrazosHUD barras;
    private RectTransform grupoMonedas;
    private TextMeshProUGUI textoMonedas;
    private TextMeshProUGUI textoGanancia;
    private TrazosHUD iconoMoneda;
    private TrazosHUD placaFondoMonedas;
    private float anchoPlacaMonedas = -1f;
    private RectTransform grupoControles;
    private readonly List<GameObject> filasControles = new List<GameObject>();
    private int firmaControles = int.MinValue;
    private CanvasGroup grupoControlesAlfa;
    private float alfaControles;

    // Objetivos.
    private RectTransform grupoObjetivos;
    private readonly List<GameObject> filasObjetivos = new List<GameObject>();
    private readonly List<ObjetivosDemo.Objetivo> objetivosActivos = new List<ObjetivosDemo.Objetivo>();
    private string firmaObjetivos = "";
    private float siguienteObjetivos;

    // Avisos.
    private RectTransform grupoAviso;
    private TextMeshProUGUI tituloAviso;
    private TextMeshProUGUI detalleAviso;
    private float tiempoAviso = -1f;

    // Inventario.
    private RectTransform hueco;
    private RawImage vistaModelo;
    private RawImage imagenManos;
    private TextMeshProUGUI nombreEnMano;
    private Transform estudio;
    private Camera camaraEstudio;
    private RenderTexture texturaEstudio;
    private Transform giroModelo;
    private Material materialHolo;
    private int firmaModelo = int.MinValue;

    // Referencias del juego.
    private Cartera cartera;
    private GestorEquipamiento equipo;
    private AgarreLanzamiento agarre;
    private CambioCamaraIntro intro;
    private float siguienteBusqueda;

    // Animación.
    private float alfa;
    private bool encendidoHecho;
    private float glitch;
    private Color colorTituloAviso = new Color(0f, 0f, 0f, 0f);
    private float siguienteCorte;
    private int monedasReales;
    private float monedasMostradas;
    private float pulsoMonedas;
    private float tiempoGanancia = -10f;
    private Vector2 tamanoAnterior;
    private float textoControlesAnterior = -1f;
    private bool inventarioAnterior;

    private static readonly int IdCurvatura = Shader.PropertyToID("_Curvatura");
    private static readonly int IdAberracion = Shader.PropertyToID("_Aberracion");
    private static readonly int IdInicioBorde = Shader.PropertyToID("_InicioBorde");
    private static readonly int IdAlfaBorde = Shader.PropertyToID("_AlfaBorde");
    private static readonly int IdDesenfoque = Shader.PropertyToID("_Desenfoque");
    private static readonly int IdLineas = Shader.PropertyToID("_Lineas");
    private static readonly int IdBanda = Shader.PropertyToID("_Banda");
    private static readonly int IdParpadeo = Shader.PropertyToID("_Parpadeo");
    private static readonly int IdGlitch = Shader.PropertyToID("_Glitch");

    // =====================================================
    // CICLO DE VIDA
    // =====================================================

    private void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Destroy(this);
            return;
        }
        Instancia = this;
    }

    private void Start()
    {
        tema = TemaUINeon.Actual;
        capa = BuscarCapa();

        BuscarReferencias();
        ConstruirRender();
        ConstruirContenido();
        if (ocultarContadorAntiguo) OcultarContadorAntiguo();

        siguienteCorte = Time.unscaledTime + Random.Range(15f, 40f);
    }

    private void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
        if (cartera != null) cartera.OnMonedasCambiadas -= AlCambiarMonedas;
        if (texturaHUD != null) texturaHUD.Release();
        if (texturaEstudio != null) texturaEstudio.Release();
        if (estudio != null) Destroy(estudio.gameObject);
        if (materialPantalla != null) Destroy(materialPantalla);
        if (materialHolo != null) Destroy(materialHolo);
    }

    private void Update()
    {
        if (raizHUD == null) return;
        float dt = Time.unscaledDeltaTime;

        if (Time.unscaledTime >= siguienteBusqueda) BuscarReferencias();

        // ¿Se ve?
        bool introLista = !esperarFinIntro || intro == null || !intro.isActiveAndEnabled || intro.OmitirIntro || CambioCamaraIntro.IntroTerminada;
        bool enMenu = ocultarEnMenus && (MenuTienda.HayMenuAbierto || Time.timeScale <= 0f);
        bool visible = introLista && !enMenu && ocultadores.Count == 0;

        float antes = alfa;
        alfa = Mathf.MoveTowards(alfa, visible ? 1f : 0f, dt * velocidadFundido);
        if (antes <= 0f && alfa > 0f)
        {
            glitch = encendidoHecho ? 0.45f : 1f; // se "enciende" el casco (la primera vez, más fuerte)
            encendidoHecho = true;
        }

        bool dibujar = alfa > 0.001f;
        if (lienzoPantalla.enabled != dibujar) lienzoPantalla.enabled = dibujar;
        if (camaraHUD.enabled != dibujar) camaraHUD.enabled = dibujar;
        if (!dibujar)
        {
            if (camaraEstudio != null) camaraEstudio.enabled = false;
            return;
        }

        CrearTexturaHUD();
        ActualizarDisposicion();
        ActualizarMonedas(dt);
        ActualizarInventario(dt);
        ActualizarControles();
        ActualizarObjetivos();
        ActualizarAviso(dt);
        ActualizarEfecto(dt);
    }

    // =====================================================
    // REFERENCIAS
    // =====================================================

    private void BuscarReferencias()
    {
        siguienteBusqueda = Time.unscaledTime + 1f;

        if (equipo == null) equipo = FindAnyObjectByType<GestorEquipamiento>();
        if (agarre == null) agarre = equipo != null && equipo.agarreLanzamiento != null ? equipo.agarreLanzamiento : FindAnyObjectByType<AgarreLanzamiento>();
        if (intro == null) intro = FindAnyObjectByType<CambioCamaraIntro>();

        if (cartera == null)
        {
            cartera = FindAnyObjectByType<Cartera>();
            if (cartera != null)
            {
                cartera.OnMonedasCambiadas += AlCambiarMonedas;
                monedasReales = cartera.Monedas;
                monedasMostradas = monedasReales;
            }
        }
    }

    private void OcultarContadorAntiguo()
    {
        foreach (ContadorMonedasUI viejo in FindObjectsByType<ContadorMonedasUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (TMP_Text t in viejo.GetComponentsInChildren<TMP_Text>(true))
                t.enabled = false;
    }

    // Una capa libre para la cámara del HUD y su estudio 3D (distinta de la del estudio de la tienda).
    private static int BuscarCapa()
    {
        int deLaTienda = TiendaHolografica.BuscarCapaLibre();
        for (int i = 31; i >= 8; i--)
            if (i != deLaTienda && string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
        return deLaTienda >= 0 ? deLaTienda : 5;
    }

    // =====================================================
    // RENDER: el HUD se dibuja en una textura y se pone en pantalla con el shader del casco
    // =====================================================

    private void ConstruirRender()
    {
        transform.position = new Vector3(0f, -7000f, 0f);

        GameObject goCamara = new GameObject("CamaraHUD");
        goCamara.transform.SetParent(transform, false);
        camaraHUD = goCamara.AddComponent<Camera>();
        camaraHUD.orthographic = true;
        camaraHUD.orthographicSize = 1f;
        camaraHUD.nearClipPlane = 0.1f;
        camaraHUD.farClipPlane = 10f;
        camaraHUD.clearFlags = CameraClearFlags.SolidColor;
        camaraHUD.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camaraHUD.cullingMask = 1 << capa;
        camaraHUD.allowHDR = false; // sin HDR para conservar el fondo transparente
        camaraHUD.allowMSAA = false;
        camaraHUD.depth = -100f;
        camaraHUD.enabled = false;

        // Que las cámaras del juego no vean la capa del HUD.
        if (capa != 5)
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c != camaraHUD) c.cullingMask &= ~(1 << capa);

        // Lienzo donde se dibuja el HUD (lo ve solo la cámara del HUD).
        GameObject goLienzo = new GameObject("LienzoHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        goLienzo.layer = capa;
        goLienzo.transform.SetParent(transform, false);
        Canvas lienzo = goLienzo.GetComponent<Canvas>();
        lienzo.renderMode = RenderMode.ScreenSpaceCamera;
        lienzo.worldCamera = camaraHUD;
        lienzo.planeDistance = 1f;
        escalador = goLienzo.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f) / Mathf.Max(0.1f, escalaHUD);
        escalador.matchWidthOrHeight = 0.5f;
        raizHUD = (RectTransform)goLienzo.transform;

        // Lienzo de pantalla que enseña esa textura con el efecto del casco (debajo de los menús).
        GameObject goPantalla = new GameObject("LienzoPantallaHUD", typeof(RectTransform), typeof(Canvas));
        goPantalla.transform.SetParent(transform, false);
        lienzoPantalla = goPantalla.GetComponent<Canvas>();
        lienzoPantalla.renderMode = RenderMode.ScreenSpaceOverlay;
        lienzoPantalla.sortingOrder = -50;
        lienzoPantalla.enabled = false;

        GameObject goImagen = new GameObject("VisorCasco", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        goImagen.transform.SetParent(goPantalla.transform, false);
        Estirar((RectTransform)goImagen.transform);
        imagenPantalla = goImagen.GetComponent<RawImage>();
        imagenPantalla.raycastTarget = false;

        Shader shader = Shader.Find("PiedrasIncr/HUDCasco");
        if (shader != null) materialPantalla = new Material(shader) { name = "HUDCasco (instancia)" };
        else Debug.LogWarning("HUDCasco: no encuentro el shader 'PiedrasIncr/HUDCasco' (Resources/HUDCasco.shader). El HUD se ve sin efecto de casco.", this);
        imagenPantalla.material = materialPantalla;

        CrearTexturaHUD();
    }

    private void CrearTexturaHUD()
    {
        int ancho = Mathf.Max(64, Screen.width), alto = Mathf.Max(64, Screen.height);
        if (texturaHUD != null && texturaHUD.width == ancho && texturaHUD.height == alto) return;

        if (texturaHUD != null)
        {
            camaraHUD.targetTexture = null;
            texturaHUD.Release();
            Destroy(texturaHUD);
        }
        texturaHUD = new RenderTexture(ancho, alto, 16, RenderTextureFormat.ARGB32) { name = "HUDCasco" };
        texturaHUD.Create();
        camaraHUD.targetTexture = texturaHUD;
        imagenPantalla.texture = texturaHUD;
    }

    private void ActualizarEfecto(float dt)
    {
        Shader.SetGlobalFloat("_HoloTiempo", Time.unscaledTime);

        // Cortes de señal de vez en cuando.
        if (cortesPorMinuto > 0f && Time.unscaledTime >= siguienteCorte)
        {
            glitch = Mathf.Max(glitch, Random.Range(0.35f, 0.7f));
            siguienteCorte = Time.unscaledTime + 60f / cortesPorMinuto * Random.Range(0.5f, 1.5f);
        }
        glitch = Mathf.MoveTowards(glitch, 0f, dt * 2.5f);
        float parpadeo = glitch > 0.01f ? (Mathf.PerlinNoise(Time.unscaledTime * 30f, 7f) > 0.55f ? 0.6f * glitch : 0f) : 0f;

        imagenPantalla.color = new Color(1f, 1f, 1f, alfa * opacidad);
        if (materialPantalla == null) return;
        materialPantalla.SetFloat(IdCurvatura, pecera);
        materialPantalla.SetFloat(IdAberracion, aberracion);
        materialPantalla.SetFloat(IdInicioBorde, inicioDifuminado);
        materialPantalla.SetFloat(IdAlfaBorde, alfaEnBorde);
        materialPantalla.SetFloat(IdDesenfoque, desenfoqueBorde);
        materialPantalla.SetFloat(IdLineas, lineas);
        materialPantalla.SetFloat(IdBanda, banda);
        materialPantalla.SetFloat(IdParpadeo, parpadeo);
        materialPantalla.SetFloat(IdGlitch, glitch);
    }

    // =====================================================
    // CONTENIDO
    // =====================================================

    private void ConstruirContenido()
    {
        barras = Nuevo<TrazosHUD>("Barras", raizHUD);
        Estirar(barras.rectTransform);

        // Monedas.
        grupoMonedas = Nuevo("Monedas", raizHUD);
        Colocar(grupoMonedas, Vector2.zero, new Vector2(10f, 10f), new Vector2(0.5f, 0.5f));

        // Placa oscura detrás (va primero para quedar por debajo del icono y del número).
        placaFondoMonedas = Nuevo<TrazosHUD>("Placa", grupoMonedas);
        Colocar(placaFondoMonedas.rectTransform, Vector2.zero, new Vector2(10f, 10f), new Vector2(0.5f, 0.5f));

        iconoMoneda = Nuevo<TrazosHUD>("IconoMoneda", grupoMonedas);
        Colocar(iconoMoneda.rectTransform, Vector2.zero, new Vector2(44f, 44f), new Vector2(0.5f, 0.5f));
        DibujarMoneda(iconoMoneda, 17f);

        textoMonedas = Texto("Cantidad", grupoMonedas, tamanoTextoMonedas, TextAlignmentOptions.Right);
        Colocar(textoMonedas.rectTransform, new Vector2(-34f, 0f), new Vector2(300f, 70f), new Vector2(1f, 0.5f));
        textoMonedas.color = colorMonedas;
        textoMonedas.fontStyle |= FontStyles.Bold;
        textoMonedas.text = monedasReales.ToString();
        AplicarContorno(textoMonedas);

        textoGanancia = Texto("Ganancia", grupoMonedas, tamanoTextoMonedas * 0.6f, TextAlignmentOptions.Right);
        Colocar(textoGanancia.rectTransform, new Vector2(-34f, 48f), new Vector2(220f, 40f), new Vector2(1f, 0.5f));
        textoGanancia.color = ConAlfa(colorDestelloMonedas, 0f);
        textoGanancia.fontStyle |= FontStyles.Bold;
        textoGanancia.text = "";
        AplicarContorno(textoGanancia);

        // Controles.
        grupoControles = Nuevo("Controles", raizHUD);
        Colocar(grupoControles, Vector2.zero, new Vector2(10f, 10f), new Vector2(1f, 0f));
        grupoControlesAlfa = grupoControles.gameObject.AddComponent<CanvasGroup>();
        grupoControlesAlfa.alpha = 0f;

        // Objetivos (arriba a la izquierda, junto a la barra).
        grupoObjetivos = Nuevo("Objetivos", raizHUD);
        Colocar(grupoObjetivos, Vector2.zero, new Vector2(10f, 10f), new Vector2(0f, 1f));

        // Aviso (arriba en el centro).
        grupoAviso = Nuevo("Aviso", raizHUD);
        Colocar(grupoAviso, Vector2.zero, new Vector2(900f, 100f), new Vector2(0.5f, 0.5f));
        grupoAviso.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
        tituloAviso = Texto("Titulo", grupoAviso, tamanoTextoAviso * 0.6f, TextAlignmentOptions.Center);
        Colocar(tituloAviso.rectTransform, new Vector2(0f, 22f), new Vector2(900f, 30f), new Vector2(0.5f, 0.5f));
        tituloAviso.color = tema.colorNeonAlto;
        detalleAviso = Texto("Detalle", grupoAviso, tamanoTextoAviso, TextAlignmentOptions.Center);
        Colocar(detalleAviso.rectTransform, new Vector2(0f, -14f), new Vector2(900f, 44f), new Vector2(0.5f, 0.5f));

        // Inventario (hueco de la barra izquierda).
        hueco = Nuevo("Inventario", raizHUD);
        Colocar(hueco, Vector2.zero, new Vector2(tamanoHueco, tamanoHueco), new Vector2(0.5f, 0.5f));

        TrazosHUD marco = Nuevo<TrazosHUD>("Marco", hueco);
        Estirar(marco.rectTransform);
        DibujarMarcoHueco(marco, tamanoHueco);

        vistaModelo = Nuevo<RawImage>("Holograma", hueco);
        Colocar(vistaModelo.rectTransform, Vector2.zero, Vector2.one * tamanoHueco * 0.9f, new Vector2(0.5f, 0.5f));
        vistaModelo.raycastTarget = false;

        imagenManos = Nuevo<RawImage>("Manos", hueco);
        Colocar(imagenManos.rectTransform, Vector2.zero, Vector2.one * tamanoHueco * 0.62f, new Vector2(0.5f, 0.5f));
        imagenManos.raycastTarget = false;
        imagenManos.color = ConAlfa(tema.colorNeonAlto, 0.85f);

        nombreEnMano = Texto("Nombre", hueco, 19f, TextAlignmentOptions.Left);
        Colocar(nombreEnMano.rectTransform, new Vector2(tamanoHueco * 0.5f + 12f, 0f), new Vector2(220f, 24f), new Vector2(0f, 0.5f));
        nombreEnMano.color = ConAlfa(tema.colorNeon, 0.8f);

        hueco.gameObject.SetActive(false);
    }

    // Recoloca todo cuando cambia el tamaño de la pantalla o se enciende/apaga el inventario.
    private void ActualizarDisposicion()
    {
        // Tamaño del HUD y de los textos (se puede cambiar jugando desde el Inspector).
        if (!Mathf.Approximately(escalaHUD, escalaAnterior))
        {
            escalaAnterior = escalaHUD;
            escalador.referenceResolution = new Vector2(1920f, 1080f) / Mathf.Max(0.1f, escalaHUD);
            return; // el lienzo se reajusta en el siguiente frame
        }
        if (!Mathf.Approximately(tamanoTextoMonedas, textoMonedasAnterior))
        {
            textoMonedasAnterior = tamanoTextoMonedas;
            textoMonedas.fontSize = tamanoTextoMonedas;
            textoGanancia.fontSize = tamanoTextoMonedas * 0.6f;
            anchoPlacaMonedas = -1f;
            tamanoAnterior = Vector2.zero; // rehacer el corte de la barra con el nuevo tamaño
        }

        Vector2 tam = raizHUD.rect.size;
        if (tam == tamanoAnterior && mostrarInventario == inventarioAnterior && tamanoTextoControles == textoControlesAnterior) return;
        textoControlesAnterior = tamanoTextoControles;
        tamanoAnterior = tam;
        inventarioAnterior = mostrarInventario;

        float w = tam.x * 0.5f, h = tam.y * 0.5f;
        float xExt = w - margenLateral;
        float xInt = xExt - profundidadMuesca;
        float yArriba = h * altoBarras;
        float yA = h * muescaExterior;
        float yB = Mathf.Min(h * muescaInterior, yA - 4f);

        Color linea = ConAlfa(tema.colorNeonAlto, 0.9f);
        barras.Limpiar();

        // Derecha: el tramo interior se corta para dejar sitio a las monedas.
        float corteMonedas = Mathf.Max(30f, AltoPlacaMonedas() + 6f);
        DibujarBarra(+1f, xExt, xInt, yArriba, yA, yB, corteMonedas, linea);

        // Izquierda: simétrica; con inventario, el corte deja sitio al hueco.
        float corteInventario = mostrarInventario ? tamanoHueco * 0.5f + 10f : 0f;
        DibujarBarra(-1f, xExt, xInt, yArriba, yA, yB, corteInventario, linea);

        grupoMonedas.anchoredPosition = new Vector2(xInt, 0f);
        hueco.anchoredPosition = new Vector2(-xInt, 0f);
        hueco.gameObject.SetActive(mostrarInventario);

        grupoControles.anchoredPosition = new Vector2(xExt - 34f, -yArriba + 4f);
        firmaControles = int.MinValue; // re-maquetar las filas
        grupoObjetivos.anchoredPosition = new Vector2(-xExt + 30f, yArriba - 2f);
        firmaObjetivos = "";
        grupoAviso.anchoredPosition = new Vector2(0f, h * 0.62f);
    }

    // Una barra: arriba, diagonal hacia dentro, tramo interior (con un corte opcional en el centro),
    // diagonal hacia fuera y abajo. 'lado' = +1 derecha, -1 izquierda.
    private void DibujarBarra(float lado, float xExt, float xInt, float yArriba, float yA, float yB, float corte, Color c)
    {
        float e = lado * xExt, i = lado * xInt;
        float remate = 14f * -lado; // pequeño remate horizontal en los extremos, hacia el centro

        if (corte > 0f && corte < yB)
        {
            barras.Linea(new[] { new Vector2(e + remate, yArriba), new Vector2(e, yArriba), new Vector2(e, yA), new Vector2(i, yB), new Vector2(i, corte) }, grosorLinea, c, false, halo);
            barras.Linea(new[] { new Vector2(i, -corte), new Vector2(i, -yB), new Vector2(e, -yA), new Vector2(e, -yArriba), new Vector2(e + remate, -yArriba) }, grosorLinea, c, false, halo);

            // Marcas finas junto al corte.
            Color tenue = ConAlfa(c, 0.5f);
            barras.Linea(new[] { new Vector2(i, corte), new Vector2(i - lado * 8f, corte) }, grosorLinea * 0.7f, tenue);
            barras.Linea(new[] { new Vector2(i, -corte), new Vector2(i - lado * 8f, -corte) }, grosorLinea * 0.7f, tenue);
        }
        else
        {
            barras.Linea(new[]
            {
                new Vector2(e + remate, yArriba), new Vector2(e, yArriba), new Vector2(e, yA), new Vector2(i, yB),
                new Vector2(i, -yB), new Vector2(e, -yA), new Vector2(e, -yArriba), new Vector2(e + remate, -yArriba)
            }, grosorLinea, c, false, halo);
        }

        // Pequeñas marcas de escala en los tramos largos (detalle de visor).
        Color marca = ConAlfa(c, 0.35f);
        for (int k = 1; k <= 3; k++)
        {
            float y = Mathf.Lerp(yA, yArriba, k / 4f);
            barras.Linea(new[] { new Vector2(e, y), new Vector2(e - lado * 6f, y) }, 1.4f, marca);
            barras.Linea(new[] { new Vector2(e, -y), new Vector2(e - lado * 6f, -y) }, 1.4f, marca);
        }
    }

    // =====================================================
    // MONEDAS
    // =====================================================

    private void AlCambiarMonedas(int cantidad)
    {
        int diferencia = cantidad - monedasReales;
        monedasReales = cantidad;
        if (diferencia > 0)
        {
            textoGanancia.text = "+" + diferencia;
            tiempoGanancia = Time.unscaledTime;
            pulsoMonedas = 1f;
        }
        else if (diferencia < 0)
        {
            pulsoMonedas = 0.5f;
        }
    }

    private void ActualizarMonedas(float dt)
    {
        // El número sube (o baja) contando, rápido.
        float paso = Mathf.Max(1f, Mathf.Abs(monedasReales - monedasMostradas) * 8f) * dt;
        monedasMostradas = Mathf.MoveTowards(monedasMostradas, monedasReales, paso);
        textoMonedas.text = Mathf.RoundToInt(monedasMostradas).ToString();

        pulsoMonedas = Mathf.MoveTowards(pulsoMonedas, 0f, dt * 2.5f);
        float escala = 1f + 0.25f * pulsoMonedas;
        iconoMoneda.rectTransform.localScale = Vector3.one * escala;
        iconoMoneda.rectTransform.localRotation = Quaternion.Euler(0f, 360f * pulsoMonedas, 0f); // la moneda da una vuelta
        textoMonedas.rectTransform.localScale = Vector3.one * (1f + 0.12f * pulsoMonedas);
        textoMonedas.color = Color.Lerp(colorMonedas, colorDestelloMonedas, pulsoMonedas);

        // La placa sigue el ancho del número y se enciende con el pulso.
        ActualizarPlacaMonedas();

        // "+N" que sube y se apaga.
        float t = (Time.unscaledTime - tiempoGanancia) / 1.4f;
        if (t >= 0f && t <= 1f)
        {
            textoGanancia.rectTransform.anchoredPosition = new Vector2(-34f, 44f + 30f * t);
            textoGanancia.color = ConAlfa(colorDestelloMonedas, 1f - t * t);
        }
        else if (textoGanancia.color.a > 0f)
        {
            textoGanancia.color = ConAlfa(colorDestelloMonedas, 0f);
        }
    }

    private float AltoPlacaMonedas() => tamanoTextoMonedas * 0.62f;

    private void ActualizarPlacaMonedas()
    {
        if (placaFondoMonedas == null) return;
        if (!placaMonedas)
        {
            if (anchoPlacaMonedas != 0f) { placaFondoMonedas.Limpiar(); anchoPlacaMonedas = 0f; }
            return;
        }

        float ancho = Mathf.Ceil(textoMonedas.preferredWidth / 8f) * 8f; // a saltos, para no redibujar a cada número
        float brillo = Mathf.Round(pulsoMonedas * 10f) / 10f;
        float firma = ancho + brillo * 0.01f;
        if (Mathf.Approximately(firma, anchoPlacaMonedas)) return;
        anchoPlacaMonedas = firma;

        float h = AltoPlacaMonedas();
        float izq = -34f - ancho - 16f, der = 26f, bisel = h * 0.45f;
        Vector2[] forma =
        {
            new Vector2(izq + bisel, h), new Vector2(der, h), new Vector2(der, -h),
            new Vector2(izq, -h), new Vector2(izq, h - bisel)
        };
        Color borde = Color.Lerp(colorMonedas, colorDestelloMonedas, brillo);
        placaFondoMonedas.Limpiar();
        placaFondoMonedas.Poligono(forma, new Color(0.02f, 0.015f, 0.05f, 0.78f));
        placaFondoMonedas.Linea(forma, 2f + brillo, ConAlfa(borde, 0.75f + 0.25f * brillo), true, 6f + 6f * brillo);
    }

    private static void AplicarContorno(TextMeshProUGUI t, float grosor)
    {
        if (grosor <= 0f) return;
        t.outlineWidth = grosor;
        t.outlineColor = new Color32(20, 10, 0, 230);
    }

    private void AplicarContorno(TextMeshProUGUI t) => AplicarContorno(t, contornoMonedas);

    // =====================================================
    // CONTROLES (abajo a la derecha)
    // =====================================================

    private struct Fila
    {
        public KeyCode[] teclas;     // se dibujan con "+" entre ellas
        public string texto;
        public bool resaltada;
        public bool cabecera;
        public bool tenue;           // aviso secundario (más pequeño y apagado)
    }

    // Juego final: 0 = sin jetpack, 1 = solo salta, 2 = también vuela.
    private static int NivelJetpackVisible => JuegoFinal.Activo ? Mathf.Clamp(NivelesMejoras.Nivel(EconomiaDemo.Ids.Jetpack), 0, 2) : 0;

    private void ActualizarControles()
    {
        if (!mostrarControles || equipo == null)
        {
            if (grupoControles.gameObject.activeSelf) grupoControles.gameObject.SetActive(false);
            return;
        }
        if (!grupoControles.gameObject.activeSelf) grupoControles.gameObject.SetActive(true);

        // Se ven mientras mantienes la tecla del escáner (la E del desgaste de las piedras), con un fundido rápido.
        bool mostrar = true;
        if (soloAlMantenerEscaner)
        {
            KeyCode tecla = AimAssistVisual.Instancia != null ? AimAssistVisual.Instancia.teclaEscanear : teclaMostrarControles;
            mostrar = tecla != KeyCode.None && Input.GetKey(tecla);
        }
        alfaControles = Mathf.MoveTowards(alfaControles, mostrar ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        grupoControlesAlfa.alpha = alfaControles;

        GestorEquipamiento.TipoEquipamiento tipo = equipo.ObtenerEquipamientoActual();
        bool sosteniendo = agarre != null && agarre.EstaSosteniendoPiedra();
        int firma = (int)tipo * 16 + (sosteniendo ? 1 : 0) + (equipo.ArmaLanzadoraDesbloqueada() ? 2 : 0) +
                    (equipo.TorbellinoDesbloqueado() ? 4 : 0) + (mostrarTeclasEquipar ? 8 : 0) +
                    (equipo.PulsoAireDesbloqueado() ? 1 << 10 : 0) + (RuedaArmas.Disponible ? 1 << 11 : 0) +
                    (NivelJetpackVisible << 20) +
                    (equipo.ArmaActual != null ? (int)equipo.ArmaActual.tecla << 12 : 0);
        if (firma == firmaControles) return;
        firmaControles = firma;

        List<Fila> filas = new List<Fila>();

        filas.Add(new Fila { texto = NombreEquipo(tipo, sosteniendo), cabecera = true });
        ControlesDe(tipo, sosteniendo, filas);

        if (mostrarTeclasEquipar)
        {
            filas.Add(new Fila { texto = "EQUIPAR", cabecera = true });
            string nombreTecla3 = equipo.ArmaLanzadoraDesbloqueada() ? "FUSIL"
                                : equipo.monedaEnManoSinFusil && equipo.lanzamientoMoneda != null ? "MONEDA" : null;
            if (nombreTecla3 != null)
            {
                bool activo = tipo == GestorEquipamiento.TipoEquipamiento.ArmaLanzadora || tipo == GestorEquipamiento.TipoEquipamiento.MonedaEnMano;
                filas.Add(FilaEquipar(equipo.teclaArmaLanzadora, nombreTecla3, activo));
            }
            if (equipo.TorbellinoDesbloqueado())
                filas.Add(FilaEquipar(equipo.teclaTorbellino, "TORBELLINO", tipo == GestorEquipamiento.TipoEquipamiento.Torbellino));
            if (equipo.PulsoAireDesbloqueado())
                filas.Add(FilaEquipar(equipo.teclaPulsoAire, "PULSO DE AIRE", tipo == GestorEquipamiento.TipoEquipamiento.PulsoAire));
            if (RuedaArmas.Disponible) filas.Add(new Fila { teclas = new[] { RuedaArmas.Tecla }, texto = "ELEGIR ARMA (MANTÉN)" });
            if (NivelJetpackVisible > 0) filas.Add(new Fila { teclas = new[] { KeyCode.Space }, texto = NivelJetpackVisible > 1 ? "SALTAR / VOLAR (MANTÉN)" : "SALTAR" });
            if (!JuegoFinal.Activo) filas.Add(FilaEquipar(equipo.teclaConstruccion, "MARTILLO", tipo == GestorEquipamiento.TipoEquipamiento.Construccion));
        }

        MaquetarFilas(filas);
    }

    private static Fila FilaEquipar(KeyCode tecla, string nombre, bool activo)
    {
        return new Fila { teclas = new[] { tecla }, texto = activo ? "GUARDAR " + nombre : nombre, resaltada = activo };
    }

    private string NombreEquipo(GestorEquipamiento.TipoEquipamiento tipo, bool sosteniendo)
    {
        switch (tipo)
        {
            case GestorEquipamiento.TipoEquipamiento.ArmaLanzadora: return "FUSIL DE MONEDAS";
            case GestorEquipamiento.TipoEquipamiento.MonedaEnMano: return "MONEDA";
            case GestorEquipamiento.TipoEquipamiento.Torbellino: return "TORBELLINO";
            case GestorEquipamiento.TipoEquipamiento.Construccion: return "MARTILLO";
            case GestorEquipamiento.TipoEquipamiento.PulsoAire: return "PULSO DE AIRE";
            case GestorEquipamiento.TipoEquipamiento.Arma: return equipo.ArmaActual != null ? equipo.ArmaActual.nombre : "";
            default: return sosteniendo ? "PIEDRA" : "MANOS LIBRES";
        }
    }

    // Lo que hace cada herramienta (las teclas se leen de sus scripts, así no se desfasan).
    private void ControlesDe(GestorEquipamiento.TipoEquipamiento tipo, bool sosteniendo, List<Fila> filas)
    {
        switch (tipo)
        {
            case GestorEquipamiento.TipoEquipamiento.ArmaLanzadora:
            {
                ArmaLanzadora arma = equipo.armaLanzadora;
                filas.Add(new Fila { teclas = new[] { arma != null ? arma.teclaDisparo : KeyCode.Mouse0 }, texto = "DISPARAR (MANTÉN)" });
                filas.Add(new Fila { teclas = new[] { arma != null ? arma.teclaAspirar : KeyCode.Mouse1 }, texto = "ASPIRAR MONEDAS (MANTÉN)" });
                break;
            }
            case GestorEquipamiento.TipoEquipamiento.MonedaEnMano:
            {
                LanzamientoMonedaMano mano = equipo.lanzamientoMoneda;
                filas.Add(new Fila { teclas = new[] { mano != null ? mano.teclaLanzar : KeyCode.Mouse0 }, texto = "LANZAR MONEDA" });
                break;
            }
            case GestorEquipamiento.TipoEquipamiento.Torbellino:
                filas.Add(new Fila { teclas = new[] { KeyCode.Mouse0 }, texto = "TORBELLINO (MANTÉN)" });
                break;
            case GestorEquipamiento.TipoEquipamiento.Arma:
                if (equipo.ArmaActual != null) filas.Add(new Fila { teclas = new[] { KeyCode.Mouse0 }, texto = equipo.ArmaActual.textoClic });
                break;
            case GestorEquipamiento.TipoEquipamiento.PulsoAire:
            {
                HerramientaPulsoAire pulso = equipo.herramientaPulsoAire;
                filas.Add(new Fila { teclas = new[] { pulso != null ? pulso.teclaDisparo : KeyCode.Mouse0 }, texto = "EMPUJAR PIEDRAS" });
                filas.Add(new Fila { texto = "APUNTA ATRÁS O AL SUELO PARA IMPULSARTE", tenue = true });
                break;
            }
            case GestorEquipamiento.TipoEquipamiento.Construccion:
            {
                SistemaConstruccion s = equipo.sistemaConstruccion;
                filas.Add(new Fila { teclas = new[] { KeyCode.Mouse0 }, texto = "CONSTRUIR" });
                filas.Add(new Fila { teclas = new[] { s != null ? s.teclaCambiarTipo : KeyCode.Tab }, texto = "CAMBIAR PIEZA" });
                filas.Add(new Fila { teclas = new[] { s != null ? s.teclaRotarPaso : KeyCode.R }, texto = "GIRAR" });
                filas.Add(new Fila { teclas = new[] { KeyCode.Mouse1 }, texto = "GIRO LIBRE (MANTÉN + RATÓN)" });
                filas.Add(new Fila { teclas = new[] { s != null ? s.teclaCurvar : KeyCode.Space, KeyCode.Mouse2 }, texto = "CURVAR RAMPA" });
                break;
            }
            default:
                if (sosteniendo)
                {
                    filas.Add(new Fila { teclas = new[] { KeyCode.Mouse1 }, texto = "SUELTA PARA LANZAR" });
                }
                else
                {
                    filas.Add(new Fila { teclas = new[] { KeyCode.Mouse1 }, texto = "AGARRAR (MANTÉN)" });
                    filas.Add(new Fila { teclas = new[] { KeyCode.Mouse0 }, texto = "GOLPEAR / RECOGER MONEDA" });
                    if (!JuegoFinal.Activo) filas.Add(new Fila { teclas = new[] { KeyCode.Space }, texto = "GOLPEAR" });
                }
                break;
        }
    }

    // Filas alineadas a la derecha, de arriba abajo, apoyadas en el final de la barra derecha.
    private void MaquetarFilas(List<Fila> filas)
    {
        foreach (GameObject f in filasControles) Destroy(f);
        filasControles.Clear();

        float altoFila = tamanoTextoControles * 1.85f;
        float y = 0f;
        for (int k = filas.Count - 1; k >= 0; k--)
        {
            Fila fila = filas[k];
            RectTransform r = Nuevo("Fila", grupoControles);
            Colocar(r, new Vector2(0f, y + altoFila * 0.5f), new Vector2(10f, altoFila), new Vector2(1f, 0.5f));
            filasControles.Add(r.gameObject);

            if (fila.cabecera)
            {
                TextMeshProUGUI cab = Texto("Cabecera", r, tamanoTextoControles * 0.75f, TextAlignmentOptions.Right);
                cab.text = Mayus("·  " + fila.texto + "  ·");
                cab.color = ConAlfa(tema.colorNeonAlto, 0.6f);
                Colocar(cab.rectTransform, new Vector2(0f, -2f), new Vector2(400f, altoFila), new Vector2(1f, 0.5f));
                y += altoFila * 0.85f + (k > 0 ? 6f : 0f);
                continue;
            }

            float cursor = 0f;
            TextMeshProUGUI etiqueta = Texto("Accion", r, tamanoTextoControles * (fila.tenue ? 0.8f : 1f), TextAlignmentOptions.Right);
            etiqueta.text = Mayus(fila.texto);
            etiqueta.color = fila.resaltada ? tema.colorNeonAlto : ConAlfa(tema.colorNeon, fila.tenue ? 0.5f : 0.9f);
            float anchoTexto = etiqueta.GetPreferredValues(etiqueta.text).x;
            Colocar(etiqueta.rectTransform, new Vector2(cursor, 0f), new Vector2(anchoTexto + 4f, altoFila), new Vector2(1f, 0.5f));
            cursor -= anchoTexto + 12f;

            if (fila.teclas != null)
            {
                for (int j = fila.teclas.Length - 1; j >= 0; j--)
                {
                    float ancho = Simbolo(r, fila.teclas[j], cursor, fila.resaltada, fila.tenue);
                    cursor -= ancho + 6f;
                    if (j > 0)
                    {
                        TextMeshProUGUI mas = Texto("Mas", r, tamanoTextoControles * 0.9f, TextAlignmentOptions.Center);
                        mas.text = "+";
                        mas.color = ConAlfa(tema.colorNeon, 0.6f);
                        Colocar(mas.rectTransform, new Vector2(cursor, 0f), new Vector2(14f, altoFila), new Vector2(1f, 0.5f));
                        cursor -= 20f;
                    }
                }
            }
            y += altoFila;
        }
    }

    // Dibuja el símbolo de una tecla (ratón o tecla) con su borde derecho en 'x'. Devuelve su ancho.
    private float Simbolo(RectTransform fila, KeyCode tecla, float x, bool resaltada, bool tenue = false)
    {
        Color c = resaltada ? tema.colorNeonAlto : tenue ? ConAlfa(tema.colorNeon, 0.5f) : tema.colorNeon;
        float alto = tamanoTextoControles * (tenue ? 1.2f : 1.5f);

        if (tecla == KeyCode.Mouse0 || tecla == KeyCode.Mouse1 || tecla == KeyCode.Mouse2)
        {
            float ancho = alto * 0.72f;
            TrazosHUD raton = Nuevo<TrazosHUD>("Raton", fila);
            Colocar(raton.rectTransform, new Vector2(x, 0f), new Vector2(ancho, alto), new Vector2(1f, 0.5f));
            raton.rectTransform.pivot = new Vector2(1f, 0.5f);
            DibujarRaton(raton, ancho, alto, tecla, c);
            return ancho;
        }

        string texto = NombreTecla(tecla);
        TextMeshProUGUI letra = Texto("Tecla", fila, tamanoTextoControles * 0.82f, TextAlignmentOptions.Center);
        letra.text = texto;
        letra.color = c;
        float anchoTecla = Mathf.Max(alto, letra.GetPreferredValues(texto).x + 14f);
        Colocar(letra.rectTransform, new Vector2(x, 0f), new Vector2(anchoTecla, alto), new Vector2(1f, 0.5f));

        // La caja va detrás de la letra (hermana anterior), con el mismo rectángulo y el pivote a la derecha.
        TrazosHUD caja = Nuevo<TrazosHUD>("Caja", fila);
        Colocar(caja.rectTransform, new Vector2(x, 0f), new Vector2(anchoTecla, alto), new Vector2(1f, 0.5f));
        caja.transform.SetSiblingIndex(letra.transform.GetSiblingIndex());
        DibujarCajaTecla(caja, anchoTecla, alto, c);
        return anchoTecla;
    }

    private static string NombreTecla(KeyCode tecla)
    {
        switch (tecla)
        {
            case KeyCode.Space: return "ESPACIO";
            case KeyCode.Tab: return "TAB";
            case KeyCode.Escape: return "ESC";
            case KeyCode.LeftShift: case KeyCode.RightShift: return "SHIFT";
            case KeyCode.LeftControl: case KeyCode.RightControl: return "CTRL";
            case KeyCode.Return: return "ENTER";
        }
        if (tecla >= KeyCode.Alpha0 && tecla <= KeyCode.Alpha9) return ((int)(tecla - KeyCode.Alpha0)).ToString();
        if (tecla >= KeyCode.Keypad0 && tecla <= KeyCode.Keypad9) return ((int)(tecla - KeyCode.Keypad0)).ToString();
        return tecla.ToString().ToUpperInvariant();
    }

    // =====================================================
    // OBJETIVOS (arriba a la izquierda)
    // =====================================================

    private void ActualizarObjetivos()
    {
        ObjetivosDemo objetivos = ObjetivosDemo.Instancia;
        bool ver = mostrarObjetivos && objetivos != null;
        if (grupoObjetivos.gameObject.activeSelf != ver) grupoObjetivos.gameObject.SetActive(ver);
        if (!ver || Time.unscaledTime < siguienteObjetivos) return;
        siguienteObjetivos = Time.unscaledTime + 0.2f;

        objetivos.ObjetivosActivos(objetivosActivos);
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (ObjetivosDemo.Objetivo o in objetivosActivos) sb.Append(o.id).Append(':').Append(o.Progreso).Append('/').Append(o.meta).Append(o.texto).Append(o.completado ? '#' : ' ').Append(';');
        string firma = sb.ToString();
        if (firma == firmaObjetivos) return;
        firmaObjetivos = firma;

        foreach (GameObject f in filasObjetivos) Destroy(f);
        filasObjetivos.Clear();
        if (objetivosActivos.Count == 0) return;

        float altoFila = tamanoTextoObjetivos * 1.7f;
        float y = 0f;

        TextMeshProUGUI cabecera = Texto("Cabecera", grupoObjetivos, tamanoTextoObjetivos * 0.75f, TextAlignmentOptions.Left);
        cabecera.text = Mayus("·  Objetivos  ·");
        cabecera.color = ConAlfa(tema.colorNeonAlto, 0.6f);
        Colocar(cabecera.rectTransform, new Vector2(0f, y), new Vector2(500f, altoFila), new Vector2(0f, 1f));
        filasObjetivos.Add(cabecera.gameObject);
        y -= altoFila * 0.9f;

        foreach (ObjetivosDemo.Objetivo o in objetivosActivos)
        {
            TextMeshProUGUI fila = Texto("Objetivo", grupoObjetivos, tamanoTextoObjetivos, TextAlignmentOptions.Left);
            string progreso = o.meta > 1 ? "   " + o.Progreso + "/" + o.meta : "";
            if (o.completado)
            {
                // Recién cumplido: tachado y en el color de "listo" unos segundos antes de dar paso al siguiente.
                fila.richText = true;
                fila.text = "\u00BB <s>" + Mayus(o.texto) + "</s>"; // (sin \u2713: la fuente pixelada puede no tenerlo)
                fila.color = ConAlfa(tema.colorNeonListo, 0.95f);
            }
            else
            {
                fila.text = "\u00BB " + Mayus(o.texto) + progreso;
                fila.color = ConAlfa(tema.colorNeon, 0.92f);
            }
            Colocar(fila.rectTransform, new Vector2(0f, y), new Vector2(600f, altoFila), new Vector2(0f, 1f));
            filasObjetivos.Add(fila.gameObject);
            y -= altoFila;
        }
    }

    // =====================================================
    // AVISOS (arriba en el centro: aparece, se queda y se desvanece)
    // =====================================================

    private void ActualizarAviso(float dt)
    {
        CanvasGroup grupo = grupoAviso.GetComponent<CanvasGroup>();

        if (tiempoAviso < 0f)
        {
            if (avisos.Count == 0) return;
            AvisoPendiente a = avisos.Dequeue();
            tituloAviso.text = Mayus(a.titulo ?? "");
            detalleAviso.text = Mayus(a.detalle ?? "");
            tiempoAviso = 0f;
            glitch = Mathf.Max(glitch, a.celebrar ? 0.6f : 0.3f);
            destelloAviso = a.celebrar ? 1f : 0f;
            if (a.celebrar) SonarObjetivo();
        }

        tiempoAviso += dt;
        float entrada = 0.25f, salida = 0.6f;
        float total = Mathf.Max(duracionAviso, entrada + salida);
        float alfaAviso = tiempoAviso < entrada ? tiempoAviso / entrada
                        : tiempoAviso > total - salida ? Mathf.Clamp01((total - tiempoAviso) / salida) : 1f;
        grupo.alpha = alfaAviso;
        float escala = 1f + (destelloAviso > 0f ? 0.22f : 0.08f) * (1f - Mathf.Clamp01(tiempoAviso / entrada));
        grupoAviso.localScale = Vector3.one * escala;

        // Destello: el título se pone blanco un momento y vuelve a su color.
        if (destelloAviso > 0f)
        {
            destelloAviso = Mathf.MoveTowards(destelloAviso, 0f, dt * 1.6f);
            if (colorTituloAviso.a <= 0f) colorTituloAviso = tituloAviso.color;
            tituloAviso.color = Color.Lerp(colorTituloAviso, Color.white, destelloAviso);
        }

        if (tiempoAviso >= total)
        {
            tiempoAviso = -1f;
            grupo.alpha = 0f;
        }
    }

    // =====================================================
    // INVENTARIO: holograma 3D de lo que llevas en la mano
    // =====================================================

    private void ActualizarInventario(float dt)
    {
        if (!mostrarInventario || equipo == null)
        {
            if (camaraEstudio != null) camaraEstudio.enabled = false;
            return;
        }
        if (estudio == null) ConstruirEstudio();

        GestorEquipamiento.TipoEquipamiento tipo = equipo.ObtenerEquipamientoActual();
        bool sosteniendo = agarre != null && agarre.EstaSosteniendoPiedra();
        int firma = (int)tipo * 2 + (sosteniendo ? 1 : 0);
        if (firma != firmaModelo)
        {
            firmaModelo = firma;
            RellenarModelo(tipo, sosteniendo);
            nombreEnMano.text = Mayus(NombreEquipo(tipo, sosteniendo));
        }

        if (giroModelo != null)
        {
            giroModelo.Rotate(0f, velocidadGiroModelo * dt, 0f, Space.Self);
            giroModelo.localPosition = new Vector3(0f, Mathf.Sin(Time.unscaledTime * 1.6f) * 0.03f, 0f);
        }
        if (camaraEstudio != null) camaraEstudio.enabled = giroModelo != null && giroModelo.childCount > 0;
    }

    private void ConstruirEstudio()
    {
        estudio = new GameObject("HUDCasco_Estudio").transform;
        estudio.position = new Vector3(0f, -7600f, 0f);

        texturaEstudio = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "HUDCascoInventario" };
        texturaEstudio.Create();

        GameObject goCamara = new GameObject("CamaraInventario");
        goCamara.transform.SetParent(estudio, false);
        goCamara.transform.localPosition = new Vector3(0f, 0f, -3.2f);
        camaraEstudio = goCamara.AddComponent<Camera>();
        camaraEstudio.fieldOfView = 30f;
        camaraEstudio.nearClipPlane = 0.1f;
        camaraEstudio.farClipPlane = 10f;
        camaraEstudio.clearFlags = CameraClearFlags.SolidColor;
        camaraEstudio.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camaraEstudio.cullingMask = 1 << capa;
        camaraEstudio.targetTexture = texturaEstudio;
        camaraEstudio.allowHDR = false;
        camaraEstudio.allowMSAA = false;
        camaraEstudio.depth = -101f;
        camaraEstudio.enabled = false;

        Transform inclinacion = new GameObject("Inclinacion").transform;
        inclinacion.SetParent(estudio, false);
        inclinacion.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        giroModelo = new GameObject("Giro").transform;
        giroModelo.SetParent(inclinacion, false);

        Shader holo = Shader.Find("PiedrasIncr/HologramaTienda");
        if (holo != null)
        {
            materialHolo = new Material(holo) { name = "HologramaInventario" };
            materialHolo.SetColor("_Color", tema.colorNeonAlto);
            materialHolo.SetFloat("_Lineas", 40f);
            materialHolo.SetFloat("_Alpha", 0.95f);
        }

        vistaModelo.texture = texturaEstudio;
    }

    private void RellenarModelo(GestorEquipamiento.TipoEquipamiento tipo, bool sosteniendo)
    {
        for (int i = giroModelo.childCount - 1; i >= 0; i--) Destroy(giroModelo.GetChild(i).gameObject);
        giroModelo.localRotation = Quaternion.identity;

        GameObject fuente = null;
        switch (tipo)
        {
            case GestorEquipamiento.TipoEquipamiento.ArmaLanzadora:
                if (equipo.armaLanzadora != null)
                    fuente = equipo.armaLanzadora.modeloArma != null ? equipo.armaLanzadora.modeloArma : equipo.armaLanzadora.gameObject;
                break;
            case GestorEquipamiento.TipoEquipamiento.Torbellino:
                if (equipo.herramientaTorbellino != null)
                    fuente = equipo.herramientaTorbellino.modeloHerramienta != null ? equipo.herramientaTorbellino.modeloHerramienta : equipo.herramientaTorbellino.gameObject;
                break;
            case GestorEquipamiento.TipoEquipamiento.Construccion:
                if (equipo.sistemaConstruccion != null) fuente = equipo.sistemaConstruccion.modeloMartillo;
                break;
            case GestorEquipamiento.TipoEquipamiento.PulsoAire:
                if (equipo.herramientaPulsoAire != null) fuente = equipo.herramientaPulsoAire.modeloHerramienta;
                break;
            case GestorEquipamiento.TipoEquipamiento.Arma:
                if (equipo.ArmaActual != null) fuente = equipo.ArmaActual.modelo;
                break;
            case GestorEquipamiento.TipoEquipamiento.MonedaEnMano:
                if (equipo.lanzamientoMoneda != null) fuente = equipo.lanzamientoMoneda.prefabMoneda;
                if (fuente == null && equipo.armaLanzadora != null) fuente = equipo.armaLanzadora.prefabProyectil;
                break;
        }

        GameObject copia = fuente != null ? CopiarMallas(fuente) : null;
        if (copia == null && tipo == GestorEquipamiento.TipoEquipamiento.ManosVacias && sosteniendo) copia = PiedraProvisional();

        bool manos = tipo == GestorEquipamiento.TipoEquipamiento.ManosVacias && !sosteniendo;
        imagenManos.texture = iconoManosVacias;
        imagenManos.enabled = manos && iconoManosVacias != null;
        vistaModelo.enabled = copia != null;

        if (copia == null) return;
        TiendaHolografica.Ajustar(copia.transform, giroModelo, 1.3f);
        TiendaHolografica.AplicarCapa(copia, capa);
    }

    // Copia solo las mallas visibles (sin scripts ni colliders) con el material holográfico.
    private GameObject CopiarMallas(GameObject fuente)
    {
        GameObject raiz = new GameObject("Copia_" + fuente.name);
        Matrix4x4 aLocal = fuente.transform.worldToLocalMatrix;
        int piezas = 0;

        foreach (MeshFilter mf in fuente.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null || !mr.enabled) continue;
            if (!TiendaHolografica.VisibleDentroDe(mf.transform, fuente.transform)) continue;
            Pieza(raiz.transform, mf.sharedMesh, aLocal * mf.transform.localToWorldMatrix);
            piezas++;
        }
        foreach (SkinnedMeshRenderer smr in fuente.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null || !smr.enabled || !TiendaHolografica.VisibleDentroDe(smr.transform, fuente.transform)) continue;
            Pieza(raiz.transform, smr.sharedMesh, aLocal * smr.transform.localToWorldMatrix);
            piezas++;
        }

        if (piezas > 0) return raiz;
        Destroy(raiz);
        return null;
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

    // Para una piedra en la mano: una roca sencilla hecha con una esfera aplastada.
    private GameObject PiedraProvisional()
    {
        GameObject roca = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        roca.name = "Piedra";
        Destroy(roca.GetComponent<Collider>());
        roca.transform.localScale = new Vector3(1f, 0.78f, 0.9f);
        roca.transform.localRotation = Quaternion.Euler(12f, 30f, 8f);
        roca.GetComponent<MeshRenderer>().sharedMaterial = materialHolo;
        GameObject raiz = new GameObject("Copia_Piedra");
        roca.transform.SetParent(raiz.transform, false);
        return raiz;
    }

    // =====================================================
    // DIBUJOS
    // =====================================================

    private void DibujarMoneda(TrazosHUD t, float radio)
    {
        Color c = colorMonedas;
        t.Limpiar();
        t.Poligono(Circulo(radio * 0.95f, 28), ConAlfa(c, 0.45f));
        t.Linea(Circulo(radio, 28), 2.8f, c, true, 7f);
        t.Linea(Circulo(radio * 0.55f, 20), 2f, colorDestelloMonedas, true);
    }

    private void DibujarMarcoHueco(TrazosHUD t, float lado)
    {
        float m = lado * 0.5f, l = lado * 0.22f;
        Color c = tema.colorNeonAlto;
        t.Limpiar();
        t.Poligono(new[] { new Vector2(-m, -m), new Vector2(-m, m), new Vector2(m, m), new Vector2(m, -m) }, ConAlfa(tema.colorPlaca, 0.35f));
        t.Linea(new[] { new Vector2(-m, -m), new Vector2(-m, m), new Vector2(m, m), new Vector2(m, -m) }, 1.2f, ConAlfa(tema.colorNeon, 0.35f), true);
        // Esquinas de visor.
        t.Linea(new[] { new Vector2(-m, m - l), new Vector2(-m, m), new Vector2(-m + l, m) }, 2.2f, c, false, 5f);
        t.Linea(new[] { new Vector2(m - l, m), new Vector2(m, m), new Vector2(m, m - l) }, 2.2f, c, false, 5f);
        t.Linea(new[] { new Vector2(-m, -m + l), new Vector2(-m, -m), new Vector2(-m + l, -m) }, 2.2f, c, false, 5f);
        t.Linea(new[] { new Vector2(m - l, -m), new Vector2(m, -m), new Vector2(m, -m + l) }, 2.2f, c, false, 5f);
    }

    // Ratón con el botón que toca encendido. El pivote del dibujo está en su borde derecho.
    private static void DibujarRaton(TrazosHUD t, float ancho, float alto, KeyCode boton, Color c)
    {
        float cx = -ancho * 0.5f;
        float mx = ancho * 0.5f - 1.5f, my = alto * 0.5f - 1.5f;
        float r = Mathf.Min(mx, my * 0.75f);
        float yBotones = my * 0.15f;

        List<Vector2> contorno = new List<Vector2>();
        // Arco de arriba (de izquierda a derecha) y arco de abajo (de derecha a izquierda).
        for (int i = 0; i <= 10; i++)
        {
            float a = Mathf.PI - Mathf.PI * i / 10f;
            contorno.Add(new Vector2(cx + Mathf.Cos(a) * mx, my - r + Mathf.Sin(a) * r));
        }
        for (int i = 0; i <= 10; i++)
        {
            float a = -Mathf.PI * i / 10f;
            contorno.Add(new Vector2(cx + Mathf.Cos(a) * mx, -my + r + Mathf.Sin(a) * r));
        }

        t.Limpiar();
        Color tenue = ConAlfa(c, 0.55f);
        if (boton == KeyCode.Mouse0)
            t.Poligono(new[] { new Vector2(cx - mx + 1.5f, yBotones), new Vector2(cx - mx + 1.5f, my - r * 0.6f), new Vector2(cx - mx * 0.5f, my - 1.5f), new Vector2(cx - 1f, my - 0.5f), new Vector2(cx - 1f, yBotones) }, ConAlfa(c, 0.85f));
        else if (boton == KeyCode.Mouse1)
            t.Poligono(new[] { new Vector2(cx + 1f, yBotones), new Vector2(cx + 1f, my - 0.5f), new Vector2(cx + mx * 0.5f, my - 1.5f), new Vector2(cx + mx - 1.5f, my - r * 0.6f), new Vector2(cx + mx - 1.5f, yBotones) }, ConAlfa(c, 0.85f));

        t.Linea(contorno.ToArray(), 1.6f, c, true, 3f);
        t.Linea(new[] { new Vector2(cx - mx, yBotones), new Vector2(cx + mx, yBotones) }, 1.2f, tenue);
        t.Linea(new[] { new Vector2(cx, yBotones), new Vector2(cx, my) }, 1.2f, tenue);

        // Rueda.
        Color rueda = boton == KeyCode.Mouse2 ? c : tenue;
        t.Linea(new[] { new Vector2(cx, my * 0.75f), new Vector2(cx, my * 0.35f) }, boton == KeyCode.Mouse2 ? 3.2f : 2f, rueda, false, boton == KeyCode.Mouse2 ? 4f : 0f);
    }

    // Tecla: caja de esquinas redondeadas. El pivote del texto está a la derecha y centrado en vertical.
    private static void DibujarCajaTecla(TrazosHUD t, float ancho, float alto, Color c)
    {
        float cx = -ancho * 0.5f;
        float mx = ancho * 0.5f - 1f, my = alto * 0.5f - 1f, r = 4f;
        List<Vector2> puntos = new List<Vector2>();
        Vector2[] centros = { new Vector2(cx + mx - r, my - r), new Vector2(cx - mx + r, my - r), new Vector2(cx - mx + r, -my + r), new Vector2(cx + mx - r, -my + r) };
        for (int k = 0; k < 4; k++)
            for (int i = 0; i <= 4; i++)
            {
                float a = (k * 90f + i * 22.5f) * Mathf.Deg2Rad;
                puntos.Add(centros[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
        t.Limpiar();
        t.Poligono(new[] { new Vector2(cx - mx, -my), new Vector2(cx - mx, my), new Vector2(cx + mx, my), new Vector2(cx + mx, -my) }, ConAlfa(c, 0.08f));
        t.Linea(puntos.ToArray(), 1.5f, ConAlfa(c, 0.85f), true, 3f);
    }

    private static Vector2[] Circulo(float radio, int lados)
    {
        Vector2[] p = new Vector2[lados];
        for (int i = 0; i < lados; i++)
        {
            float a = i * Mathf.PI * 2f / lados;
            p[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radio;
        }
        return p;
    }

    // =====================================================
    // AYUDAS
    // =====================================================

    private RectTransform Nuevo(string nombre, Transform padre)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.layer = capa;
        go.transform.SetParent(padre, false);
        return (RectTransform)go.transform;
    }

    private T Nuevo<T>(string nombre, Transform padre) where T : Component
    {
        return Nuevo(nombre, padre).gameObject.AddComponent<T>();
    }

    private TextMeshProUGUI Texto(string nombre, Transform padre, float tamano, TextAlignmentOptions alineacion)
    {
        TextMeshProUGUI t = Nuevo<TextMeshProUGUI>(nombre, padre);
        if (tema.fuenteTMP != null) t.font = tema.fuenteTMP;
        if (haloEnLetras && tema.MaterialTexto != null) t.fontSharedMaterial = tema.MaterialTexto;
        t.fontSize = tamano;
        t.color = tema.colorNeon;
        t.alignment = alineacion;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    private string Mayus(string texto)
    {
        if (tema.forzarMayusculas) texto = texto.ToUpperInvariant();
        return SinTildes.Quitar(texto);
    }

    private static void Colocar(RectTransform r, Vector2 posicion, Vector2 tamano, Vector2 pivote)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = pivote;
        r.sizeDelta = tamano;
        r.anchoredPosition = posicion;
    }

    private static void Estirar(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.pivot = new Vector2(0.5f, 0.5f);
    }

    private static Color ConAlfa(Color c, float a) => new Color(c.r, c.g, c.b, a);
}
