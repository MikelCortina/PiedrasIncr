using UnityEngine;

public class GolpeadorCentroPantalla : MonoBehaviour
{
    [Header("Controles")]
    public KeyCode teclaGolpe = KeyCode.Mouse0; // Clic izquierdo

    [Header("Configuración del Raycast")]
    public float distanciaMaxima = 100f;
    [Tooltip("Capas con las que puede interactuar")]
    public LayerMask capasInteractuables = ~0; // Todo por defecto

    private Camera cam;

    // Golpear la diana tiene prioridad sobre las armas: si el clic empieza apuntando a la diana,
    // ese clic (hasta soltar el botón) es solo para la diana y las armas no disparan.
    private static GolpeadorCentroPantalla instancia;
    private int frameComprobado = -1;
    private bool clicEnDiana;
    private DianaBloop dianaPendiente;
    private Vector3 puntoPendiente;

    /// <summary>
    /// true mientras el clic actual empezó apuntando a la diana. Las armas (fusil, moneda en la mano, torbellino)
    /// lo consultan antes de disparar para no gastar monedas al golpear la diana.
    /// </summary>
    public static bool ClicReservadoParaDiana
    {
        get
        {
            if (RuedaArmas.Abierta) return true; // eligiendo arma (juego final)
            if (PuestoAlmacen.ClicReservado) return true; // comprando en el almacén (juego final)
            if (instancia == null || !instancia.isActiveAndEnabled) return false;
            instancia.Comprobar();
            return instancia.clicEnDiana;
        }
    }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
    }

    private void OnEnable()
    {
        instancia = this;
    }

    private void OnDisable()
    {
        if (instancia == this) instancia = null;
    }

    private void Update()
    {
        Comprobar();

        if (dianaPendiente != null)
        {
            DianaBloop diana = dianaPendiente;
            dianaPendiente = null;
            // Pasa el punto exacto de la colisión para ubicar el VFX
            diana.RecibirImpacto(puntoPendiente);
        }
    }

    // Se calcula una sola vez por frame, la pida quien la pida primero (este Update o el de un arma),
    // así no importa en qué orden ejecuta Unity los scripts.
    private void Comprobar()
    {
        if (frameComprobado == Time.frameCount) return;
        frameComprobado = Time.frameCount;

        if (Input.GetKeyDown(teclaGolpe))
        {
            DianaBloop diana = DianaEnCentro(out Vector3 punto);
            clicEnDiana = diana != null;
            if (clicEnDiana)
            {
                dianaPendiente = diana;
                puntoPendiente = punto;
            }
        }
        else if (!Input.GetKey(teclaGolpe))
        {
            clicEnDiana = false;
        }
    }

    private DianaBloop DianaEnCentro(out Vector3 punto)
    {
        punto = Vector3.zero;
        if (cam == null) return null;

        // Genera un rayo desde el centro matemático del viewport (0.5, 0.5)
        Ray rayo = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(rayo, out RaycastHit hit, distanciaMaxima, capasInteractuables))
        {
            // Busca si el objeto impactado tiene el componente DianaBloop (o en sus padres)
            DianaBloop diana = hit.collider.GetComponentInParent<DianaBloop>();
            if (diana != null && diana.isActiveAndEnabled)
            {
                punto = hit.point;
                return diana;
            }
        }
        return null;
    }
}
