using UnityEngine;

/// <summary>
/// Segunda zona de pago de la diana (solo juego final): las monedas que se le lanzan cambian el tipo de piedra que da,
/// un tipo cada vez. Sin tope a propósito: se puede comprar un tipo que la luna aún no ha soltado. La bola de encima tiene el color del siguiente tipo.
/// Se pone sola al lado de la diana cuando está construida. Para elegir el sitio, colocar este componente en la
/// escena con un Collider trigger: entonces no se crea otra.
/// </summary>
public class ZonaTipoDiana : MonoBehaviour
{
    private const string Id = EconomiaJuego.IdsJuego.DianaTipo;

    [Tooltip("La diana. Vacío = la de la escena.")]
    public ConstruccionDianaBloopMonedas diana;
    [Tooltip("Lo que se ve; la etiqueta sale encima. Vacío = un pedestal provisional.")]
    public Transform visual;
    [Tooltip("Se pinta del color del siguiente tipo.")]
    public Renderer muestra;

    private ProyectilArma ultimoCobrado; // Destroy no es inmediato: que no pague dos veces
    private float rebote;
    private int nivelPintado = -1;
    private MaterialPropertyBlock bloque;

    /// <summary>Crea la zona junto a la diana si la escena no trae ya una.</summary>
    public static void Asegurar(ConstruccionDianaBloopMonedas diana)
    {
        if (!JuegoFinal.Activo || FindAnyObjectByType<ZonaTipoDiana>(FindObjectsInactive.Include) != null) return;
        GameObject go = new GameObject("Zona de pago: tipo de piedra");
        go.transform.position = SitioLibre(diana);
        BoxCollider caja = go.AddComponent<BoxCollider>();
        caja.isTrigger = true;
        caja.center = new Vector3(0f, 1.5f, 0f);
        caja.size = new Vector3(2.4f, 3f, 2.4f);
        go.AddComponent<ZonaTipoDiana>().diana = diana;
    }

