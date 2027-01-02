using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Piezas que cambian al alcanzar un nivel. Cada construcción añade sus propias estadísticas.
/// </summary>
[Serializable]
public class NivelConstruccionMonedas
{
    [Header("Evolución Visual (Mejora)")]
    [Tooltip("Piezas que se encogerán y desaparecerán al alcanzar este nivel.")]
    public GameObject[] piezasViejas;
    [Tooltip("Piezas que brotarán y aparecerán al alcanzar este nivel.")]
    public GameObject[] piezasNuevas;
}

/// <summary>
/// Base común de las construcciones que se pagan con monedas (disparadas o desde la tienda) y
/// tienen 3 niveles: ruinas que se encogen, arma que aparece en cascada, antena con LED,
/// pantalla de monedas restantes, sway físico, bloops y guardado.
/// Cada construcción concreta (ametralladora, diana...) solo define sus estadísticas por nivel,
/// a qué objeto se aplican y sus textos.
/// Los nombres de los campos son los de siempre: los valores guardados en la escena se mantienen.
/// </summary>
public abstract class ConstruccionMonedasBase : MonoBehaviour
{
    [Header("Referencias de la construcción base")]
    [Tooltip("Lista de piezas que forman las ruinas. Se encogerán en cascada al completarse la construcción.")]
    public GameObject[] partesRuinas;

    [Tooltip("Lista de piezas que forman la construcción inicial (Nivel 1).")]
    [FormerlySerializedAs("piezasMaquinaBase")]
    public GameObject[] partesArmaDesbloqueada;

    [Header("Antena de Progreso (LED)")]
    [Tooltip("El objeto 3D de la antena. Ahora se mantiene activa en todos los niveles.")]
    public Transform antenaVisual;
    [Tooltip("El script ControladorNeon asignado a la bombilla de la antena.")]
    public ControladorNeon ledAntena;

    [Space(5)]
    [ColorUsage(true, true)] public Color colorInicio = Color.red;
    [ColorUsage(true, true)] public Color colorFinal = Color.green;

    [Range(0f, 10f)] public float intensidadInicio = 1f;
    [Range(0f, 10f)] public float intensidadFinal = 5f;

    private float progresoVisualLed = 0f;
    private Vector3 escalaOriginalAntena;
    private Quaternion rotacionOriginalAntena;

    [Header("Pantalla LED Antena (Render Texture)")]
    [Tooltip("El texto TextMeshPro que muestra el contador.")]
    public TMP_Text textoPantallaAntena;
    [Tooltip("Velocidad a la que bajan los números visualmente.")]
    public float velocidadNumerosPantalla = 15f;
    [Tooltip("Formato del texto. Pon '0' para números normales, '00' si quieres que el 5 se vea como 05.")]
    public string formatoNumeros = "0";

    private float valorMostradoEnPantalla = 0f;

    [Header("Costes (monedas)")]
    [FormerlySerializedAs("monedasNecesarias")]
    [Min(1)] public int precioConstruccion = 20;
    [Min(1)] public int precioNivel2 = 10;
    [Min(1)] public int precioNivel3 = 20;

    [Header("Progreso")]
    [SerializeField] private bool construida = false;
    [SerializeField, Range(1, 5)] private int nivelActual = 1;
    [Tooltip("Monedas acumuladas para la etapa actual, ya sea con disparos o desde la tienda.")]
    [SerializeField, Min(0)] private int monedasAportadas = 0;

    [Header("Tienda y UI (opcionales)")]
    public Cartera cartera;
    public TiendaTrabajo tiendaTrabajo;
    [Tooltip("Texto de progreso fuera de las ruinas y de la construcción, para que no se oculte.")]
    public TMP_Text textoProgreso;

    [Header("Efectos (opcionales)")]
    [FormerlySerializedAs("particulasDesbloqueo")]
    public ParticleSystem[] particulasConstruccion;
    public ParticleSystem[] particulasMejora;
    public AudioSource audioSource;
    public AudioClip sonidoMoneda;
    [FormerlySerializedAs("sonidoDesbloqueo")]
    public AudioClip sonidoConstruccion;
    public AudioClip sonidoMejora;

    [Header("Game Feel: Bloop de Antena")]
    [Tooltip("Cuánto crece la antena al recibir una moneda (1.15 = 15% más grande).")]
    public float multiplicadorBloopAntena = 1.15f;
    [Tooltip("Velocidad a la que la antena recupera su tamaño original tras el bloop.")]
    public float velocidadBloopAntena = 15f;

    [Header("Game Feel: Bloop de Estructura")]
    [Tooltip("Cuánto crece el cuerpo al recibir una moneda. Usa valores bajos para simular peso (ej: 1.05).")]
    public float multiplicadorBloopEstructura = 1.05f;
    [Tooltip("Velocidad a la que el cuerpo recupera su tamaño original.")]
    public float velocidadBloopEstructura = 12f;

    [Header("Game Feel: Sway Físico de Antena")]
    [Tooltip("Fuerza del golpe. Se sumará como velocidad pura, permitiendo múltiples impactos solapados.")]
    public float fuerzaImpactoMoneda = 1500f;
    [Tooltip("Rigidez del muelle. Valores altos = intenta volver al centro con mucha fuerza.")]
    public float rigidezAntena = 250f;
    [Tooltip("Fricción. Valores bajos = la antena se quedará rebotando más tiempo (efecto muelle loco).")]
    public float amortiguacionAntena = 15f;

