using UnityEngine;
using System.Collections.Generic;
using PiedrasIncr.Audio;

[System.Serializable]
public struct PiezaGiratoria
{
    [Tooltip("La parte del modelo que va a girar")]
    public Transform objeto;
    [Tooltip("Velocidad máxima en el eje Z para esta pieza en concreto")]
    public float velocidadMaximaZ;
}

public class HerramientaTorbellino : MonoBehaviour
{
    [Header("Modelo")]
    public bool equipada = false;
    public GameObject modeloHerramienta;

    [Header("Animación del Modelo (Sway & Bobbing)")]
    public float intensidadSway = 0.02f;
    public float limiteSway = 0.06f;
    public float intensidadInclinacion = 2f;
    public float velocidadBobbing = 10f;
    public float intensidadBobbing = 0.015f;
    public float suavidadAnimacion = 8f;

    [Header("Efectos Visuales (Giro con Inercia)")]
    [Tooltip("Lista de piezas del modelo que girarán, cada una con su propia velocidad")]
    public PiezaGiratoria[] piezasGiratorias;
    public float aceleracionGiro = 5f;
    public float desaceleracionGiro = 2f;
    private float intensidadGiroActual = 0f;

    [Header("Efectos Visuales (Neones)")]
    [Tooltip("Arrastra aquí las piezas de la herramienta que tengan el script ControladorNeon")]
    public ControladorNeon[] neonesHerramienta;

    [ColorUsage(true, true)]
    public Color colorNeonInicio = Color.cyan;

    [ColorUsage(true, true)]
    public Color colorNeonFinal = new Color(1f, 0.3f, 0f, 1f);

    [Range(0f, 10f)]
    public float intensidadNeonInicio = 1f;

    [Range(0f, 10f)]
    public float intensidadNeonFinal = 3f;

    [Tooltip("Velocidad de parpadeo extra que se sumará a los neones al disparar aire")]
    public float aumentoParpadeoActivo = 15f;

    [Tooltip("Velocidad a la que el neón hace la transición de encendido a apagado (20 es rápido)")]
    public float velocidadTransicionNeon = 20f;
    private float transicionNeonActual = 0f;

    private float[] intensidadesBaseNeones;
    private float[] parpadeosBaseNeones;

    [Header("Raycast y Apuntado")]
    public LayerMask capaSuelo;
    public float alcanceMaximo = 100f;

    [Tooltip("Sistema de partículas que aparecerá en el punto donde toca el tornado (Se mueve y rota)")]
    public ParticleSystem particulasTorbellino;

    [Tooltip("Sistemas de partículas que se activan al usar la herramienta pero NO cambian su posición ni rotación")]
    public ParticleSystem[] particulasEstaticas;

    [Header("Visualización del Área")]
    public LineRenderer circuloAreaVisual;
    public int segmentosCirculo = 50;

    [Header("Físicas Estables del Vórtice")]
    public float radioAtraccion = 15f;
    public float radioOjoTornado = 3f;
    public float velocidadRotacion = 25f;

    public float multiplicadorErosionTornado = 0.5f;
    public string tagPiedra = "Piedra";

    [Header("Efectos en el Jugador")]
    public MovimientoPersonaje scriptMovimiento;
    public CamaraPrimeraPersona scriptCamara;

    [Header("Mejora - Radio del Torbellino")]
    [SerializeField, Range(1, 4)]
    private int nivelRadio = 1;

    [Header("Radio de Atracción")]
    public float radioAtraccionNivel1 = 8f;
    public float radioAtraccionNivel2 = 12f;
    public float radioAtraccionNivel3 = 18f;
    [Tooltip("0 = automático: sigue la progresión de los niveles 2 y 3")]
    public float radioAtraccionNivel4 = 0f;

    [Header("Radio del Ojo")]
    public float radioOjoNivel1 = 1.5f;
    public float radioOjoNivel2 = 2.25f;
    public float radioOjoNivel3 = 3.4f;
    [Tooltip("0 = automático: sigue la progresión de los niveles 2 y 3")]
    public float radioOjoNivel4 = 0f;

    [Header("Efecto que crece con el radio")]
    [Tooltip("Partículas que crecen al subir el nivel del radio. Vacío = busca un hijo llamado FX_WindFloor_In.")]
    public Transform efectoRadio;
    [Tooltip("Escala del efecto en cada nivel, multiplicando su tamaño original (1 = sin cambio)")]
    [Min(0.01f)] public float escalaEfectoNivel1 = 1f;
    [Min(0.01f)] public float escalaEfectoNivel2 = 1.25f;
    [Min(0.01f)] public float escalaEfectoNivel3 = 1.5f;
    [Min(0.01f)] public float escalaEfectoNivel4 = 1.75f;
    [Tooltip("Nivel 5 del Torbellino (solo con niveles unificados).")]
    [Min(0.01f)] public float escalaEfectoNivel5 = 2f;
    // Valores originales de cada sistema de partículas del efecto (se escalan sin tocar el transform).
    private ParticleSystem[] sistemasEfecto;
    private float[] tamanosOriginales;
    private Vector3[] tamanos3DOriginales;
    private float[] radiosFormaOriginales;
    private Vector3[] escalasFormaOriginales;


    [Header("Mejora - Alcance del Torbellino")]
    [SerializeField, Range(1, 3)]
    private int nivelAlcance = 1;

