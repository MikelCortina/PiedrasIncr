using UnityEngine;

/// <summary>
/// Rescate progresivo: el jugador asciende visiblemente desde el vacío,
/// vuelve sobre el último suelo seguro y aterriza automáticamente.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(MovimientoPersonaje))]
public class RescateVacioJugador : MonoBehaviour
{
    [Header("Detección del vacío")]
    [Tooltip("Profundidad bajo el último suelo seguro que activa el rescate.")]
    [Min(1f)] public float profundidadParaRescatar = 10f;

    [Header("Ascenso visible")]
    [Tooltip("Velocidad vertical aproximada en metros por segundo.")]
    [Min(0.1f)] public float velocidadAscenso = 8f;

    [Tooltip("Velocidad para volver sobre el suelo, después de subir.")]
    [Min(0.1f)] public float velocidadHorizontalRescate = 6f;

    [Tooltip("Altura de los pies sobre el suelo seguro antes de dejarse caer.")]
    [Min(0.2f)] public float alturaLevitacion = 0.8f;

    [Header("Punto de aterrizaje")]
    [Tooltip("Cuánto se aleja del borde (hacia dentro) al volver al suelo seguro.")]
    [Min(0f)] public float margenBorde = 0.75f;

    [Header("Superficies válidas")]
    [Tooltip("Selecciona SOLO terreno/plataformas. Excluye Player, piedras y triggers.")]
    public LayerMask capasSuelo = ~0;
    public bool respetarPendienteMaxima = true;

    [Header("Depuración")]
    public bool mostrarGizmos = true;
    public bool mostrarMensajes = true;

    private enum Estado { Normal, Ascendiendo, VolviendoAlSuelo }
    private Estado estado = Estado.Normal;

    private CharacterController controller;
    private MovimientoPersonaje movimiento;

    private bool existeSueloSeguro;
    private bool estabaEnSuelo;
    private Vector3 ultimoPuntoSeguro;
    private Vector3 ultimaPosicionSegura;
    private Vector3 ultimaDireccionHorizontal = Vector3.forward;
    private Vector3 destinoRescate;

    private Vector3 inicioTramo;
    private Vector3 finTramo;
    private float progresoTramo;
    private float duracionTramo;

    public bool RescateActivo => estado != Estado.Normal;

    /// <summary>True si ya se ha pisado algun suelo seguro desde el inicio o la ultima carga.</summary>
    public bool TieneSueloSeguro => existeSueloSeguro;

