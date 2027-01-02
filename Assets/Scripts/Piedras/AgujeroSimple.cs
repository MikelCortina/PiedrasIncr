using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[System.Serializable]
public class TramoTuberia
{
    [Tooltip("El controlador de la tubería por la que pasará la piedra.")]
    public ControladorDeformacionTuberia tuberia;

    [Tooltip("Velocidad a la que la panza viaja por ESTA tubería en concreto.")]
    public float velocidadDeformacion = 2f;

    [Tooltip("Desde dónde empieza (Panner) en ESTA tubería.")]
    public float pannerInicio = -0.5f;

    [Tooltip("Hasta dónde llega (Panner) en ESTA tubería.")]
    public float pannerFin = 1.5f;
}

public class AgujeroSimple : MonoBehaviour
{
    [Header("Conexión con la Pantalla")]
    public ContadorGasolinera contadorFuelo;

    [Header("Monedas")]
    [Tooltip("Al tragar una piedra da monedas. Salen por la ranura del PayZone.")]
    public bool darMonedasPorTramos = true;
    [Tooltip("Todas las piedras dan las mismas monedas ('monedasPorPiedra'). Desactivado = tabla o tramos de pureza de abajo.")]
    public bool monedasFijas = true;
    [Min(0)] public int monedasPorPiedra = 5;
    [Tooltip("Suma el % extra de monedas ganado con los objetivos (ObjetivosDemo) a las monedas de cada piedra.")]
    public bool aplicarBonusObjetivos = true;

    [Header("Solo piedras al 100 %")]
    [Tooltip("Solo se tragan piedras al 100 % de desgaste (esfera perfecta). Las demás las escupe hacia fuera.")]
    public bool soloPiedrasAl100 = true;
    [Tooltip("La piedra rechazada se saca del agujero sin chocar con nada hasta esta altura (m) por encima del agujero " +
             "(o de la piedra, si se detecta más arriba). Así no se queda atascada aunque el detector esté muy abajo.")]
    [Min(0f)] public float alturaSalidaRechazo = 4.5f;
    [Tooltip("Distancia (m) hacia el jugador a la que la deja al salir del agujero.")]
    [Min(0f)] public float distanciaSalidaRechazo = 2f;
    [Tooltip("Segundos que tarda en salir del agujero.")]
    [Min(0.05f)] public float duracionSalidaRechazo = 0.35f;
    [Tooltip("Velocidad hacia arriba que le queda al salir (m/s): hace la parábola de rebote.")]
    public float fuerzaRechazoArriba = 6f;
    [Tooltip("Velocidad hacia el jugador que le queda al salir (m/s).")]
    public float fuerzaRechazoLateral = 4f;
    [Tooltip("Segundos en los que la misma piedra no se vuelve a rechazar (el trigger puede avisar varias veces).")]
    [Min(0f)] public float esperaEntreRechazos = 0.4f;

    /// <summary>Piedra escupida por no estar al 100 %: (agujero, piedra, desgaste 0-1).</summary>
    public static event System.Action<AgujeroSimple, GameObject, float> OnPiedraRechazada;

    public static event System.Action<AgujeroSimple, float, float> OnPiedraTragada;
    /// <summary>Empiezan a salir monedas: (agujero, punto por el que salen, cantidad).</summary>
    public static event System.Action<AgujeroSimple, Vector3, int> OnMonedasEscupidas;
    /// <summary>Piedra tragada, con el objeto (aún sin destruir): (piedra, pureza 0-1, monedas que da). Para la telemetría.</summary>
    public static event System.Action<GameObject, float, int> OnPiedraRecibida;

    /// <summary>
    /// Si alguien lo asigna, se le pregunta antes de pagar una piedra tragada (agujero, monedas que va a dar).
    /// Puede devolver una espera (corrutina): las monedas y la gasolina por los tubos no salen hasta que acabe.
    /// Devolver null = pagar ya. Lo usa SecuenciaIntro para que la primera vez la cámara llegue antes al plano general.
    /// </summary>
    public static System.Func<AgujeroSimple, int, IEnumerator> EsperaAntesDePagar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEventos()
    {
        OnPiedraTragada = null;
        OnMonedasEscupidas = null;
        EsperaAntesDePagar = null;
        OnPiedraRecibida = null;
        OnPiedraRechazada = null;
    }

    [Header("Recompensas (Tramos de Pureza)")]
    public GameObject prefabDinero;
    [Tooltip("Salida antigua, encima del agujero. Solo se usa si no se encuentra el PayZone.")]
    public Transform puntoDeExpulsion;

