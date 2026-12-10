using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PiedrasIncr.Audio;

/// <summary>
/// Boquilla de la manguera: se agarra mirándola y MANTENIENDO el clic derecho (como las piedras);
/// al soltar el clic se enchufa si está junto a la toma de la nave; si no, la manguera se recoge
/// sola hasta su sitio inicial (así nunca se queda tirada ni cae al vacío). Se puede volver a agarrar mientras vuelve.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class AgarrarManguera : MonoBehaviour
{
    [Header("Referencias")]
    public Transform camaraJugador;
    public Transform puntoAgarre;

    [Header("Interaccion")]
    [Tooltip("Botón del ratón que hay que mantener (0 izquierdo, 1 derecho, 2 central).")]
    public int botonAgarrar = 1;
    [Tooltip("Distancia máxima desde la cámara para agarrarla.")]
    public float distanciaMaximaAgarrar = 8f;
    [Tooltip("Margen al apuntar: no hace falta acertar justo en la boquilla.")]
    public float radioApuntado = 0.5f;

    [Header("Tope de la manguera")]
    [Tooltip("Si se tira de la manguera más allá de su largo, se suelta sola y se recoge.")]
    public bool soltarAlLlegarAlTope = true;
    [Tooltip("Metros que hay que tirar más allá del largo de la manguera para que se suelte.")]
    [Min(0f)] public float margenTironTope = 0.6f;
    [Tooltip("Segundos tirando en el tope antes de soltarse (evita sueltas por un tirón de un frame).")]
    [Min(0f)] public float tiempoAntesDeSoltarEnTope = 0.15f;

    [Header("Recogida al soltar")]
    [Tooltip("Sitio donde se para la boquilla al recogerse (vacío = donde estaba al empezar). " +
             "En Play, clic derecho en el componente > 'Guardar posición actual como sitio de recogida'.")]
    public Transform sitioRecogida;
    [Tooltip("Metros por segundo a los que la boquilla vuelve a su sitio inicial al soltarla.")]
    [Min(0.1f)] public float velocidadRecogida = 2.5f;
    [Tooltip("Altura máxima del arco que hace al volver (para no arrastrarse por el suelo).")]
    [Min(0f)] public float alturaArcoRecogida = 1f;
    [Tooltip("Si se cae (p. ej. por un borde) más de estos metros por debajo de su sitio inicial, se recoge sola.")]
    [Min(0.5f)] public float caidaMaximaPermitida = 6f;
    [Tooltip("Segundos que tarda el carrete en coger velocidad al empezar a recoger.")]
    [Min(0.01f)] public float tiempoArranqueRecogida = 0.35f;
    [Tooltip("Lo fuerte que tira el cable para alcanzar la velocidad de recogida.")]
    [Min(0f)] public float rigidezTiron = 12f;
    [Tooltip("Frena el balanceo lateral mientras se recoge (0 = se balancea libremente).")]
    [Min(0f)] public float amortiguacionLateralRecogida = 1.5f;
    [Tooltip("A esta distancia de su sitio deja la física y encaja suavemente.")]
    [Min(0.05f)] public float distanciaEncaje = 0.6f;
    [Tooltip("La boquilla sigue el recorrido del tubo al recogerse (la punta llega la última).")]
    public bool seguirRecorridoCable = true;
    [Tooltip("Metros por detrás de la boquilla del punto del tubo hacia el que tira el cable.")]
    [Min(0.2f)] public float distanciaGuiaCable = 0.8f;
    [Tooltip("Tope: al recogerse la boquilla no sube más de estos metros por encima de su sitio inicial.")]
    [Min(0f)] public float alturaMaximaRecogida = 0.1f;
    [Tooltip("Al llegar no se coloca perfecta: el cable deja de tirar y se queda como caiga, con física.")]
    public bool llegadaNatural = true;
    [Tooltip("Segundos en los que el tirón se va apagando al llegar.")]
    [Min(0.05f)] public float tiempoAsentarse = 0.8f;

    [Header("Movimiento fisico")]
    public float fuerzaSeguimiento = 350f;
    public float amortiguacionSeguimiento = 45f;
    public float fuerzaMaxima = 500f;

    [Header("Conexion con la nave")]
    public Transform puntoConexionNave;
    public float distanciaConexion = 1.5f;
    [Tooltip("Válvula que hay que abrir antes de poder enchufar la manguera. Vacío = la RuletaInteractivaGasoil más cercana a la toma.")]
    public RuletaInteractivaGasoil valvulaRequerida;
    [Tooltip("Si está marcado, la manguera no se enchufa hasta que la válvula esté abierta.")]
    public bool exigirValvulaAbierta = true;
    [Tooltip("Aviso que sale al acercar la boquilla a la toma con la válvula cerrada.")]
    public string textoValvulaCerrada = "ABRE LA VÁLVULA PRIMERO";

    [Header("Indicador de la toma")]
    [Tooltip("Con la válvula abierta y la manguera sin enchufar, marca en pantalla la toma de la nave.")]
    public bool mostrarIndicadorToma = true;
    [Tooltip("Cartel de texto junto al rombo de la toma. Desmarcado: solo el rombo (la instrucción ya la da el cuadro de objetivo de arriba).")]
    public bool mostrarTextoIndicadorToma = false;
    [Tooltip("Texto del indicador (se le añade la distancia).")]
    public string textoIndicadorToma = "METE LA MANGUERA AQUÍ";
    [Tooltip("Texto cuando la boquilla ya está junto a la toma.")]
    public string textoIndicadorSoltar = "SUELTA PARA ENCHUFAR";
    [Tooltip("Altura sobre la toma a la que se dibuja el indicador (metros).")]
    public float alturaIndicadorToma = 0.6f;
    [Tooltip("Separación con el borde cuando la toma está fuera de pantalla (a 1080p).")]
    public float margenBordeIndicador = 70f;

    [Header("Tapa del agujero")]
    [Tooltip("Ruleta de la tapa del agujero, que no se puede abrir hasta enchufar la manguera. " +
             "Vacío = la RuletaInteractivaGasoil más cercana al agujero (AgujeroSimple).")]
    public RuletaInteractivaGasoil tapaAgujero;
    [Tooltip("Si está marcado, la tapa del agujero no gira hasta que la manguera esté enchufada.")]
    public bool bloquearTapaAgujeroHastaConectar = true;

    [Header("Cambio al conectar")]
    [Tooltip("Objeto que se activa al conectar la manguera (ej: una manguera estática ya enchufada)")]
    public GameObject objetoActivarAlConectar;
    [Tooltip("Objetos que se desactivan al conectar. Vacío = la manguera física entera (su MangueraSistema, con el tubo, y esta boquilla)")]
    public GameObject[] objetosDesactivarAlConectar;
    [Tooltip("Segundos tras conectar antes de hacer el cambio (0 = en el mismo instante)")]
    [Min(0f)] public float retrasoCambioAlConectar = 0f;
    [Tooltip("Desactiva también esta boquilla al conectar, aunque no esté en la lista de objetos a desactivar")]
    public bool desactivarBoquillaAlConectar = true;

    [Header("Aviso del raton (al mirar la boquilla)")]
    [Tooltip("Muestra un iconito de ratón con el botón de agarrar pulsándose cuando se mira la boquilla.")]
    public bool mostrarAvisoRaton = true;
    [Tooltip("Texto junto al icono (vacío = solo el icono).")]
    public string textoAviso = "AGARRAR";
    [Tooltip("Desplazamiento desde el centro de la pantalla (píxeles a 1080p).")]
    public Vector2 desplazamientoAviso = new Vector2(34f, 18f);
    [Tooltip("Tamaño del icono (1 = 22 x 34 px a 1080p).")]
    [Min(0.3f)] public float escalaAviso = 1f;
    [Tooltip("Segundos que tarda en aparecer / desaparecer.")]
    [Min(0.01f)] public float fundidoAviso = 0.15f;

    /// <summary>Se lanza al enchufar la manguera a la nave.</summary>
    public static event System.Action OnMangueraConectada;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEventos() { OnMangueraConectada = null; }

    public bool Conectada => conectada;
    public bool Agarrada => agarrada;

    // Para que AgarreLanzamiento no coja una piedra con el mismo clic.
    private static readonly List<AgarrarManguera> instancias = new List<AgarrarManguera>();

    /// <summary>Alguna manguera está en la mano o la cámara la está apuntando (el clic derecho es para ella).</summary>
    public static bool OcupaElClic(Ray rayo)
    {
        foreach (AgarrarManguera m in instancias)
            if (m != null && (m.agarrada || m.EstaApuntada(rayo)))
                return true;
        return false;
    }

    private Rigidbody rb;
    private MangueraFisica manguera;
    private bool agarrada = false;
    private bool conectada = false;
    private bool volviendo = false;
    private Coroutine rutinaRecogida;
    private bool eraCinematicoAntesDeRecoger;
    private Vector3 posicionInicial;
    private Quaternion rotacionInicial;
    private GestorEquipamiento gestorEquipamiento;
    private LimiteBoquillaManguera limite;
    private float tiempoEnTope;
    private bool avisoVisible;
    private float alfaAviso;
    private float alfaValvula;
    private GUIStyle estiloAviso;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        manguera = GetComponentInParent<MangueraFisica>();
        // Sitio al que vuelve al soltarla (en el espacio del padre, por si el surtidor se mueve).
        posicionInicial = transform.localPosition;
        rotacionInicial = transform.localRotation;
    }

    void OnEnable() { instancias.Add(this); }
    void OnDisable() { instancias.Remove(this); }

    void Start()
    {
        gestorEquipamiento = FindAnyObjectByType<GestorEquipamiento>();

        // La tapa del agujero queda bloqueada hasta que esta manguera se enchufe.
        if (bloquearTapaAgujeroHastaConectar)
        {
            if (tapaAgujero == null) tapaAgujero = BuscarTapaAgujero();
            if (exigirValvulaAbierta && valvulaRequerida == null) valvulaRequerida = BuscarValvulaMasCercana();
            if (tapaAgujero != null && exigirValvulaAbierta && tapaAgujero == valvulaRequerida)
            {
                Debug.LogWarning("[Manguera] La ruleta más cercana al agujero es la misma válvula que hay que abrir " +
                                 "para enchufar la manguera: no se bloquea (asigna 'tapaAgujero' a mano).", this);
            }
            else if (tapaAgujero != null && tapaAgujero.mangueraRequerida == null)
            {
                tapaAgujero.mangueraRequerida = this;
            }
        }
    }

    RuletaInteractivaGasoil BuscarTapaAgujero()
    {
        AgujeroSimple agujero = FindAnyObjectByType<AgujeroSimple>();
        if (agujero == null) return null;
        RuletaInteractivaGasoil mejor = null;
        float mejorDistancia = float.MaxValue;
        foreach (RuletaInteractivaGasoil r in FindObjectsByType<RuletaInteractivaGasoil>(FindObjectsInactive.Include))
        {
            float d = (r.transform.position - agujero.transform.position).sqrMagnitude;
            if (d < mejorDistancia) { mejorDistancia = d; mejor = r; }
        }
        return mejor;
    }

    void Update()
    {
        if (conectada)
            return;

        if (agarrada)
        {
            // Al soltar el clic: si estamos junto a la toma de combustible se enchufa; si no, se suelta.
            if (!Input.GetMouseButton(botonAgarrar))
            {
                if (JuntoALaToma() && ValvulaAbierta())
                    ConectarANave();
                else
                    Soltar();
                return;
            }

            // Tope de la manguera: si el jugador tira más allá de lo que da de sí, se le escapa
            // de la mano y se recoge sola (hay que volver a hacer clic para cogerla).
            if (soltarAlLlegarAlTope && LlegaAlTope())
            {
                tiempoEnTope += Time.deltaTime;
                if (tiempoEnTope >= tiempoAntesDeSoltarEnTope)
                    Soltar();
            }
            else
            {
                tiempoEnTope = 0f;
            }
            return;
        }

        bool pulsado = Input.GetMouseButtonDown(botonAgarrar);
        if ((!pulsado && !mostrarAvisoRaton) || camaraJugador == null || puntoAgarre == null)
            return;

        // Igual que las piedras: con una herramienta en la mano no se agarra.
        if (gestorEquipamiento != null && !gestorEquipamiento.PuedeUsarManos())
            return;

        Camera cam = Camera.main;
        Ray rayo = cam != null
            ? cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f))
            : new Ray(camaraJugador.position, camaraJugador.forward);

        bool apuntada = EstaApuntada(rayo);
        avisoVisible = apuntada && Time.timeScale > 0f;

        if (pulsado && apuntada)
            Agarrar();
    }

    bool JuntoALaToma()
    {
        return puntoConexionNave != null &&
               Vector3.Distance(transform.position, puntoConexionNave.position) <= distanciaConexion;
    }

    /// <summary>La válvula de la toma ya está abierta (o no hace falta).</summary>
    public bool ValvulaAbierta()
    {
        if (!exigirValvulaAbierta) return true;
        if (valvulaRequerida == null) valvulaRequerida = BuscarValvulaMasCercana();
        return valvulaRequerida == null || valvulaRequerida.Abierta;
    }

    RuletaInteractivaGasoil BuscarValvulaMasCercana()
    {
        if (puntoConexionNave == null) return null;
        RuletaInteractivaGasoil mejor = null;
        float mejorDistancia = float.MaxValue;
        foreach (RuletaInteractivaGasoil r in FindObjectsByType<RuletaInteractivaGasoil>(FindObjectsInactive.Include))
        {
            float d = (r.transform.position - puntoConexionNave.position).sqrMagnitude;
            if (d < mejorDistancia) { mejorDistancia = d; mejor = r; }
        }
        return mejor;
    }

    // El aviso se apaga solo cada frame si no se vuelve a ver la boquilla.
    void LateUpdate()
    {
        float objetivo = avisoVisible && mostrarAvisoRaton ? 1f : 0f;
        alfaAviso = Mathf.MoveTowards(alfaAviso, objetivo, Time.unscaledDeltaTime / fundidoAviso);
        avisoVisible = false;

        bool bloqueada = agarrada && !conectada && JuntoALaToma() && !ValvulaAbierta();
        alfaValvula = Mathf.MoveTowards(alfaValvula, bloqueada ? 1f : 0f, Time.unscaledDeltaTime / fundidoAviso);
    }

    // Aviso junto a la mira: con la válvula cerrada la boquilla no encaja en la toma.
    void DibujarAvisoValvula()
    {
        if (alfaValvula <= 0.001f || string.IsNullOrEmpty(textoValvulaCerrada)) return;

        TemaUINeon tema = TemaUINeon.Actual;
        Color aviso = tema != null ? tema.colorNeonBajo : new Color(1f, 0.3f, 0.34f);
        Color placa = tema != null ? tema.colorPlaca : new Color(0.035f, 0.025f, 0.09f, 0.88f);

        float e = Screen.height / 1080f;
        float a = alfaValvula * alfaValvula * (3f - 2f * alfaValvula);
        float parpadeo = Mathf.Repeat(Time.unscaledTime * 2.5f, 1f) < 0.6f ? 1f : 0.55f;

        if (estiloAviso == null) estiloAviso = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
        Font fuente = tema != null ? TemaUINeon.FuenteHUD() : null;
        if (fuente != null) estiloAviso.font = fuente;
        estiloAviso.fontSize = Mathf.Max(8, Mathf.RoundToInt(18f * e));
        float ancho = estiloAviso.CalcSize(new GUIContent(textoValvulaCerrada)).x + 32f * e;

        Rect r = new Rect(Screen.width * 0.5f - ancho * 0.5f, Screen.height * 0.5f + 48f * e, ancho, 36f * e);
        EstiloNeonIMGUI.Rectangulo(r, EstiloNeonIMGUI.ConAlfa(placa, placa.a * a), 4f * e);
        EstiloNeonIMGUI.BordeNeon(r, EstiloNeonIMGUI.ConAlfa(aviso, 0.8f * a * parpadeo), e, 4f * e);
        EstiloNeonIMGUI.TextoNeon(estiloAviso, r, textoValvulaCerrada, 18f * e, TextAnchor.MiddleCenter,
                                  EstiloNeonIMGUI.ConAlfa(aviso, a * parpadeo), 1f);
    }

    private float alfaIndicadorToma;

    // Tras abrir la válvula: rombo de neón sobre la toma de la nave con la distancia, para saber dónde va la manguera.
    // Si la toma no se ve, se queda en el borde de la pantalla con una flecha hacia ella.
    void DibujarIndicadorToma()
    {
        bool mostrar = mostrarIndicadorToma && !conectada && puntoConexionNave != null &&
                       exigirValvulaAbierta && ValvulaAbierta();
        alfaIndicadorToma = Mathf.MoveTowards(alfaIndicadorToma, mostrar ? 1f : 0f, Time.unscaledDeltaTime / 0.3f);
        if (alfaIndicadorToma <= 0.001f || puntoConexionNave == null) return;

        Camera cam = Camera.main;
        TemaUINeon tema = TemaUINeon.Actual;
        if (cam == null || tema == null) return;

        float e = Screen.height / 1080f;
        float a = alfaIndicadorToma * alfaIndicadorToma * (3f - 2f * alfaIndicadorToma);
        bool listaParaSoltar = agarrada && JuntoALaToma();

        Vector3 punto = puntoConexionNave.position + Vector3.up * alturaIndicadorToma;
        Vector3 p = cam.WorldToScreenPoint(punto);
        float margen = margenBordeIndicador * e;
        bool enPantalla = p.z > 0f && p.x >= margen && p.x <= Screen.width - margen &&
                          p.y >= margen && p.y <= Screen.height - margen;

        Vector2 mitad = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 centro;
        Vector2 direccion = Vector2.zero;
        if (enPantalla)
        {
            centro = new Vector2(p.x, Screen.height - p.y);
        }
        else
        {
            // Delante: dirección en pantalla. Detrás: la del espacio de la cámara (la proyección sale invertida).
            Vector2 d;
            if (p.z > 0f) d = new Vector2(p.x, Screen.height - p.y) - mitad;
            else
            {
                Vector3 local = cam.transform.InverseTransformPoint(punto);
                d = new Vector2(local.x, -local.y);
                if (d.sqrMagnitude < 0.0001f) d = Vector2.up;
            }
            direccion = d.normalized;
            float limiteX = Mathf.Max(1f, mitad.x - margen);
            float limiteY = Mathf.Max(1f, mitad.y - margen);
            float t = Mathf.Min(limiteX / Mathf.Max(Mathf.Abs(direccion.x), 0.0001f),
                                limiteY / Mathf.Max(Mathf.Abs(direccion.y), 0.0001f));
            centro = mitad + direccion * t;
        }

        Color neon = listaParaSoltar ? tema.colorNeonAlto : tema.colorNeon;
        float lado = 34f * e * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.1f);
        // Sobre la toma el rombo bota un poco hacia ella.
        if (enPantalla) centro.y -= Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 10f * e;

        // Rombo: un cuadrado con borde de neón girado 45°.
        Matrix4x4 matriz = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, centro);
        Rect rombo = new Rect(centro.x - lado * 0.5f, centro.y - lado * 0.5f, lado, lado);
        EstiloNeonIMGUI.Rectangulo(rombo, EstiloNeonIMGUI.ConAlfa(tema.colorPlaca, tema.colorPlaca.a * 0.8f * a), 3f * e);
        EstiloNeonIMGUI.BordeNeon(rombo, EstiloNeonIMGUI.ConAlfa(neon, 0.9f * a), e, 3f * e);
        float interior = lado * 0.4f;
        EstiloNeonIMGUI.Rectangulo(new Rect(centro.x - interior * 0.5f, centro.y - interior * 0.5f, interior, interior),
                                   EstiloNeonIMGUI.ConAlfa(neon, 0.9f * a), 1.5f * e);
        GUI.matrix = matriz;

        if (!mostrarTextoIndicadorToma)
        {
            // Sin cartel: fuera de pantalla queda la flecha junto al rombo.
            if (!enPantalla)
                DibujarFlechaIndicador(centro + direccion * (lado * 1.05f), direccion, lado * 0.5f, 2.5f * e,
                                       EstiloNeonIMGUI.ConAlfa(neon, a));
            return;
        }

        if (estiloAviso == null) estiloAviso = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
        Font fuente = TemaUINeon.FuenteHUD();
        if (fuente != null) estiloAviso.font = fuente;

        float distancia = Vector3.Distance(cam.transform.position, puntoConexionNave.position);
        string texto = listaParaSoltar ? textoIndicadorSoltar : textoIndicadorToma + "  " + Mathf.RoundToInt(distancia) + " M";

        // Placa oscura detrás del texto, como el aviso de la válvula: sobre la nave (blanca) el neón solo no se leía.
        float tamanoTexto = 20f * e;
        estiloAviso.fontSize = Mathf.Max(8, Mathf.RoundToInt(tamanoTexto));
        float ancho = estiloAviso.CalcSize(new GUIContent(texto)).x + 32f * e;
        float alto = 36f * e;
        Vector2 centroPlaca;
        if (enPantalla)
        {
            centroPlaca = new Vector2(centro.x, centro.y - lado - alto * 0.5f - 8f * e);
        }
        else
        {
            DibujarFlechaIndicador(centro + direccion * (lado * 1.05f), direccion, lado * 0.5f, 2.5f * e,
                                   EstiloNeonIMGUI.ConAlfa(neon, a));
            // Hacia dentro de la pantalla, sin salirse por los lados.
            centroPlaca = centro - direccion * (lado * 1.3f + alto);
            centroPlaca.x = Mathf.Clamp(centroPlaca.x, ancho * 0.5f + 8f * e, Screen.width - ancho * 0.5f - 8f * e);
            centroPlaca.y = Mathf.Clamp(centroPlaca.y, alto * 0.5f + 8f * e, Screen.height - alto * 0.5f - 8f * e);
        }
        Rect etiqueta = new Rect(centroPlaca.x - ancho * 0.5f, centroPlaca.y - alto * 0.5f, ancho, alto);
        Color placa = tema.colorPlaca;
        EstiloNeonIMGUI.Rectangulo(etiqueta, EstiloNeonIMGUI.ConAlfa(placa, Mathf.Max(placa.a, 0.92f) * a), 4f * e);
        EstiloNeonIMGUI.BordeNeon(etiqueta, EstiloNeonIMGUI.ConAlfa(neon, 0.8f * a), e, 4f * e);
        EstiloNeonIMGUI.TextoNeon(estiloAviso, etiqueta, texto, tamanoTexto, TextAnchor.MiddleCenter,
                                  EstiloNeonIMGUI.ConAlfa(neon, a), 1f);
    }

    // Flecha ">" con la punta en 'punta', apuntando en 'direccion' (coordenadas de GUI).
    static void DibujarFlechaIndicador(Vector2 punta, Vector2 direccion, float largo, float grosor, Color color)
    {
        float angulo = Mathf.Atan2(direccion.y, direccion.x) * Mathf.Rad2Deg;
        Matrix4x4 matriz = GUI.matrix;
        Rect brazo = new Rect(punta.x - largo, punta.y - grosor * 0.5f, largo, grosor);
        foreach (float abertura in new[] { 40f, -40f })
        {
            GUI.matrix = matriz;
            GUIUtility.RotateAroundPivot(angulo + abertura, punta);
            EstiloNeonIMGUI.Rectangulo(brazo, color, grosor * 0.5f);
        }
        GUI.matrix = matriz;
    }

    // Iconito de ratón con el botón de agarrar pulsándose, junto a la mira.
    void OnGUI()
    {
        if (Event.current.type == EventType.Repaint)
        {
            DibujarAvisoValvula();
            DibujarIndicadorToma();
        }

        if (Event.current.type != EventType.Repaint || alfaAviso <= 0.001f || conectada || agarrada)
            return;

        TemaUINeon tema = TemaUINeon.Actual;
        Color neon = tema != null ? tema.colorNeon : Color.white;
        Color acento = tema != null ? tema.colorNeonAlto : new Color(0.91f, 0.62f, 1f);
        Color placa = tema != null ? tema.colorPlaca : new Color(0.035f, 0.025f, 0.09f, 0.88f);

        float e = Screen.height / 1080f;
        float a = alfaAviso * alfaAviso * (3f - 2f * alfaAviso);
        float s = e * escalaAviso;

        // "Clic" cada 1,1 s: el botón se hunde un pelo y se enciende.
        float ciclo = Mathf.Repeat(Time.unscaledTime, 1.1f);
        float pulsado = ciclo < 0.45f ? 1f - Mathf.Abs(ciclo / 0.45f * 2f - 1f) * 0.35f : 0f;

        float ancho = 22f * s, alto = 34f * s, radio = ancho * 0.5f;
        float x = Screen.width * 0.5f + desplazamientoAviso.x * e;
        float y = Screen.height * 0.5f + desplazamientoAviso.y * e - alto * 0.5f;
        Rect cuerpo = new Rect(x, y, ancho, alto);
        float altoBotones = alto * 0.42f;
        float grosor = Mathf.Max(1f, 1.6f * s);

        // Cuerpo: relleno oscuro y borde de neón.
        EstiloNeonIMGUI.Rectangulo(cuerpo, EstiloNeonIMGUI.ConAlfa(placa, placa.a * a), radio);

        // Botón que hay que pulsar (0 izquierdo, 1 derecho, 2 rueda).
        Color relleno = EstiloNeonIMGUI.ConAlfa(acento, Mathf.Lerp(0.35f, 0.95f, pulsado) * a);
        float hundido = pulsado * 1.2f * s;
        if (botonAgarrar == 2)
        {
            Rect rueda = new Rect(x + ancho * 0.5f - 2.5f * s, y + altoBotones * 0.25f + hundido, 5f * s, altoBotones * 0.5f);
            EstiloNeonIMGUI.Rectangulo(rueda, relleno, 2.5f * s);
        }
        else
        {
            bool derecho = botonAgarrar != 0;
            Rect boton = new Rect(derecho ? x + ancho * 0.5f : x, y + hundido, ancho * 0.5f, altoBotones - hundido);
            Vector4 radios = derecho ? new Vector4(0f, radio, 0f, 0f) : new Vector4(radio, 0f, 0f, 0f);
            GUI.DrawTexture(boton, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, relleno, Vector4.zero, radios);
            // Halo al hacer clic.
            if (pulsado > 0f)
            {
                Rect halo = new Rect(boton.x - 2f * s, boton.y - 2f * s, boton.width + 4f * s, boton.height + 4f * s);
                GUI.DrawTexture(halo, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                                EstiloNeonIMGUI.ConAlfa(acento, 0.2f * pulsado * a), Vector4.zero, radios + Vector4.one * 2f * s);
            }
        }

        // Separaciones de los botones y contorno.
        Color linea = EstiloNeonIMGUI.ConAlfa(neon, 0.85f * a);
        EstiloNeonIMGUI.Rectangulo(new Rect(x + ancho * 0.5f - grosor * 0.5f, y, grosor, altoBotones), linea, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(x + grosor, y + altoBotones - grosor * 0.5f, ancho - grosor * 2f, grosor), linea, 0f);
        EstiloNeonIMGUI.BordeNeon(cuerpo, linea, s, radio);

        if (!string.IsNullOrEmpty(textoAviso))
        {
            if (estiloAviso == null) estiloAviso = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
            Font fuente = tema != null ? TemaUINeon.FuenteHUD() : null;
            if (fuente != null) estiloAviso.font = fuente;
            Rect r = new Rect(x + ancho + 8f * s, y, 300f * s, alto);
            EstiloNeonIMGUI.TextoNeon(estiloAviso, r, textoAviso, 17f * s, TextAnchor.MiddleLeft, EstiloNeonIMGUI.ConAlfa(neon, a), 1f);
        }
    }

    // La cámara mira a la boquilla y está a distancia de agarre.
    bool EstaApuntada(Ray rayo)
    {
        if (conectada || rb == null) return false;
        if (camaraJugador != null && Vector3.Distance(camaraJugador.position, rb.position) > distanciaMaximaAgarrar) return false;

        RaycastHit[] impactos = Physics.SphereCastAll(rayo, radioApuntado, distanciaMaximaAgarrar,
                                                      Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit impacto in impactos)
            if (impacto.collider != null && impacto.collider.attachedRigidbody == rb)
                return true;
        return false;
    }

    void FixedUpdate()
    {
        if (conectada || volviendo)
            return;

        // Se ha caído por un borde (o algo la ha empujado lejos hacia abajo): se recoge.
        if (!agarrada && rb.position.y < PosicionInicialMundo().y - caidaMaximaPermitida)
        {
            EmpezarRecogida();
            return;
        }

        if (!agarrada || puntoAgarre == null)
            return;

        Vector3 diferencia = puntoAgarre.position - rb.position;

        Vector3 fuerza = diferencia * fuerzaSeguimiento;

        fuerza -= rb.linearVelocity * amortiguacionSeguimiento;

        fuerza = Vector3.ClampMagnitude(
            fuerza,
            fuerzaMaxima
        );

        rb.AddForce(fuerza, ForceMode.Force);
    }

    // La manguera está estirada del todo y el jugador sigue tirando más allá.
    bool LlegaAlTope()
    {
        if (limite == null) limite = GetComponent<LimiteBoquillaManguera>();
        if (limite == null || limite.LongitudMaxima <= 0f || limite.manguera == null ||
            limite.manguera.puntoFijo == null || puntoAgarre == null)
            return false;

        Vector3 fijo = limite.manguera.puntoFijo.position;
        float largo = limite.LongitudMaxima;
        bool estirada = Vector3.Distance(fijo, rb.position) >= largo * 0.97f;
        bool tirandoMas = Vector3.Distance(fijo, puntoAgarre.position) >= largo + margenTironTope;
        return estirada && tirandoMas;
    }

    void Agarrar()
    {
        tiempoEnTope = 0f;
        // Si se estaba recogiendo, se corta y vuelve a ser física.
        PararRecogida();
        agarrada = true;
        rb.WakeUp();
        AudioManager.Play(Sonidos.MangueraCoger, transform.position);
    }

    void Soltar()
    {
        agarrada = false;
        EmpezarRecogida();
    }

    Vector3 PosicionInicialMundo()
    {
        if (sitioRecogida != null) return sitioRecogida.position;
        return transform.parent != null ? transform.parent.TransformPoint(posicionInicial) : posicionInicial;
    }

    Quaternion RotacionInicialMundo()
    {
        if (sitioRecogida != null) return sitioRecogida.rotation;
        return transform.parent != null ? transform.parent.rotation * rotacionInicial : rotacionInicial;
    }

