using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public partial class BotRecolector : MonoBehaviour
{
    public enum EstadoBot
    {
        Buscando,
        YendoAPiedra,
        LlevandoPiedra,
        EntregandoPiedra,
        Esperando,

        // Escalada:
        PreparandoEscalada,
        Escalando,
        SaliendoEscalada,

        // Descenso:
        YendoABordeDescenso,
        PreparandoDescenso,
        Descendiendo,
        SaliendoDescenso,

        // Cadena especial:
        // Bot -> Procesadora -> espera -> piedra procesada -> Agujero.
        YendoAEsperaSalidaProcesadora,
        EsperandoSalidaProcesadora,
        YendoAPiedraProcesada
    }



    private EstadisticasBot estadisticasBot;

    private ConfiguracionBot.DestinoTrabajo
    destinoPiedraActual =
        ConfiguracionBot.DestinoTrabajo.Agujero;

    // =====================================================
    // ESTADO
    // =====================================================

    [Header("Estado")]

    [SerializeField]
    private EstadoBot estadoActual =
        EstadoBot.Buscando;


    // =====================================================
    // INICIO
    // =====================================================

    [Header("Inicio")]

    public bool aparecerEnParkingAlIniciar =
        true;


    public bool empezarEnPausa =
        true;


    // =====================================================
    // REFERENCIAS
    // =====================================================

    [Header("Referencias")]

    public Transform puntoAgarre;


    [Header("Desprendimiento por patada")]
    [Min(0f)] public float impulsoHorizontalDesprendimiento = 0.85f;
    [Min(0f)] public float impulsoVerticalDesprendimiento = 0.55f;
    [Min(0f)] public float impulsoAngularDesprendimiento = 0.15f;



    [Header("Procesadora")]

    public MaquinaErosion maquinaErosion;

    public float distanciaEntregaProcesadora =
        1.5f;


    [Header("Espera salida procesadora")]

    [Tooltip(
        "Distancia a la que el Bot considera que ha llegado " +
        "al punto de espera de la salida."
    )]
    public float distanciaLlegadaEsperaProcesadora =
        0.8f;


    [Tooltip(
        "Tiempo máximo que el Bot esperará su piedra antes " +
        "de abandonar esta tarea por seguridad."
    )]
    public float tiempoMaximoEsperaProcesadora =
        15f;


    [Tooltip(
        "Pequeño retardo después de que la piedra salga para " +
        "dar tiempo a que la física la deje caer."
    )]
    public float retardoRecogidaProcesada =
        0.35f;


    [Tooltip(
        "Radio usado para buscar NavMesh cerca de la piedra " +
        "recién expulsada."
    )]
    public float radioNavMeshPiedraProcesada =
        3f;


    [Tooltip(
        "Velocidad máxima de la piedra para que el Bot intente recogerla."
    )]
    public float velocidadMaximaRecogerProcesada =
        1.5f;

    // =====================================================
    // GESTOR GLOBAL
    // =====================================================

    [Header("Gestor Global de Piedras")]

    public GestorPiedras gestorPiedras;


    // =====================================================
    // ENTREGA
    // =====================================================

    [Header("Sistema de Entrega")]

    public GestorPuntosEntregaBots gestorPuntosEntrega;

    public Transform puntoEntradaAgujero;

    public AgujeroSimple agujeroDestino;

    public float distanciaEntrega =
        1.5f;

    [Header("Zona Piedras - nuevo destino de entrega")]
    [Tooltip("Zona en la que se dejan las piedras sin procesarlas ni destruirlas.")]
    public ZonaPiedras zonaPiedras;

    [Min(0.2f)] public float distanciaEntregaZonaPiedras = 1.5f;
    [Min(0.05f)] public float duracionLanzamientoZonaPiedras = 0.45f;
    [Min(0f)] public float alturaArcoZonaPiedras = 0.35f;

    // Este punto se utiliza solo para la zona, sin ocupar reservas del agujero.
    private bool puntoReservadoEsZonaPiedras = false;

    public float duracionLanzamiento =
        0.5f;

    public float alturaArcoLanzamiento =
        2f;

    public float velocidadGiroLanzamiento =
        360f;


    [Header("Entrega visual al agujero")]

    [Tooltip(
        "Antes de soltar la piedra, el Bot intenta mirar hacia la boca del agujero."
    )]
    public bool orientarAntesDeLanzar =
        true;


    [Tooltip(
        "Velocidad de orientación final hacia el agujero, en grados por segundo."
    )]
    public float velocidadGiroEntrega =
        180f;


    [Tooltip(
        "Tiempo máximo que dedicamos a orientar el cuerpo antes de lanzar."
    )]
    public float tiempoMaximoOrientacionEntrega =
        0.45f;


    [Tooltip(
        "Límite visual de altura del arco. Evita lanzamientos gigantes aunque " +
        "Altura Arco Lanzamiento tenga un valor antiguo muy alto."
    )]
    public float alturaMaximaArcoEntrega =
        0.45f;


    [Tooltip(
        "Tiempo de la pequeña caída visual desde la boca hasta el interior."
    )]
    public float duracionCaidaDentroAgujero =
        0.18f;


    [Tooltip(
        "Cuánto baja visualmente la piedra dentro del agujero antes de contar la entrega."
    )]
    public float profundidadVisualAgujero =
        0.35f;


    [Header("Debug lanzamiento al agujero")]

    [Tooltip(
        "Dibuja en la Scene la trayectoria prevista del lanzamiento. " +
        "Amarillo = arco hasta la boca. Rojo = caída visual dentro del agujero."
    )]
    public bool mostrarDebugTrazadaLanzamiento =
        true;


    [Tooltip(
        "Cantidad de segmentos usados para dibujar la curva de debug."
    )]
    [Range(4, 100)]
    public int segmentosDebugTrazadaLanzamiento =
        30;


    [Tooltip(
        "Segundos que permanece visible la trazada hecha con Debug.DrawLine."
    )]
    public float duracionDebugTrazada =
        4f;


    // =====================================================
    // PARKING
    // =====================================================

    [Header("Parking")]

    public GestorPuntosEsperaBots gestorPuntosEspera;

    public float distanciaLlegadaParking =
        0.6f;

    public float intervaloBusquedaEnEspera =
        1f;


    // =====================================================
    // BÚSQUEDA GLOBAL
    // =====================================================

    [Header("Búsqueda Global")]

    public string tagPiedra =
        "Piedra";


    public float tiempoEntreBusquedas =
        0.5f;


    [Tooltip(
        "Solo se mantiene para compatibilidad. " +
        "La búsqueda actual es global."
    )]
    public float radioBusqueda =
        20f;


    // =====================================================
    // PIEDRAS INACCESIBLES
    // =====================================================

    [Header("Piedras Inaccesibles")]

    public float tiempoIgnorarPiedraInaccesible =
        3f;


    public float distanciaMaximaPiedraANavMesh =
        1.5f;


    public float intervaloRevalidacionObjetivo =
        0.4f;




    // =====================================================
    // RECOGIDA
    // =====================================================

    [Header("Recogida")]

    public float distanciaRecogida =
        1.5f;


    // =====================================================
    // ANTI ATASCO
    // =====================================================

    [Header("Anti-Atasco")]

    public float intervaloComprobacionAtasco =
        0.75f;


    public float distanciaMinimaAvance =
        0.15f;


    public float tiempoMaximoAtascado =
        2f;


    public int maxReintentosRuta =
        2;


    // =====================================================
    // INTERACCIÓN
    // =====================================================

    [Header("Interacción con jugador")]

    public float velocidadGiroInteraccion =
        6f;


    // =====================================================
    // MOVIMIENTO - GIRO PROGRESIVO
    // =====================================================

    [Header("Movimiento - Giro progresivo")]

    [Tooltip(
        "Si está activo, el Bot no hace giros bruscos ni se para para girar. " +
        "Rota de forma progresiva mientras avanza."
    )]
    public bool usarGiroProgresivo =
        true;


    [Tooltip(
        "Velocidad máxima de rotación del Bot en grados por segundo. " +
        "Un valor más bajo produce curvas más amplias y suaves."
    )]
    public float velocidadGiroMovimiento =
        110f;


    [Tooltip(
        "A partir de este ángulo el Bot empieza a reducir su velocidad " +
        "de avance para dar tiempo a las patas a recolocarse."
    )]
    [Range(0f, 180f)]
    public float anguloInicioReducirVelocidad =
        20f;


    [Tooltip(
        "Ángulo a partir del cual se aplica la velocidad mínima de giro."
    )]
    [Range(1f, 180f)]
    public float anguloVelocidadMinima =
        110f;


    [Tooltip(
        "Fracción de la velocidad normal que conserva el Bot durante " +
        "un giro muy grande. 0.20 significa un 20%."
    )]
    [Range(0.05f, 1f)]
    public float factorVelocidadMinimaGiro =
        0.20f;


    [Tooltip(
        "Rapidez con la que la velocidad se adapta al ángulo. " +
        "Valores mayores reaccionan más rápido."
    )]
    public float suavizadoVelocidadPorGiro =
        7f;


    // =====================================================
    // ESCALADA - PASO 1
    // =====================================================

    [Header("Escalada - Preparación")]

    [Tooltip(
        "Detector que avisa al Bot cuando tiene delante una pared escalable. " +
        "Si se deja vacío, se busca automáticamente en este mismo GameObject."
    )]
    public DetectorEscalada detectorEscalada;


    [Tooltip(
        "Gestor de las seis patas. Se usa para cambiar progresivamente " +
        "la normal de apoyo desde el suelo hacia la pared."
    )]
    public GestorPatasArana gestorPatasArana;


    [Tooltip(
        "Tiempo que tardan las patas en cambiar su normal de apoyo " +
        "desde Vector3.up hasta la normal de la pared."
    )]
    [Min(0.05f)]
    public float duracionTransicionPatasPared =
        0.75f;


    [Header("Escalada - Entrada natural a pared")]

    [Tooltip(
        "Si está activo, las patas delanteras buscan la pared antes de que " +
        "el cuerpo empiece a inclinarse. Evita que las patas atraviesen la pared."
    )]
    public bool usarEntradaEscaladaNatural =
        true;


    [Tooltip(
        "Duración total de la entrada natural suelo -> pared."
    )]
    [Min(0.10f)]
    public float duracionEntradaEscaladaNatural =
        1.00f;


    [Tooltip(
        "Fracción de la transición que esperamos antes de empezar a mover el cuerpo. " +
        "Da tiempo a que las patas delanteras apoyen primero."
    )]
    [Range(0f, 0.60f)]
    public float retrasoCuerpoEntradaEscalada =
        0.28f;


    [Header("Escalada - Transición visual del cuerpo")]

    [Tooltip(
        "Raíz visual de la araña. Debe ser SpiderVisual, NO el Bot raíz. " +
        "Si queda vacío se intenta obtener automáticamente desde GestorPatasArana."
    )]
    public Transform spiderVisual;


    [Tooltip(
        "Cuánto se acerca visualmente SpiderVisual hacia la pared durante " +
        "la transición. Valores pequeños evitan atravesar la pared."
    )]
    [Min(0f)]
    public float acercamientoVisualPared =
        0.12f;


    [Tooltip(
        "Cuánto sube visualmente SpiderVisual mientras gira hacia la pared. " +
        "Ayuda a que el cuerpo no barra el suelo al rotar."
    )]
    [Min(0f)]
    public float elevacionVisualTransicion =
        0.18f;


    [Tooltip(
        "Si está activo, SpiderVisual rota progresivamente hasta quedar " +
        "con su eje Up alineado con la normal de la pared y su Forward subiendo."
    )]
    public bool rotarVisualHaciaPared =
        true;


    [Header("Escalada - Movimiento por pared")]

    [Tooltip(
        "Velocidad con la que el Bot sube por la pared durante esta primera prueba. " +
        "Conviene empezar despacio para que las patas puedan recolocarse."
    )]
    [Min(0.05f)]
    public float velocidadEscalada =
        0.65f;


    [Tooltip(
        "Distancia máxima que sube en esta fase de prueba. Al alcanzarla se queda " +
        "quieto en la pared; todavía no hacemos la salida por el borde superior."
    )]
    [Min(0.1f)]
    public float distanciaMaximaPruebaEscalada =
        2.0f;


    [Tooltip(
        "Si está activo, la escalada se detiene al alcanzar la distancia de prueba."
    )]
    public bool limitarDistanciaPruebaEscalada =
        true;


    [Tooltip(
        "Distancia del raycast que comprueba que sigue existiendo pared escalable " +
        "delante del cuerpo mientras sube."
    )]
    [Min(0.1f)]
    public float distanciaComprobacionParedEscalada =
        1.5f;


    [Tooltip(
        "Separa el origen del raycast un poco hacia fuera de la pared para evitar " +
        "que empiece dentro del collider."
    )]
    [Min(0f)]
    public float separacionOrigenRaycastEscalada =
        0.35f;


    [Header("Escalada - Detección del borde superior")]

    [Tooltip(
        "Activa la detección del suelo superior cuando deja de verse la pared."
    )]
    public bool detectarBordeSuperior =
        true;


    [Tooltip(
        "Layers válidas para el suelo superior. " +
        "Normalmente Floor y, si la parte superior pertenece al mismo collider, Escalable."
    )]
    public LayerMask capaSueloSalidaEscalada;


    [Tooltip(
        "Cuánto avanzamos el punto de sondeo hacia el interior de la plataforma " +
        "desde la cara de la pared."
    )]
    [Min(0f)]
    public float avanceSondeoBorde =
        0.45f;


    [Tooltip(
        "Cuánto elevamos el origen del raycast por encima del cuerpo visual " +
        "para buscar la superficie superior."
    )]
    [Min(0f)]
    public float alturaSondeoBorde =
        0.80f;


    [Tooltip(
        "Distancia máxima del raycast vertical hacia abajo que busca el suelo superior."
    )]
    [Min(0.1f)]
    public float distanciaRaycastSueloSuperior =
        1.50f;


    [Header("Escalada - Salida al suelo (Paso 5B)")]

    [Tooltip(
        "Cuando se detecta correctamente el borde superior, inicia automáticamente " +
        "la transición pared -> suelo."
    )]
    public bool salirAutomaticamenteAlDetectarBorde =
        true;


    [Tooltip(
        "Duración de la transición completa desde la pose vertical de pared " +
        "hasta la pose normal sobre el suelo superior."
    )]
    [Min(0.05f)]
    public float duracionTransicionSalidaSuelo =
        0.90f;


    [Tooltip(
        "Distancia adicional que el Bot avanza hacia el interior de la plataforma " +
        "después del punto de suelo detectado."
    )]
    [Min(0f)]
    public float distanciaEntradaSueloSuperior =
        0.20f;


    [Tooltip(
        "Pequeño arco vertical durante el paso por encima del borde. " +
        "Ayuda a que el cuerpo no roce el canto."
    )]
    [Min(0f)]
    public float alturaArcoSalidaBorde =
        0.18f;

    [Header("Coronación natural - patas delanteras primero")]
    [Tooltip("Busca suelo desde los targets delanteros ANTES de perder contacto con la pared.")]
    public bool usarCoronacionNatural = true;

    [Tooltip("Tiempo máximo de espera del apoyo delantero antes de recurrir a la salida tradicional.")]
    [Min(0.2f)] public float tiempoMaximoApoyoDelantero = 3f;

    [Tooltip("Altura máxima del arco del cuerpo cuando se ha conseguido apoyo delantero.")]
    [Min(0f)] public float arcoMaximoCoronacion = 0.025f;


    [Tooltip(
        "Radio usado para localizar NavMesh alrededor del punto de salida superior."
    )]
    [Min(0.1f)]
    public float radioBuscarNavMeshSalida =
        1.50f;


    [Tooltip(
        "Si está activo, la araña no comienza la salida si no existe NavMesh " +
        "válido en la plataforma superior."
    )]
    public bool exigirNavMeshEnSalida =
        true;


    [Header("Escalada - Conexiones entre NavMesh")]

    [Tooltip(
        "Permite considerar piedras situadas en otra isla de NavMesh si existe " +
        "una ConexionEscalada válida que una ambos niveles."
    )]
    public bool usarConexionesEscaladaParaPiedras =
        true;


    [Tooltip(
        "Distancia a uno de los puntos de entrada de la conexión para comenzar " +
        "la transición de subida o bajada."
    )]
    [Min(0.10f)]
    public float distanciaLlegadaConexionEscalada =
        0.55f;


    [Tooltip(
        "Muestra mensajes de selección y uso de rutas mediante conexiones de escalada."
    )]
    public bool debugConexionesEscalada =
        false;


    [Header("Escalada - Descenso (Paso 6)")]

    [Tooltip(
        "Permite que el Bot regrese por la misma pared que utilizó para subir " +
        "cuando el destino de entrega está en otra isla de NavMesh."
    )]
    public bool permitirDescensoAutomatico =
        true;


    [Tooltip(
        "Distancia a la que consideramos que el Bot ha regresado al punto " +
        "superior desde el que comenzó a caminar por la plataforma."
    )]
    [Min(0.05f)]
    public float distanciaLlegadaBordeDescenso =
        0.35f;


    [Tooltip(
        "Tiempo de la transición suelo superior -> pared."
    )]
    [Min(0.05f)]
    public float duracionEntradaDescenso =
        0.80f;


    [Tooltip(
        "Velocidad de bajada por la pared. " +
        "Puede ser igual o ligeramente menor que Velocidad Escalada."
    )]
    [Min(0.05f)]
    public float velocidadDescenso =
        0.60f;


    [Tooltip(
        "Si está activo, la araña gira 180 grados sobre la pared antes de bajar " +
        "para descender con la cabeza orientada hacia el suelo."
    )]
    public bool bajarCabezaPrimero =
        true;


    [Tooltip(
        "Mantiene forzada la orientación de SpiderVisual durante toda la bajada: " +
        "Forward hacia el suelo y Up pegado a la normal de la pared. " +
        "Evita que otro sistema lo vuelva a girar mientras desciende."
    )]
    public bool bloquearOrientacionDescenso =
        true;


    [Tooltip(
        "Distancia al suelo inferior a la que dejamos de bajar en vertical " +
        "y empezamos la salida natural: patas delanteras al suelo -> cuerpo -> patas traseras."
    )]
    [Min(0.10f)]
    public float distanciaInicioSalidaNaturalDescenso =
        0.55f;


    [Tooltip(
        "Tiempo de la transición natural pared -> suelo inferior."
    )]
    [Min(0.05f)]
    public float duracionSalidaDescenso =
        0.90f;


    [Tooltip(
        "Distancia al punto inferior guardado para considerar terminada la bajada."
    )]
    [Min(0.02f)]
    public float toleranciaLlegadaSueloDescenso =
        0.10f;


    [Tooltip(
        "Radio para recuperar el NavMesh inferior al terminar el descenso."
    )]
    [Min(0.1f)]
    public float radioNavMeshDescenso =
        1.50f;


    [Tooltip(
        "Muestra mensajes cuando el Bot conserva una piedra como objetivo " +
        "y entra en PreparandoEscalada."
    )]
    public bool debugEscalada =
        false;


    // =====================================================
    // DEBUG
    // =====================================================

    [Header("Debug búsqueda")]

    public bool debugBusqueda =
        false;


    // =====================================================
    // INTERNAS
    // =====================================================

    private NavMeshAgent agente;

    private ConfiguracionBot configuracionBot;

    private Rigidbody piedraObjetivo;

    private Transform puntoLlegadaReservado;

    private Transform puntoEsperaReservado;


    private float temporizadorBusqueda;

    private float temporizadorBusquedaEnEspera;

    private float temporizadorRevalidacionObjetivo;


    // =====================================================
    // CADENA PROCESADORA
    // =====================================================

    // Referencia exacta a la piedra que este Bot ha metido
    // en la procesadora y está esperando recuperar.
    private Rigidbody piedraEsperadaProcesadora;

    private float temporizadorEsperaProcesadora;

    private float temporizadorRetardoProcesada;


    private bool pausaForzada =
        false;

    private bool parkingForzado =
        false;


    // =====================================================
    // INTERACCIÓN
    // =====================================================

    private bool enInteraccion =
        false;

    private Transform jugadorInteraccion;


    // =====================================================
    // GIRO PROGRESIVO
    // =====================================================

    private float velocidadBaseAgente =
        0f;

    private float factorVelocidadGiroActual =
        1f;


    // =====================================================
    // ESCALADA INTERNA
    // =====================================================

    private bool transicionPatasEscaladaSolicitada =
        false;

    private bool mensajeTransicionPatasTerminada =
        false;

    private Vector3 normalParedEscalada =
        Vector3.up;


    // Entrada natural suelo -> pared.
    private bool entradaEscaladaNaturalEnCurso =
        false;

    private float tiempoEntradaEscaladaNatural =
        0f;


    // =====================================================
    // CONEXIÓN DE ESCALADA PARA PIEDRAS EN OTRA ISLA NAVMESH
    // =====================================================

    private enum SentidoConexionEscaladaObjetivo
    {
        Ninguno,
        Subir,
        Bajar
    }


    private ConexionEscalada conexionEscaladaObjetivo =
        null;

    private SentidoConexionEscaladaObjetivo sentidoConexionEscaladaObjetivo =
        SentidoConexionEscaladaObjetivo.Ninguno;

    private Vector3 puntoEntradaConexionEscaladaObjetivo =
        Vector3.zero;

    // Evita recalcular el grafo completo cada fotograma si no hay ruta.
    private float siguienteIntentoPlanEntrega = 0f;



    // =====================================================
    // TRANSICIÓN VISUAL DEL CUERPO
    // =====================================================

    private bool transicionVisualEscaladaPreparada =
        false;

    private Vector3 posicionInicioVisualEscalada;

    private Vector3 posicionObjetivoVisualEscalada;

    private Quaternion rotacionInicioVisualEscalada;

    private Quaternion rotacionObjetivoVisualEscalada;


    // =====================================================
    // MOVIMIENTO POR PARED
    // =====================================================

    private Vector3 posicionInicioMovimientoEscalada;

    [SerializeField]
    private float distanciaRecorridaEscalada =
        0f;

    [SerializeField]
    private bool paredPresenteDuranteEscalada =
        false;

    [SerializeField]
    private bool escaladaDetenidaEnPrueba =
        false;

    private bool mensajeFinPruebaEscaladaMostrado =
        false;


    [SerializeField]
    private bool bordeSuperiorDetectado =
        false;


    [SerializeField]
    private Vector3 puntoSueloSuperior =
        Vector3.zero;


    [SerializeField]
    private Vector3 normalSueloSuperior =
        Vector3.up;


    // =====================================================
    // PASO 5B - SALIDA DE LA PARED AL SUELO
    // =====================================================

    private bool salidaEscaladaPreparada =
        false;

    private float tiempoSalidaEscalada =
        0f;

    private bool apoyosDelanterosDetectadosCoronacion = false;
    private bool esperandoApoyosDelanteros = false;
    private bool coronacionConApoyos = false;
    private float temporizadorApoyoDelantero = 0f;
    private Vector3 apoyoDelanteroIzquierdo;
    private Vector3 apoyoDelanteroDerecho;

    private Vector3 posicionInicioRaizSalida;

    private Vector3 posicionObjetivoRaizSalida;

    private Vector3 posicionInicioLocalVisualSalida;

    private Quaternion rotacionInicioLocalVisualSalida;

    private Vector3 posicionLocalVisualSuelo;

    private Quaternion rotacionLocalVisualSuelo;

    private bool poseLocalVisualSueloGuardada =
        false;

    [SerializeField]
    private bool navMeshSalidaEncontrado =
        false;

    [SerializeField]
    private Vector3 puntoNavMeshSalida =
        Vector3.zero;


    // =====================================================
    // PASO 6 - DESCENSO POR LA MISMA PARED
    // =====================================================

    [SerializeField]
    private bool datosDescensoDisponibles =
        false;


    [SerializeField]
    private Vector3 puntoNavMeshInferiorEscalada =
        Vector3.zero;


    [SerializeField]
    private Vector3 puntoRaizParedSuperiorDescenso =
        Vector3.zero;


    [SerializeField]
    private Vector3 puntoNavMeshSuperiorDescenso =
        Vector3.zero;


    private Quaternion rotacionRaizParedDescenso =
        Quaternion.identity;


    private Vector3 posicionLocalVisualParedDescenso;

    private Quaternion rotacionLocalVisualParedDescenso;

    private Quaternion rotacionLocalVisualParedDescensoCabezaPrimero =
        Quaternion.identity;


    private Vector3 posicionInicioRaizEntradaDescenso;

    private Quaternion rotacionInicioRaizEntradaDescenso;

    private Vector3 posicionInicioLocalVisualEntradaDescenso;

    private Quaternion rotacionInicioLocalVisualEntradaDescenso;


    // Paso 6D: salida natural al suelo inferior.
    private Vector3 posicionInicioRaizSalidaDescenso;

    private Quaternion rotacionInicioRaizSalidaDescenso;

    private Quaternion rotacionObjetivoRaizSalidaDescenso;

    private Quaternion rotacionInicioVisualMundoSalidaDescenso;

    private Quaternion rotacionObjetivoVisualMundoSalidaDescenso;


    private float tiempoTransicionDescenso =
        0f;


    private bool descensoPreparado =
        false;


    // =====================================================
    // PIEDRAS IGNORADAS
    // =====================================================

    private readonly Dictionary<Rigidbody, float>
        piedrasIgnoradasHasta =
        new Dictionary<Rigidbody, float>();


    // =====================================================
    // ANTI ATASCO INTERNO
    // =====================================================

    private Vector3 ultimaPosicionAntiAtasco;

    private float temporizadorAntiAtasco;

    private float tiempoAtascado;

    private int reintentosRuta;


    // =====================================================
    // START
    // =====================================================

    private void Start()
    {
        // =====================================================
        // COMPONENTES DEL BOT
        // =====================================================

        agente =
            GetComponent<NavMeshAgent>();


        // =====================================================
        // ROTACIÓN CONTROLADA POR EL BOT
        // =====================================================
        //
        // Con giro progresivo dejamos que NavMesh calcule la ruta,
        // pero controlamos manualmente la orientación. También
        // guardamos la velocidad base para reducirla únicamente
        // mientras la curva sea cerrada.
        // =====================================================

        if (agente != null)
        {
            velocidadBaseAgente =
                agente.speed;

            factorVelocidadGiroActual =
                1f;

            agente.updateRotation =
                !usarGiroProgresivo;
        }


        configuracionBot =
            GetComponent<ConfiguracionBot>();


        // =====================================================
        // DETECTOR DE ESCALADA
        // =====================================================

        if (detectorEscalada == null)
        {
            detectorEscalada =
                GetComponent<DetectorEscalada>();
        }


        // =====================================================
        // GESTOR DE PATAS
        // =====================================================

        if (gestorPatasArana == null)
        {
            gestorPatasArana =
                GetComponentInChildren<GestorPatasArana>(
                    true
                );
        }


        // =====================================================
        // SPIDER VISUAL
        // =====================================================

        if (spiderVisual == null &&
            gestorPatasArana != null)
        {
            // En nuestra jerarquía GestorPatas vive dentro de SpiderVisual.
            // Usamos su padre como raíz visual para no inclinar el Bot raíz
            // ni pelear con el NavMeshAgent.
            spiderVisual =
                gestorPatasArana.transform.parent;
        }


        // Guardamos una sola vez la pose local NORMAL de suelo.
        // Al salir de la pared volveremos exactamente a esta pose,
        // aunque el Bot raíz se haya desplazado varios metros escalando.
        if (spiderVisual != null)
        {
            posicionLocalVisualSuelo =
                spiderVisual.localPosition;

            rotacionLocalVisualSuelo =
                spiderVisual.localRotation;

            poseLocalVisualSueloGuardada =
                true;
        }


        // =====================================================
        // GESTOR GLOBAL DE PIEDRAS
        // =====================================================

        if (gestorPiedras == null)
        {
            gestorPiedras =
                GestorPiedras.Instancia;
        }


        // =====================================================
        // PUNTOS DE ENTREGA DEL AGUJERO
        // =====================================================

        if (gestorPuntosEntrega == null)
        {
            gestorPuntosEntrega =
                FindAnyObjectByType<
                    GestorPuntosEntregaBots
                >();
        }

        estadisticasBot =
    GetComponent<EstadisticasBot>();

        // =====================================================
        // PARKING
        // =====================================================

        if (gestorPuntosEspera == null)
        {
            gestorPuntosEspera =
                FindAnyObjectByType<
                    GestorPuntosEsperaBots
                >();
        }


        // =====================================================
        // AGUJERO
        // =====================================================

        if (agujeroDestino == null)
        {
            agujeroDestino =
                FindAnyObjectByType<
                    AgujeroSimple
                >();
        }


        // =====================================================
        // PROCESADORA
        // IMPORTANTE: BUSCARLA ANTES DEL RETURN DEL PARKING
        // =====================================================

        if (maquinaErosion == null)
        {
            maquinaErosion =
                FindAnyObjectByType<
                    MaquinaErosion
                >(
                    FindObjectsInactive.Include
                );
        }


        // =====================================================
        // ZONA PIEDRAS (puede estar asignada directamente o en la escena)
        // =====================================================
        if (zonaPiedras == null)
        {
            zonaPiedras = FindAnyObjectByType<ZonaPiedras>();
        }

        // =====================================================
        // DEBUG DE REFERENCIAS
        // =====================================================

        if (debugBusqueda)
        {
            LogJuego.Info(
                name +
                " | GestorPiedras: " +
                (gestorPiedras != null) +
                " | Procesadora: " +
                (maquinaErosion != null)
            );
        }


        ResetearAntiAtasco();


        // =====================================================
        // APARECER EN PARKING
        // =====================================================

        if (aparecerEnParkingAlIniciar)
        {
            if (ColocarEnParkingInicial())
            {
                return;
            }
        }


        // =====================================================
        // SI NO PUDO IR AL PARKING
        // =====================================================

        estadoActual =
            EstadoBot.Buscando;


        if (empezarEnPausa)
        {
            pausaForzada =
                true;


            if (configuracionBot != null)
            {
                configuracionBot.modoActual =
                    ConfiguracionBot.ModoBot.Pausa;
            }
        }
    }


    // =====================================================
    // UPDATE
    // =====================================================

    private void Update()
    {
        // =================================================
        // HABLANDO CON EL JUGADOR
        // =================================================

        if (enInteraccion)
        {
            MantenerBotDuranteInteraccion();

            return;
        }


        // =================================================
        // PAUSA
        // =================================================

        if (pausaForzada)
        {
            DetenerAgente();

            MantenerPiedraEnAgarre();

            return;
        }


        // =================================================
        // COMPORTAMIENTO
        // =================================================

        switch (estadoActual)
        {
            case EstadoBot.Buscando:

                ComportamientoBuscar();

                break;


            case EstadoBot.YendoAPiedra:

                ComportamientoIrAPiedra();

                break;


            case EstadoBot.PreparandoEscalada:

                ComportamientoPrepararEscalada();

                break;


            case EstadoBot.Escalando:

                ComportamientoEscalando();

                break;


            case EstadoBot.SaliendoEscalada:

                ComportamientoSalidaEscalada();

                break;


            case EstadoBot.YendoABordeDescenso:

                ComportamientoYendoABordeDescenso();

                break;


            case EstadoBot.PreparandoDescenso:

                ComportamientoPreparandoDescenso();

                break;


            case EstadoBot.Descendiendo:

                ComportamientoDescendiendo();

                break;


            case EstadoBot.SaliendoDescenso:

                ComportamientoSaliendoDescenso();

                break;


            case EstadoBot.LlevandoPiedra:

                ComportamientoLlevarPiedra();

                break;


            case EstadoBot.EntregandoPiedra:

                break;


            case EstadoBot.Esperando:

                ComportamientoEsperar();

                break;


            case EstadoBot.YendoAEsperaSalidaProcesadora:

                ComportamientoIrAEsperaSalidaProcesadora();

                break;


            case EstadoBot.EsperandoSalidaProcesadora:

                ComportamientoEsperarSalidaProcesadora();

                break;


            case EstadoBot.YendoAPiedraProcesada:

                ComportamientoIrAPiedraProcesada();

                break;
        }


        // =================================================
        // ROTACIÓN / AVANCE DEL NAVMESH
        // =================================================

        GestionarGiroProgresivo();


        ComprobarAntiAtasco();
    }


    // =====================================================
    // MANTENER PIEDRA FIJA EN EL PUNTO DE AGARRE
    // =====================================================
    //
    // La piedra ya se hace hija de PuntoAgarre al recogerla,
    // pero durante las transiciones de escalada/descenso varios
    // sistemas modifican transforms en Update/LateUpdate.
    //
    // Por seguridad la fijamos al FINAL del frame siempre que
    // siga siendo realmente una piedra transportada.
    // =====================================================

    private void LateUpdate()
    {
        MantenerOrientacionCabezaAbajoDuranteDescenso();
        MantenerPiedraEnPuntoAgarre();
    }


    // =====================================================
    // BLOQUEAR ORIENTACIÓN DURANTE EL DESCENSO
    // =====================================================
    //
    // En Descendiendo ya no dependemos de la rotación guardada
    // durante la subida. Calculamos la pose correcta directamente:
    //
    // SpiderVisual.forward = hacia ABAJO por la pared
    // SpiderVisual.up      = normal de la pared
    //
    // Al ejecutarse en LateUpdate se aplica después de la mayoría
    // de sistemas de movimiento y evita que el cuerpo vuelva a
    // orientarse como en la subida.
    // =====================================================

    private void MantenerOrientacionCabezaAbajoDuranteDescenso()
    {
        if (!bloquearOrientacionDescenso ||
            !bajarCabezaPrimero ||
            estadoActual != EstadoBot.Descendiendo ||
            spiderVisual == null ||
            normalParedEscalada.sqrMagnitude < 0.0001f)
        {
            return;
        }


        Vector3 normalPared =
            normalParedEscalada.normalized;


        Vector3 direccionSubida =
            ObtenerDireccionSubidaPared(
                normalPared
            );


        if (direccionSubida.sqrMagnitude < 0.0001f)
        {
            return;
        }


        Vector3 direccionBajada =
            -direccionSubida.normalized;


        spiderVisual.rotation =
            Quaternion.LookRotation(
                direccionBajada,
                normalPared
            );
    }


    // La piedra se cuelga de PuntoAgarre con su tamaño real aunque la jerarquía del bot tenga escala,
    // y el bot pasa a ser el único que la escala: si una máquina la estaba encogiendo o aún
    // estaba creciendo, deja de hacerlo.
    private void ColgarPiedraDelAgarre(Rigidbody piedra)
    {
        if (piedra == null || puntoAgarre == null)
            return;

        Vector3 tamanoReal = EscalaPiedra.De(piedra).TomarControl(this);

        piedra.transform.SetParent(puntoAgarre, false);

        Vector3 escalaPadre = puntoAgarre.lossyScale;
        piedra.transform.localScale = new Vector3(
            tamanoReal.x / Mathf.Max(Mathf.Abs(escalaPadre.x), 0.0001f),
            tamanoReal.y / Mathf.Max(Mathf.Abs(escalaPadre.y), 0.0001f),
            tamanoReal.z / Mathf.Max(Mathf.Abs(escalaPadre.z), 0.0001f)
        );
    }


    // Al soltarla vuelve a su tamaño real. Con SetParent(null, true) se quedaba con la escala que
    // tuviera en ese momento en el mundo (el cuerpo comprimido por una patada, etc.) para siempre.
    private void SoltarPiedraDelAgarre(Rigidbody piedra)
    {
        if (piedra == null)
            return;

        piedra.transform.SetParent(null, true);
        EscalaPiedra.De(piedra).RestaurarBase();
    }


    private void MantenerPiedraEnPuntoAgarre()
    {
        if (piedraObjetivo == null ||
            puntoAgarre == null)
        {
            return;
        }


        // Solo intervenimos mientras la piedra siga enganchada
        // al punto de agarre. Durante el lanzamiento se hace
        // SetParent(null), así que este bloque deja de actuar.
        if (piedraObjetivo.transform.parent != puntoAgarre)
        {
            return;
        }


        // La piedra transportada debe seguir siendo kinematic.
        // Si ya ha entrado en otra fase de física, no la tocamos.
        if (!piedraObjetivo.isKinematic)
        {
            return;
        }


        piedraObjetivo.transform.localPosition =
            Vector3.zero;


        piedraObjetivo.transform.localRotation =
            Quaternion.identity;
    }


    // =====================================================
    // GIRO PROGRESIVO
    // =====================================================

    private void GestionarGiroProgresivo()
    {
        if (agente == null ||
            !agente.enabled ||
            !agente.isOnNavMesh)
        {
            return;
        }


        // Si se desactiva desde el Inspector, devolvemos el
        // comportamiento normal de rotación al NavMeshAgent.
        if (!usarGiroProgresivo)
        {
            agente.updateRotation =
                true;

            RestaurarVelocidadMovimiento();

            return;
        }


        agente.updateRotation =
            false;


        // Interacción y pausa tienen sus propios controles.
        if (enInteraccion ||
            pausaForzada)
        {
            RestaurarVelocidadMovimiento();

            return;
        }


        // Sin ruta no hay curva que gestionar.
        if (!agente.hasPath ||
            agente.pathPending)
        {
            RestaurarVelocidadMovimiento();

            return;
        }


        if (agente.remainingDistance <=
            agente.stoppingDistance +
            0.05f)
        {
            RestaurarVelocidadMovimiento();

            return;
        }


        // El steeringTarget representa el siguiente tramo real
        // de la ruta. Es mejor para las curvas que mirar solamente
        // el destino final.
        Vector3 direccion =
            agente.steeringTarget -
            transform.position;


        direccion.y =
            0f;


        if (direccion.sqrMagnitude <
            0.0001f)
        {
            RestaurarVelocidadMovimiento();

            return;
        }


        direccion.Normalize();


        float angulo =
            Vector3.Angle(
                transform.forward,
                direccion
            );


        // =================================================
        // 1. GIRAR SIEMPRE DE FORMA PROGRESIVA
        // =================================================
        //
        // Ya no existe:
        //
        //   giro grande -> STOP -> giro en seco -> avanzar
        //
        // El cuerpo siempre rota como máximo unos grados por
        // segundo. Esto convierte un cambio de 90º/180º en una
        // sucesión de pequeños giros, que es justo donde la
        // locomoción procedural de las patas funciona mejor.
        // =================================================

        RotarHaciaDireccionRuta(
            direccion
        );


        // =================================================
        // 2. REDUCIR AVANCE SEGÚN EL ÁNGULO
        // =================================================
        //
        // Recto / curva suave -> velocidad completa.
        // Giro grande         -> avanza más despacio.
        //
        // Nunca lo detenemos solamente por el giro.
        // =================================================

        float anguloInicio =
            Mathf.Max(
                0f,
                anguloInicioReducirVelocidad
            );


        float anguloMinimo =
            Mathf.Max(
                anguloInicio + 0.01f,
                anguloVelocidadMinima
            );


        float progresoGiro =
            Mathf.InverseLerp(
                anguloInicio,
                anguloMinimo,
                angulo
            );


        float factorObjetivo =
            Mathf.Lerp(
                1f,
                Mathf.Clamp(
                    factorVelocidadMinimaGiro,
                    0.05f,
                    1f
                ),
                progresoGiro
            );


        float factorSuavizado =
            1f -
            Mathf.Exp(
                -Mathf.Max(
                    0.01f,
                    suavizadoVelocidadPorGiro
                ) *
                Time.deltaTime
            );


        factorVelocidadGiroActual =
            Mathf.Lerp(
                factorVelocidadGiroActual,
                factorObjetivo,
                factorSuavizado
            );


        AplicarVelocidadMovimiento();
    }


    private void RotarHaciaDireccionRuta(
        Vector3 direccion)
    {
        direccion.y =
            0f;


        if (direccion.sqrMagnitude <
            0.0001f)
        {
            return;
        }


        Quaternion rotacionObjetivo =
            Quaternion.LookRotation(
                direccion.normalized,
                Vector3.up
            );


        transform.rotation =
            Quaternion.RotateTowards(
                transform.rotation,
                rotacionObjetivo,
                Mathf.Max(
                    0f,
                    velocidadGiroMovimiento
                ) *
                Time.deltaTime
            );
    }


    private void AplicarVelocidadMovimiento()
    {
        if (agente == null)
            return;


        // Seguridad por si el componente empezó con speed = 0.
        if (velocidadBaseAgente <= 0f)
        {
            velocidadBaseAgente =
                Mathf.Max(
                    0f,
                    agente.speed
                );
        }


        agente.speed =
            velocidadBaseAgente *
            Mathf.Clamp(
                factorVelocidadGiroActual,
                0.05f,
                1f
            );
    }


    private void RestaurarVelocidadMovimiento()
    {
        if (agente == null)
            return;


        factorVelocidadGiroActual =
            1f;


        if (velocidadBaseAgente > 0f)
        {
            agente.speed =
                velocidadBaseAgente;
        }
    }


}