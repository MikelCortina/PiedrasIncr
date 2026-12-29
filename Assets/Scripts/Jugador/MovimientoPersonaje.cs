
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class MovimientoPersonaje : MonoBehaviour
{
    [Header("Ajustes de Movimiento")]
    public float velocidad = 5f;
    public float gravedad = -9.81f;
    public float fuerzaPegadoAlSuelo = -5f;

    [Header("Botas de Velocidad")]
    [SerializeField, Min(0)]
    private int nivelBotas = 0;

    [SerializeField]
    private float[] multiplicadoresBotas =
    {
        1f, 1.15f, 1.30f, 1.50f
    };

    [Tooltip("Niveles de botas por encima de la lista de multiplicadores: cada nivel extra suma esto a la velocidad (0.2 = +20 %).")]
    [Min(0f)] public float multiplicadorExtraPorNivelBotas = 0.2f;

    public int NivelBotas => nivelBotas;

    [Tooltip("Si está activo, las botas dan solo un poquito de velocidad por nivel y, sobre todo, que cada patada desgaste un poco más (ignora la lista de multiplicadores).")]
    public bool botasDePatada = true;
    [Tooltip("Velocidad extra por nivel de botas cuando 'botasDePatada' está activo (0.04 = +4 %).")]
    [Min(0f)] public float velocidadPorNivelBotas = 0.04f;
    [Tooltip("(Ya no se usa: las botas no dan fuerza de patada, la piedra se iba muy lejos.)")]
    [Min(0f)] public float fuerzaPatadaPorNivelBotas = 0.2f;
    [Tooltip("Desgaste extra de cada patada por nivel de botas (0.08 = +8 %).")]
    [Min(0f)] public float desgastePatadaPorNivelBotas = 0.08f;

    [Tooltip("Solo en el juego final (en la demo no hace nada): cada nivel de botas quita una patada a cada piedra " +
             "(6 -> 5 -> 4 -> 3 en la lunar). Desmarcado: las botas solo dan velocidad.")]
    public bool botasRestanPatadas = true;
    [Tooltip("Tope de patadas que pueden restar las botas. Por encima de este nivel solo dan velocidad.")]
    [Min(0)] public int maximoPatadasMenos = 3;
    [Tooltip("Velocidad extra por nivel cuando las botas restan patadas (0.08 = +8 %).")]
    [Min(0f)] public float velocidadPorNivelRestando = 0.08f;

    private bool RestanPatadas => botasRestanPatadas && JuegoFinal.Activo;

    /// <summary>Patadas que quitan ahora mismo las botas a cada piedra.</summary>
    public int PatadasMenosBotas => RestanPatadas ? Mathf.Clamp(nivelBotas, 0, maximoPatadasMenos) : 0;

    // Se llama siempre que cambia el nivel (comprar, cargar) y al empezar la escena.
    private void AplicarBotasAPatada()
    {
        PerfilDesgaste.PatadasMenosGlobal = PatadasMenosBotas;
    }

    /// <summary>Multiplicador del desgaste de cada patada que dan las botas.</summary>
    public float MultiplicadorDesgastePatadaBotas =>
        1f + desgastePatadaPorNivelBotas * Mathf.Max(0, nivelBotas);

    public float VelocidadActual =>
        velocidad * ObtenerMultiplicadorBotas() * ObjetivosDemo.MultiplicadorVelocidad; // + recompensas de objetivos

    [Header("Jetpack")]
    [SerializeField, Min(0)]
    private int nivelJetpack = 0;

    public KeyCode teclaSalto = KeyCode.Space;

    [Min(0.1f)]
    public float alturaSalto = 2f;

    public SistemaConstruccion sistemaConstruccion;

    [Header("Propulsion Jetpack")]
    [Min(0f)] public float aceleracionPropulsion = 25f;
    [Min(0f)] public float aceleracionNivel4 = 35f;
    [Min(0f)] public float velocidadVerticalMaxima = 10f;

    [Header("Combustible Jetpack")]
    [Min(0f)] public float combustibleNivel2 = 2f;
    [Min(0f)] public float combustibleNivel3 = 4f;
    [Min(0f)] public float combustibleNivel4 = 6f;
    [Tooltip("Nivel 5 en adelante: segundos de combustible que suma cada nivel por encima del 4.")]
    [Min(0f)] public float combustibleExtraPorNivel = 2f;
    [Min(0f)] public float velocidadRecarga = 2f;

    public int NivelJetpack => nivelJetpack;
    public float CombustibleActual => combustibleActual;
    public float CombustibleMaximo => ObtenerCombustibleMaximo();
    public bool EstaPropulsandose => estaPropulsandose;

    private float combustibleActual;
    private bool estaPropulsandose;

    [Header("Impulsos externos (pulso de aire)")]
    [Tooltip("Frenado del empujón horizontal en el suelo (m/s por segundo).")]
    [Min(0f)] public float frenadoImpulsoSuelo = 22f;
    [Tooltip("Frenado del empujón horizontal en el aire (m/s por segundo). Bajo = vuelas más lejos.")]
    [Min(0f)] public float frenadoImpulsoAire = 5f;
    [Tooltip("Velocidad horizontal máxima que pueden sumar los empujones.")]
    [Min(0f)] public float impulsoHorizontalMaximo = 22f;

    private Vector3 velocidadImpulso;

    public bool EnSuelo => controller != null && controller.isGrounded;

    [Header("Sonido de Pasos")]
    public AudioClip sonidoPasos;
    [Range(0f, 1f)] public float volumenPasos = 0.5f;
    public float velocidadFade = 15f;

    private CharacterController controller;
    private Vector3 velocidadCaida;
    private AudioSource audioPasos;
    private Vector3 movimientoCinta = Vector3.zero;

    private Vector3 normalDelSuelo = Vector3.up;
    private bool tocandoSueloExtra = false;
    private Vector3 puntoSueloDetectado;
    private Collider colliderSueloDetectado;

    private bool modoRescate = false;
    private bool permitirMovimientoEnRescate = false;

    public bool EstaLevitandoPorRescate => modoRescate;
    public bool SueloDetectado => tocandoSueloExtra;
    public Vector3 NormalSueloDetectado => normalDelSuelo;
    public Vector3 PuntoSueloDetectado => puntoSueloDetectado;
    public Collider ColliderSueloDetectado => colliderSueloDetectado;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        AplicarBotasAPatada();

        if (sistemaConstruccion == null)
        {
            sistemaConstruccion =
                FindAnyObjectByType<SistemaConstruccion>();
        }

        combustibleActual = ObtenerCombustibleMaximo();

        audioPasos = gameObject.AddComponent<AudioSource>();
        audioPasos.clip = sonidoPasos;
        audioPasos.volume = 0f;
        audioPasos.loop = true;
        audioPasos.spatialBlend = 0f;
        audioPasos.playOnAwake = false;
    }

    private void Update()
    {
        if (controller == null || !controller.enabled)
        {
            ApagarPasos();
            return;
        }

        if (Time.timeScale == 0f)
        {
            estaPropulsandose = false;
            ApagarPasos();
            return;
        }

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        Vector3 direccion =
            transform.right * h +
            transform.forward * v;

        float velocidadMovimiento = VelocidadActual;

        if (modoRescate)
        {
            velocidadCaida = Vector3.zero;
            movimientoCinta = Vector3.zero;
            estaPropulsandose = false;

            if (permitirMovimientoEnRescate)
            {
                Vector3 horizontal =
                    Vector3.ProjectOnPlane(
                        direccion,
                        Vector3.up
                    ) * velocidadMovimiento;

                controller.Move(horizontal * Time.deltaTime);
            }

            ManejarSonidoPasos(0f, 0f);
            return;
        }

        DetectarSueloYCinta();

        if (tocandoSueloExtra)
        {
            direccion =
                Vector3.ProjectOnPlane(
                    direccion,
                    normalDelSuelo
                ).normalized * direccion.magnitude;
        }

        bool enSuelo = controller.isGrounded;

        if (enSuelo && velocidadCaida.y < 0f)
            velocidadCaida.y = fuerzaPegadoAlSuelo;

        ManejarSalto(enSuelo);
        ManejarPropulsion(enSuelo);

        velocidadCaida.y += gravedad * Time.deltaTime;

        // Empujones (pulso de aire): se van frenando, más rápido en el suelo que en el aire.
        velocidadImpulso = Vector3.MoveTowards(
            velocidadImpulso,
            Vector3.zero,
            (enSuelo ? frenadoImpulsoSuelo : frenadoImpulsoAire) * Time.deltaTime);

        Vector3 movimientoFinal =
            direccion * velocidadMovimiento +
            velocidadCaida +
            movimientoCinta +
            velocidadImpulso;

        controller.Move(movimientoFinal * Time.deltaTime);

        ManejarSonidoPasos(h, v);
    }

    private bool PuedeUsarJetpack()
    {
        if (modoRescate)
            return false;

        if (sistemaConstruccion != null &&
            sistemaConstruccion.modoConstruccion)
            return false;

        return true;
    }

    private void ManejarSalto(bool enSuelo)
    {
        if (nivelJetpack < 1 || !PuedeUsarJetpack())
            return;

        if (!enSuelo)
            return;

        if (!Input.GetKeyDown(teclaSalto))
            return;

        if (gravedad >= 0f)
            return;

        velocidadCaida.y =
            Mathf.Sqrt(alturaSalto * -2f * gravedad);
    }

    private void ManejarPropulsion(bool enSuelo)
    {
        estaPropulsandose = false;

        if (nivelJetpack < 2)
            return;

        float combustibleMaximo = ObtenerCombustibleMaximo();

        if (enSuelo)
        {
            combustibleActual = Mathf.MoveTowards(
                combustibleActual,
                combustibleMaximo,
                velocidadRecarga * Time.deltaTime
            );
        }

        if (!PuedeUsarJetpack())
            return;

        if (enSuelo)
            return;

        if (!Input.GetKey(teclaSalto))
            return;

        if (combustibleActual <= 0f)
            return;

        float tiempoPropulsion = Mathf.Min(
            Time.deltaTime,
            combustibleActual
        );

        float aceleracion = nivelJetpack >= 4
            ? aceleracionNivel4
            : aceleracionPropulsion;

        velocidadCaida.y +=
            aceleracion * tiempoPropulsion;

        velocidadCaida.y = Mathf.Min(
            velocidadCaida.y,
            velocidadVerticalMaxima
        );

        combustibleActual -= tiempoPropulsion;
        combustibleActual = Mathf.Max(0f, combustibleActual);

        estaPropulsandose = true;
    }

    private float ObtenerCombustibleMaximo()
    {
        // Juego final: 3 niveles y vuelos más cortos (salto, 1 s, 2 s).
        if (JuegoFinal.Activo) return JuegoFinal.Economia.SegundosJetpack(nivelJetpack);

        switch (nivelJetpack)
        {
            case 2:
                return combustibleNivel2;

            case 3:
                return combustibleNivel3;

            case 4:
                return combustibleNivel4;

            default:
                // Nivel 5 en adelante: el del 4 más un extra por cada nivel.
                if (nivelJetpack > 4)
                    return combustibleNivel4 + combustibleExtraPorNivel * (nivelJetpack - 4);
                return 0f;
        }
    }

    public float ObtenerMultiplicadorBotas()
    {
        if (RestanPatadas)
            return 1f + velocidadPorNivelRestando * Mathf.Max(0, nivelBotas);

        if (botasDePatada)
            return 1f + velocidadPorNivelBotas * Mathf.Max(0, nivelBotas);

        if (multiplicadoresBotas == null ||
            multiplicadoresBotas.Length == 0)
            return 1f;

        int ultimo = multiplicadoresBotas.Length - 1;
        int indice = Mathf.Clamp(nivelBotas, 0, ultimo);
        float multiplicador = multiplicadoresBotas[indice];

        // Niveles por encima de la lista: se sigue sumando por cada nivel extra.
        if (nivelBotas > ultimo)
            multiplicador += multiplicadorExtraPorNivelBotas * (nivelBotas - ultimo);

        return Mathf.Max(0f, multiplicador);
    }

    // El tope de niveles lo pone la tienda (EconomiaDemo: niveles de Botas y Jetpack).
    public void EstablecerNivelBotas(int nivel)
    {
        nivelBotas = Mathf.Max(0, nivel);
        AplicarBotasAPatada();
    }

    public bool MejorarBotas()
    {
        nivelBotas++;
        AplicarBotasAPatada();

        LogJuego.Info(
            "Botas nivel " + nivelBotas +
            " - Velocidad: " + VelocidadActual +
            " - Patadas menos por piedra: " + PatadasMenosBotas
        );

        return true;
    }

    public void EstablecerNivelJetpack(int nivel)
    {
        nivelJetpack = Mathf.Max(0, nivel);
        combustibleActual = ObtenerCombustibleMaximo();
        estaPropulsandose = false;
    }

    public bool MejorarJetpack()
    {
        EstablecerNivelJetpack(nivelJetpack + 1);

        LogJuego.Info("Jetpack nivel " + nivelJetpack);
        return true;
    }

    /// <summary>
    /// Empujón al jugador (retroceso del pulso de aire). La parte horizontal se va frenando sola;
    /// la vertical pasa a la caída, así la gravedad hace el resto (disparar al suelo = salto).
    /// </summary>
    public void AplicarImpulso(Vector3 impulso)
    {
        if (modoRescate || controller == null || !controller.enabled)
            return;

        Vector3 horizontal = new Vector3(impulso.x, 0f, impulso.z);
        velocidadImpulso = Vector3.ClampMagnitude(velocidadImpulso + horizontal, impulsoHorizontalMaximo);

        if (impulso.y > 0f)
            velocidadCaida.y = Mathf.Max(velocidadCaida.y, 0f) + impulso.y;
        else
            velocidadCaida.y += impulso.y;
    }

    private void DetectarSueloYCinta()
    {
        float radioEsfera = controller.radius * 0.9f;
        float distanciaRayo = (controller.height / 2f) + 0.3f;
        Vector3 origen = transform.position + controller.center;

        if (Physics.SphereCast(
            origen,
            radioEsfera,
            Vector3.down,
            out RaycastHit hit,
            distanciaRayo,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            tocandoSueloExtra = true;
            normalDelSuelo = hit.normal;
            puntoSueloDetectado = hit.point;
            colliderSueloDetectado = hit.collider;

            CintaTransportadora cinta =
                hit.collider.GetComponentInParent<CintaTransportadora>();

            if (cinta != null)
            {
                Vector3 direccionMundo =
                    cinta.DireccionEn(hit.point);

                movimientoCinta =
                    direccionMundo * cinta.velocidad;
            }
            else
            {
                movimientoCinta = Vector3.zero;
            }
        }
        else
        {
            tocandoSueloExtra = false;
            normalDelSuelo = Vector3.up;
            colliderSueloDetectado = null;
            movimientoCinta = Vector3.zero;
        }
    }

    public void ComenzarAscensoRescate()
    {
        modoRescate = true;
        permitirMovimientoEnRescate = false;
        velocidadCaida = Vector3.zero;
        movimientoCinta = Vector3.zero;
        velocidadImpulso = Vector3.zero;
        combustibleActual = ObtenerCombustibleMaximo();
        estaPropulsandose = false;
        tocandoSueloExtra = false;
        colliderSueloDetectado = null;
        normalDelSuelo = Vector3.up;
        ApagarPasos();
    }

    public void ComenzarLevitacionRescate()
    {
        modoRescate = true;
        permitirMovimientoEnRescate = true;
        velocidadCaida = Vector3.zero;
        movimientoCinta = Vector3.zero;
        velocidadImpulso = Vector3.zero;
        estaPropulsandose = false;
        ApagarPasos();
    }

    public void RestablecerEstadoTrasCarga()
    {
        modoRescate = false;
        permitirMovimientoEnRescate = false;
        velocidadCaida = Vector3.zero;
        movimientoCinta = Vector3.zero;
        velocidadImpulso = Vector3.zero;
        normalDelSuelo = Vector3.up;
        tocandoSueloExtra = false;
        puntoSueloDetectado = Vector3.zero;
        colliderSueloDetectado = null;
        combustibleActual = ObtenerCombustibleMaximo();
        estaPropulsandose = false;
        ApagarPasos();
    }

    public void TerminarLevitacionRescate()
    {
        modoRescate = false;
        permitirMovimientoEnRescate = false;
        velocidadCaida = Vector3.zero;
        movimientoCinta = Vector3.zero;
        velocidadImpulso = Vector3.zero;
        estaPropulsandose = false;
    }

    // Las explicaciones del guion (zoom a la zona de pago...) desactivan este script mientras andas:
    // sin Update el bucle de pasos se quedaba sonando.
    private void OnDisable()
    {
        ApagarPasos();
    }

    private void ApagarPasos()
    {
        if (audioPasos == null)
            return;

        audioPasos.volume = 0f;

        if (audioPasos.isPlaying)
            audioPasos.Pause();
    }

    private void ManejarSonidoPasos(float h, float v)
    {
        bool pulsandoTeclas =
            Mathf.Abs(h) > 0.1f ||
            Mathf.Abs(v) > 0.1f;

        bool deberiaCaminar =
            pulsandoTeclas &&
            controller.isGrounded &&
            !modoRescate;

        if (sonidoPasos == null || audioPasos == null)
            return;

        if (deberiaCaminar)
        {
            if (!audioPasos.isPlaying)
                audioPasos.Play();

            audioPasos.volume = Mathf.Lerp(
                audioPasos.volume,
                volumenPasos,
                velocidadFade * Time.deltaTime
            );
        }
        else
        {
            audioPasos.volume = Mathf.Lerp(
                audioPasos.volume,
                0f,
                velocidadFade * Time.deltaTime
            );

            if (audioPasos.volume < 0.01f &&
                audioPasos.isPlaying)
            {
                audioPasos.volume = 0f;
                audioPasos.Pause();
            }
        }
    }
}