#if UNITY_EDITOR
    // En Play no se guarda nada en la escena, así que se apunta la pose y se crea el sitio al salir de Play
    // (lo hace GuardarSitioRecogidaManguera, en Assets/Editor).
    [ContextMenu("Guardar posición actual como sitio de recogida")]
    void GuardarSitioRecogidaActual()
    {
        if (Application.isPlaying)
        {
            UnityEditor.SessionState.SetString("AgarrarManguera.SitioPendiente",
                JsonUtility.ToJson(new PoseSitioRecogida { nombre = name, posicion = transform.position, rotacion = transform.rotation }));
            LogJuego.Info("[Manguera] Sitio de recogida apuntado: se creará al salir de Play.", this);
        }
        else
        {
            CrearSitioRecogida(transform.position, transform.rotation);
        }
    }

    [System.Serializable]
    public class PoseSitioRecogida { public string nombre; public Vector3 posicion; public Quaternion rotacion; }

    public void CrearSitioRecogida(Vector3 posicion, Quaternion rotacion)
    {
        if (sitioRecogida == null)
        {
            GameObject sitio = new GameObject("SitioRecogidaManguera");
            UnityEditor.Undo.RegisterCreatedObjectUndo(sitio, "Sitio de recogida");
            sitio.transform.SetParent(transform.parent, false);
            UnityEditor.Undo.RecordObject(this, "Sitio de recogida");
            sitioRecogida = sitio.transform;
        }
        UnityEditor.Undo.RecordObject(sitioRecogida, "Sitio de recogida");
        sitioRecogida.SetPositionAndRotation(posicion, rotacion);
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.EditorUtility.SetDirty(sitioRecogida);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        LogJuego.Info("[Manguera] Sitio de recogida guardado en " + posicion, sitioRecogida);
    }