    /// <summary>Ultima posicion del jugador sobre suelo seguro (valida si TieneSueloSeguro).</summary>
    public Vector3 UltimaPosicionSegura => ultimaPosicionSegura;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        movimiento = GetComponent<MovimientoPersonaje>();
    }

    private void Update()
    {
        if (estado != Estado.Normal)
            AvanzarAnimacion();
    }

    // Tras MovimientoPersonaje.Update, ya conocemos el apoyo real del fotograma.
    private void LateUpdate()
    {
        if (estado != Estado.Normal || controller == null || movimiento == null ||
            !controller.enabled)
            return;

        bool sobreSuelo = movimiento.SueloDetectado &&
                          controller.isGrounded &&
                          EsPendienteValida(movimiento.NormalSueloDetectado) &&
                          EsCapaSueloValida(movimiento.ColliderSueloDetectado);

        if (sobreSuelo)
        {
            if (existeSueloSeguro)
            {
                Vector3 desplazamiento = transform.position - ultimaPosicionSegura;
                desplazamiento.y = 0f;
                if (desplazamiento.sqrMagnitude > 0.0004f)
                    ultimaDireccionHorizontal = desplazamiento.normalized;
            }

            ultimaPosicionSegura = transform.position;
            ultimoPuntoSeguro = movimiento.PuntoSueloDetectado;
            existeSueloSeguro = true;
        }
        else if (estabaEnSuelo && existeSueloSeguro)
        {
            Vector3 salida = transform.position - ultimaPosicionSegura;
            salida.y = 0f;
            if (salida.sqrMagnitude > 0.0004f)
                ultimaDireccionHorizontal = salida.normalized;
        }

        estabaEnSuelo = sobreSuelo;

        if (existeSueloSeguro &&
            transform.position.y < ultimoPuntoSeguro.y - profundidadParaRescatar)
        {
            IniciarRescate();
        }
    }


    /// <summary>
    /// Borra las referencias al suelo anterior y cualquier fase de rescate,
    /// para que LateUpdate reconozca el nuevo suelo despues de una carga.
    /// El adaptador de guardado controla el CharacterController y el Transform.
    /// </summary>
    public void RestablecerEstadoTrasCarga()
    {
        estado = Estado.Normal;
        existeSueloSeguro = false;
        estabaEnSuelo = false;
        ultimoPuntoSeguro = Vector3.zero;
        ultimaPosicionSegura = Vector3.zero;
        ultimaDireccionHorizontal = Vector3.forward;
        destinoRescate = Vector3.zero;
        inicioTramo = Vector3.zero;
        finTramo = Vector3.zero;
        progresoTramo = 0f;
        duracionTramo = 0f;
    }

    private bool EsCapaSueloValida(Collider col)
    {
        return col != null && (capasSuelo.value & (1 << col.gameObject.layer)) != 0;
    }

    private bool EsPendienteValida(Vector3 normal)
    {
        if (!respetarPendienteMaxima) return true;
        return Vector3.Angle(normal, Vector3.up) <= controller.slopeLimit;
    }

    private void IniciarRescate()
    {
        Vector3 direccion = transform.position - ultimaPosicionSegura;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.05f)
            direccion = ultimaDireccionHorizontal;
        if (direccion.sqrMagnitude < 0.001f)
            direccion = transform.forward;

        direccion.y = 0f;
        direccion.Normalize();

        // Vuelve a la última posición segura, algo separada del borde
        // por donde cayó, si hay suelo ahí.
        Vector3 puntoHorizontal = ultimaPosicionSegura;
        Vector3 haciaDentro = ultimaPosicionSegura - direccion * margenBorde;
        if (margenBorde > 0f && TieneSueloALaAlturaSegura(haciaDentro))
            puntoHorizontal = haciaDentro;

        float escalaY = Mathf.Abs(transform.lossyScale.y);
        float desplazamientoRaizSobrePies =
            (controller.height * 0.5f - controller.center.y) * escalaY;

        destinoRescate = new Vector3(
            puntoHorizontal.x,
            ultimoPuntoSeguro.y + alturaLevitacion + desplazamientoRaizSobrePies,
            puntoHorizontal.z
        );

        // El CharacterController no debe aplicar gravedad ni bloquear el ascenso.
        // Se desactiva SOLO durante la animación y se reactiva al terminar.
        movimiento.ComenzarAscensoRescate();
        controller.enabled = false;

        // Primero subimos desde el punto de caída (sin teletransportar).
        // Si la meta está por debajo del jugador, no lo hacemos descender.
        Vector3 metaVertical = new Vector3(
            transform.position.x,
            Mathf.Max(transform.position.y, destinoRescate.y),
            transform.position.z
        );

        estado = Estado.Ascendiendo;
        IniciarTramo(metaVertical, velocidadAscenso);

        if (mostrarMensajes)
            LogJuego.Info("Rescate: ascendiendo desde el vacío...", this);
    }

    private void IniciarTramo(Vector3 destino, float velocidad)
    {
        inicioTramo = transform.position;
        finTramo = destino;
        progresoTramo = 0f;
        duracionTramo = Mathf.Max(0.01f,
            Vector3.Distance(inicioTramo, finTramo) / Mathf.Max(0.1f, velocidad));
    }

    private void AvanzarAnimacion()
    {
        progresoTramo += Time.deltaTime / duracionTramo;
        float t = Mathf.Clamp01(progresoTramo);
        // Suaviza el inicio y la llegada, manteniendo un ascenso visible.
        float tSuave = t * t * (3f - 2f * t);
        transform.position = Vector3.LerpUnclamped(inicioTramo, finTramo, tSuave);

        if (t < 1f) return;

        transform.position = finTramo;

        if (estado == Estado.Ascendiendo)
        {
            estado = Estado.VolviendoAlSuelo;
            // Moverse horizontalmente hasta encima del suelo seguro.
            IniciarTramo(destinoRescate, velocidadHorizontalRescate);
        }
        else if (estado == Estado.VolviendoAlSuelo)
        {
            Aterrizar();
        }
    }

    private void Aterrizar()
    {
        // Restauramos colisiones y gravedad: caída natural desde la
        // altura de levitación sobre el suelo seguro.
        if (controller != null)
            controller.enabled = true;

        movimiento.TerminarLevitacionRescate();
        estado = Estado.Normal;
        estabaEnSuelo = false;

        if (mostrarMensajes)
            LogJuego.Info("Rescate: de vuelta en suelo seguro.", this);
    }

    private bool TieneSueloALaAlturaSegura(Vector3 candidato)
    {
        Vector3 origen = new Vector3(candidato.x, ultimoPuntoSeguro.y + 1.25f,
            candidato.z);

        if (!Physics.Raycast(origen, Vector3.down, out RaycastHit hit,
                2f, capasSuelo, QueryTriggerInteraction.Ignore))
            return false;

        if (hit.collider.transform == transform ||
            hit.collider.transform.IsChildOf(transform))
            return false;

        return EsPendienteValida(hit.normal);
    }

    private void OnDisable()
    {
        // Si se desactiva este componente a mitad del ascenso, no dejes
        // al jugador con el CharacterController deshabilitado.
        if (controller != null && !controller.enabled)
            controller.enabled = true;

        if (movimiento != null && estado != Estado.Normal)
            movimiento.TerminarLevitacionRescate();

        estado = Estado.Normal;
    }

    private void OnDrawGizmosSelected()
    {
        if (!mostrarGizmos || !Application.isPlaying || !existeSueloSeguro)
            return;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(ultimoPuntoSeguro, 0.25f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(destinoRescate, 0.35f);
        Gizmos.DrawLine(ultimoPuntoSeguro, destinoRescate);
    }
}