    public float alcanceNivel1 = 20f;
    public float alcanceNivel2 = 30f;
    public float alcanceNivel3 = 45f;

    [Header("Mejora - Movilidad del Torbellino")]
    [SerializeField, Range(1, 3)]
    private int nivelMovilidad = 1;

    [Range(0.1f, 1f)]
    public float movilidadNivel1 = 0.50f;

    [Range(0.1f, 1f)]
    public float movilidadNivel2 = 0.75f;

    [Range(0.1f, 1f)]
    public float movilidadNivel3 = 1.00f;

    [SerializeField]
    private float multiplicadorMovilidadActual = 0.50f;

    public int NivelMovilidad => nivelMovilidad;
    public int NivelAlcance => nivelAlcance;
    public int NivelRadio => nivelRadio;
    // Centro del torbellino en el suelo (último punto válido apuntado) y si está apuntando a uno.
    public Vector3 CentroTorbellino => posicionActualTorbellino;
    public Vector3 NormalTorbellino => normalActualTorbellino;
    public bool TorbellinoActivo => torbellinoActivo;

    [Header("Mejora - Nivel del Excel (EconomiaDemo)")]
    [Tooltip("Si está activo, el torbellino lleva como máximo tantas piedras como su nivel (1-5). " +
             "Solo cuenta si 'Piedras Ilimitadas' está desactivado.")]
    public bool limitarPiedrasPorNivel = true;
    [Tooltip("Desde el nivel 1 lleva todas las piedras que quieras; los niveles hacen que se desgasten más rápido.")]
    public bool piedrasIlimitadas = true;
    [Tooltip("Desgaste extra por cada nivel por encima del 1 (0,10 = +10 % por nivel).")]
    [Range(0f, 1f)] public float desgasteExtraPorNivel = 0.10f;
    [SerializeField, Range(1, 5)] private int nivelCapacidad = 1;
    public int NivelCapacidad => nivelCapacidad;
    public int MaximoPiedras => piedrasIlimitadas || !limitarPiedrasPorNivel ? int.MaxValue : nivelCapacidad;
    /// <summary>Multiplicador del desgaste del torbellino según su nivel (1 en el nivel 1).</summary>
    public float MultiplicadorDesgaste => 1f + desgasteExtraPorNivel * (nivelCapacidad - 1);
    public bool CapacidadAlMaximo() => nivelCapacidad >= 5;

    [Header("Mejora unificada")]
    [Tooltip("Un solo nivel (1-5, el del Excel) mejora a la vez capacidad, radio, alcance y movilidad. " +
             "Sin apartados de alcance y movilidad en la tienda.")]
    public bool nivelesUnificados = true;

    // Avisa cuando cambia el nivel del Torbellino (compra, carga de partida...). Lo usan el modelo y el holograma.
    public event System.Action<int> OnNivelCambiado;

    public bool MejorarCapacidad()
    {
        if (nivelCapacidad >= 5) return false;
        nivelCapacidad++;
        if (nivelesUnificados) AplicarNivelUnificado();
        else EstablecerNivelRadio(Mathf.Min(nivelCapacidad, 4));
        OnNivelCambiado?.Invoke(nivelCapacidad);
        return true;
    }

    public void RestaurarNivelCapacidad(int nivel)
    {
        nivelCapacidad = Mathf.Clamp(nivel, 1, 5);
        if (nivelesUnificados) AplicarNivelUnificado();
        OnNivelCambiado?.Invoke(nivelCapacidad);
    }

    // Todas las estadísticas salen del nivel del Torbellino: del 1 al 5 se reparten de forma continua
    // entre los valores de nivel 1 y nivel 3 de alcance y movilidad, y el radio sube un paso por nivel.
    // Los niveles sueltos (radio, alcance, movilidad) se rellenan para el guardado y la interfaz.
    private void AplicarNivelUnificado()
    {
        float t = (nivelCapacidad - 1) / 4f;
        nivelRadio = Mathf.Min(nivelCapacidad, 4);
        nivelAlcance = 1 + Mathf.FloorToInt(t * 2f + 0.001f);
        nivelMovilidad = nivelAlcance;
        AplicarValoresUnificados();
    }

    // Solo los valores reales (radio, alcance, movilidad) a partir del nivel del Torbellino.
    private void AplicarValoresUnificados()
    {
        float t = (nivelCapacidad - 1) / 4f;
        AplicarNivelRadio();
        alcanceMaximo = Mathf.Lerp(alcanceNivel1, alcanceNivel3, t);
        multiplicadorMovilidadActual = Mathf.Lerp(movilidadNivel1, movilidadNivel3, t);
    }

    // Nivel con el que se calculan radio y efecto: el del Torbellino si está unificado (llega a 5).
    private int NivelEfectivoRadio => nivelesUnificados ? nivelCapacidad : nivelRadio;

    // Valor de un nivel; el 4 (si es 0) y el 5 siguen la progresión de los anteriores.
    private static float ValorNivel(int nivel, float v1, float v2, float v3, float v4)
    {
        if (v4 <= 0f) v4 = v3 + (v3 - v2);
        switch (nivel)
        {
            case 1: return v1;
            case 2: return v2;
            case 3: return v3;
            case 4: return v4;
            default: return v4 + (v4 - v3);
        }
    }

