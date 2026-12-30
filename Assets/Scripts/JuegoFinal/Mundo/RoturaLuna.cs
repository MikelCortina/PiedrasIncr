using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// El momento en que un misil rompe la luna (juego final): medio segundo de silencio y, después, destello, onda en el
/// cielo y temblor. Se crea sola en cada impacto y se borra al acabar. Los valores están en GestorFasesLunares.
/// </summary>
public class RoturaLuna : MonoBehaviour
{
    [Serializable]
    public class Ajustes
    {
        [Tooltip("Silencio total entre el impacto y el estallido.")]
        [Min(0f)] public float segundosSilencio = 0.5f;
        [Tooltip("Blanco máximo en pantalla mirando a la luna. De espaldas se queda en una tercera parte.")]
        [Range(0f, 1f)] public float destello = 0.6f;
        [Min(0.05f)] public float segundosDestello = 0.9f;
        [Tooltip("Tamaño final de la onda en el cielo, en proporción a lo lejos que está la luna.")]
        [Min(0f)] public float tamanoOnda = 0.6f;
        [Min(0.1f)] public float segundosOnda = 2.5f;
        public Color colorOnda = new Color(1f, 0.85f, 0.6f, 1f);
        [Min(0f)] public float temblor = 0.1f;
        [Min(0f)] public float segundosTemblor = 0.8f;
    }

    private const int PuntosOnda = 96;

    private Ajustes ajustes;
    private float volumenAntes;
    private bool enSilencio;
    private float alfaDestello;

    /// <summary>Ya se ha oído el silencio: toca el estallido.</summary>
    public bool Estallando { get; private set; }

    public static RoturaLuna Crear(Vector3 punto, Ajustes ajustes)
    {
        RoturaLuna rotura = new GameObject("Rotura de la luna").AddComponent<RoturaLuna>();
        rotura.transform.position = punto;
        rotura.ajustes = ajustes;
        rotura.StartCoroutine(rotura.Secuencia());
        return rotura;
    }

    private IEnumerator Secuencia()
    {
        if (ajustes.segundosSilencio > 0f)
        {
            volumenAntes = AudioListener.volume;
            enSilencio = true;
            AudioListener.volume = 0f;
            yield return new WaitForSecondsRealtime(ajustes.segundosSilencio);
            DevolverSonido();
        }
        Estallando = true;

        if (CameraShake.Instancia != null && ajustes.temblor > 0f)
            CameraShake.Instancia.Temblar(ajustes.segundosTemblor, ajustes.temblor);

        Camera camara = Camera.main;
        float distancia = camara != null ? Vector3.Distance(camara.transform.position, transform.position) : 300f;
        float mirando = camara != null
            ? Mathf.Clamp01(Vector3.Dot(camara.transform.forward, (transform.position - camara.transform.position).normalized))
            : 1f;
        float pico = ajustes.destello * Mathf.Lerp(0.33f, 1f, mirando);

        LineRenderer onda = CrearOnda();
        float total = Mathf.Max(ajustes.segundosDestello, ajustes.segundosOnda);
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            float d = 1f - Mathf.Clamp01(t / ajustes.segundosDestello);
            alfaDestello = pico * d * d;

            float o = Mathf.Clamp01(t / ajustes.segundosOnda);
            float radio = distancia * ajustes.tamanoOnda * (1f - (1f - o) * (1f - o)); // sale rápido y frena
            if (camara != null) transform.rotation = Quaternion.LookRotation(transform.position - camara.transform.position);
            onda.transform.localScale = Vector3.one * Mathf.Max(0.01f, radio);
            onda.widthMultiplier = distancia * 0.03f * (1f - o);
            Color color = ajustes.colorOnda;
            color.a *= 1f - o;
            onda.startColor = onda.endColor = color;
            yield return null;
        }
        Destroy(gameObject);
    }

    private LineRenderer CrearOnda()
    {
        LineRenderer onda = new GameObject("Onda").AddComponent<LineRenderer>();
        onda.transform.SetParent(transform, false);
        onda.useWorldSpace = false;
        onda.loop = true;
        onda.positionCount = PuntosOnda;
        onda.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        onda.sharedMaterial = MaterialOnda;
        for (int i = 0; i < PuntosOnda; i++)
        {
            float a = i * Mathf.PI * 2f / PuntosOnda;
            onda.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
        }
        return onda;
    }

    private static Material materialOnda;
    private static Material MaterialOnda =>
        materialOnda != null ? materialOnda : materialOnda = new Material(Shader.Find("Sprites/Default"));

    private void DevolverSonido()
    {
        if (!enSilencio) return;
        enSilencio = false;
        // Si alguien ha cambiado el volumen mientras tanto (opciones), manda lo que haya puesto.
        if (AudioListener.volume <= 0f) AudioListener.volume = volumenAntes;
    }

    // Si se cambia de escena a mitad del silencio, el juego no se puede quedar mudo.
    private void OnDestroy() { DevolverSonido(); }

    private void OnGUI()
    {
        if (alfaDestello <= 0.001f || Event.current.type != EventType.Repaint) return;
        Color antes = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alfaDestello);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = antes;
    }
}
