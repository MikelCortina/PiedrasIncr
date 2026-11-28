using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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

    [Header("Recogida al soltar")]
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

    [Header("Movimiento fisico")]
    public float fuerzaSeguimiento = 350f;
    public float amortiguacionSeguimiento = 45f;
    public float fuerzaMaxima = 500f;

    [Header("Conexion con la nave")]
    public Transform puntoConexionNave;
    public float distanciaConexion = 1.5f;

    [Header("Cambio al conectar")]
    [Tooltip("Objeto que se activa al conectar la manguera (ej: una manguera estática ya enchufada)")]
    public GameObject objetoActivarAlConectar;
    [Tooltip("Objetos que se desactivan al conectar. Vacío = la manguera física entera (su MangueraSistema, con el tubo, y esta boquilla)")]
    public GameObject[] objetosDesactivarAlConectar;
    [Tooltip("Segundos tras conectar antes de hacer el cambio (0 = en el mismo instante)")]
    [Min(0f)] public float retrasoCambioAlConectar = 0f;
    [Tooltip("Desactiva también esta boquilla al conectar, aunque no esté en la lista de objetos a desactivar")]
    public bool desactivarBoquillaAlConectar = true;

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
        gestorEquipamiento = FindFirstObjectByType<GestorEquipamiento>();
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
                if (puntoConexionNave != null &&
                    Vector3.Distance(transform.position, puntoConexionNave.position) <= distanciaConexion)
                    ConectarANave();
                else
                    Soltar();
            }
            return;
        }

        if (!Input.GetMouseButtonDown(botonAgarrar) || camaraJugador == null || puntoAgarre == null)
            return;

        // Igual que las piedras: con una herramienta en la mano no se agarra.
        if (gestorEquipamiento != null && !gestorEquipamiento.PuedeUsarManos())
            return;

        Camera cam = Camera.main;
        Ray rayo = cam != null
            ? cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f))
            : new Ray(camaraJugador.position, camaraJugador.forward);

        if (EstaApuntada(rayo))
            Agarrar();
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

    void Agarrar()
    {
        // Si se estaba recogiendo, se corta y vuelve a ser física.
        PararRecogida();
        agarrada = true;
        rb.WakeUp();
    }

    void Soltar()
    {
        agarrada = false;
        EmpezarRecogida();
    }

    Vector3 PosicionInicialMundo()
    {
        return transform.parent != null ? transform.parent.TransformPoint(posicionInicial) : posicionInicial;
    }

    Quaternion RotacionInicialMundo()
    {
        return transform.parent != null ? transform.parent.rotation * rotacionInicial : rotacionInicial;
    }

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

        // Fase 2: encaje final en su sitio (corto y suave, conservando la inercia que traía).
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
            rb.MovePosition(punto);
            rb.MoveRotation(Quaternion.Slerp(rotacionDesde, RotacionInicialMundo(), k));
            yield return new WaitForFixedUpdate();
        }

        rb.position = PosicionInicialMundo();
        rb.rotation = RotacionInicialMundo();
        rb.isKinematic = eraCinematicoAntesDeRecoger;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.WakeUp();
        volviendo = false;
        rutinaRecogida = null;
    }

    void ConectarANave()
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

        Debug.Log("MANGUERA CONECTADA A LA NAVE");
        OnMangueraConectada?.Invoke();

        if (retrasoCambioAlConectar > 0f)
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