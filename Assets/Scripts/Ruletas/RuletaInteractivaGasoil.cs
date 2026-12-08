using UnityEngine;
using PiedrasIncr.Audio;

/// <summary>
/// Ruleta que se gira con la mano (GestorRuletasFPS) para abrir una tapa o válvula.
/// La ruleta gira exactamente lo mismo que la mano y en el mismo sentido en pantalla:
/// las vueltas que das son las vueltas que da ella.
/// </summary>
public class RuletaInteractivaGasoil : MonoBehaviour
{
    // Ángulo con el que se ajustaron las velocidades de retorno (2 vueltas).
    private const float AnguloReferenciaRetorno = 720f;

    [Header("Ajustes de Giro de la Ruleta")]
    [Tooltip("Vueltas que hay que dar (con la mano y con la ruleta, es lo mismo) para abrir.")]
    [Min(0.25f)] public float vueltasParaAbrir = 6f;
    [Tooltip("Eje local sobre el cual girará la ruleta (Normalmente Vector3.forward, Vector3.up o Vector3.right)")]
    public Vector3 ejeGiroLocal = Vector3.forward;
    [Tooltip("El sentido visual se calcula solo para que la ruleta acompañe a la mano. Márcalo si en esta ruleta sale al revés.")]
    public bool invertirGiroVisual = false;

    [Min(1f)]
    [Tooltip("Velocidad a la que la ruleta se desenrosca, en grados por segundo para 2 vueltas. " +
             "Con más vueltas va proporcionalmente más rápida: tarda lo mismo en volver.")]
    public float velocidadRetorno = 300f;

    [Min(0.1f)]
    [Tooltip("Multiplica la velocidad de la apertura (cuando ya se ha completado el giro y la tapa se abre). " +
             "1 = igual que el desenroscado; 4 = cuatro veces más rápida. No cambia el desenroscado al soltar a medias.")]
    public float multiplicadorVelocidadApertura = 1f;

    /// <summary>Grados totales de giro para abrir.</summary>
    public float AnguloObjetivo => Mathf.Max(1f, vueltasParaAbrir * 360f);
    private float VelocidadRetornoEfectiva => velocidadRetorno * AnguloObjetivo / AnguloReferenciaRetorno;
    private float VelocidadAperturaEfectiva => VelocidadRetornoEfectiva * multiplicadorVelocidadApertura;

    [Header("Bloqueo por manguera")]
    [Tooltip("Manguera que hay que enchufar antes de poder girar esta ruleta. " +
             "Vacío = sin bloqueo (la tapa del agujero la recibe sola de la manguera al empezar).")]
    public AgarrarManguera mangueraRequerida;
    [Tooltip("Aviso que sale al intentar girarla sin la manguera enchufada.")]
    public string textoMangueraDesconectada = "CONECTA LA MANGUERA PRIMERO";
    [Tooltip("Segundos que se queda el aviso tras soltar la ruleta.")]
    [Min(0.1f)] public float duracionAvisoBloqueo = 1.5f;

    /// <summary>No se puede girar porque falta enchufar la manguera.</summary>
    public bool Bloqueada => estadoActual == EstadoRuleta.Girando && mangueraRequerida != null && !mangueraRequerida.Conectada;

    [Header("Segundo Objeto (Activación)")]
    [Tooltip("El objeto que rotará al alcanzar el objetivo")]
    public Transform objetoSecundario;
    [Tooltip("Rotación final que tomará el objeto secundario al activarse")]
    public Vector3 rotacionObjetivoSecundario = new Vector3(-90f, 0f, 0f);
    [Tooltip("Cantidad a bajar en el eje Y (ej: -0.5) cuando la válvula 'suelta el aire' y el LED se descarga")]
    public float bajadaEjeYSecundario = -0.5f;

    [Header("Efectos al Completar (Explosión/Vaciado)")]
    [Tooltip("Tiempo en segundos que tarda el LED en apagarse (vaciarse) al llegar a 720 antes de iniciar el retorno")]
    public float tiempoDescarga = 1.5f;
    [Tooltip("Partículas que saltan en el momento exacto en el que la ruleta llega a su objetivo (720)")]
    public ParticleSystem[] particulasExplosion;