    [Header("Salida por la ranura del PayZone")]
    [Tooltip("Punto por el que salen las monedas: su eje Z (azul) es hacia dónde salen. " +
             "Vacío = se crea solo en la ranura del objeto llamado como 'nombrePayzone'.")]
    public Transform ranuraPayzone;
    public string nombrePayzone = "Payzone";
    [Tooltip("Posición de la ranura dentro de la caja del modelo Payzone.fbx (0..1 en X, Y, Z locales). " +
             "Medida en el modelo: centrada, en la cara -Y (la del cartel PAY ZONE) y al 72% de la altura.")]
    public Vector3 fraccionRanura = new Vector3(0.5f, 0.061f, 0.72f);
    [Tooltip("Distancia delante de la ranura a la que aparecen las monedas (para no chocar con el PayZone).")]
    public float separacionRanura = 0.12f;
    [Tooltip("Velocidad hacia delante con la que salen por la ranura (m/s).")]
    public float velocidadSalidaRanura = 3f;
    [Tooltip("Velocidad hacia arriba al salir: hace una pequeña parábola (m/s).")]
    public float elevacionSalidaRanura = 1.2f;
    [Tooltip("Desvío lateral aleatorio al salir (m/s).")]
    public float dispersionRanura = 0.5f;

    [Header("Game Feel del PayZone (Efecto Bloop al escupir)")]
    [Tooltip("Modelo del PayZone que se infla al escupir cada moneda. Vacío = el objeto 'nombrePayzone'.")]
    public Transform modeloPayzone;
    [Tooltip("Cuánto se ensancha el PayZone en cada moneda (0.15 = un 15%).")]
    public float fuerzaBloopPayzone = 0.15f;
    public float velocidadRecuperacionBloopPayzone = 15f;

    [Header("Tapa de la ranura del PayZone")]
    [Tooltip("Tapa que se levanta antes de escupir monedas. Gira sobre su pivote. " +
             "Vacío = se busca dentro del PayZone un hijo cuyo nombre contenga 'nombreTapa'.")]
    public Transform tapaPayzone;
    public string nombreTapa = "Tapa";
    [Tooltip("Eje LOCAL de la tapa sobre el que gira (el de la bisagra).")]
    public Vector3 ejeGiroTapa = Vector3.right;
    [Tooltip("Grados que se levanta. Si se abre hacia dentro, cámbialo de signo.")]
    public float anguloAperturaTapa = 100f;
    [Tooltip("Duración de la apertura, rebote incluido (s). Las monedas salen en cuanto llega arriba por primera vez.")]
    public float duracionAperturaTapa = 0.6f;
    [Tooltip("Duración del cierre, rebote incluido (s).")]
    public float duracionCierreTapa = 0.5f;
    [Tooltip("Tiempo que se queda abierta tras la última moneda (s).")]
    public float esperaAntesDeCerrarTapa = 0.4f;
    [Tooltip("Cuántas veces oscila sobre la posición final.")]
    public float oscilacionesReboteTapa = 1.5f;
    [Tooltip("Cuanto más alto, antes se calma el rebote (y más pequeño es).")]
    public float amortiguacionReboteTapa = 6f;

    [Space(10)]
    public float umbralPerfecto = 95f;
    public int premioPerfecto = 15;
    public float umbralBueno = 70f;
    public int premioBueno = 5;
    public float umbralAceptable = 40f;
    public int premioAceptable = 2;
    public int premioMalo = 0;