    private Vector2 velocidadSwayAntena;
    private Vector2 swayActualAntena;

    [Header("Animación de Construcción y Mejora")]
    public float velocidadDesaparicion = 10f;
    public float velocidadAparicion = 15f;
    [Tooltip("Tiempo (0.1 a 1) para solapar las animaciones. 0.1 = Ráfaga inmediata. 1.0 = Escalonado.")]
    [Range(0.1f, 1f)] public float porcentajeCascada = 0.5f;

    [Header("Rebote del Arma al Construir")]
    public float velocidadReboteArma = 12f;
    public float intensidadReboteArma = 0.15f;

    [Header("Economía demo v2")]
    [Tooltip("Precios y efectos por nivel de EconomiaDemo. Si el nivel 1 cuesta 0, puede construirse sola al empezar.")]
    public bool usarEconomiaDemo = true;

    public event Action ProgresoActualizado;

    public bool EstaConstruida => EstadoConstruida;
    public int NivelActual => EstadoConstruida ? EstadoNivel : 0;
    public bool NivelMaximo => EstadoConstruida && EstadoNivel >= NivelesTotales;

    // Demo: siempre 3. Juego final: los que diga su fila de precios (el disparo automático tiene 5); a partir
    // del 3 el aspecto ya no cambia, solo las estadísticas.
    private int NivelesTotales
    {
        get
        {
            int niveles = JuegoFinal.Activo ? ProveedorEconomia.Actual.NivelesMax(IdEconomiaConstruccion) : 3;
            return niveles > 0 ? niveles : 3;
        }
    }
    public int MonedasAportadas => EstadoAportadas;

    public virtual int PrecioActual
    {
        get
        {
            if (usarEconomiaDemo)
            {
                // Construir cuesta lo que diga la matriz (nivel 1).
                if (!construida) return ProveedorEconomia.Actual.Coste(IdEconomiaConstruccion, 1);
                if (nivelActual < NivelesTotales) return ProveedorEconomia.Actual.Coste(IdEconomiaConstruccion, nivelActual + 1);
                return 0;
            }
            if (!construida) return Mathf.Max(1, precioConstruccion);
            if (nivelActual == 1) return Mathf.Max(1, precioNivel2);
            if (nivelActual == 2) return Mathf.Max(1, precioNivel3);
            return 0;
        }
    }

    public int MonedasRestantes => NivelMaximo ? 0 : Mathf.Max(0, PrecioActual - EstadoAportadas);

    // =========================================================================
    // ESTADO (dónde se guarda si está construida, su nivel y lo pagado)
    // Por defecto en los campos de este componente; la procesadora lo lee de MaquinaErosion.
    // =========================================================================

    protected virtual bool EstadoConstruida => construida;
    protected virtual int EstadoNivel => nivelActual;
    protected virtual int EstadoAportadas
    {
        get => monedasAportadas;
        set => monedasAportadas = value;
    }

    /// <summary>Pasa a la siguiente etapa (construir o subir un nivel). False si no se pudo.</summary>
    protected virtual bool SubirEtapa()
    {
        monedasAportadas = 0;
        if (!construida)
        {
            construida = true;
            nivelActual = 1;
        }
        else if (nivelActual < NivelesTotales) nivelActual++;
        else return false;
        return true;
    }

    /// <summary>Avisa de la compra (economía, hitos y guardado).</summary>
    protected virtual void AvisarCompra(int nivelComprado, int coste)
    {
        EventosEconomia.NotificarCompra(IdEconomiaConstruccion, nivelComprado, coste);
    }

    /// <summary>Se llama antes de sumar un pago (p. ej. para cuadrar lo pagado con el nivel).</summary>
    protected virtual void PrepararPago() { }

    /// <summary>Tras poner el aspecto sin animar (ruinas o construcción visibles).</summary>
    protected virtual void AlSincronizarAspecto(bool estaConstruida) { }

    /// <summary>Al empezar la animación de construir.</summary>
    protected virtual void AlEmpezarConstruccion() { }

    /// <summary>La primera pieza (la base) aparece de golpe en vez de en la cascada.</summary>
    protected virtual bool PrimeraPiezaDeGolpe => true;

    /// <summary>Texto del cartel de progreso (Texto Progreso).</summary>
    protected virtual string TextoProgreso()
    {
        if (!EstadoConstruida) return "CONSTRUIR " + NombreMostrado + "\n" + EstadoAportadas + " / " + PrecioActual + " MONEDAS";
        if (NivelMaximo) return NombreMostrado + "\nNIVEL MÁXIMO (" + NivelesTotales + ")";
        return NombreMostrado + " NIVEL " + EstadoNivel + "\nMEJORA: " + EstadoAportadas + " / " + PrecioActual + " MONEDAS";
    }

    // =========================================================================
    // LO QUE DEFINE CADA CONSTRUCCIÓN
    // =========================================================================

    /// <summary>Id de la construcción en EconomiaDemo (precios y efectos por nivel).</summary>
    protected abstract string IdEconomiaConstruccion { get; }

    /// <summary>Nombre que sale en el texto de progreso, p. ej. "DIANA BLOOP".</summary>
    protected abstract string NombreMostrado { get; }

    /// <summary>Lo que pone encima de la antena: qué se compra y cuánto falta.</summary>
    protected virtual string TextoEtiqueta() =>
        EtiquetaAntena.Formatear(NombreMostrado, EstadoConstruida, NivelMaximo, EstadoNivel + 1, MonedasRestantes);