    [Header("Sistema de LED / Neón")]
    [Tooltip("Controlador de neón del LED asociado a esta ruleta (opcional)")]
    public ControladorNeon ledControlador;

    [Header("1. Estado Inicial (Enfriado)")]
    [ColorUsage(true, true)] public Color colorLedApagado = Color.black;
    public float intensidadInicio = 1f;
    public float parpadeoInicio = 2f;

    [Header("2. Estado Final (Punto Máximo / Cargado)")]
    [ColorUsage(true, true)] public Color colorLedEncendido = Color.green;
    public float intensidadFin = 5f;
    public float parpadeoFin = 25f;

    // Variables de Estado Internas
    private float gradosAcumuladosGiro = 0f;
    private Quaternion rotacionOrigen;
    // +1 o -1: para que el giro visual vaya en el mismo sentido que la mano en pantalla.
    private float signoVisual = 1f;

    // Variables para el objeto secundario (Tapa / Válvula)
    private Quaternion rotacionOrigenSecundario;
    private Vector3 posicionOrigenSecundario;

    // Máquina de estados
    private enum EstadoRuleta { Girando, Vaciando, Retornando, Completado }
    private EstadoRuleta estadoActual = EstadoRuleta.Girando;

    private bool estaSiendoGirada = false;

    // Sonidos (como en el vídeo de Iñigo): giro en bucle mientras se gira, confirmación al llegar al tope,
    // apertura cuando la tapa empieza a abrirse y, en la tapa de la gasolinera, el golpe final al terminar.
    private AudioHandle sonidoGiro;
    // Tapa de la manguera: sonido largo de apertura desde que llega al tope; se corta con fundido al terminar de abrirse.
    private AudioHandle sonidoAperturaTapa;

    /// <summary>La tapa del agujero de la manguera es la que exige la manguera (se la asigna AgarrarManguera);
    /// la otra es la puerta redonda de la nave.</summary>
    private bool EsTapaGasolinera => mangueraRequerida != null;

    // Sincronización del tiempo de retorno
    private float progresoSecundario = 0f;

    // --- Lectura para el indicador de sentido de giro (IndicadorGiroRuleta) ---
    /// <summary>Cuánto se ha girado hacia la apertura (0-1).</summary>
    public float Progreso => Mathf.Clamp01(gradosAcumuladosGiro / AnguloObjetivo);
    /// <summary>True desde que llega al objetivo (se vacía, se abre y queda bloqueada).</summary>
    public bool Abierta => estadoActual != EstadoRuleta.Girando;
    /// <summary>Último giro que mandó el jugador (positivo = hacia abrir, negativo = al revés).</summary>
    public float UltimoDeltaGiro { get; private set; }
    /// <summary>Time.time del último giro del jugador.</summary>
    public float TiempoUltimoGiro { get; private set; } = -999f;

    // Progreso del efecto de "Vaciado" (Descarga del LED y bajada del eje Y)
    private float progresoVaciado = 1f;

    // Aviso de "conecta la manguera" al intentar girarla bloqueada.
    private float tiempoIntentoBloqueado = -999f;
    private float alfaAvisoBloqueo;
    private GUIStyle estiloAvisoBloqueo;

    void Start()
    {
        rotacionOrigen = transform.localRotation;
        CalcularSignoVisual(Camera.main);
        if (objetoSecundario != null)
        {
            rotacionOrigenSecundario = objetoSecundario.localRotation;
            posicionOrigenSecundario = objetoSecundario.localPosition;
        }
    }