    private Camera camaraPrincipal;

    private bool torbellinoActivo = false;
    private Vector3 posicionActualTorbellino;
    private Vector3 normalActualTorbellino = Vector3.up;

    private Vector3 posicionAnteriorTorbellino;
    private Vector3 velocidadTraslacionTornado;
    private HashSet<Rigidbody> piedrasAtrapadas = new HashSet<Rigidbody>();
    // Modo de colisión que tenía cada piedra antes de entrar al torbellino (se le pone continuo para que no
    // atraviese paredes a la velocidad a la que gira, y se le devuelve el suyo al soltarla).
    private readonly Dictionary<Rigidbody, CollisionDetectionMode> modoColisionOriginal = new Dictionary<Rigidbody, CollisionDetectionMode>();
    private readonly List<Rigidbody> piedrasBloqueadas = new List<Rigidbody>();
    // Búfer reutilizado para la detección (OverlapSphere creaba un array nuevo en cada paso físico).
    private Collider[] bufferDeteccion = new Collider[256];
    private static readonly System.Predicate<Rigidbody> piedraNoValida = rb => rb == null || !rb.gameObject.activeInHierarchy;

    private float velocidadOriginalMovimiento;
    private float sensibilidadOriginalCamara;
    private bool penalizacionAplicada = false;

    private Vector3 posicionInicialModelo;
    private Quaternion rotacionInicialModelo;
    private float temporizadorBobbing = 0f;


    private void OnValidate()
    {
        nivelRadio = Mathf.Clamp(nivelRadio, 1, 4);
        nivelAlcance = Mathf.Clamp(nivelAlcance, 1, 3);
        nivelMovilidad = Mathf.Clamp(nivelMovilidad, 1, 3);

        AplicarNivelRadio();
        AplicarNivelAlcance();
        AplicarNivelMovilidad();
        if (nivelesUnificados) AplicarNivelUnificado();
    }

    void Start()
    {
        AplicarNivelRadio();
        AplicarNivelAlcance();
        AplicarNivelMovilidad();
        if (nivelesUnificados) AplicarNivelUnificado();
        camaraPrincipal = Camera.main;

        if (neonesHerramienta != null && neonesHerramienta.Length > 0)
        {
            intensidadesBaseNeones = new float[neonesHerramienta.Length];
            parpadeosBaseNeones = new float[neonesHerramienta.Length];

            for (int i = 0; i < neonesHerramienta.Length; i++)
            {
                if (neonesHerramienta[i] != null)
                {
                    // Ya no necesitamos guardar la intensidad base de esta forma
                    parpadeosBaseNeones[i] = neonesHerramienta[i].velocidadParpadeo;
                    //neonesHerramienta[i].colorNeon = colorNeonReposo; //Se actualizara en el update
                }
            }
        }

        if (modeloHerramienta != null)
        {
            posicionInicialModelo = modeloHerramienta.transform.localPosition;
            rotacionInicialModelo = modeloHerramienta.transform.localRotation;
            modeloHerramienta.SetActive(equipada);
        }

        if (particulasTorbellino != null)
        {
            particulasTorbellino.transform.SetParent(null);
            if (!particulasTorbellino.isPlaying) particulasTorbellino.Play(true);
            particulasTorbellino.Clear(true);
        }

        if (particulasEstaticas != null)
        {
            foreach (ParticleSystem ps in particulasEstaticas)
            {
                if (ps != null)
                {
                    if (!ps.isPlaying) ps.Play(true);
                    ps.Clear(true);
                }
            }
        }

        ControlarEmisionParticulas(false);

        if (circuloAreaVisual != null)
        {
            circuloAreaVisual.positionCount = segmentosCirculo + 1;
            circuloAreaVisual.useWorldSpace = true;
            circuloAreaVisual.gameObject.SetActive(false);
        }

        if (scriptMovimiento != null) velocidadOriginalMovimiento = scriptMovimiento.velocidad;
        if (scriptCamara != null) sensibilidadOriginalCamara = scriptCamara.sensibilidadRaton;
    }

    public void SetEquipada(bool estado)
    {
        if (equipada == estado) return;
        equipada = estado;

        if (modeloHerramienta != null)
        {
            modeloHerramienta.SetActive(equipada);

            if (equipada)
            {
                modeloHerramienta.transform.localPosition = posicionInicialModelo;
                modeloHerramienta.transform.localRotation = rotacionInicialModelo;
                temporizadorBobbing = 0f;
                intensidadGiroActual = 0f;
                transicionNeonActual = 0f; // Reseteamos la transición de la luz
                ManejarNeones();

                if (particulasEstaticas != null)
                {
                    foreach (ParticleSystem ps in particulasEstaticas)
                    {
                        if (ps != null && !ps.isPlaying) ps.Play(true);
                    }
                }
            }
        }

        if (!equipada)
        {
            ApagarTorbellino();
        }
    }

    private AudioHandle sonidoTorbellino;

