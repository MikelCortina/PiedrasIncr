using TMPro;
using UnityEngine;

/// <summary>
/// Mesa de la tienda principal: al pulsar E cerca abre la tienda holográfica (TiendaHolografica, que se añade sola).
/// Pausa, ratón, cámara y arma: MenuTienda. Las compras: TiendaTrabajo.
/// </summary>
public class MesaTrabajo : MonoBehaviour
{
    [Header("Interacción")]
    public KeyCode teclaInteractuar = KeyCode.E;

    [Tooltip("Texto en pantalla de los avisos 'Pulsa E...'. Lo usan también el resto de tiendas.")]
    public TextMeshProUGUI textoInteraccion;

    public string mensajeInteraccion = "Pulsa E para abrir la tienda";

    [Header("Distancia para abrir")]
    [Tooltip("Para abrir la tienda hay que estar a esta distancia (metros, en horizontal) de la pantalla del ATM, " +
             "además de dentro del trigger. 0 = automático (un 40 % del lado corto del trigger). Negativo = basta con el trigger.")]
    public float distanciaParaAbrir = 0f;
    [Tooltip("Punto desde el que se mide. Vacío = el centro de la pantalla del ATM (o esta mesa si no hay ATM).")]
    public Transform puntoCercania;

    [Header("Cerrada al empezar")]
    [Tooltip("La tienda no se puede usar hasta meter estas piedras en el depósito (0 = abierta desde el principio). " +
             "Al abrirse: Botro la presenta (GuionBotro, 'Al abrirse la tienda'), el rombo la señala.")]
    [Min(0)] public int piedrasParaAbrir = 2;
    [Tooltip("Aviso al acercarse mientras está cerrada.")]
    public string mensajeCerrada = "Tienda cerrada: mete más piedras en el depósito";