    void Update()
    {
        // -------------------------------------------------------------
        // ESTADO 1: GIRANDO (Libre o apretando)
        // -------------------------------------------------------------
        if (estadoActual == EstadoRuleta.Girando)
        {
            // Si el jugador suelta el clic antes de alcanzar el objetivo, desenroscamos
            if (!estaSiendoGirada)
            {
                // Vuelve a 0 a velocidad constante
                gradosAcumuladosGiro = Mathf.MoveTowards(gradosAcumuladosGiro, 0f, VelocidadRetornoEfectiva * Time.deltaTime);
                AplicarRotacionRuleta();

                // LED se adapta al giro actual
                ActualizarLed(Progreso);
            }

            // Aseguramos que el objeto secundario esté cerrado
            if (objetoSecundario != null)
            {
                float tiempoDeRetornoTotal = AnguloObjetivo / VelocidadRetornoEfectiva;
                float velocidadProgresoSecundario = 1f / tiempoDeRetornoTotal;
                progresoSecundario = Mathf.MoveTowards(progresoSecundario, 0f, velocidadProgresoSecundario * Time.deltaTime);

                Quaternion rotacionDeseada = rotacionOrigenSecundario * Quaternion.Euler(rotacionObjetivoSecundario);
                objetoSecundario.localRotation = Quaternion.Slerp(rotacionOrigenSecundario, rotacionDeseada, progresoSecundario);
            }
        }

        // -------------------------------------------------------------
        // ESTADO 2: VACIANDO (Llegó a 720, tira partículas, luz se apaga y baja el objeto)
        // -------------------------------------------------------------
        else if (estadoActual == EstadoRuleta.Vaciando)
        {
            // El LED y el eje Y se "vacían" según el tiempo establecido
            if (tiempoDescarga <= 0.01f) tiempoDescarga = 0.01f;
            progresoVaciado -= Time.deltaTime / tiempoDescarga;

            // Actualizamos LED durante el vaciado
            ActualizarLed(progresoVaciado);

            // Bajar el objeto secundario en el eje Y
            if (objetoSecundario != null)
            {
                // Interpolamos desde Y original hasta (Y original + bajadaEjeYSecundario)
                float factorBajada = 1f - progresoVaciado;
                Vector3 posDeseada = posicionOrigenSecundario + new Vector3(0f, bajadaEjeYSecundario * factorBajada, 0f);
                objetoSecundario.localPosition = posDeseada;
            }

            // Cuando termina el vaciado, pasamos a la fase de Retorno
            if (progresoVaciado <= 0f)
            {
                progresoVaciado = 0f;
                estadoActual = EstadoRuleta.Retornando;

                // Empieza a abrirse la puerta redonda (la tapa de la manguera ya suena desde que llegó al tope).
                if (!EsTapaGasolinera)
                    AudioManager.PlayAttached(Sonidos.PuertaNaveApertura, objetoSecundario != null ? objetoSecundario : transform);
            }
        }

        // -------------------------------------------------------------
        // ESTADO 3: RETORNANDO (Se abren simultáneamente la ruleta y la rotación del secundario)
        // -------------------------------------------------------------
        else if (estadoActual == EstadoRuleta.Retornando)
        {
            // A. Recuperamos la altura Y del objeto secundario (hacia la original)
            if (objetoSecundario != null)
            {
                objetoSecundario.localPosition = Vector3.MoveTowards(objetoSecundario.localPosition, posicionOrigenSecundario, Time.deltaTime * Mathf.Abs(bajadaEjeYSecundario));
            }

            // B. La ruleta se desenrosca a velocidad constante
            gradosAcumuladosGiro = Mathf.MoveTowards(gradosAcumuladosGiro, 0f, VelocidadAperturaEfectiva * Time.deltaTime);
            AplicarRotacionRuleta();

            // C. El objeto secundario se ROTA abriéndose
            if (objetoSecundario != null)
            {
                float tiempoDeRetornoTotal = AnguloObjetivo / VelocidadAperturaEfectiva;
                float velocidadProgresoSecundario = 1f / tiempoDeRetornoTotal;

                progresoSecundario = Mathf.MoveTowards(progresoSecundario, 1f, velocidadProgresoSecundario * Time.deltaTime);

                Quaternion rotacionDeseada = rotacionOrigenSecundario * Quaternion.Euler(rotacionObjetivoSecundario);
                objetoSecundario.localRotation = Quaternion.Slerp(rotacionOrigenSecundario, rotacionDeseada, progresoSecundario);
            }

            // Si la ruleta ya volvió a cero por completo y el objeto recuperó su altura, el ciclo terminó.
            if (gradosAcumuladosGiro <= 0f)
            {
                gradosAcumuladosGiro = 0f;

                // ¡BLOQUEO PERMANENTE!
                // A partir de aquí no hace nada más y se queda en su rotación final.
                estadoActual = EstadoRuleta.Completado;

                // La puerta de la nave ya lleva su golpe final dentro del clip de apertura.
                if (EsTapaGasolinera)
                {
                    sonidoAperturaTapa.Stop();
                    AudioManager.Play(Sonidos.TapaGasolineraFin, PosicionSonido());
                }
            }
        }

        // Restablecemos el flag de interacción manual para el siguiente frame
        estaSiendoGirada = false;
    }