    /// <summary>Datos del nivel 1, 2 o 3.</summary>
    protected abstract NivelConstruccionMonedas Nivel(int nivel);

    /// <summary>Busca el objeto que se mejora (si no está asignado) entre las partes del arma.</summary>
    protected abstract void BuscarObjetivo();

    /// <summary>Aplica las estadísticas del nivel al objeto mejorado. Solo se llama si está construida.</summary>
    protected abstract void AplicarEstadisticasNivel(int nivel);

    /// <summary>Ajusta los valores de los niveles en el Inspector (OnValidate).</summary>
    protected virtual void ValidarNiveles() { }

    /// <summary>Al aparecer una pieza se activan también todos sus hijos.</summary>
    protected virtual bool ActivarHijosAlAparecer => false;

    /// <summary>Las monedas que golpean las ruinas también pagan.</summary>
    protected virtual bool CobrarAlGolpearRuinas => false;

    /// <summary>Si la economía dice que construirla cuesta 0, empieza ya construida.</summary>
    protected virtual bool ConstruirSolaSiGratis => false;

    /// <summary>Avisa en consola si la zona de pago no tiene un collider trigger.</summary>
    protected virtual bool AvisarSiFaltaTrigger => false;

    /// <summary>Nombre para los mensajes de consola al construir y mejorar; null = sin mensajes.</summary>
    protected virtual string NombreLog => null;

    // =========================================================================

    private readonly HashSet<ProyectilArma> proyectilesDelFrame = new HashSet<ProyectilArma>();
    private int frameRegistro = -1;

    // Guarda el tamaño original de cualquier pieza automáticamente.
    private readonly Dictionary<GameObject, Vector3> escalasOriginales = new Dictionary<GameObject, Vector3>();

    private Coroutine corrutinaBloopAntena;
    private Coroutine corrutinaBloopEstructura;
    private bool enTransicion = false;
    private int piezasEnAnimacion = 0;

    protected virtual void OnValidate()
    {
        precioConstruccion = Mathf.Max(1, precioConstruccion);
        precioNivel2 = Mathf.Max(1, precioNivel2);
        precioNivel3 = Mathf.Max(1, precioNivel3);
        nivelActual = Mathf.Clamp(nivelActual, 1, 5);
        monedasAportadas = Mathf.Clamp(monedasAportadas, 0, PrecioActual);
        ValidarNiveles();
    }

    protected virtual void Awake()
    {
        BuscarObjetivo();
    }

    private void RegistrarEscalas(GameObject[] piezas)
    {
        if (piezas == null) return;
        foreach (var pieza in piezas)
        {
            if (pieza != null && !escalasOriginales.ContainsKey(pieza))
                escalasOriginales.Add(pieza, pieza.transform.localScale);
        }
    }

    protected virtual void Start()
    {
        if (partesRuinas == null || partesRuinas.Length == 0 || partesArmaDesbloqueada == null || partesArmaDesbloqueada.Length == 0)
        {
            Debug.LogError(name + ": asigna al menos una pieza en Partes Ruinas y una en Partes Arma Desbloqueada.", this);
            enabled = false;
            return;
        }

        if (AvisarSiFaltaTrigger)
        {
            Collider trigger = GetComponent<Collider>();
            if (trigger == null || !trigger.isTrigger)
                Debug.LogWarning(name + ": usa un BoxCollider con Is Trigger activado en ZonaPago.", this);
        }

        RegistrarEscalas(partesRuinas);
        RegistrarEscalas(partesArmaDesbloqueada);
        for (int n = 1; n <= 3; n++)
        {
            NivelConstruccionMonedas nivel = Nivel(n);
            if (nivel == null) continue;
            RegistrarEscalas(nivel.piezasViejas);
            RegistrarEscalas(nivel.piezasNuevas);
        }

        if (antenaVisual != null)
        {
            escalaOriginalAntena = antenaVisual.localScale;
            rotacionOriginalAntena = antenaVisual.localRotation;
        }

        if (ConstruirSolaSiGratis && usarEconomiaDemo && !construida && PrecioActual <= 0)
        {
            construida = true;
            nivelActual = 1;
            monedasAportadas = 0;
        }

        if (EstadoConstruida) EstadoAportadas = Mathf.Clamp(EstadoAportadas, 0, PrecioActual);

        valorMostradoEnPantalla = NivelMaximo ? 0f : MonedasRestantes;

        SincronizarAspecto(false);
        AplicarEstadisticas();
        ActualizarPresentacion();
        if (CobrarAlGolpearRuinas) PrepararRuinasParaCobrar();

        // Encima de la antena, el nombre de lo que se compra y qué pasa al pagar.
        EtiquetaAntena.Poner(this, () => antenaVisual,
            TextoEtiqueta);
    }