    void Update()
    {
        // PLACEHOLDER: bucle mientras el torbellino está activo con el clic mantenido (igual que los neones).
        AudioManager.MantenerBucle(ref sonidoTorbellino, Sonidos.HerramientaTorbellino,
                                   equipada && torbellinoActivo && Input.GetMouseButton(0) && Time.timeScale > 0f, transform);

        if (equipada)
        {
            ActualizarAnimacionModelo();
            ManejarGiroObjetos();
            ManejarNeones();
        }

        // Golpear la diana tiene prioridad: ese clic no activa el torbellino.
        if (equipada && Input.GetMouseButton(0) && !GolpeadorCentroPantalla.ClicReservadoParaDiana)
        {
            Ray ray = camaraPrincipal.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));

            bool puntoValidoEncontrado = false;
            Vector3 nuevoPuntoTorbellino = posicionActualTorbellino;
            Vector3 nuevaNormalTorbellino = normalActualTorbellino;

            if (Physics.Raycast(ray, out RaycastHit hit, 2000f, capaSuelo))
            {
                if (hit.distance <= alcanceMaximo)
                {
                    nuevoPuntoTorbellino = hit.point;
                    nuevaNormalTorbellino = hit.normal;
                    puntoValidoEncontrado = true;
                }
                else
                {
                    Vector3 puntoLimiteAire = ray.GetPoint(alcanceMaximo);
                    if (Physics.Raycast(puntoLimiteAire + (Vector3.up * 50f), Vector3.down, out RaycastHit hitAbajo, 150f, capaSuelo))
                    {
                        nuevoPuntoTorbellino = hitAbajo.point;
                        nuevaNormalTorbellino = hitAbajo.normal;
                        puntoValidoEncontrado = true;
                    }
                    else if (torbellinoActivo) puntoValidoEncontrado = true;
                }
            }
            else
            {
                Vector3 puntoLimiteAire = ray.GetPoint(alcanceMaximo);
                if (Physics.Raycast(puntoLimiteAire, Vector3.down, out RaycastHit hitAbajo, 200f, capaSuelo))
                {
                    nuevoPuntoTorbellino = hitAbajo.point;
                    nuevaNormalTorbellino = hitAbajo.normal;
                    puntoValidoEncontrado = true;
                }
                else if (torbellinoActivo) puntoValidoEncontrado = true;
            }