    // Método llamado desde GestorRuletasFPS.
    // deltaGiro: grados que ha girado la mano alrededor de la ruleta en pantalla (positivo = hacia abrir).
    // Se aplican tal cual, sin multiplicar: la ruleta va exactamente con la mano.
    public void ModificarDesdeGiroVisual(float deltaGiro, Camera camara)
    {
        // Si no estamos en la fase normal de giro, ignoramos el input del jugador por completo
        if (estadoActual != EstadoRuleta.Girando) return;

        // Sin la manguera enchufada no gira: solo se avisa.
        if (Bloqueada)
        {
            tiempoIntentoBloqueado = Time.unscaledTime;
            return;
        }

        estaSiendoGirada = true;
        UltimoDeltaGiro = deltaGiro;
        TiempoUltimoGiro = Time.time;
        CalcularSignoVisual(camara);

        gradosAcumuladosGiro += deltaGiro;
        if (gradosAcumuladosGiro < 0f) gradosAcumuladosGiro = 0f;

        // COMPROBAR ACTIVACIÓN (Alcanzar el ángulo objetivo)
        if (gradosAcumuladosGiro >= AnguloObjetivo)
        {
            gradosAcumuladosGiro = AnguloObjetivo;
            estaSiendoGirada = false; // Forzamos el soltado visual de la interacción

            // Activamos la fase de vaciado
            estadoActual = EstadoRuleta.Vaciando;
            progresoVaciado = 1f; // Reseteamos el progreso del vaciado para que empiece desde 100%

            if (EsTapaGasolinera)
                sonidoAperturaTapa = AudioManager.PlayAttached(Sonidos.TapaGasolineraApertura,
                                                               objetoSecundario != null ? objetoSecundario : transform);
            else
                AudioManager.Play(Sonidos.RuletaTope, transform.position);

            // Disparamos partículas de explosión
            if (particulasExplosion != null && particulasExplosion.Length > 0)
            {
                foreach (ParticleSystem ps in particulasExplosion)
                {
                    if (ps != null)
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        ps.Play();
                    }
                }
            }
        }

        // Aplicamos rotación física de la ruleta manual
        AplicarRotacionRuleta();