    // Las monedas que golpean las ruinas también pagan (la zona de pago puede estar donde irá el arma construida).
    // Si una pieza no tiene collider, se le pone una caja trigger del tamaño de sus mallas.
    private void PrepararRuinasParaCobrar()
    {
        if (EstadoConstruida || partesRuinas == null) return;
        foreach (GameObject pieza in partesRuinas)
        {
            if (pieza == null) continue;
            Collider[] colliders = pieza.GetComponentsInChildren<Collider>(true);
            if (colliders.Length == 0)
            {
                Renderer[] mallas = pieza.GetComponentsInChildren<Renderer>(true);
                if (mallas.Length == 0) continue;
                Bounds limites = mallas[0].bounds;
                foreach (Renderer r in mallas) limites.Encapsulate(r.bounds);

                BoxCollider caja = pieza.AddComponent<BoxCollider>();
                caja.isTrigger = true;
                Vector3 escala = pieza.transform.lossyScale;
                caja.center = pieza.transform.InverseTransformPoint(limites.center);
                caja.size = new Vector3(limites.size.x / Mathf.Max(0.0001f, Mathf.Abs(escala.x)),
                                        limites.size.y / Mathf.Max(0.0001f, Mathf.Abs(escala.y)),
                                        limites.size.z / Mathf.Max(0.0001f, Mathf.Abs(escala.z)));
                colliders = new Collider[] { caja };
            }
            foreach (Collider c in colliders)
                if (c.GetComponent<ReceptorPagoConstruccion>() == null)
                    c.gameObject.AddComponent<ReceptorPagoConstruccion>().construccion = this;
        }
    }

    private void ApagarPiezasFuturas()
    {
        bool hecha = EstadoConstruida;
        int nivel = EstadoNivel;
        if (nivel < 2 || !hecha) Activar(Nivel(2)?.piezasNuevas, false);
        if (nivel < 3 || !hecha) Activar(Nivel(3)?.piezasNuevas, false);
    }

    private static void Activar(GameObject[] piezas, bool activas)
    {
        if (piezas == null) return;
        foreach (var p in piezas) if (p) p.SetActive(activas);
    }

    protected virtual void Update()
    {
        // 1. LED y pantalla de la antena
        float progresoObjetivo = 0f;
        float monedasFaltantesReales = NivelMaximo ? 0f : MonedasRestantes;

        if (!NivelMaximo)
        {
            if (PrecioActual > 0) progresoObjetivo = (float)EstadoAportadas / PrecioActual;
        }
        else progresoObjetivo = 1f;

        if (ledAntena != null)
        {
            progresoVisualLed = Mathf.Lerp(progresoVisualLed, progresoObjetivo, Time.deltaTime * 5f);
            ledAntena.colorNeon = Color.Lerp(colorInicio, colorFinal, progresoVisualLed);
            ledAntena.intensidad = Mathf.Lerp(intensidadInicio, intensidadFinal, progresoVisualLed);
        }

        if (textoPantallaAntena != null)
        {
            if (valorMostradoEnPantalla < monedasFaltantesReales)
                valorMostradoEnPantalla = monedasFaltantesReales;

            if (valorMostradoEnPantalla != monedasFaltantesReales)
                valorMostradoEnPantalla = Mathf.MoveTowards(valorMostradoEnPantalla, monedasFaltantesReales, velocidadNumerosPantalla * Time.deltaTime);

            if (NivelMaximo && valorMostradoEnPantalla <= 0.01f)
                textoPantallaAntena.text = "MAX";
            else
                textoPantallaAntena.text = Mathf.CeilToInt(valorMostradoEnPantalla).ToString(formatoNumeros);
        }

        // 2. Físicas aditivas de muelle (sway)
        if (antenaVisual != null && antenaVisual.gameObject.activeSelf && !enTransicion)
        {
            Vector2 fuerzaResorte = -swayActualAntena * rigidezAntena;
            Vector2 fuerzaAmortiguacion = -velocidadSwayAntena * amortiguacionAntena;

            velocidadSwayAntena += (fuerzaResorte + fuerzaAmortiguacion) * Time.deltaTime;
            swayActualAntena += velocidadSwayAntena * Time.deltaTime;

            antenaVisual.localRotation = rotacionOriginalAntena * Quaternion.Euler(swayActualAntena.x, 0f, swayActualAntena.y);
        }
    }

    protected virtual void OnTriggerEnter(Collider otro)
    {
        IntentarCobrar(otro);
    }

    /// <summary>La moneda lanzada (fusil o mano) a la que pertenece un collider, o null si no lo es.</summary>
    public static Moneda MonedaLanzada(Collider otro, out ProyectilArma proyectil)
    {
        Rigidbody rb = otro.attachedRigidbody;
        proyectil = rb != null ? rb.GetComponent<ProyectilArma>() : null;
        if (proyectil == null) proyectil = otro.GetComponentInParent<ProyectilArma>();
        if (proyectil == null) return null;

        Moneda moneda = proyectil.GetComponentInChildren<Moneda>();
        return moneda != null ? moneda : otro.GetComponentInParent<Moneda>();
    }

    /// <summary>Si 'otro' es una moneda lanzada (fusil o mano), paga y la destruye. Lo usan también las ruinas.</summary>
    public void IntentarCobrar(Collider otro)
    {
        if (otro == null || NivelMaximo || !aceptarMonedas) return;

        Moneda moneda = MonedaLanzada(otro, out ProyectilArma proyectil);
        if (moneda == null) return;

        if (frameRegistro != Time.frameCount)
        {
            proyectilesDelFrame.Clear();
            frameRegistro = Time.frameCount;
        }

        if (!proyectilesDelFrame.Add(proyectil)) return;

        AportarPago(CambioMonedas.Cobrar(moneda, MonedasRestantes));
        EfectosDePago();

        if (audioSource != null && sonidoMoneda != null) audioSource.PlayOneShot(sonidoMoneda);
        Destroy(proyectil.gameObject);
    }