    [Header("Monedas por desgaste (tabla)")]
    [Tooltip("Si está activo, las monedas salen de la tabla de abajo en vez de los tramos de arriba.")]
    public bool usarTablaDesgaste = true;
    [Tooltip("% de desgaste mínimo de cada escalón (de menor a mayor).")]
    public float[] escalonesDesgaste = { 45f, 50f, 55f, 60f, 65f, 70f, 75f, 80f, 85f, 90f, 95f, 100f };
    [Tooltip("Monedas de cada escalón (mismo orden que la lista de arriba). Por debajo del primero: 'premioMalo'.")]
    public int[] monedasPorEscalon = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 13, 17 };

    [Header("Expulsión (Hacia Arriba)")]
    public float tiempoEntreMonedas = 0.05f;
    public float fuerzaHaciaArriba = 8f;
    public float dispersionLateral = 1.5f;
    public float rotacionMax = 20f;
    public float multiplicadorRebote = 1.2f;

    [Header("Flujo de Tuberías (Deformación)")]
    public List<TramoTuberia> recorridoTuberias = new List<TramoTuberia>();

    [Header("Efectos Visuales y Sonido")]
    public ParticleSystem particulasTragar;
    public ParticleSystem particulasEscupir;
    public AudioSource audioSource;
    public AudioClip sonidoTragar;
    public AudioClip sonidoEscupir;

    [Header("Game Feel (Efecto Bloop X/Z)")]
    [Tooltip("El agujero se infla ('bloop') al tragar una piedra o una moneda. Desactivado: no se mueve nunca. " +
             "(El PayZone tiene su propio bloop al escupir monedas.)")]
    public bool bloopAlTragar = false;
    public Transform modeloVisual;
    public float fuerzaBloop = 0.3f;
    public float velocidadRecuperacionBloop = 15f;

    private Vector3 escalaOriginal;
    private float impulsoBloopActual = 0f;

    private bool[] tuberiaOcupada;
    private bool ranuraBuscada;
    private bool payzoneBuscado;
    private Vector3 escalaOriginalPayzone;
    private float impulsoBloopPayzone;

    private bool tapaBuscada;
    private Quaternion rotacionCerradaTapa;
    private float aperturaTapa;      // 0 = cerrada, 1 = abierta (puede pasarse por el rebote)
    private bool tapaAbierta;        // ya ha llegado arriba: pueden salir monedas
    private int usuariosTapa;        // tandas de monedas que la necesitan abierta
    private float aperturaObjetivo;   // hacia dónde va la animación en curso
    private Coroutine animacionTapa;

    void Start()
    {
        if (contadorFuelo == null) contadorFuelo = FindAnyObjectByType<ContadorGasolinera>();
        if (modeloVisual != null) escalaOriginal = modeloVisual.localScale;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        if (particulasEscupir != null)
        {
            var emision = particulasEscupir.emission;
            emision.rateOverTime = 0f;
            particulasEscupir.Stop();
        }

        if (recorridoTuberias != null)
        {
            tuberiaOcupada = new bool[recorridoTuberias.Count];
        }
    }

    void Update()
    {
        if (modeloVisual != null)
        {
            impulsoBloopActual = Mathf.Lerp(impulsoBloopActual, 0f, Time.deltaTime * velocidadRecuperacionBloop);

            modeloVisual.localScale = new Vector3(
                escalaOriginal.x * (1f + impulsoBloopActual),
                escalaOriginal.y,
                escalaOriginal.z * (1f + impulsoBloopActual)
            );
        }

        // Bloop del PayZone: se ensancha en horizontal (X/Y locales; su "arriba" es Z, modelo de Blender).
        if (modeloPayzone != null && payzoneBuscado)
        {
            impulsoBloopPayzone = Mathf.Lerp(impulsoBloopPayzone, 0f, Time.deltaTime * velocidadRecuperacionBloopPayzone);

            modeloPayzone.localScale = new Vector3(
                escalaOriginalPayzone.x * (1f + impulsoBloopPayzone),
                escalaOriginalPayzone.y * (1f + impulsoBloopPayzone),
                escalaOriginalPayzone.z
            );
        }
    }

    public void RecibirPiedra(GameObject piedra)
    {
        if (piedra == null) return;

        DeformacionPiedra scriptPiedra = piedra.GetComponentInParent<DeformacionPiedra>();
        DesgastePiedra estado = piedra.GetComponentInParent<DesgastePiedra>();
        int cantidadMonedas = 0;
        float pureza = scriptPiedra != null ? scriptPiedra.ObtenerPorcentajeDesgasteHaciaEsfera()
                     : estado != null ? estado.Desgaste * 100f : 0f;

        // Solo entran las piedras al 100 %: las demás salen escupidas.
        if (soloPiedrasAl100 && (estado == null || !estado.EsEsferaPerfecta))
        {
            RechazarPiedra(piedra, estado, pureza);
            return;
        }

        bool esPiedraAceptable = false;
        float incrementoCombustible = 0f;

        if (scriptPiedra != null || estado != null)
        {
            if (darMonedasPorTramos) cantidadMonedas = monedasFijas ? monedasPorPiedra : CalcularRecompensa(pureza);

            // + el porcentaje de monedas ganado con los objetivos (ObjetivosDemo), igual para todas las piedras.
            if (cantidadMonedas > 0 && aplicarBonusObjetivos)
                cantidadMonedas = ObjetivosDemo.AplicarBonusMonedas(cantidadMonedas);

            incrementoCombustible = ProveedorEconomia.Actual.GasolinaPorPiedra(pureza / 100f);
            esPiedraAceptable = incrementoCombustible > 0f;
        }

        // Juego final: cada tipo paga siempre lo mismo y ninguna mejora lo sube (solo la dorada multiplica las monedas).
        TipoPiedra tipo = PiedraConTipo.De(piedra.transform);
        if (tipo != null)
        {
            cantidadMonedas = JuegoFinal.Economia.MonedasDe(tipo, PiedraConTipo.EsDorada(piedra.transform));
            incrementoCombustible = JuegoFinal.Economia.GasolinaDe(tipo);
            esPiedraAceptable = incrementoCombustible > 0f;
        }

        if (OnPiedraTragada != null) OnPiedraTragada(this, pureza / 100f, incrementoCombustible);
        if (OnPiedraRecibida != null) OnPiedraRecibida(piedra, pureza / 100f, cantidadMonedas);

        // Feedback inmediato en el agujero (texto, chispas, sonido): las monedas llegan luego por el PayZone.
        Renderer render = piedra.GetComponentInChildren<Renderer>();
        Vector3 posicionPiedra = render != null ? render.bounds.center : piedra.transform.position;
        float tamanoPiedra = render != null ? render.bounds.extents.magnitude : 1f;
        FeedbackAgujero.De(this).Mostrar(posicionPiedra, tamanoPiedra, pureza, cantidadMonedas);

        Destroy(piedra);

        if (particulasTragar != null) particulasTragar.Play();
        if (audioSource != null && sonidoTragar != null) audioSource.PlayOneShot(sonidoTragar);
        HacerBloop();

        IEnumerator espera = EsperaAntesDePagar != null ? EsperaAntesDePagar(this, cantidadMonedas) : null;
        if (espera != null) StartCoroutine(PagarTrasEspera(espera, esPiedraAceptable, incrementoCombustible, cantidadMonedas, pureza));
        else Pagar(esPiedraAceptable, incrementoCombustible, cantidadMonedas, pureza);
    }

    // ---------------------------------------------------------------- Rechazo (piedras a menos del 100 %)

    private readonly Dictionary<GameObject, float> ultimoRechazo = new Dictionary<GameObject, float>();

    private void RechazarPiedra(GameObject piedra, DesgastePiedra estado, float pureza)
    {
        Rigidbody rb = piedra.GetComponentInParent<Rigidbody>();
        GameObject raiz = rb != null ? rb.gameObject : piedra;

        if (ultimoRechazo.TryGetValue(raiz, out float ultimo) && Time.time - ultimo < esperaEntreRechazos) return;
        if (ultimoRechazo.Count > 32)
        {
            List<GameObject> viejas = new List<GameObject>();
            foreach (KeyValuePair<GameObject, float> par in ultimoRechazo)
                if (par.Key == null || Time.time - par.Value > 5f) viejas.Add(par.Key);
            foreach (GameObject vieja in viejas) ultimoRechazo.Remove(vieja);
        }
        ultimoRechazo[raiz] = Time.time;

        // Si la traía colgada un bot (cinemática, sin colliders ni deformación), se suelta como una piedra normal.
        Transform padre = raiz.transform.parent;
        if (padre != null && padre.GetComponentInParent<BotRecolector>() != null)
        {
            raiz.transform.SetParent(null, true);
            foreach (Collider c in raiz.GetComponentsInChildren<Collider>(true)) c.enabled = true;
            if (GestorPiedras.Instancia != null && rb != null) GestorPiedras.Instancia.RegistrarPiedra(rb);
        }

        DeformacionPiedra deformacion = raiz.GetComponent<DeformacionPiedra>();
        if (deformacion != null)
        {
            deformacion.enabled = true;
            deformacion.Despertar();
        }

        if (rb != null)
        {
            // Hacia el jugador (para que pueda seguir pateándola), con algo de azar.
            Vector3 lateral = Vector3.zero;
            Camera cam = Camera.main;
            if (cam != null) lateral = cam.transform.position - transform.position;
            lateral.y = 0f;
            if (lateral.sqrMagnitude < 0.01f) lateral = raiz.transform.position - transform.position;
            lateral.y = 0f;
            if (lateral.sqrMagnitude < 0.01f) lateral = new Vector3(Random.value - 0.5f, 0f, Random.value - 0.5f);
            Vector3 azar = Random.insideUnitSphere * 0.25f;
            azar.y = 0f;
            lateral = (lateral.normalized + azar).normalized;

            StartCoroutine(SacarPiedraRechazada(rb, lateral));
        }

        Renderer render = raiz.GetComponentInChildren<Renderer>();
        Vector3 posicion = render != null ? render.bounds.center : raiz.transform.position;
        float tamano = render != null ? render.bounds.extents.magnitude : 1f;
        int faltan = estado != null
            ? Mathf.Max(1, Mathf.CeilToInt(estado.PatadasNecesarias - estado.PatadasEquivalentes - 0.01f))
            : 0;
        FeedbackAgujero.De(this).MostrarRechazo(posicion, tamano, pureza, faltan);
        HacerBloop();

        if (OnPiedraRechazada != null) OnPiedraRechazada(this, raiz, pureza / 100f);
    }

    // El detector está en el fondo del agujero: si solo se le diera velocidad, la piedra chocaría con las paredes y se
    // quedaría dentro. Sale "volando" sin colisiones hasta por encima del borde y desde ahí sigue con física.
    private IEnumerator SacarPiedraRechazada(Rigidbody rb, Vector3 lateral)
    {
        if (rb == null) yield break;

        Collider[] colliders = rb.GetComponentsInChildren<Collider>();
        bool[] estabanActivos = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
        {
            estabanActivos[i] = colliders[i].enabled;
            colliders[i].enabled = false;
        }

        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.isKinematic = true;

        Vector3 desde = rb.position;
        float alturaFinal = Mathf.Max(desde.y, transform.position.y) + alturaSalidaRechazo;
        Vector3 hasta = new Vector3(desde.x, alturaFinal, desde.z) + lateral * distanciaSalidaRechazo;
        Quaternion giroInicial = rb.rotation;
        Vector3 ejeGiro = Random.onUnitSphere;

        for (float t = 0f; t < 1f; t += Time.deltaTime / duracionSalidaRechazo)
        {
            if (rb == null) yield break;
            // Sube rápido al principio (ease-out) y el desplazamiento lateral llega al final.
            float subida = 1f - (1f - t) * (1f - t);
            Vector3 p = Vector3.Lerp(desde, hasta, t);
            p.y = Mathf.Lerp(desde.y, hasta.y, subida);
            rb.MovePosition(p);
            rb.MoveRotation(giroInicial * Quaternion.AngleAxis(720f * t, ejeGiro));
            yield return null;
        }
        if (rb == null) yield break;

        rb.position = hasta;
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = estabanActivos[i];

        rb.isKinematic = false;
        rb.linearVelocity = lateral * fuerzaRechazoLateral + Vector3.up * fuerzaRechazoArriba;
        rb.angularVelocity = Random.insideUnitSphere * 8f;

        DeformacionPiedra deformacion = rb.GetComponent<DeformacionPiedra>();
        if (deformacion != null) deformacion.Despertar();
    }

    private IEnumerator PagarTrasEspera(IEnumerator espera, bool esPiedraAceptable, float incrementoCombustible, int cantidadMonedas, float pureza)
    {
        yield return espera;
        Pagar(esPiedraAceptable, incrementoCombustible, cantidadMonedas, pureza);
    }

    // Gasolina por los tubos y monedas por el PayZone.
    private void Pagar(bool esPiedraAceptable, float incrementoCombustible, int cantidadMonedas, float pureza)
    {
        if (esPiedraAceptable)
        {
            if (recorridoTuberias != null && recorridoTuberias.Count > 0)
            {
                // Pasamos la cantidad de fuel a la rutina de las tuberías para que la sume al final
                StartCoroutine(RutinaViajePorTuberias(incrementoCombustible));
            }
            else
            {
                // Si por algún motivo no hay tuberías configuradas, sumamos el fuel directamente
                if (contadorFuelo != null) contadorFuelo.AgregarFraccion(incrementoCombustible);
            }
        }

        if (cantidadMonedas > 0)
        {
            StartCoroutine(EscupirMonedas(cantidadMonedas, pureza));
        }
    }

    // --- NUEVO: La rutina ahora recibe la cantidad de combustible a sumar ---
    private IEnumerator RutinaViajePorTuberias(float fuelASumar)
    {
        for (int i = 0; i < recorridoTuberias.Count; i++)
        {
            TramoTuberia paso = recorridoTuberias[i];
            if (paso == null || paso.tuberia == null) continue;

            while (tuberiaOcupada[i])
            {
                yield return null;
            }

            tuberiaOcupada[i] = true;

            float progresoActual = paso.pannerInicio;

            while (progresoActual != paso.pannerFin)
            {
                progresoActual = Mathf.MoveTowards(progresoActual, paso.pannerFin, Time.deltaTime * Mathf.Abs(paso.velocidadDeformacion));
                paso.tuberia.SetPannerGlobal(progresoActual);
                yield return null;
            }

            paso.tuberia.SetPannerGlobal(paso.pannerInicio);
            tuberiaOcupada[i] = false;
        }

        // --- NUEVO: Una vez que el bucle 'for' ha terminado (todas las tuberías han hecho su animación), sumamos el fuel ---
        if (contadorFuelo != null && fuelASumar > 0f)
        {
            contadorFuelo.AgregarFraccion(fuelASumar);
        }
    }

    private int CalcularRecompensa(float pureza)
    {
        if (usarTablaDesgaste && escalonesDesgaste != null && monedasPorEscalon != null &&
            escalonesDesgaste.Length > 0)
        {
            // Pequeño margen para que un 59.999 % cuente como 60 %.
            float p = pureza + 0.01f;
            int premio = premioMalo;
            int n = Mathf.Min(escalonesDesgaste.Length, monedasPorEscalon.Length);
            for (int i = 0; i < n; i++)
                if (p >= escalonesDesgaste[i]) premio = monedasPorEscalon[i];
            return premio;
        }

        if (pureza >= umbralPerfecto) return premioPerfecto;
        else if (pureza >= umbralBueno) return premioBueno;
        else if (pureza >= umbralAceptable) return premioAceptable;
        else return premioMalo;
    }

    private IEnumerator EscupirMonedas(int cantidad, float pureza)
    {
        ValorPorSalir += Mathf.Max(0, cantidad);
        float emisionExtra = 0f;

        if (pureza >= umbralPerfecto) emisionExtra = 0f;
        else if (pureza >= umbralBueno) emisionExtra = 15f;
        else emisionExtra = 30f;

        if (particulasEscupir != null)
        {
            var emision = particulasEscupir.emission;
            emision.rateOverTime = emisionExtra;
            if (!particulasEscupir.isPlaying) particulasEscupir.Play();
        }

        Transform ranura = RanuraPayzone();

        // Antes de escupir se levanta la tapa de la ranura.
        if (ranura != null) yield return AbrirTapa();

        Transform salida = ranura != null ? ranura : puntoDeExpulsion;
        if (OnMonedasEscupidas != null && salida != null && prefabDinero != null)
            OnMonedasEscupidas(this, salida.position, cantidad);

        // Demo: una moneda física por cada moneda. Juego final: pocas monedas que valen más (una estelar paga 1.100).
        // Si ya hay muchas por el suelo salen aún menos: el portal mete decenas de piedras seguidas.
        int fisicas = cantidad;
        if (JuegoFinal.Activo && cantidad > 0)
        {
            EconomiaJuego e = JuegoFinal.Economia;
            int hueco = Mathf.Max(1, e.maximoMonedasEnElSuelo - FindObjectsByType<Moneda>().Length - monedasPorSalir);
            fisicas = Mathf.Min(cantidad, e.maximoMonedasFisicas, hueco);
        }

        monedasPorSalir += fisicas;
        for (int i = 0; i < fisicas; i++)
        {
            monedasPorSalir--;
            int valor = cantidad / fisicas + (i < cantidad % fisicas ? 1 : 0);
            ValorPorSalir -= valor;
            if (prefabDinero != null && ranura != null)
            {
                // Sale por la ranura del PayZone: el agujero ya no hace "bloop".
                GameObject nuevaMoneda = Instantiate(prefabDinero, ranura.position, Random.rotation);
                PonerValor(nuevaMoneda, valor);
                SacarPorRanura(nuevaMoneda.GetComponent<Rigidbody>(), ranura);
            }
            else if (prefabDinero != null && puntoDeExpulsion != null)
            {
                GameObject nuevaMoneda = Instantiate(prefabDinero, puntoDeExpulsion.position, Random.rotation);
                PonerValor(nuevaMoneda, valor);
                AplicarFuerzaMoneda(nuevaMoneda.GetComponent<Rigidbody>(), 1f);

                ReproducirSonidoEscupir();
                HacerBloop();
            }

            yield return new WaitForSeconds(tiempoEntreMonedas);
        }

        if (ranura != null) LiberarTapa();

        if (particulasEscupir != null)
        {
            var emision = particulasEscupir.emission;
            emision.rateOverTime = 0f;
            particulasEscupir.Stop();
        }
    }

    /// <summary>Lo que falta por salir de pagos ya hechos. Para el guardado.</summary>
    public int ValorPorSalir { get; private set; }

    private int monedasPorSalir; // ya contadas en un pago, pero aún dentro de la máquina

    private static void PonerValor(GameObject moneda, int valor)
    {
        if (!JuegoFinal.Activo) return;
        Moneda m = moneda.GetComponentInChildren<Moneda>();
        if (m != null) m.valor = valor;
    }

    // Monedas que ya están saliendo por la ranura (el detector y la zona del agujero pueden avisar las dos).
    private readonly HashSet<Rigidbody> monedasRebotando = new HashSet<Rigidbody>();

    public void RebotarMoneda(GameObject moneda)
    {
        if (moneda == null) return;
        Rigidbody rb = moneda.GetComponent<Rigidbody>();
        if (rb != null && monedasRebotando.Contains(rb)) return;

        // Una moneda que cae al agujero vuelve a salir por la ranura del PayZone.
        Transform ranura = RanuraPayzone();
        if (rb != null && ranura != null)
        {
            StartCoroutine(RebotarPorRanura(rb, ranura));
            return;
        }

        if (rb != null && puntoDeExpulsion != null)
        {
            rb.linearVelocity = Vector3.zero;
            moneda.transform.position = puntoDeExpulsion.position;

            AplicarFuerzaMoneda(rb, multiplicadorRebote);

            ReproducirSonidoEscupir();
            HacerBloop();
        }
    }

    // La moneda espera quieta en el agujero a que se abra la tapa y luego sale por la ranura.
    private IEnumerator RebotarPorRanura(Rigidbody rb, Transform ranura)
    {
        monedasRebotando.Add(rb);
        bool eraCinematica = rb.isKinematic;
        rb.linearVelocity = Vector3.zero;
        rb.isKinematic = true;

        yield return AbrirTapa();

        if (rb != null)
        {
            rb.isKinematic = eraCinematica;
            rb.transform.position = ranura.position;
            SacarPorRanura(rb, ranura);
        }
        LiberarTapa();
        monedasRebotando.Remove(rb);
        monedasRebotando.RemoveWhere(m => m == null);
    }

    private void AplicarFuerzaMoneda(Rigidbody rb, float multiplicadorFuerza)
    {
        if (rb == null) return;

        Vector3 direccionSalida = puntoDeExpulsion.up * (fuerzaHaciaArriba * multiplicadorFuerza);
        direccionSalida += new Vector3(
            Random.Range(-dispersionLateral, dispersionLateral),
            0f,
            Random.Range(-dispersionLateral, dispersionLateral)
        );

        rb.AddForce(direccionSalida, ForceMode.Impulse);
        rb.AddTorque(Random.insideUnitSphere * Random.Range(5f, rotacionMax), ForceMode.Impulse);
    }

    // ---------------------------------------------------------------- Ranura del PayZone

    private Transform RanuraPayzone()
    {
        if (ranuraPayzone != null || ranuraBuscada) return ranuraPayzone;
        ranuraBuscada = true;

        MeshFilter malla = MallaCuerpoPayzone();
        if (malla == null || malla.sharedMesh == null)
        {
            Debug.LogWarning("[AgujeroSimple] No encuentro el PayZone '" + nombrePayzone + "': las monedas salen por el agujero.", this);
            return null;
        }

        // La ranura está en la cara -Y local del modelo y su "arriba" es +Z local (modelo exportado de Blender).
        Transform modelo = malla.transform;
        Bounds caja = malla.sharedMesh.bounds;
        Vector3 puntoLocal = caja.min + Vector3.Scale(caja.size, fraccionRanura);
        Vector3 haciaFuera = modelo.TransformDirection(Vector3.down).normalized;
        Vector3 arriba = modelo.TransformDirection(Vector3.forward).normalized;

        GameObject punto = new GameObject("RanuraMonedas");
        punto.transform.SetParent(modelo.parent, false);
        punto.transform.position = modelo.TransformPoint(puntoLocal) + haciaFuera * separacionRanura;
        punto.transform.rotation = Quaternion.LookRotation(haciaFuera, arriba);
        ranuraPayzone = punto.transform;
        return ranuraPayzone;
    }

    private void SacarPorRanura(Rigidbody rb, Transform ranura)
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            Vector3 velocidad = ranura.forward * velocidadSalidaRanura +
                                ranura.up * elevacionSalidaRanura +
                                ranura.right * Random.Range(-dispersionRanura, dispersionRanura);
            rb.AddForce(velocidad, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * Random.Range(1f, 4f), ForceMode.VelocityChange);
        }

        if (sonidoEscupir != null)
            AudioSource.PlayClipAtPoint(sonidoEscupir, ranura.position, 0.5f);

        HacerBloopPayzone();
    }

    private void HacerBloopPayzone()
    {
        if (!payzoneBuscado)
        {
            payzoneBuscado = true;
            if (modeloPayzone == null)
            {
                MeshFilter malla = MallaCuerpoPayzone();
                if (malla != null) modeloPayzone = malla.transform;
            }
            if (modeloPayzone != null) escalaOriginalPayzone = modeloPayzone.localScale;
        }

        impulsoBloopPayzone = fuerzaBloopPayzone;
    }

    // La malla más grande del PayZone que no sea la tapa (el modelo ya tiene varias piezas).
    private MeshFilter MallaCuerpoPayzone()
    {
        GameObject payzone = GameObject.Find(nombrePayzone);
        if (payzone == null) return null;

        Transform tapa = TapaPayzone();
        MeshFilter mejor = null;
        float mayorVolumen = -1f;
        foreach (MeshFilter malla in payzone.GetComponentsInChildren<MeshFilter>())
        {
            if (malla.sharedMesh == null) continue;
            if (tapa != null && malla.transform.IsChildOf(tapa)) continue;

            Vector3 tam = Vector3.Scale(malla.sharedMesh.bounds.size, malla.transform.lossyScale);
            float volumen = Mathf.Abs(tam.x * tam.y * tam.z);
            if (volumen > mayorVolumen) { mayorVolumen = volumen; mejor = malla; }
        }
        return mejor;
    }

    // ---------------------------------------------------------------- Tapa del PayZone

    private Transform TapaPayzone()
    {
        if (tapaPayzone == null && !tapaBuscada)
        {
            GameObject payzone = GameObject.Find(nombrePayzone);
            if (payzone != null && !string.IsNullOrEmpty(nombreTapa))
            {
                foreach (Transform hijo in payzone.GetComponentsInChildren<Transform>(true))
                {
                    if (hijo.name.IndexOf(nombreTapa, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        tapaPayzone = hijo;
                        break;
                    }
                }
            }
            if (tapaPayzone == null)
                Debug.LogWarning("[AgujeroSimple] No encuentro la tapa del PayZone (asígnala en 'tapaPayzone'): las monedas salen sin abrirla.", this);
        }

        if (tapaPayzone != null && !tapaBuscada) rotacionCerradaTapa = tapaPayzone.localRotation;
        tapaBuscada = true;
        return tapaPayzone;
    }

    /// <summary>Pide la tapa abierta y espera a que llegue arriba (el rebote sigue mientras salen las monedas).
    /// Cada llamada debe ir seguida de un LiberarTapa().</summary>
    private IEnumerator AbrirTapa()
    {
        usuariosTapa++;
        if (TapaPayzone() == null) yield break;

        if (!tapaAbierta)
        {
            // Si ya se está abriendo no se reinicia; si se estaba cerrando, se da la vuelta.
            if (animacionTapa == null || aperturaObjetivo != 1f)
                IniciarAnimacionTapa(1f);
            while (!tapaAbierta) yield return null;
        }
    }

    private void LiberarTapa()
    {
        usuariosTapa = Mathf.Max(0, usuariosTapa - 1);
        if (usuariosTapa == 0 && tapaPayzone != null) StartCoroutine(CerrarTapaTrasEspera());
    }

    private IEnumerator CerrarTapaTrasEspera()
    {
        yield return new WaitForSeconds(esperaAntesDeCerrarTapa);
        if (usuariosTapa == 0) IniciarAnimacionTapa(0f);
    }

    private void IniciarAnimacionTapa(float destino)
    {
        if (animacionTapa != null) StopCoroutine(animacionTapa);
        aperturaObjetivo = destino;
        animacionTapa = StartCoroutine(AnimarTapa(destino));
    }

    private IEnumerator AnimarTapa(float destino)
    {
        float desde = aperturaTapa;
        bool abriendo = destino > desde;
        if (!abriendo) tapaAbierta = false;

        float duracion = Mathf.Max(0.01f, abriendo ? duracionAperturaTapa : duracionCierreTapa);
        float w = oscilacionesReboteTapa * 2f * Mathf.PI;

        for (float t = 0f; t < 1f; t += Time.deltaTime / duracion)
        {
            // Oscilación amortiguada: llega al destino, se pasa un poco y vuelve.
            float oscilacion = Mathf.Exp(-amortiguacionReboteTapa * t) * Mathf.Cos(w * t);

            if (abriendo)
            {
                aperturaTapa = destino + (desde - destino) * oscilacion;
                if (aperturaTapa >= destino) tapaAbierta = true;
            }
            else
            {
                // Al cerrar no atraviesa el PayZone: golpea y rebota hacia arriba.
                aperturaTapa = destino + (desde - destino) * Mathf.Abs(oscilacion);
            }

            AplicarAperturaTapa();
            yield return null;
        }

        aperturaTapa = destino;
        if (abriendo) tapaAbierta = true;
        AplicarAperturaTapa();
        animacionTapa = null;
    }

    private void AplicarAperturaTapa()
    {
        if (tapaPayzone == null) return;
        tapaPayzone.localRotation = rotacionCerradaTapa *
            Quaternion.AngleAxis(anguloAperturaTapa * aperturaTapa, ejeGiroTapa.normalized);
    }

    private void ReproducirSonidoEscupir()
    {
        if (audioSource != null && sonidoEscupir != null)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.PlayOneShot(sonidoEscupir, 0.5f);
        }
    }

    private void HacerBloop()
    {
        if (!bloopAlTragar) return;
        impulsoBloopActual = fuerzaBloop;
    }
}