        // LED acompaña al giro manual
        ActualizarLed(Progreso);
    }

    /// <summary>
    /// Carga de partida: deja la ruleta ya abierta del todo (tapa girada, LED apagado), sin partículas ni animación.
    /// </summary>
    public void RestaurarAbierta()
    {
        estadoActual = EstadoRuleta.Completado;
        estaSiendoGirada = false;
        gradosAcumuladosGiro = 0f;
        progresoVaciado = 0f;
        progresoSecundario = 1f;
        AplicarRotacionRuleta();

        if (objetoSecundario != null)
        {
            objetoSecundario.localPosition = posicionOrigenSecundario;
            objetoSecundario.localRotation = rotacionOrigenSecundario * Quaternion.Euler(rotacionObjetivoSecundario);
        }

        ActualizarLed(0f);
    }

    // La tapa si la hay (es lo que se abre); si no, la propia ruleta.
    private Vector3 PosicionSonido()
    {
        return objetoSecundario != null ? objetoSecundario.position : transform.position;
    }

    private void AplicarRotacionRuleta()
    {
        transform.localRotation = rotacionOrigen * Quaternion.AngleAxis(gradosAcumuladosGiro * signoVisual, ejeGiroLocal);
    }

    // El gesto se mide en pantalla con ángulo antihorario positivo. Un giro positivo de Unity se ve
    // horario si el eje apunta hacia la cámara y antihorario si apunta hacia el otro lado.
    private void CalcularSignoVisual(Camera camara)
    {
        if (camara == null) return;
        Vector3 ejeMundo = transform.TransformDirection(ejeGiroLocal);
        float signo = Vector3.Dot(ejeMundo, camara.transform.forward) < 0f ? -1f : 1f;
        signoVisual = invertirGiroVisual ? -signo : signo;
    }

    void LateUpdate()
    {
        // Suena mientras el jugador la está girando (con un margen para los fotogramas sin movimiento de ratón).
        bool girando = estadoActual == EstadoRuleta.Girando && Time.time - TiempoUltimoGiro < 0.15f;
        AudioManager.MantenerBucle(ref sonidoGiro, Sonidos.RuletaGiro, girando, transform);

        bool mostrar = Bloqueada && Time.unscaledTime - tiempoIntentoBloqueado < duracionAvisoBloqueo;
        alfaAvisoBloqueo = Mathf.MoveTowards(alfaAvisoBloqueo, mostrar ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
    }

    // Aviso junto a la mira (mismo estilo que los avisos de la manguera).
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || alfaAvisoBloqueo <= 0.001f ||
            string.IsNullOrEmpty(textoMangueraDesconectada))
            return;

        TemaUINeon tema = TemaUINeon.Actual;
        Color aviso = tema != null ? tema.colorNeonBajo : new Color(1f, 0.3f, 0.34f);
        Color placa = tema != null ? tema.colorPlaca : new Color(0.035f, 0.025f, 0.09f, 0.88f);

        float e = Screen.height / 1080f;
        float a = alfaAvisoBloqueo * alfaAvisoBloqueo * (3f - 2f * alfaAvisoBloqueo);
        float parpadeo = Mathf.Repeat(Time.unscaledTime * 2.5f, 1f) < 0.6f ? 1f : 0.55f;

        if (estiloAvisoBloqueo == null)
            estiloAvisoBloqueo = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
        Font fuente = tema != null ? TemaUINeon.FuenteHUD() : null;
        if (fuente != null) estiloAvisoBloqueo.font = fuente;
        estiloAvisoBloqueo.fontSize = Mathf.Max(8, Mathf.RoundToInt(18f * e));
        float ancho = estiloAvisoBloqueo.CalcSize(new GUIContent(textoMangueraDesconectada)).x + 32f * e;

        Rect r = new Rect(Screen.width * 0.5f - ancho * 0.5f, Screen.height * 0.5f + 48f * e, ancho, 36f * e);
        EstiloNeonIMGUI.Rectangulo(r, EstiloNeonIMGUI.ConAlfa(placa, placa.a * a), 4f * e);
        EstiloNeonIMGUI.BordeNeon(r, EstiloNeonIMGUI.ConAlfa(aviso, 0.8f * a * parpadeo), e, 4f * e);
        EstiloNeonIMGUI.TextoNeon(estiloAvisoBloqueo, r, textoMangueraDesconectada, 18f * e, TextAnchor.MiddleCenter,
                                  EstiloNeonIMGUI.ConAlfa(aviso, a * parpadeo), 1f);
    }

    void ActualizarLed(float progreso)
    {
        if (ledControlador != null)
        {
            ledControlador.colorNeon = Color.Lerp(colorLedApagado, colorLedEncendido, progreso);
            ledControlador.intensidad = Mathf.Lerp(intensidadInicio, intensidadFin, progreso);
            ledControlador.velocidadParpadeo = Mathf.Lerp(parpadeoInicio, parpadeoFin, progreso);
        }
    }
}