    /// <summary>La tienda ya se puede usar.</summary>
    public static bool TiendaDisponible { get; private set; }
    public static event System.Action OnTiendaAbierta;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        TiendaDisponible = false;
        OnTiendaAbierta = null;
    }

    private bool jugadorCerca;     // dentro del trigger Y a la distancia para abrir
    private bool jugadorEnZona;    // dentro del trigger
    private Transform jugador;
    private bool tiendaAbierta;
    private int piedrasMetidas;
    private TiendaHolografica holografica;

    /// <summary>El jugador está lo bastante cerca para abrir la tienda.</summary>
    public bool JugadorCerca => jugadorCerca;

    /// <summary>El jugador está dentro del trigger de la tienda (aunque aún no tan cerca como para abrirla).</summary>
    public bool JugadorEnZona => jugadorEnZona;

    // Distancia para abrir en metros (la automática sale del tamaño del trigger).
    private float DistanciaParaAbrir
    {
        get
        {
            if (distanciaParaAbrir != 0f) return distanciaParaAbrir;
            BoxCollider caja = GetComponent<BoxCollider>();
            if (caja == null) return -1f;
            Vector3 tam = Vector3.Scale(caja.size, transform.lossyScale);
            return 0.4f * Mathf.Min(Mathf.Abs(tam.x), Mathf.Abs(tam.z));
        }
    }

    private Vector3 PuntoCercania
    {
        get
        {
            if (puntoCercania != null) return puntoCercania.position;
            TiendaHolografica holo = GetComponent<TiendaHolografica>();
            Vector3? pantalla = holo != null ? holo.CentroPantallaMundo : null;
            return pantalla ?? transform.position;
        }
    }

    // Dentro del trigger, ¿está ya a la distancia para abrir?
    private bool CalcularCerca()
    {
        if (!jugadorEnZona || jugador == null) return false;
        float maximo = DistanciaParaAbrir;
        if (maximo < 0f) return true;
        Vector3 d = jugador.position - PuntoCercania;
        d.y = 0f;
        return d.sqrMagnitude <= maximo * maximo;
    }

    private void ActualizarCercania()
    {
        bool cerca = CalcularCerca();
        if (cerca == jugadorCerca) return;
        jugadorCerca = cerca;
        if (tiendaAbierta) return;
        if (jugadorCerca) MenuTienda.MostrarAviso(this, MensajeAviso);
        else MenuTienda.OcultarAviso(this);
    }

    private void Awake()
    {
        MenuTienda.RegistrarTextoAviso(textoInteraccion);
        TiendaDisponible = false;
    }

    private void OnEnable() { AgujeroSimple.OnPiedraTragada += AlTragarPiedra; }

    private void Start()
    {
        // Partida cargada: ya pasó por aquí (no se repite la presentación de Botro).
        bool cargada = GuardadoPartidaJuego.InicioActual == GuardadoPartidaJuego.TipoInicio.PartidaCargada;
        if (piedrasParaAbrir <= 0 || cargada)
            AbrirTiendaAlPublico(false);
    }

    private void AlTragarPiedra(AgujeroSimple agujero, float pureza, float gasolina)
    {
        if (TiendaDisponible) return;
        piedrasMetidas++;
        if (piedrasMetidas >= piedrasParaAbrir)
            AbrirTiendaAlPublico(true);
    }

    // La tienda pasa a estar disponible. Con 'presentar', Botro la explica y el rombo la señala hasta que se abre.
    private void AbrirTiendaAlPublico(bool presentar)
    {
        if (TiendaDisponible) return;
        TiendaDisponible = true;

        if (presentar)
        {
            BotroHabla.Lanzar(GuionBotro.Cuando.TiendaAbierta);
            SecuenciaIntro.SenalarObjetivo(transform);
        }

        if (jugadorCerca && !tiendaAbierta) MenuTienda.MostrarAviso(this, mensajeInteraccion);
        OnTiendaAbierta?.Invoke();
    }

    private string MensajeAviso => TiendaDisponible ? mensajeInteraccion : mensajeCerrada;

    private TiendaHolografica Holografica
    {
        get
        {
            if (holografica == null) holografica = GetComponent<TiendaHolografica>();
            return holografica != null && holografica.isActiveAndEnabled ? holografica : null;
        }
    }

    private void Update()
    {
        ActualizarCercania();

        if (tiendaAbierta)
        {
            if (Input.GetKeyDown(teclaInteractuar) || Input.GetKeyDown(KeyCode.Escape))
                CerrarTienda();
            return;
        }

        if (jugadorCerca && TiendaDisponible && Input.GetKeyDown(teclaInteractuar))
            AbrirTienda();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        jugadorEnZona = true;
        jugador = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
        ActualizarCercania();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        jugadorEnZona = false;
        jugadorCerca = false;
        MenuTienda.OcultarAviso(this);
    }

    // Con la mesa seleccionada: el círculo desde el que se puede abrir la tienda.
    private void OnDrawGizmosSelected()
    {
        float maximo = DistanciaParaAbrir;
        if (maximo <= 0f) return;
        Vector3 c = PuntoCercania;
        Gizmos.color = new Color(1f, 0.74f, 0.16f, 1f);
        const int pasos = 48;
        for (int i = 0; i < pasos; i++)
        {
            float a = i * Mathf.PI * 2f / pasos, b = (i + 1) * Mathf.PI * 2f / pasos;
            Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * maximo, c + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * maximo);
        }
    }

    public void AbrirTienda()
    {
        TiendaHolografica holo = Holografica;
        if (tiendaAbierta || holo == null || !TiendaDisponible) return;

        tiendaAbierta = true;
        // Ya la ha encontrado: el rombo deja de señalarla.
        SecuenciaIntro.QuitarObjetivo(transform);
        MenuTienda.OcultarAviso(this);
        holo.Mostrar();
        MenuTienda.Abrir();
    }

    public void CerrarTienda()
    {
        if (!tiendaAbierta) return;
        tiendaAbierta = false;

        TiendaHolografica holo = Holografica;
        if (holo != null) holo.Ocultar();

        MenuTienda.Cerrar();
        if (jugadorCerca) MenuTienda.MostrarAviso(this, MensajeAviso);
    }

    public bool EstaTiendaAbierta()
    {
        return tiendaAbierta;
    }

    private void OnDisable()
    {
        AgujeroSimple.OnPiedraTragada -= AlTragarPiedra;
        if (tiendaAbierta)
        {
            tiendaAbierta = false;
            MenuTienda.Cerrar();
        }
        MenuTienda.OcultarAviso(this);
    }
}