            if (puntoValidoEncontrado)
            {
                if (!torbellinoActivo) posicionAnteriorTorbellino = nuevoPuntoTorbellino;

                posicionActualTorbellino = nuevoPuntoTorbellino;
                normalActualTorbellino = nuevaNormalTorbellino;
                torbellinoActivo = true;

                if (particulasTorbellino != null)
                {
                    particulasTorbellino.transform.position = posicionActualTorbellino;
                    particulasTorbellino.transform.up = normalActualTorbellino;
                }

                ControlarEmisionParticulas(true);
                DibujarCirculo(posicionActualTorbellino, normalActualTorbellino);
                AplicarPenalizacionAlJugador();
            }
            else
            {
                ApagarTorbellino();
            }
        }
        else
        {
            ApagarTorbellino();
        }
    }

    void ManejarGiroObjetos()
    {
        if (piezasGiratorias == null || piezasGiratorias.Length == 0) return;

        if (torbellinoActivo && Input.GetMouseButton(0))
        {
            intensidadGiroActual = Mathf.Lerp(intensidadGiroActual, 1f, Time.deltaTime * aceleracionGiro);
        }
        else
        {
            intensidadGiroActual = Mathf.Lerp(intensidadGiroActual, 0f, Time.deltaTime * desaceleracionGiro);
        }

        if (intensidadGiroActual > 0.01f)
        {
            foreach (PiezaGiratoria pieza in piezasGiratorias)
            {
                if (pieza.objeto != null)
                {
                    float velocidadActual = pieza.velocidadMaximaZ * intensidadGiroActual;
                    pieza.objeto.Rotate(0f, 0f, velocidadActual * Time.deltaTime, Space.Self);
                }
            }
        }
    }

    // ========================================================
    // LÓGICA DE NEONES: Lerp rápido separado del giro físico
    // ========================================================
    void ManejarNeones()
    {
        if (neonesHerramienta == null || neonesHerramienta.Length == 0) return;

        bool disparando = torbellinoActivo && Input.GetMouseButton(0);
        float transicionObjetivo = disparando ? 1f : 0f;

        // Lerp rápido (efecto filamento encendiéndose/apagándose)
        transicionNeonActual = Mathf.Lerp(transicionNeonActual, transicionObjetivo, Time.deltaTime * velocidadTransicionNeon);

        Color colorActualizado = Color.Lerp(colorNeonInicio, colorNeonFinal, transicionNeonActual);
        float intensidadActualizada = Mathf.Lerp(intensidadNeonInicio, intensidadNeonFinal, transicionNeonActual);

        for (int i = 0; i < neonesHerramienta.Length; i++)
        {
            if (neonesHerramienta[i] != null)
            {
                neonesHerramienta[i].colorNeon = colorActualizado;
                neonesHerramienta[i].intensidad = intensidadActualizada;
                neonesHerramienta[i].velocidadParpadeo = parpadeosBaseNeones[i] + (aumentoParpadeoActivo * transicionNeonActual);
            }
        }
    }
    // ========================================================

    void ControlarEmisionParticulas(bool activar)
    {
        if (particulasTorbellino != null)
        {
            ParticleSystem[] sistemasHijos = particulasTorbellino.GetComponentsInChildren<ParticleSystem>();
            foreach (ParticleSystem ps in sistemasHijos)
            {
                if (activar && !ps.isPlaying) ps.Play(false);

                var emision = ps.emission;
                if (emision.enabled != activar)
                {
                    emision.enabled = activar;
                }
            }
        }

        if (particulasEstaticas != null)
        {
            foreach (ParticleSystem psEstatica in particulasEstaticas)
            {
                if (psEstatica != null)
                {
                    ParticleSystem[] estaticasHijas = psEstatica.GetComponentsInChildren<ParticleSystem>();
                    foreach (ParticleSystem psHija in estaticasHijas)
                    {
                        if (activar && !psHija.isPlaying) psHija.Play(false);

                        var emision = psHija.emission;
                        if (emision.enabled != activar)
                        {
                            emision.enabled = activar;
                        }
                    }
                }
            }
        }
    }

    void ActualizarAnimacionModelo()
    {
        if (modeloHerramienta == null) return;

        float mouseX = Input.GetAxis("Mouse X");
        float mouseY = Input.GetAxis("Mouse Y");
        float movX = Input.GetAxis("Horizontal");
        float movY = Input.GetAxis("Vertical");

        float moveX = Mathf.Clamp(mouseX * intensidadSway, -limiteSway, limiteSway);
        float moveY = Mathf.Clamp(mouseY * intensidadSway, -limiteSway, limiteSway);
        Vector3 posicionObjetivo = posicionInicialModelo + new Vector3(-moveX, -moveY, 0f);

        if (Mathf.Abs(movX) > 0.1f || Mathf.Abs(movY) > 0.1f)
        {
            temporizadorBobbing += Time.deltaTime * velocidadBobbing;
            posicionObjetivo.y += Mathf.Sin(temporizadorBobbing) * intensidadBobbing;
            posicionObjetivo.x += Mathf.Cos(temporizadorBobbing * 0.5f) * (intensidadBobbing * 1.5f);
        }
        else
        {
            temporizadorBobbing = 0f;
        }

        float tiltZ = Mathf.Clamp((movX + mouseX) * intensidadInclinacion, -intensidadInclinacion * 2f, intensidadInclinacion * 2f);
        float tiltX = Mathf.Clamp(-mouseY * intensidadInclinacion, -intensidadInclinacion, intensidadInclinacion);
        Quaternion rotacionObjetivo = rotacionInicialModelo * Quaternion.Euler(tiltX, 0f, -tiltZ);

        modeloHerramienta.transform.localPosition = Vector3.Lerp(modeloHerramienta.transform.localPosition, posicionObjetivo, Time.deltaTime * suavidadAnimacion);
        modeloHerramienta.transform.localRotation = Quaternion.Slerp(modeloHerramienta.transform.localRotation, rotacionObjetivo, Time.deltaTime * suavidadAnimacion);
    }

    void AplicarPenalizacionAlJugador()
    {
        if (scriptMovimiento != null)
        {
            scriptMovimiento.velocidad = velocidadOriginalMovimiento * multiplicadorMovilidadActual;
        }

        if (scriptCamara != null)
        {
            scriptCamara.sensibilidadRaton = sensibilidadOriginalCamara * multiplicadorMovilidadActual;
        }

        penalizacionAplicada = true;
    }

    void RestaurarValoresJugador()
    {
        if (penalizacionAplicada)
        {
            if (scriptMovimiento != null) scriptMovimiento.velocidad = velocidadOriginalMovimiento;
            if (scriptCamara != null) scriptCamara.sensibilidadRaton = sensibilidadOriginalCamara;
            penalizacionAplicada = false;
        }
    }

    void ApagarTorbellino()
    {
        foreach (Rigidbody rb in piedrasAtrapadas)
        {
            if (rb != null)
            {
                DeformacionPiedra deformacion = rb.GetComponent<DeformacionPiedra>();
                if (deformacion != null) deformacion.multiplicadorErosion = 1f;
            }
        }

        RestaurarTodosLosModosColision();
        torbellinoActivo = false;
        piedrasAtrapadas.Clear();
        velocidadTraslacionTornado = Vector3.zero;

        ControlarEmisionParticulas(false);

        if (circuloAreaVisual != null) circuloAreaVisual.gameObject.SetActive(false);

        RestaurarValoresJugador();
    }

    void FixedUpdate()
    {
        if (torbellinoActivo)
        {
            velocidadTraslacionTornado = (posicionActualTorbellino - posicionAnteriorTorbellino) / Time.fixedDeltaTime;
            posicionAnteriorTorbellino = posicionActualTorbellino;

            ActualizarPiedras(posicionActualTorbellino);
        }
    }

    void DibujarCirculo(Vector3 centro, Vector3 normal)
    {
        if (circuloAreaVisual == null) return;
        if (!circuloAreaVisual.gameObject.activeSelf) circuloAreaVisual.gameObject.SetActive(true);

        float angulo = 0f;
        float pasoAngulo = 360f / segmentosCirculo;

        Quaternion rotacionPlano = Quaternion.FromToRotation(Vector3.up, normal);

        for (int i = 0; i < (segmentosCirculo + 1); i++)
        {
            float x = Mathf.Sin(Mathf.Deg2Rad * angulo) * radioAtraccion;
            float z = Mathf.Cos(Mathf.Deg2Rad * angulo) * radioAtraccion;

            Vector3 posicionRelativa = new Vector3(x, 0.2f, z);
            Vector3 posicionRotada = rotacionPlano * posicionRelativa;

            circuloAreaVisual.SetPosition(i, centro + posicionRotada);
            angulo += pasoAngulo;
        }
    }

    void ActualizarPiedras(Vector3 centroTorbellino)
    {
        int detectados = Physics.OverlapSphereNonAlloc(centroTorbellino, radioAtraccion, bufferDeteccion);
        if (detectados == bufferDeteccion.Length)
        {
            // Búfer lleno: se amplía para no dejar piedras fuera el siguiente paso.
            bufferDeteccion = new Collider[bufferDeteccion.Length * 2];
            detectados = Physics.OverlapSphereNonAlloc(centroTorbellino, radioAtraccion, bufferDeteccion);
        }

        for (int i = 0; i < detectados; i++)
        {
            Collider col = bufferDeteccion[i];
            if (col.CompareTag(tagPiedra))
            {
                Rigidbody rb = col.GetComponent<Rigidbody>();
                if (rb != null && !piedrasAtrapadas.Contains(rb) && piedrasAtrapadas.Count < MaximoPiedras &&
                    !HayParedEnMedio(rb, centroTorbellino))
                {
                    piedrasAtrapadas.Add(rb);
                    ActivarColisionContinua(rb);

                    DeformacionPiedra deformacion = rb.GetComponent<DeformacionPiedra>();
                    if (deformacion != null)
                    {
                        deformacion.Despertar();
                        deformacion.multiplicadorErosion = multiplicadorErosionTornado;
                    }
                }
            }
        }

        piedrasAtrapadas.RemoveWhere(piedraNoValida);
        LimpiarModosColisionHuerfanos();
        piedrasBloqueadas.Clear();

        DesgastarEnJuegoFinal();

        Vector3 velTornadoPlana = new Vector3(velocidadTraslacionTornado.x, 0f, velocidadTraslacionTornado.z);

        foreach (Rigidbody rb in piedrasAtrapadas)
        {
            DesgastePiedra desgaste = rb.GetComponent<DesgastePiedra>();
            if (desgaste != null) desgaste.AplicarTorbellino(Time.fixedDeltaTime * MultiplicadorDesgaste * ObjetivosDemo.MultiplicadorTorbellino);

            Vector3 posicionPlana = new Vector3(rb.position.x, 0f, rb.position.z);
            Vector3 centroPlano = new Vector3(centroTorbellino.x, 0f, centroTorbellino.z);

            Vector3 direccionAlCentro = centroPlano - posicionPlana;
            float distancia = direccionAlCentro.magnitude;

            if (distancia < 0.1f) direccionAlCentro = Vector3.forward;
            direccionAlCentro.Normalize();

            if (distancia > radioAtraccion)
            {
                // Se ha quedado fuera del radio: se la acerca de golpe, pero SOLO si no hay nada en medio.
                // Antes se teletransportaba y, con una pared entre la piedra y el torbellino, la atravesaba.
                Vector3 posCorregida = centroPlano - (direccionAlCentro * radioAtraccion);
                Vector3 destino = new Vector3(posCorregida.x, rb.position.y, posCorregida.z);
                Vector3 salto = destino - rb.position;
                if (salto.sqrMagnitude > 0.000001f &&
                    rb.SweepTest(salto.normalized, out RaycastHit choque, salto.magnitude, QueryTriggerInteraction.Ignore) &&
                    EsPared(choque))
                {
                    // Una pared la separa del torbellino: se suelta y se queda a este lado.
                    piedrasBloqueadas.Add(rb);
                    continue;
                }
                rb.MovePosition(destino);
                distancia = radioAtraccion;
            }

            float errorDistancia = distancia - radioOjoTornado;
            float velocidadRadial = errorDistancia * 10f;

            Vector3 vectorAtraccion = direccionAlCentro * velocidadRadial;
            Vector3 direccionGiro = Vector3.Cross(direccionAlCentro, Vector3.up).normalized;
            Vector3 vectorGiro = direccionGiro * velocidadRotacion;

            Vector3 velocidadDeseada = vectorAtraccion + vectorGiro + velTornadoPlana;

            rb.linearVelocity = new Vector3(velocidadDeseada.x, rb.linearVelocity.y - 2f, velocidadDeseada.z);
        }

        foreach (Rigidbody rb in piedrasBloqueadas)
            SoltarPiedra(rb);
    }

    // En el juego final desgasta por dureza y nivel, por la misma puerta que las demás armas (así la cadena también lo nota).
    // En la demo no hace nada: allí manda DesgastePiedra.AplicarTorbellino.
    private readonly List<DesgastePiedra> desgastadas = new List<DesgastePiedra>();
    private void DesgastarEnJuegoFinal()
    {
        EconomiaJuego economia = JuegoFinal.Economia;
        if (economia == null) return;
        desgastadas.Clear();
        foreach (Rigidbody rb in piedrasAtrapadas)
            if (rb.TryGetComponent(out DesgastePiedra piedra)) desgastadas.Add(piedra);
        GolpeArma.Desgastar(desgastadas, EconomiaJuego.DeNivel(economia.durezaTorbellinoPorSegundo, nivelCapacidad), Time.fixedDeltaTime);
    }

    // ---------- Que las piedras no atraviesen paredes ----------

    private void ActivarColisionContinua(Rigidbody rb)
    {
        if (rb == null || rb.isKinematic || modoColisionOriginal.ContainsKey(rb)) return;
        modoColisionOriginal[rb] = rb.collisionDetectionMode;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    private void RestaurarModoColision(Rigidbody rb)
    {
        if (rb == null || !modoColisionOriginal.TryGetValue(rb, out CollisionDetectionMode modo)) return;
        modoColisionOriginal.Remove(rb);
        // Un Rigidbody kinemático (lo ha cogido el jugador o una máquina) no admite ContinuousDynamic.
        if (rb.isKinematic && modo == CollisionDetectionMode.ContinuousDynamic) modo = CollisionDetectionMode.ContinuousSpeculative;
        rb.collisionDetectionMode = modo;
    }

    private void RestaurarTodosLosModosColision()
    {
        foreach (KeyValuePair<Rigidbody, CollisionDetectionMode> par in modoColisionOriginal)
            if (par.Key != null) par.Key.collisionDetectionMode = par.Key.isKinematic && par.Value == CollisionDetectionMode.ContinuousDynamic
                ? CollisionDetectionMode.ContinuousSpeculative : par.Value;
        modoColisionOriginal.Clear();
    }

    // Piedras que han salido del torbellino por otro lado (destruidas, recogidas...): se les devuelve su modo.
    private readonly List<Rigidbody> huerfanas = new List<Rigidbody>();
    private void LimpiarModosColisionHuerfanos()
    {
        if (modoColisionOriginal.Count == piedrasAtrapadas.Count) return;
        huerfanas.Clear();
        foreach (Rigidbody rb in modoColisionOriginal.Keys)
            if (rb == null || !piedrasAtrapadas.Contains(rb)) huerfanas.Add(rb);
        foreach (Rigidbody rb in huerfanas)
        {
            if (rb != null) RestaurarModoColision(rb);
            else modoColisionOriginal.Remove(rb);
        }
    }

    private void SoltarPiedra(Rigidbody rb)
    {
        if (rb == null) return;
        piedrasAtrapadas.Remove(rb);
        RestaurarModoColision(rb);
        DeformacionPiedra deformacion = rb.GetComponent<DeformacionPiedra>();
        if (deformacion != null) deformacion.multiplicadorErosion = 1f;
    }

    // ¿Hay una pared entre la piedra y el centro del torbellino? Entonces no se la atrapa
    // (si no, se la arrastraría contra la pared o a través de ella).
    private bool HayParedEnMedio(Rigidbody rb, Vector3 centroTorbellino)
    {
        Vector3 origen = rb.worldCenterOfMass;
        Vector3 destino = new Vector3(centroTorbellino.x, origen.y, centroTorbellino.z);
        Vector3 recorrido = destino - origen;
        float distancia = recorrido.magnitude;
        if (distancia < 0.01f) return false;

        foreach (RaycastHit golpe in Physics.RaycastAll(origen, recorrido / distancia, distancia,
                                                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (golpe.collider.attachedRigidbody != rb && EsPared(golpe)) return true;
        return false;
    }

    // Solo cuentan las cosas fijas (paredes, edificios...), no otras piedras, monedas ni el jugador.
    private bool EsPared(RaycastHit golpe)
    {
        Collider c = golpe.collider;
        if (c == null || c.isTrigger) return false;
        Rigidbody rb = c.attachedRigidbody;
        if (rb != null && !rb.isKinematic) return false;
        if (c.CompareTag(tagPiedra) || c.CompareTag("Coin") || c.CompareTag("Misil") || c.CompareTag("Player")) return false;
        if (scriptMovimiento != null && c.transform.IsChildOf(scriptMovimiento.transform.root)) return false;
        // Suelo, rampas suaves...: no son pared (una superficie que mira hacia arriba se puede pisar).
        if (Vector3.Angle(golpe.normal, Vector3.up) < anguloMinimoPared) return false;
        return true;
    }

    [Tooltip("Inclinación (grados) a partir de la cual una superficie cuenta como pared para el torbellino.")]
    [Range(10f, 90f)] public float anguloMinimoPared = 50f;

    public bool MejorarRadio()
    {
        if (nivelRadio >= 4) return false;
        nivelRadio++;
        AplicarNivelRadio();
        return true;
    }

    // Para volver a un nivel concreto (por ejemplo, al reiniciar una secuencia de pruebas).
    public void EstablecerNivelRadio(int nivel)
    {
        nivelRadio = Mathf.Clamp(nivel, 1, 4);
        AplicarNivelRadio();
    }

    private void AplicarNivelRadio()
    {
        // Sin valor propio, los niveles 4 y 5 dan el mismo salto que hubo del anterior.
        int nivel = NivelEfectivoRadio;
        radioAtraccion = ValorNivel(nivel, radioAtraccionNivel1, radioAtraccionNivel2, radioAtraccionNivel3, radioAtraccionNivel4);
        radioOjoTornado = ValorNivel(nivel, radioOjoNivel1, radioOjoNivel2, radioOjoNivel3, radioOjoNivel4);

        EscalarEfectoRadio();
    }

    // El efecto toma la escala configurada para el nivel actual (respecto a su tamaño original).
    private void EscalarEfectoRadio()
    {
        // Solo en juego: en el editor (OnValidate) no se toca la escala guardada en la escena.
        if (!Application.isPlaying)
            return;

        if (efectoRadio == null)
            efectoRadio = BuscarHijo(transform, "FX_WindFloor_In") ??
                          (modeloHerramienta != null ? BuscarHijo(modeloHerramienta.transform, "FX_WindFloor_In") : null);

        if (efectoRadio == null)
            return;

        // Se escala el tamaño de las partículas y la forma del emisor, no el transform ni el modo de escalado:
        // cambiar el modo a Hierarchy hacía que heredasen de golpe la escala de los padres (salto enorme del nivel 1 al 2).
        if (sistemasEfecto == null)
            GuardarValoresEfecto();

        float escala = NivelEfectivoRadio switch
        {
            2 => escalaEfectoNivel2,
            3 => escalaEfectoNivel3,
            4 => escalaEfectoNivel4,
            >= 5 => escalaEfectoNivel5,
            _ => escalaEfectoNivel1,
        };

        for (int i = 0; i < sistemasEfecto.Length; i++)
        {
            ParticleSystem sistema = sistemasEfecto[i];
            if (sistema == null)
                continue;

            ParticleSystem.MainModule principal = sistema.main;
            if (principal.startSize3D)
            {
                principal.startSizeXMultiplier = tamanos3DOriginales[i].x * escala;
                principal.startSizeYMultiplier = tamanos3DOriginales[i].y * escala;
                principal.startSizeZMultiplier = tamanos3DOriginales[i].z * escala;
            }
            else
            {
                principal.startSizeMultiplier = tamanosOriginales[i] * escala;
            }

            ParticleSystem.ShapeModule forma = sistema.shape;
            forma.radius = radiosFormaOriginales[i] * escala;
            forma.scale = escalasFormaOriginales[i] * escala;
        }
    }

    private void GuardarValoresEfecto()
    {
        sistemasEfecto = efectoRadio.GetComponentsInChildren<ParticleSystem>(true);
        int n = sistemasEfecto.Length;
        tamanosOriginales = new float[n];
        tamanos3DOriginales = new Vector3[n];
        radiosFormaOriginales = new float[n];
        escalasFormaOriginales = new Vector3[n];

        for (int i = 0; i < n; i++)
        {
            ParticleSystem.MainModule principal = sistemasEfecto[i].main;
            tamanosOriginales[i] = principal.startSizeMultiplier;
            tamanos3DOriginales[i] = new Vector3(principal.startSizeXMultiplier, principal.startSizeYMultiplier, principal.startSizeZMultiplier);

            ParticleSystem.ShapeModule forma = sistemasEfecto[i].shape;
            radiosFormaOriginales[i] = forma.radius;
            escalasFormaOriginales[i] = forma.scale;
        }
    }

    private static Transform BuscarHijo(Transform raiz, string nombre)
    {
        foreach (Transform hijo in raiz.GetComponentsInChildren<Transform>(true))
        {
            if (hijo.name == nombre)
                return hijo;
        }

        return null;
    }

    public bool RadioAlMaximo() { return nivelesUnificados ? CapacidadAlMaximo() : nivelRadio >= 4; }

    public bool MejorarAlcance()
    {
        if (nivelAlcance >= 3) return false;
        nivelAlcance++;
        AplicarNivelAlcance();
        return true;
    }

    private void AplicarNivelAlcance()
    {
        switch (nivelAlcance)
        {
            case 1: alcanceMaximo = alcanceNivel1; break;
            case 2: alcanceMaximo = alcanceNivel2; break;
            case 3: alcanceMaximo = alcanceNivel3; break;
        }
    }

    public bool MejorarMovilidad()
    {
        if (nivelMovilidad >= 3) return false;
        nivelMovilidad++;
        AplicarNivelMovilidad();
        return true;
    }

    private void AplicarNivelMovilidad()
    {
        switch (nivelMovilidad)
        {
            case 1: multiplicadorMovilidadActual = movilidadNivel1; break;
            case 2: multiplicadorMovilidadActual = movilidadNivel2; break;
            case 3: multiplicadorMovilidadActual = movilidadNivel3; break;
        }
    }


    public void RestaurarNiveles(int radio, int alcance, int movilidad)
    {
        if (radio < 1 || radio > 4)
            throw new System.ArgumentOutOfRangeException(nameof(radio));

        if (alcance < 1 || alcance > 3)
            throw new System.ArgumentOutOfRangeException(nameof(alcance));

        if (movilidad < 1 || movilidad > 3)
            throw new System.ArgumentOutOfRangeException(nameof(movilidad));

        nivelRadio = radio;
        nivelAlcance = alcance;
        nivelMovilidad = movilidad;

        AplicarNivelRadio();
        AplicarNivelAlcance();
        AplicarNivelMovilidad();
        // Con niveles unificados, los valores reales salen del nivel del Torbellino
        // (da igual el orden en que se cargue la partida); los niveles sueltos se respetan tal cual.
        if (nivelesUnificados) AplicarValoresUnificados();
    }

    public bool MovilidadAlMaximo() { return nivelMovilidad >= 3; }
    public bool AlcanceAlMaximo() { return nivelAlcance >= 3; }
}