    // Bloop de antena, bloop de estructura e impacto físico en la antena.
    private void EfectosDePago()
    {
        if (enTransicion) return;

        if (corrutinaBloopAntena != null) StopCoroutine(corrutinaBloopAntena);
        corrutinaBloopAntena = StartCoroutine(HacerBloopAntena());

        if (corrutinaBloopEstructura != null) StopCoroutine(corrutinaBloopEstructura);
        corrutinaBloopEstructura = StartCoroutine(HacerBloopEstructura());

        AplicarGolpeFisicoAntena();
    }

    private void AplicarGolpeFisicoAntena()
    {
        if (antenaVisual == null || !antenaVisual.gameObject.activeSelf) return;

        Vector2 direccionImpacto = UnityEngine.Random.insideUnitCircle.normalized;
        float fuerzaReal = UnityEngine.Random.Range(fuerzaImpactoMoneda * 0.7f, fuerzaImpactoMoneda);

        velocidadSwayAntena += direccionImpacto * fuerzaReal;
    }

    private void AportarPago(int cantidad)
    {
        PrepararPago();
        int pendienteDeAplicar = cantidad;
        while (pendienteDeAplicar > 0 && !NivelMaximo)
        {
            int faltan = MonedasRestantes;
            if (faltan == 0)
            {
                if (!CompletarEtapa()) break;
                continue;
            }

            int aporte = Mathf.Min(pendienteDeAplicar, faltan);
            EstadoAportadas += aporte;
            pendienteDeAplicar -= aporte;

            if (EstadoAportadas >= PrecioActual && !CompletarEtapa()) break;
        }

        ActualizarPresentacion();
    }

    // Devuelve false si la etapa no pudo avanzar (así el bucle de pago no se queda atascado).
    private bool CompletarEtapa()
    {
        int costePagado = PrecioActual;
        bool eraRuina = !EstadoConstruida;
        int nivelComprado = eraRuina ? 1 : EstadoNivel + 1;
        if (!SubirEtapa()) return false;
        if (nivelComprado <= NivelesTotales) AvisarCompra(nivelComprado, costePagado);
        if (eraRuina)
        {
            SincronizarAspecto(true);
            AplicarEstadisticas();
            ReproducirParticulas(particulasConstruccion);
            ReproducirSonido(sonidoConstruccion);
            if (NombreLog != null) LogJuego.Info(NombreLog + " construida: nivel 1", this);
        }
        else
        {
            AplicarEstadisticas();
            ReproducirParticulas(particulasMejora);
            ReproducirSonido(sonidoMejora);

            ApagarPiezasFuturas();
            StartCoroutine(AnimarMejora(Nivel(EstadoNivel)));
            if (NombreLog != null) LogJuego.Info(NombreLog + " mejorada al nivel " + EstadoNivel, this);
        }
        return true;
    }

    private void SincronizarAspecto(bool animado)
    {
        ApagarPiezasFuturas();

        if (animado)
        {
            StartCoroutine(AnimarTransicionConstruccion());
            return;
        }

        bool construida = EstadoConstruida;
        int nivelActual = EstadoNivel;

        foreach (var p in partesRuinas) { if (p) { p.SetActive(!construida); p.transform.localScale = construida ? Vector3.zero : escalasOriginales[p]; } }
        if (antenaVisual)
        {
            antenaVisual.gameObject.SetActive(true);
            antenaVisual.localScale = escalaOriginalAntena;
            antenaVisual.localRotation = rotacionOriginalAntena;
            swayActualAntena = Vector2.zero;
            velocidadSwayAntena = Vector2.zero;
        }

        // Si está construida, se activan todas las partes base del arma.
        foreach (var p in partesArmaDesbloqueada)
        {
            if (p)
            {
                p.SetActive(construida);
                p.transform.localScale = construida ? escalasOriginales[p] : Vector3.zero;
                if (construida) ActivarHijos(p);
            }
        }

        if (construida)
        {
            NivelConstruccionMonedas n2 = Nivel(2), n3 = Nivel(3);
            if (n2 != null && n2.piezasViejas != null) foreach (var p in n2.piezasViejas) if (p) p.SetActive(nivelActual < 2);
            if (n3 != null && n3.piezasViejas != null) foreach (var p in n3.piezasViejas) if (p) p.SetActive(nivelActual < 3);

            if (nivelActual >= 2) MostrarPiezasNuevas(n2);
            if (nivelActual >= 3) MostrarPiezasNuevas(n3);
        }

        AlSincronizarAspecto(construida);
    }

    private void MostrarPiezasNuevas(NivelConstruccionMonedas nivel)
    {
        if (nivel == null || nivel.piezasNuevas == null) return;
        foreach (var p in nivel.piezasNuevas)
        {
            if (!p) continue;
            p.SetActive(true);
            p.transform.localScale = escalasOriginales[p];
            ActivarHijos(p);
        }
    }

    private void ActivarHijos(GameObject obj)
    {
        if (!ActivarHijosAlAparecer || obj == null) return;
        foreach (Transform hijo in obj.GetComponentsInChildren<Transform>(true))
            hijo.gameObject.SetActive(true);
    }

    private void AplicarEstadisticas()
    {
        if (!EstadoConstruida) return;
        AplicarEstadisticasNivel(EstadoNivel);
    }

    /// <summary>Si es false, las monedas lanzadas no pagan nada (p. ej. se desbloquea de otra forma, ObjetivosDemo).</summary>
    [System.NonSerialized] public bool aceptarMonedas = true;

