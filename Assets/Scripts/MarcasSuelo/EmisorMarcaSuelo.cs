using UnityEngine;

/// <summary>
/// Deja marcas en el MapaMarcasSuelo mientras su objeto se mueve sobre el suelo.
/// Sirve igual para jugador, bots o piedras: solo cambia el PerfilMarcaSuelo.
/// No depende de ningún script de movimiento: mide su propio desplazamiento y busca el suelo con un rayo.
/// </summary>
[DisallowMultipleComponent]
public class EmisorMarcaSuelo : MonoBehaviour
{
    [Tooltip("Actívalo si ajustas el perfil a mano: así AsignadorEmisoresSuelo no lo sobrescribe.")]
    public bool perfilPropio = false;
    public PerfilMarcaSuelo perfil = PerfilMarcaSuelo.Pisadas(0.45f, 0.05f);

    [Header("Suelo")]
    [Tooltip("Solo se marca lo que tenga este tag (el mismo que usan las quemaduras de meteorito).")]
    public string tagSuelo = "Floor";
    public LayerMask capasSuelo = ~0;

    // Compartido por todos los emisores: se usa y se descarta en el mismo frame.
    private static readonly RaycastHit[] Impactos = new RaycastHit[8];

    private CharacterController controlador;
    private Collider colliderPropio;
    private Vector3 ultimaPosicion;
    private Vector3 ultimoPuntoMarcado;
    private bool hayUltimoPunto;
    private float recorridoDesdeSello;

    /// <summary>Aplica un perfil (copia) salvo que este emisor tenga uno propio.</summary>
    public void Configurar(PerfilMarcaSuelo nuevo)
    {
        if (perfilPropio || nuevo == null)
            return;

        perfil = nuevo.Clonar();
    }

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        colliderPropio = controlador != null ? controlador : BuscarColliderSolido();
    }

    void OnEnable()
    {
        ultimaPosicion = transform.position;
        hayUltimoPunto = false;
        recorridoDesdeSello = 0f;
    }

    void Update()
    {
        Vector3 posicion = transform.position;
        Vector3 desplazamiento = posicion - ultimaPosicion;
        desplazamiento.y = 0f;
        ultimaPosicion = posicion;

        MapaMarcasSuelo mapa = MapaMarcasSuelo.Instancia;
        float dt = Time.deltaTime;
        if (mapa == null || !mapa.Listo || dt <= 0f || perfil == null)
            return;

        float recorrido = desplazamiento.magnitude;

        // Teletransporte (carga de partida, rescate del vacío...) o demasiado lento: se corta el trazo.
        bool teletransporte = recorrido > perfil.paso * 10f;
        bool lento = perfil.velocidadMinima > 0f && recorrido / dt < perfil.velocidadMinima;
        if (teletransporte || lento)
        {
            hayUltimoPunto = false;
            recorridoDesdeSello = 0f;
            return;
        }

        recorridoDesdeSello += recorrido;
        if (hayUltimoPunto && recorridoDesdeSello < perfil.paso)
            return;
        if (!hayUltimoPunto && recorrido <= 0f)
            return;

        recorridoDesdeSello = 0f;

        if (!BuscarSuelo(out Vector3 punto, out float radioObjeto))
        {
            hayUltimoPunto = false;
            return;
        }

        if (hayUltimoPunto)
        {
            Vector3 tramo = punto - ultimoPuntoMarcado;
            tramo.y = 0f;
            float radio = perfil.escalarConTamano ? perfil.radio * radioObjeto : perfil.radio;
            mapa.PintarTrazo(ultimoPuntoMarcado, punto, radio, perfil.intensidadPorMetro * tramo.magnitude,
                             perfil.dureza, perfil.canal);
        }

        ultimoPuntoMarcado = punto;
        hayUltimoPunto = true;
    }

    private bool BuscarSuelo(out Vector3 punto, out float radioObjeto)
    {
        punto = default;
        radioObjeto = 1f;

        if (perfil.exigirCharacterControllerEnSuelo && controlador != null && !controlador.isGrounded)
            return false;

        Vector3 origen;
        float distancia;
        if (perfil.sondearDesdeCollider && colliderPropio != null && colliderPropio.enabled)
        {
            Bounds limites = colliderPropio.bounds;
            origen = limites.center;
            distancia = limites.extents.y + perfil.distanciaSuelo;
            radioObjeto = (limites.extents.x + limites.extents.z) * 0.5f;
        }
        else
        {
            origen = transform.position + Vector3.up * perfil.alturaSondeo;
            distancia = perfil.alturaSondeo + perfil.distanciaSuelo;
        }

        int cantidad = Physics.RaycastNonAlloc(origen, Vector3.down, Impactos, distancia, capasSuelo,
                                               QueryTriggerInteraction.Ignore);
        float masCercano = float.MaxValue;
        bool encontrado = false;

        for (int i = 0; i < cantidad; i++)
        {
            RaycastHit impacto = Impactos[i];
            if (impacto.distance >= masCercano || !EsSuelo(impacto.collider))
                continue;

            masCercano = impacto.distance;
            punto = impacto.point;
            encontrado = true;
        }

        return encontrado;
    }

    private bool EsSuelo(Collider otro)
    {
        if (otro.transform.IsChildOf(transform))
            return false;

        Transform padre = otro.transform.parent;
        return otro.CompareTag(tagSuelo) || (padre != null && padre.CompareTag(tagSuelo));
    }

    private Collider BuscarColliderSolido()
    {
        foreach (Collider c in GetComponents<Collider>())
            if (!c.isTrigger)
                return c;

        foreach (Collider c in GetComponentsInChildren<Collider>())
            if (!c.isTrigger)
                return c;

        return null;
    }
}
