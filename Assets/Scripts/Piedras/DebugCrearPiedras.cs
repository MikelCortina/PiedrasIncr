using UnityEngine;

/// <summary>
/// DEBUG: crea piedras delante del jugador para probar sin ir a buscarlas por el mapa.
///  F9          → cae una piedra delante de ti.
///  Mayús + F9  → caen varias a la vez.
/// Usa la piedra de la lluvia de meteoritos de la fase actual (cae desde unos metros y se queda como piedra normal).
/// Se crea sola en el editor y en builds de desarrollo; en la build final no existe.
/// </summary>
public class DebugCrearPiedras : MonoBehaviour
{
    [Header("Teclas")]
    public KeyCode teclaCrear = KeyCode.F9;
    [Tooltip("Con Mayús pulsada se crean estas piedras de golpe.")]
    [Min(1)] public int piedrasConMayus = 10;

    [Header("Piedra")]
    [Tooltip("Vacío = la piedra de la lluvia de meteoritos de la fase actual.")]
    public GameObject prefabPiedra;
    [Tooltip("Metros delante de la cámara donde cae.")]
    public float distanciaDelante = 4f;
    [Tooltip("Metros sobre el suelo desde los que cae.")]
    public float alturaCaida = 4f;
    [Tooltip("Separación al azar entre piedras cuando se crean varias.")]
    public float dispersion = 2.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CrearSolo()
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        if (FindAnyObjectByType<DebugCrearPiedras>() != null) return;
        GameObject go = new GameObject("DebugCrearPiedras");
        go.AddComponent<DebugCrearPiedras>();
        DontDestroyOnLoad(go);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(teclaCrear)) return;

        bool varias = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        int cantidad = varias ? piedrasConMayus : 1;
        for (int i = 0; i < cantidad; i++)
            CrearPiedra(i == 0 ? Vector2.zero : Random.insideUnitCircle * dispersion);
        LogJuego.Info("[DEBUG] " + cantidad + (cantidad == 1 ? " piedra creada" : " piedras creadas") + " delante del jugador.");
    }

    private GameObject Prefab()
    {
        if (prefabPiedra != null) return prefabPiedra;
        LluviaMeteoritos lluvia = FindAnyObjectByType<LluviaMeteoritos>(FindObjectsInactive.Include);
        return lluvia != null ? lluvia.prefabPiedra : null;
    }

    private void CrearPiedra(Vector2 desplazamiento)
    {
        GameObject prefab = Prefab();
        Camera cam = Camera.main;
        if (prefab == null || cam == null)
        {
            Debug.LogWarning("DebugCrearPiedras: no hay prefab de piedra (asígnalo o pon la lluvia de meteoritos en la escena) o no hay cámara.", this);
            return;
        }

        Transform t = cam.transform;
        Vector3 delante = Vector3.ProjectOnPlane(t.forward, Vector3.up);
        if (delante.sqrMagnitude < 0.001f) delante = Vector3.ProjectOnPlane(t.up, Vector3.up);
        delante.Normalize();
        Vector3 lateral = Vector3.Cross(Vector3.up, delante);
        Vector3 punto = t.position + delante * distanciaDelante + lateral * desplazamiento.x + delante * desplazamiento.y;

        // Suelo bajo ese punto (sin triggers); si no hay, a la altura de los pies.
        float suelo = t.position.y - 1.6f;
        if (Physics.Raycast(punto + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            suelo = hit.point.y;
        Vector3 posicion = new Vector3(punto.x, suelo + alturaCaida, punto.z);

        // Igual que la lluvia de meteoritos: visual con sus alturas y forma procedural.
        GameObject piedra = Instantiate(prefab, posicion, Random.rotation);
        MeteoritoVisual visual = piedra.GetComponent<MeteoritoVisual>();
        if (visual != null) visual.ConfigurarAlturas(posicion.y, suelo);
        GeneradorPiedra generador = piedra.GetComponent<GeneradorPiedra>();
        if (generador != null) generador.Generar();

        // La piedra de la lluvia no lleva rescate del vacío: se le pone uno como el de las piedras del generador,
        // para que si la tiras por un borde vuelva arriba como las demás.
        RescateVacioPiedra rescate = piedra.GetComponent<RescateVacioPiedra>();
        if (rescate == null)
        {
            RescateVacioPiedra plantilla = PlantillaRescate();
            if (plantilla != null)
            {
                rescate = piedra.AddComponent<RescateVacioPiedra>();
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(plantilla), rescate);
            }
        }
        if (rescate != null) rescate.EstablecerAlturaSuelo(suelo);
    }

    // Configuración del rescate de las piedras que sí lo llevan (las del generador de meteoritos o la primera).
    private RescateVacioPiedra plantillaRescate;

    private RescateVacioPiedra PlantillaRescate()
    {
        if (plantillaRescate != null) return plantillaRescate;
        DianaBloop diana = FindAnyObjectByType<DianaBloop>(FindObjectsInactive.Include);
        if (diana != null && diana.prefabPiedra != null) plantillaRescate = diana.prefabPiedra.GetComponent<RescateVacioPiedra>();
        if (plantillaRescate == null)
        {
            MeteoritoInicial inicial = FindAnyObjectByType<MeteoritoInicial>(FindObjectsInactive.Include);
            if (inicial != null && inicial.prefabMeteorito != null)
                plantillaRescate = inicial.prefabMeteorito.GetComponent<RescateVacioPiedra>();
        }
        return plantillaRescate;
    }
}