    /// <summary>Construye el nivel 1 sin cobrar ni avisar a la economía (desbloqueo por objetivos), con su animación.</summary>
    public void ConstruirGratis()
    {
        if (EstadoConstruida) return;
        if (!EscalasRegistradas)
        {
            // Aún no ha pasado Start: se marca construida y Start pondrá el aspecto.
            SubirEtapa();
            return;
        }
        if (!SubirEtapa()) return;
        SincronizarAspecto(true);
        AplicarEstadisticas();
        ReproducirParticulas(particulasConstruccion);
        ReproducirSonido(sonidoConstruccion);
        ActualizarPresentacion();
    }

    public void ComprarConstruccionDesdeTienda() { if (!EstadoConstruida) PagarRestanteDesdeTienda(); }
    public void ComprarMejoraDesdeTienda() { if (EstadoConstruida && !NivelMaximo) PagarRestanteDesdeTienda(); }

    private void PagarRestanteDesdeTienda()
    {
        if (cartera == null) return;
        PrepararPago();
        int faltan = MonedasRestantes;
        if (faltan <= 0 || !cartera.GastarMonedas(faltan)) return;

        AportarPago(faltan);
        EfectosDePago();
    }

    protected void ActualizarPresentacion()
    {
        if (textoProgreso != null) textoProgreso.text = TextoProgreso();
        ProgresoActualizado?.Invoke();
        if (tiendaTrabajo != null) tiendaTrabajo.RefrescarTienda();
    }

    private void ReproducirParticulas(ParticleSystem[] sistemas)
    {
        if (sistemas == null) return;
        foreach (ParticleSystem ps in sistemas) if (ps != null) ps.Play();
    }