#endif

    void EmpezarRecogida()
    {
        if (volviendo || conectada) return;
        rutinaRecogida = StartCoroutine(Recoger());
    }

    void PararRecogida()
    {
        if (!volviendo) return;
        if (rutinaRecogida != null) StopCoroutine(rutinaRecogida);
        rutinaRecogida = null;
        volviendo = false;
        rb.isKinematic = eraCinematicoAntesDeRecoger;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    // Hacia dónde tira el cable: hacia un punto del tubo algo por detrás de la boquilla.
    // Cerca del final (o sin tubo) tira directo a su sitio.
    Vector3 DireccionPorElCable(Vector3 directo, float distanciaADestino)
    {
        if (!seguirRecorridoCable || manguera == null || manguera.CantidadPuntos < 3 ||
            distanciaADestino < distanciaGuiaCable * 1.5f)
            return directo;

        // Desde la boquilla hacia el carrete, el primer punto del tubo a la distancia guía.
        Vector3 origen = rb.position;
        for (int i = manguera.CantidadPuntos - 2; i >= 0; i--)
        {
            Vector3 aPunto = manguera.ObtenerPunto(i) - origen;
            float d = aPunto.magnitude;
            if (d >= distanciaGuiaCable)
            {
                // Mezcla suave con la dirección directa para que no se enrede en bucles del tubo.
                return Vector3.Slerp(aPunto / d, directo, 0.2f).normalized;
            }
        }
        return directo;
    }

    // La boquilla se recoge como un cable tirado por el carrete: sigue siendo física (cae por
    // gravedad, se arrastra por el suelo, se balancea y da tumbos) mientras una tensión que solo
    // tira (nunca empuja) la lleva hacia su sitio, acelerando poco a poco. Ya cerca, encaja suave.
    // Si se atasca en algo, termina el camino sola sin física para no quedarse tirada.
    IEnumerator Recoger()
    {
        volviendo = true;
        eraCinematicoAntesDeRecoger = rb.isKinematic;

        // Fase 1: tirón del cable con física.
        rb.isKinematic = false;
        rb.WakeUp();

        float distanciaInicio = Vector3.Distance(rb.position, PosicionInicialMundo());
        float tiempoMaximo = 2f + 4f * distanciaInicio / velocidadRecogida;
        float tiempo = 0f;
        float mejorDistancia = distanciaInicio;
        float tiempoSinAvanzar = 0f;

        while (true)
        {
            Vector3 aDestino = PosicionInicialMundo() - rb.position;
            float distancia = aDestino.magnitude;
            if (distancia <= distanciaEncaje) break;

            // El cable tira por donde va la manguera, no en línea recta: la boquilla sigue el
            // recorrido del tubo y es lo último en llegar, como la punta de un cable al enrollarse.
            Vector3 dir = DireccionPorElCable(aDestino / distancia, distancia);

            // Tope de altura: cerca o por encima del tope el cable ya no la sube más (solo la arrastra
            // en horizontal) y se le quita la velocidad hacia arriba que traiga.
            float tope = PosicionInicialMundo().y + alturaMaximaRecogida;
            float margenTope = tope - rb.position.y;
            if (margenTope < 0.3f && dir.y > 0f)
            {
                dir.y *= Mathf.Clamp01(margenTope / 0.3f);
                dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : aDestino / distancia;
            }
            if (margenTope < 0f && rb.linearVelocity.y > 0f)
            {
                Vector3 v = rb.linearVelocity;
                v.y = 0f;
                rb.linearVelocity = v;
            }

            // El carrete arranca suave y luego tira a velocidad constante.
            float velocidadObjetivo = velocidadRecogida * Mathf.Clamp01(tiempo / tiempoArranqueRecogida);
            // Frena un poco al llegar, como el carrete al terminar de enrollar.
            velocidadObjetivo *= Mathf.Clamp01(distancia / 1.5f) * 0.6f + 0.4f;

            float velocidadAlCable = Vector3.Dot(rb.linearVelocity, dir);
            if (velocidadAlCable < velocidadObjetivo)
                rb.AddForce(dir * (velocidadObjetivo - velocidadAlCable) * rigidezTiron, ForceMode.Acceleration);

            // Algo de rozamiento lateral para que no oscile eternamente.
            Vector3 velocidadLateral = rb.linearVelocity - dir * Vector3.Dot(rb.linearVelocity, dir);
            rb.AddForce(-velocidadLateral * amortiguacionLateralRecogida, ForceMode.Acceleration);

            // Atascos: si no se acerca en un rato (o tarda demasiado), se acaba sin física.
            // (Seguir el cable puede alejarla un momento del destino, así que moverse también cuenta.)
            bool avanza = distancia < mejorDistancia - 0.05f || velocidadAlCable > 0.25f;
            if (distancia < mejorDistancia) mejorDistancia = distancia;
            if (avanza) tiempoSinAvanzar = 0f;
            else tiempoSinAvanzar += Time.fixedDeltaTime;
            if (tiempoSinAvanzar > 0.75f || tiempo > tiempoMaximo) break;

            tiempo += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        // Llegada natural: ya cerca, el cable deja de tirar poco a poco y la boquilla se queda
        // como caiga (colgando o tirada), sin colocarse perfecta ni girar a su rotación inicial.
        if (llegadaNatural && Vector3.Distance(rb.position, PosicionInicialMundo()) <= distanciaEncaje * 2f)
        {
            for (float t = 0f; t < tiempoAsentarse; t += Time.fixedDeltaTime)
            {
                float k = 1f - t / tiempoAsentarse; // el tirón se apaga
                Vector3 aDestino = PosicionInicialMundo() - rb.position;
                if (aDestino.y > 0f) aDestino.y *= 0.3f; // casi no la sube: que cuelgue
                rb.AddForce(aDestino * rigidezTiron * 0.5f * k * k, ForceMode.Acceleration);
                rb.AddForce(-rb.linearVelocity * amortiguacionLateralRecogida * k, ForceMode.Acceleration);

                if (rb.position.y > PosicionInicialMundo().y + alturaMaximaRecogida && rb.linearVelocity.y > 0f)
                {
                    Vector3 v = rb.linearVelocity;
                    v.y = 0f;
                    rb.linearVelocity = v;
                }
                yield return new WaitForFixedUpdate();
            }

            volviendo = false;
            rutinaRecogida = null;
            yield break;
        }

        // Fase 2: encaje final en su sitio (corto y suave, conservando la inercia que traía).
        // Solo si se ha atascado lejos (o la llegada natural está apagada).
        Vector3 velocidadLlegada = rb.linearVelocity;
        rb.isKinematic = true;

        Vector3 desde = rb.position;
        Quaternion rotacionDesde = rb.rotation;
        float distanciaFinal = Vector3.Distance(desde, PosicionInicialMundo());
        float duracion = Mathf.Clamp(distanciaFinal / Mathf.Max(velocidadRecogida * 0.6f, 0.1f), 0.2f, 2.5f);
        float arco = Mathf.Min(alturaArcoRecogida, distanciaFinal * 0.25f);

        for (float t = 0f; t < duracion; t += Time.fixedDeltaTime)
        {
            float u = t / duracion;
            // Empieza con la velocidad que traía y termina parada (Hermite).
            float k = u * u * (3f - 2f * u);
            Vector3 inercia = velocidadLlegada * duracion * (u - 2f * u * u + u * u * u);
            Vector3 punto = Vector3.Lerp(desde, PosicionInicialMundo(), k) + inercia
                            + Vector3.up * Mathf.Sin(k * Mathf.PI) * arco;
            // Mismo tope en el encaje final (sin bajarla si ya venía de más arriba).
            float topeEncaje = Mathf.Max(PosicionInicialMundo().y + alturaMaximaRecogida, Mathf.Lerp(desde.y, PosicionInicialMundo().y, k));
            punto.y = Mathf.Min(punto.y, topeEncaje);
            rb.MovePosition(punto);
            if (!llegadaNatural) rb.MoveRotation(Quaternion.Slerp(rotacionDesde, RotacionInicialMundo(), k));
            yield return new WaitForFixedUpdate();
        }

        rb.position = PosicionInicialMundo();
        if (!llegadaNatural) rb.rotation = RotacionInicialMundo();
        rb.isKinematic = eraCinematicoAntesDeRecoger;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.WakeUp();
        volviendo = false;
        rutinaRecogida = null;
    }

    /// <summary>
    /// Carga de partida: deja la manguera ya enchufada a la nave (sin esperar a la válvula ni al retraso).
    /// </summary>
    public void RestaurarConectada()
    {
        if (conectada || puntoConexionNave == null) return;
        if (rutinaRecogida != null) { StopCoroutine(rutinaRecogida); rutinaRecogida = null; }
        volviendo = false;
        if (rb == null) rb = GetComponent<Rigidbody>();
        ConectarANave(true);
    }

    void ConectarANave(bool inmediato = false)
    {
        agarrada = false;
        conectada = true;

        // Detener el movimiento de la boquilla.
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // Desactivar el limite fisico mientras está conectada.
        ConfigurableJoint union =
            GetComponent<ConfigurableJoint>();

        if (union != null)
            Destroy(union);

        rb.useGravity = false;
        rb.isKinematic = true;

        // Encajar la boquilla y hacerla hija de la nave.
        MangueraFisica mangueraFisica =
    GetComponentInParent<MangueraFisica>();
        transform.SetParent(puntoConexionNave);

        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;

        if (mangueraFisica != null)
            mangueraFisica.TensarAlConectar();

        LogJuego.Info("MANGUERA CONECTADA A LA NAVE");
        if (!inmediato) AudioManager.Play(Sonidos.MangueraCoger, transform.position); // al enchufarla (no al cargar partida)
        OnMangueraConectada?.Invoke();

        if (retrasoCambioAlConectar > 0f && !inmediato)
            StartCoroutine(CambiarTrasRetraso(mangueraFisica));
        else
            CambiarPorObjetoConectado(mangueraFisica);
    }

    System.Collections.IEnumerator CambiarTrasRetraso(MangueraFisica mangueraFisica)
    {
        yield return new WaitForSeconds(retrasoCambioAlConectar);
        CambiarPorObjetoConectado(mangueraFisica);
    }

    // Sustituye la manguera física por el objeto configurado.
    // Ojo: al conectar, la boquilla pasa a ser hija de la nave, así que desactivar
    // MangueraSistema ya no la oculta; por eso por defecto se desactivan las dos.
    void CambiarPorObjetoConectado(MangueraFisica mangueraFisica)
    {
        if (objetoActivarAlConectar != null)
            objetoActivarAlConectar.SetActive(true);

        if (objetosDesactivarAlConectar != null && objetosDesactivarAlConectar.Length > 0)
        {
            foreach (GameObject objeto in objetosDesactivarAlConectar)
            {
                if (objeto != null)
                    objeto.SetActive(false);
            }

            // La boquilla va la última: al desactivarse a sí misma se detiene este script.
            if (desactivarBoquillaAlConectar)
                gameObject.SetActive(false);

            return;
        }

        if (mangueraFisica != null)
            mangueraFisica.gameObject.SetActive(false);

        // La boquilla va la última: al desactivarse a sí misma se detiene este script.
        gameObject.SetActive(false);
    }
}