    // Suelo despejado alrededor de la zona de cantidad, sin pisarla: una moneda no puede pagar en las dos.
    private static Vector3 SitioLibre(ConstruccionDianaBloopMonedas diana)
    {
        Collider zona = diana.GetComponent<Collider>();
        Vector3 centro = zona != null ? zona.bounds.center : diana.transform.position;
        float distancia = (zona != null ? Mathf.Max(zona.bounds.extents.x, zona.bounds.extents.z) : 2.5f) + 2.5f;
        Vector3 haciaAntena = diana.antenaVisual != null ? Vector3.ProjectOnPlane(diana.antenaVisual.position - centro, Vector3.up) : Vector3.zero;
        if (haciaAntena.sqrMagnitude < 0.01f) haciaAntena = Vector3.right;
        haciaAntena.Normalize();

        // Primero a los lados de la antena y, si no cabe, dando la vuelta.
        foreach (float angulo in new[] { 45f, -45f, 75f, -75f, 105f, -105f, 135f, -135f, 0f, 180f })
        {
            Vector3 punto = centro + Quaternion.Euler(0f, angulo, 0f) * haciaAntena * distancia;
            if (!Physics.Raycast(punto + Vector3.up * 6f, Vector3.down, out RaycastHit suelo, 12f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (suelo.rigidbody != null || suelo.normal.y < 0.8f) continue;
            if (Physics.CheckBox(suelo.point + Vector3.up * 1.9f, new Vector3(1f, 1.3f, 1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            return suelo.point;
        }
        Debug.LogWarning("ZonaTipoDiana: no hay sitio despejado junto a la diana. Coloca una a mano en la escena.", diana);
        return centro + Quaternion.Euler(0f, 45f, 0f) * haciaAntena * distancia;
    }

    private void Start()
    {
        if (!JuegoFinal.Activo) { gameObject.SetActive(false); return; }
        if (diana == null) diana = FindAnyObjectByType<ConstruccionDianaBloopMonedas>();
        if (visual == null) CrearPedestal();
        EtiquetaAntena.Poner(this, () => Abierta ? visual : null, Texto);
    }

    private bool Abierta => diana != null && diana.EstaConstruida;

    private void OnTriggerEnter(Collider otro)
    {
        if (!Abierta || MejorasJuego.AlMaximo(Id)) return;
        Moneda moneda = ConstruccionMonedasBase.MonedaLanzada(otro, out ProyectilArma proyectil);
        if (moneda == null || proyectil == ultimoCobrado) return;
        ultimoCobrado = proyectil;

        bool subio = MejorasJuego.Aportar(Id, CambioMonedas.Cobrar(moneda, Faltan));
        Destroy(proyectil.gameObject);
        rebote = 1f;
        if (!subio)
        {
            if (diana.audioSource != null && diana.sonidoMoneda != null) diana.audioSource.PlayOneShot(diana.sonidoMoneda);
            return;
        }
        SonidoProcedural.Reproducir(SonidoProcedural.Lista(), 0.7f);
        if (HUDCasco.Instancia != null)
            HUDCasco.Aviso("DIANA MEJORADA", "AHORA DA PIEDRAS DE TIPO " + SinTildes.Quitar(JuegoFinal.TipoDeLaDiana.nombre.ToUpperInvariant()), true);
    }

    private void Update()
    {
        if (visual == null) return;
        if (visual.gameObject.activeSelf != Abierta) visual.gameObject.SetActive(Abierta);
        rebote = Mathf.MoveTowards(rebote, 0f, Time.deltaTime * 5f);
        if (muestra != null) muestra.transform.localScale = Vector3.one * (1f + 0.2f * rebote);

        int nivel = NivelesMejoras.Nivel(Id);
        if (nivel == nivelPintado || muestra == null) return;
        nivelPintado = nivel;
        Pintar(muestra, Siguiente.color);
    }

    // Al máximo devuelve el último tipo, que es el que ya da.
    private static TipoPiedra Siguiente => JuegoFinal.Economia.Tipo(NivelesMejoras.Nivel(Id) + 2);

    private static int Faltan => MejorasJuego.PrecioSiguiente(Id) - MejorasJuego.Aportado(Id);

    private static string Texto()
    {
        bool maximo = MejorasJuego.AlMaximo(Id);
        string accion = maximo ? JuegoFinal.TipoDeLaDiana.nombre + " · NIVEL MAX" : "DE " + JuegoFinal.TipoDeLaDiana.nombre + " A " + Siguiente.nombre;
        return EtiquetaAntena.Componer("TIPO DE PIEDRA", SinTildes.Quitar(accion.ToUpperInvariant()), maximo, maximo ? 0 : Faltan);
    }

    // ---------------------------------------------------------------- Pedestal provisional

    private void CrearPedestal()
    {
        visual = new GameObject("Pedestal").transform;
        visual.SetParent(transform, false);
        Pieza(PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0f), new Vector3(1.1f, 0.6f, 1.1f), new Color(0.2f, 0.18f, 0.3f));
        muestra = Pieza(PrimitiveType.Sphere, new Vector3(0f, 1.8f, 0f), Vector3.one, Color.white);
    }

    private Renderer Pieza(PrimitiveType forma, Vector3 posicion, Vector3 escala, Color color)
    {
        GameObject pieza = GameObject.CreatePrimitive(forma);
        pieza.transform.SetParent(visual, false);
        pieza.transform.localPosition = posicion;
        pieza.transform.localScale = escala;
        Renderer r = pieza.GetComponent<Renderer>();
        Pintar(r, color);
        return r;
    }

    private void Pintar(Renderer r, Color color)
    {
        if (bloque == null) bloque = new MaterialPropertyBlock();
        bloque.SetColor("_BaseColor", color);
        r.SetPropertyBlock(bloque);
    }
}