    private void ReproducirSonido(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    // =========================================================================
    // CORRUTINAS DE ANIMACIÓN (GAME FEEL)
    // Todos los bucles tienen un tiempo máximo para que una animación atascada no bloquee la construcción.
    // =========================================================================

    private const float TiempoMaximoPaso = 2f;
    private const float TiempoMaximoCascada = 3f;

    private float EsperaCascada => Mathf.Lerp(0.01f, 0.2f, porcentajeCascada);

    private IEnumerator HacerBloopAntena()
    {
        if (antenaVisual == null || !antenaVisual.gameObject.activeSelf) yield break;

        Vector3 escalaBaseAntena = escalaOriginalAntena;
        antenaVisual.localScale = escalaBaseAntena * multiplicadorBloopAntena;

        while (true)
        {
            if (enTransicion) yield break;

            if (Vector3.Distance(antenaVisual.localScale, escalaBaseAntena) > (escalaBaseAntena.magnitude * 0.02f + 0.01f))
            {
                antenaVisual.localScale = Vector3.Lerp(antenaVisual.localScale, escalaBaseAntena, Time.deltaTime * velocidadBloopAntena);
            }
            else
            {
                antenaVisual.localScale = escalaBaseAntena;
                break;
            }
            yield return null;
        }
    }

    private IEnumerator HacerBloopEstructura()
    {
        List<GameObject> piezasActivas = new List<GameObject>();
        if (!EstadoConstruida)
        {
            foreach (var p in partesRuinas) if (p != null && p.activeSelf) piezasActivas.Add(p);
        }
        else
        {
            foreach (var p in partesArmaDesbloqueada) if (p != null && p.activeSelf) piezasActivas.Add(p);
            for (int n = 2; n <= EstadoNivel; n++)
            {
                NivelConstruccionMonedas nivel = Nivel(n);
                if (nivel != null && nivel.piezasNuevas != null)
                    foreach (var p in nivel.piezasNuevas) if (p != null && p.activeSelf) piezasActivas.Add(p);
            }
        }

        // Hinchado inicial
        foreach (var p in piezasActivas)
        {
            if (escalasOriginales.ContainsKey(p))
                p.transform.localScale = escalasOriginales[p] * multiplicadorBloopEstructura;
        }

        while (true)
        {
            if (enTransicion) yield break;

            bool todoTerminado = true;

            foreach (var p in piezasActivas)
            {
                if (p != null && p.activeSelf && escalasOriginales.ContainsKey(p))
                {
                    Vector3 escBase = escalasOriginales[p];
                    if (Vector3.Distance(p.transform.localScale, escBase) > (escBase.magnitude * 0.02f + 0.01f))
                    {
                        p.transform.localScale = Vector3.Lerp(p.transform.localScale, escBase, Time.deltaTime * velocidadBloopEstructura);
                        todoTerminado = false;
                    }
                    else
                    {
                        p.transform.localScale = escBase;
                    }
                }
            }

            if (todoTerminado) break;
            yield return null;
        }
    }

    private IEnumerator AnimarDesaparicionPieza(GameObject pieza, Vector3 escalaOriginal)
    {
        piezasEnAnimacion++;
        if (pieza != null)
        {
            float umbralCero = escalaOriginal.magnitude * 0.05f + 0.01f;
            float tiempo = 0f;
            while (pieza != null && pieza.transform.localScale.magnitude > umbralCero && tiempo < TiempoMaximoPaso)
            {
                tiempo += Time.deltaTime;
                pieza.transform.localScale = Vector3.Lerp(pieza.transform.localScale, Vector3.zero, Time.deltaTime * velocidadDesaparicion);
                yield return null;
            }
            if (pieza != null) { pieza.transform.localScale = Vector3.zero; pieza.SetActive(false); }
        }
        piezasEnAnimacion--;
    }

    private IEnumerator AnimarAparicionPieza(GameObject pieza, Vector3 escalaFinal)
    {
        piezasEnAnimacion++;
        if (pieza != null)
        {
            Vector3 escalaRebote = escalaFinal * (1f + intensidadReboteArma);

            float tiempo = 0f;
            float umbralRebote = escalaRebote.magnitude * 0.02f + 0.01f;
            while (pieza != null && Vector3.Distance(pieza.transform.localScale, escalaRebote) > umbralRebote && tiempo < TiempoMaximoPaso)
            {
                tiempo += Time.deltaTime;
                pieza.transform.localScale = Vector3.Lerp(pieza.transform.localScale, escalaRebote, Time.deltaTime * velocidadAparicion);
                yield return null;
            }
            if (pieza != null) pieza.transform.localScale = escalaRebote;

            tiempo = 0f;
            float umbralFinal = escalaFinal.magnitude * 0.02f + 0.01f;
            while (pieza != null && Vector3.Distance(pieza.transform.localScale, escalaFinal) > umbralFinal && tiempo < TiempoMaximoPaso)
            {
                tiempo += Time.deltaTime;
                pieza.transform.localScale = Vector3.Lerp(pieza.transform.localScale, escalaFinal, Time.deltaTime * velocidadReboteArma);
                yield return null;
            }
            if (pieza != null)
            {
                pieza.transform.localScale = escalaFinal;
                ActivarHijos(pieza);
            }
        }
        piezasEnAnimacion--;
    }

    // La antena hace bloop y se esconde.
    private IEnumerator EsconderAntena()
    {
        if (antenaVisual == null || !antenaVisual.gameObject.activeSelf) yield break;

        swayActualAntena = Vector2.zero;
        velocidadSwayAntena = Vector2.zero;
        antenaVisual.localRotation = rotacionOriginalAntena;

        Vector3 escalaBloop = escalaOriginalAntena * multiplicadorBloopAntena;
        float umbralBloop = escalaBloop.magnitude * 0.02f + 0.01f;
        float tiempo = 0f;
        while (Vector3.Distance(antenaVisual.localScale, escalaBloop) > umbralBloop && tiempo < TiempoMaximoPaso)
        {
            tiempo += Time.deltaTime;
            antenaVisual.localScale = Vector3.Lerp(antenaVisual.localScale, escalaBloop, Time.deltaTime * velocidadBloopAntena * 2f);
            yield return null;
        }
        antenaVisual.localScale = escalaBloop;

        tiempo = 0f;
        float umbralCero = escalaOriginalAntena.magnitude * 0.05f + 0.01f;
        while (antenaVisual.localScale.magnitude > umbralCero && tiempo < TiempoMaximoPaso)
        {
            tiempo += Time.deltaTime;
            antenaVisual.localScale = Vector3.Lerp(antenaVisual.localScale, Vector3.zero, Time.deltaTime * velocidadDesaparicion);
            yield return null;
        }
        antenaVisual.localScale = Vector3.zero;
    }

    // La antena renace y su LED empieza de cero.
    private IEnumerator MostrarAntena()
    {
        if (antenaVisual == null) yield break;

        progresoVisualLed = 0f;
        swayActualAntena = Vector2.zero;
        velocidadSwayAntena = Vector2.zero;
        antenaVisual.localRotation = rotacionOriginalAntena;

        Vector3 escalaBloop = escalaOriginalAntena * multiplicadorBloopAntena;
        float umbralBloop = escalaBloop.magnitude * 0.02f + 0.01f;
        float tiempo = 0f;
        while (Vector3.Distance(antenaVisual.localScale, escalaBloop) > umbralBloop && tiempo < TiempoMaximoPaso)
        {
            tiempo += Time.deltaTime;
            antenaVisual.localScale = Vector3.Lerp(antenaVisual.localScale, escalaBloop, Time.deltaTime * velocidadAparicion);
            yield return null;
        }
        antenaVisual.localScale = escalaBloop;

        tiempo = 0f;
        float umbralFinal = escalaOriginalAntena.magnitude * 0.02f + 0.01f;
        while (Vector3.Distance(antenaVisual.localScale, escalaOriginalAntena) > umbralFinal && tiempo < TiempoMaximoPaso)
        {
            tiempo += Time.deltaTime;
            antenaVisual.localScale = Vector3.Lerp(antenaVisual.localScale, escalaOriginalAntena, Time.deltaTime * velocidadBloopAntena);
            yield return null;
        }
        antenaVisual.localScale = escalaOriginalAntena;
    }

    // Las piezas desaparecen en cascada.
    private IEnumerator DesaparecerEnCascada(GameObject[] piezas)
    {
        if (piezas == null || piezas.Length == 0) yield break;

        foreach (GameObject pieza in piezas)
        {
            if (pieza == null || !pieza.activeSelf || !escalasOriginales.ContainsKey(pieza)) continue;
            StartCoroutine(AnimarDesaparicionPieza(pieza, escalasOriginales[pieza]));
            yield return new WaitForSeconds(EsperaCascada);
        }

        yield return EsperarPiezas();
    }

    // Las piezas aparecen en cascada (desde 'desde'; las anteriores ya deben estar puestas).
    private IEnumerator AparecerEnCascada(GameObject[] piezas, int desde)
    {
        if (piezas == null || piezas.Length == 0) yield break;

        for (int i = desde; i < piezas.Length; i++)
        {
            GameObject pieza = piezas[i];
            if (pieza == null || !escalasOriginales.ContainsKey(pieza)) continue;

            pieza.SetActive(true);
            pieza.transform.localScale = Vector3.zero;
            StartCoroutine(AnimarAparicionPieza(pieza, escalasOriginales[pieza]));
            yield return new WaitForSeconds(EsperaCascada);
        }

        yield return EsperarPiezas();
    }

    private IEnumerator EsperarPiezas()
    {
        float tiempo = 0f;
        while (piezasEnAnimacion > 0 && tiempo < TiempoMaximoCascada)
        {
            tiempo += Time.deltaTime;
            yield return null;
        }
        // Por si alguna corrutina falló.
        piezasEnAnimacion = 0;
    }

    private IEnumerator AnimarTransicionConstruccion()
    {
        enTransicion = true;
        piezasEnAnimacion = 0;
        AlEmpezarConstruccion();

        foreach (GameObject parte in partesArmaDesbloqueada)
            if (parte != null) { parte.SetActive(false); parte.transform.localScale = Vector3.zero; }

        yield return EsconderAntena();                      // 1. La antena se esconde
        yield return DesaparecerEnCascada(partesRuinas);    // 2. Las ruinas desaparecen
        yield return MostrarAntena();                       // 3. La antena renace

        // 4. El arma aparece en cascada (si se pide, la primera pieza, la base, aparece de golpe).
        if (partesArmaDesbloqueada != null && partesArmaDesbloqueada.Length > 0)
        {
            int desde = 0;
            if (PrimeraPiezaDeGolpe)
            {
                desde = 1;
                GameObject baseArma = partesArmaDesbloqueada[0];
                if (baseArma != null && escalasOriginales.ContainsKey(baseArma))
                {
                    baseArma.SetActive(true);
                    baseArma.transform.localScale = escalasOriginales[baseArma];
                    ActivarHijos(baseArma);
                }
            }
            yield return AparecerEnCascada(partesArmaDesbloqueada, desde);
        }

        enTransicion = false;

        // Cierre de seguridad: si algo falló, el aspecto queda como debe.
        SincronizarAspecto(false);
    }

    private IEnumerator AnimarMejora(NivelConstruccionMonedas nivelNuevo)
    {
        enTransicion = true;
        piezasEnAnimacion = 0;

        yield return EsconderAntena();                                         // 1. La antena se esconde
        if (nivelNuevo != null) yield return DesaparecerEnCascada(nivelNuevo.piezasViejas); // 2. Fuera las piezas viejas
        yield return MostrarAntena();                                          // 3. La antena renace
        if (nivelNuevo != null) yield return AparecerEnCascada(nivelNuevo.piezasNuevas, 0); // 4. Brotan las nuevas

        enTransicion = false;

        // Cierre de seguridad.
        SincronizarAspecto(false);
    }

    // =========================================================================
    // GUARDADO (F9)
    // =========================================================================

    /// <summary>Hay una animación de construir o mejorar en marcha.</summary>
    protected bool EnTransicion => enTransicion;

    /// <summary>Start ya guardó el tamaño original de las piezas.</summary>
    protected bool EscalasRegistradas => escalasOriginales.Count > 0;

    /// <summary>
    /// Tras cambiar el estado desde fuera (cargar partida): para los bloops y pone al instante
    /// piezas, antena, pantalla, LED y textos, sin animar.
    /// </summary>
    protected void RefrescarAlInstante()
    {
        if (corrutinaBloopAntena != null) { StopCoroutine(corrutinaBloopAntena); corrutinaBloopAntena = null; }
        if (corrutinaBloopEstructura != null) { StopCoroutine(corrutinaBloopEstructura); corrutinaBloopEstructura = null; }

        valorMostradoEnPantalla = NivelMaximo ? 0f : MonedasRestantes;
        progresoVisualLed = NivelMaximo ? 1f : PrecioActual > 0 ? (float)EstadoAportadas / PrecioActual : 0f;

        SincronizarAspecto(false);

        if (textoPantallaAntena != null)
            textoPantallaAntena.text = NivelMaximo ? "MAX" : Mathf.CeilToInt(valorMostradoEnPantalla).ToString(formatoNumeros);
        if (ledAntena != null)
        {
            ledAntena.colorNeon = Color.Lerp(colorInicio, colorFinal, progresoVisualLed);
            ledAntena.intensidad = Mathf.Lerp(intensidadInicio, intensidadFinal, progresoVisualLed);
        }

        ActualizarPresentacion();
    }

    /// <summary>
    /// Restaura construcción, nivel y monedas ya aportadas sin cobrar, sin animar y sin lanzar
    /// OnCompraRealizada. Pensado para cargar partida (se llama después de Start).
    /// </summary>
    public void RestaurarEstado(bool estaConstruida, int nivel, int aportadas)
    {
        StopAllCoroutines();
        corrutinaBloopAntena = null;
        corrutinaBloopEstructura = null;
        enTransicion = false;
        piezasEnAnimacion = 0;

        construida = estaConstruida;
        nivelActual = Mathf.Clamp(nivel, 1, NivelesTotales);
        monedasAportadas = NivelMaximo ? 0 : Mathf.Clamp(aportadas, 0, Mathf.Max(0, PrecioActual));
        valorMostradoEnPantalla = NivelMaximo ? 0f : MonedasRestantes;

        // Antes de Start aún no hay escalas registradas: Start aplicará el aspecto.
        if (escalasOriginales.Count > 0) SincronizarAspecto(false);
        AplicarEstadisticas();
        ActualizarPresentacion();
    }
}
