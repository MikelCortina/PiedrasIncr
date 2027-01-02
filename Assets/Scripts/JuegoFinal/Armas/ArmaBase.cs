using UnityEngine;

/// <summary>
/// Base de las armas del juego final. Se encarga de lo común: nivel, equipar, modelo, clic válido y aviso en la mirilla.
/// Un arma nueva es: una clase que hereda de esta + su fila de precios en EconomiaJuego + un prefab en Resources/Armas.
/// No hay que tocar GestorEquipamiento, la tienda ni el guardado.
/// </summary>
public abstract class ArmaBase : MonoBehaviour
{
    [Header("Ficha")]
    public string nombre = "ARMA";
    [Tooltip("Qué hace el clic izquierdo, para las ayudas del casco.")]
    public string textoClic = "USAR";
    public KeyCode tecla = KeyCode.None;

    [Header("Modelo")]
    [Tooltip("Modelo en la mano (hijo de este prefab). Vacío = uno provisional.")]
    public GameObject modelo;
    [Tooltip("Dónde se ve respecto a la cámara, en metros (x derecha, y arriba, z delante).")]
    public Vector3 posicionEnPantalla = new Vector3(0.35f, -0.35f, 0.8f);
    public Color color = Color.cyan;

    /// <summary>Id de su fila en EconomiaJuego. También es la clave del guardado.</summary>
    public abstract string Id { get; }

    /// <summary>Números que cambian con el nivel, para la etiqueta del almacén.</summary>
    public virtual EfectoMejora[] Efectos => System.Array.Empty<EfectoMejora>();

    public int Nivel => MejorasJuego.Nivel(Id);
    public bool Desbloqueada => Nivel > 0;
    public bool Equipada { get; private set; }

    /// <summary>0-1 para la barra de la mirilla (calor, recarga). Negativo = no se enseña.</summary>
    public virtual float Indicador => -1f;

    protected MovimientoPersonaje Jugador { get; private set; }
    protected Transform Camara => camara != null ? camara : camara = Camera.main != null ? Camera.main.transform : null;
    private Transform camara;

    protected virtual void Awake()
    {
        Jugador = FindAnyObjectByType<MovimientoPersonaje>();
        // La cámara del jugador está a escala 0,1: se compensa para que las medidas sean metros.
        float escala = transform.parent != null ? transform.parent.lossyScale.x : 1f;
        transform.localScale = Vector3.one / Mathf.Max(0.0001f, escala);
        transform.localPosition = posicionEnPantalla / Mathf.Max(0.0001f, escala);
        if (modelo == null) modelo = CrearModeloProvisional();
        modelo.SetActive(false);
    }

    public void SetEquipada(bool equipada)
    {
        if (Equipada == equipada) return;
        Equipada = equipada;
        modelo.SetActive(equipada);
        AlCambiarEquipada(equipada);
    }

    protected virtual void AlCambiarEquipada(bool equipada) { }

    protected virtual void Update()
    {
        if (Equipada && Time.timeScale > 0f) AlUsar(PuedeUsar());
    }

    /// <summary>Cada frame mientras se lleva en la mano. 'puede' = el clic es para el arma (no hay menú ni diana delante).</summary>
    protected abstract void AlUsar(bool puede);

    private static bool PuedeUsar()
    {
        return !GolpeadorCentroPantalla.ClicReservadoParaDiana && !HayMenuAbierto;
    }

    /// <summary>Un menú tiene el ratón suelto: ni disparar ni cambiar de arma.</summary>
    public static bool HayMenuAbierto => Cursor.visible && Cursor.lockState != CursorLockMode.Locked;

    /// <summary>Valor del nivel actual en una lista (sin comprar cuenta como nivel 1).</summary>
    protected float DeNivel(float[] valores) => EconomiaJuego.DeNivel(valores, Nivel);

    // ---------------------------------------------------------------- Provisional hasta tener el arte

    protected virtual GameObject CrearModeloProvisional()
    {
        GameObject pieza = CrearPieza(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(0.12f, 0.12f, 0.5f), color);
        pieza.name = "Modelo provisional";
        return pieza;
    }

    protected static GameObject CrearPieza(PrimitiveType forma, Transform padre, Vector3 posicion, Vector3 tamano, Color color)
    {
        GameObject pieza = GameObject.CreatePrimitive(forma);
        Destroy(pieza.GetComponent<Collider>());
        pieza.transform.SetParent(padre, false);
        pieza.transform.localPosition = posicion;
        pieza.transform.localScale = tamano;
        MaterialPropertyBlock bloque = new MaterialPropertyBlock();
        bloque.SetColor("_BaseColor", color);
        pieza.GetComponent<Renderer>().SetPropertyBlock(bloque);
        return pieza;
    }

    private static Material materialLinea;

    /// <summary>Línea luminosa en el mundo (rayo, goma, onda). Se crea apagada.</summary>
    protected static LineRenderer CrearLinea(string nombreObjeto, Color color, float grosor)
    {
        if (materialLinea == null) materialLinea = new Material(Shader.Find("Sprites/Default"));
        LineRenderer linea = new GameObject(nombreObjeto).AddComponent<LineRenderer>();
        linea.sharedMaterial = materialLinea;
        linea.startColor = linea.endColor = color;
        linea.widthMultiplier = grosor;
        linea.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        linea.enabled = false;
        return linea;
    }
}
