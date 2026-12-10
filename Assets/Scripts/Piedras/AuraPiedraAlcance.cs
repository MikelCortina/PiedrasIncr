using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Aura de neón alrededor de las piedras que ya están a tu alcance, para no intentar agarrar o patear desde lejos:
///  - Lila brillante: la cogerías al pulsar agarrar (clic derecho).
///  - Violeta: solo llega la patada (clic izquierdo / espacio).
/// Es un contorno "de casco invertido", como los toon: una copia de la malla un poco más grande de la que solo
/// se ve el borde, que late suave. Usa exactamente la misma búsqueda que AgarreLanzamiento y SistemaPatada.
/// No hay que montar nada: se crea sola en cada escena que tenga jugador.
/// </summary>
public class AuraPiedraAlcance : MonoBehaviour
{
    [Header("Colores (vacío/transparente = los del tema)")]
    [Tooltip("Piedra que puedes agarrar. Alfa 0 = colorNeonAlto del tema.")]
    public Color colorAgarrar = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Piedra que solo alcanza la patada. Alfa 0 = colorNeonMedio del tema.")]
    public Color colorPatada = new Color(0f, 0f, 0f, 0f);

    [Header("Forma")]
    [Tooltip("Cuánto más grande es el aura que la piedra (0,08 = un 8 %).")]
    [Range(0.01f, 0.4f)] public float grosor = 0.09f;
    [Tooltip("Opacidad del aura (en el pico del latido).")]
    [Range(0f, 1f)] public float intensidad = 0.85f;
    [Tooltip("Latidos por segundo.")]
    [Min(0f)] public float velocidadLatido = 2.2f;
    [Tooltip("Cuánto baja la opacidad en el latido (0 = fija).")]
    [Range(0f, 1f)] public float amplitudLatido = 0.35f;
    [Tooltip("Segundos de aparición/desaparición.")]
    [Min(0.01f)] public float fundido = 0.12f;

    private class Aura
    {
        public Rigidbody piedra;
        public readonly List<MeshFilter> origenes = new List<MeshFilter>();
        public readonly List<MeshFilter> copias = new List<MeshFilter>();
        public readonly List<GameObject> objetos = new List<GameObject>();
        public Material material;
        public float alfa;
        public Color color;
        public bool objetivo;
    }

    private readonly Dictionary<Rigidbody, Aura> auras = new Dictionary<Rigidbody, Aura>();
    private readonly List<Rigidbody> paraQuitar = new List<Rigidbody>();
    private AgarreLanzamiento agarre;
    private SistemaPatada patada;
    private GestorEquipamiento equipamiento;
    private Shader shader;
    private static readonly int IdColor = Shader.PropertyToID("_BaseColor");

    // =====================================================
    // INSTALACIÓN AUTOMÁTICA
    // =====================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        Anadir();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo) { Anadir(); }

    private static void Anadir()
    {
        AgarreLanzamiento jugador = FindAnyObjectByType<AgarreLanzamiento>(FindObjectsInactive.Include);
        if (jugador != null && jugador.GetComponent<AuraPiedraAlcance>() == null)
            jugador.gameObject.AddComponent<AuraPiedraAlcance>();
    }

    // =====================================================
    // CADA FRAME
    // =====================================================

    private void Start()
    {
        agarre = GetComponent<AgarreLanzamiento>();
        if (agarre == null) agarre = FindAnyObjectByType<AgarreLanzamiento>();
        patada = FindAnyObjectByType<SistemaPatada>();
        equipamiento = FindAnyObjectByType<GestorEquipamiento>();
    }

    private void LateUpdate()
    {
        foreach (Aura a in auras.Values) a.objetivo = false;

        if (PuedeMostrarse())
        {
            Rigidbody aMano = agarre != null ? agarre.ObjetivoAgarre() : null;
            if (aMano != null) Marcar(aMano, ColorAgarrar());

            if (patada != null)
                foreach (Rigidbody rb in patada.PiedrasPateablesAhora())
                    if (rb != aMano) Marcar(rb, ColorPatada());
        }

        // Fundidos, latido y limpieza.
        float dt = Time.unscaledDeltaTime;
        float latido = 1f - amplitudLatido * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * velocidadLatido * Mathf.PI * 2f));
        paraQuitar.Clear();
        foreach (KeyValuePair<Rigidbody, Aura> par in auras)
        {
            Aura a = par.Value;
            if (par.Key == null) { paraQuitar.Add(par.Key); Destruir(a); continue; }

            a.alfa = Mathf.MoveTowards(a.alfa, a.objetivo ? 1f : 0f, dt / fundido);
            bool visible = a.alfa > 0.001f;
            foreach (GameObject o in a.objetos) if (o != null && o.activeSelf != visible) o.SetActive(visible);
            if (!visible) continue;

            Color c = a.color;
            c.a = intensidad * latido * a.alfa * a.alfa * (3f - 2f * a.alfa);
            a.material.SetColor(IdColor, c);

            // Si la piedra cambia de malla (deformación, desgaste), el aura la sigue.
            for (int i = 0; i < a.origenes.Count; i++)
                if (a.origenes[i] != null && a.copias[i] != null && a.copias[i].sharedMesh != a.origenes[i].sharedMesh)
                {
                    a.copias[i].sharedMesh = a.origenes[i].sharedMesh;
                    ColocarCasco(a.copias[i].transform, a.origenes[i].sharedMesh);
                }
        }
        foreach (Rigidbody rb in paraQuitar) auras.Remove(rb);
    }

    private bool PuedeMostrarse()
    {
        if (Time.timeScale <= 0f) return false;
        if (Cursor.visible && Cursor.lockState == CursorLockMode.None) return false; // menú abierto
        if (equipamiento != null && !equipamiento.PuedeUsarManos()) return false;
        if (agarre != null && agarre.EstaSosteniendoPiedra()) return false;
        if (CambioCamaraIntro.IntroTerminada) return true;
        if (hayIntro == null) hayIntro = FindAnyObjectByType<CambioCamaraIntro>() != null;
        return !hayIntro.Value; // durante la cinemática de llegada, nada
    }

    private bool? hayIntro;

    private Color ColorAgarrar()
    {
        if (colorAgarrar.a > 0f) return colorAgarrar;
        TemaUINeon t = TemaUINeon.Actual;
        return t != null ? t.colorNeonAlto : new Color(0.914f, 0.616f, 0.992f, 1f);
    }

    private Color ColorPatada()
    {
        if (colorPatada.a > 0f) return colorPatada;
        TemaUINeon t = TemaUINeon.Actual;
        return t != null ? t.colorNeonMedio : new Color(0.579f, 0.387f, 0.943f, 1f);
    }

    private void Marcar(Rigidbody piedra, Color color)
    {
        if (!auras.TryGetValue(piedra, out Aura a))
        {
            a = Crear(piedra);
            if (a == null) return;
            auras[piedra] = a;
        }
        a.objetivo = true;
        a.color = color;
    }

    // =====================================================
    // CREAR EL AURA
    // =====================================================

    private Aura Crear(Rigidbody piedra)
    {
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;

        Aura a = new Aura { piedra = piedra, material = CrearMaterial() };
        foreach (MeshFilter mf in piedra.GetComponentsInChildren<MeshFilter>())
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null || !mr.enabled) continue;

            GameObject go = new GameObject("~AuraAlcance");
            go.layer = mf.gameObject.layer;
            go.transform.SetParent(mf.transform, false);
            MeshFilter copia = go.AddComponent<MeshFilter>();
            copia.sharedMesh = mf.sharedMesh;
            MeshRenderer render = go.AddComponent<MeshRenderer>();
            render.sharedMaterial = a.material;
            render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            render.receiveShadows = false;
            ColocarCasco(go.transform, mf.sharedMesh);
            go.SetActive(false);

            a.origenes.Add(mf);
            a.copias.Add(copia);
            a.objetos.Add(go);
        }
        if (a.objetos.Count == 0)
        {
            Destroy(a.material);
            return null;
        }
        return a;
    }

    // Más grande alrededor del centro de la malla (no del pivote), para que el borde salga igual por todos lados.
    private void ColocarCasco(Transform t, Mesh malla)
    {
        float escala = 1f + grosor;
        Vector3 centro = malla != null ? malla.bounds.center : Vector3.zero;
        t.localScale = Vector3.one * escala;
        t.localPosition = centro * (1f - escala);
        t.localRotation = Quaternion.identity;
    }

    // Unlit de URP, transparente y aditivo, dibujando solo las caras de detrás: de la copia agrandada
    // solo asoma el borde alrededor de la piedra (la piedra tapa el resto).
    private Material CrearMaterial()
    {
        Material m = new Material(shader) { name = "AuraAlcance" };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetColor(IdColor, Color.clear);
        return m;
    }

    private static void Destruir(Aura a)
    {
        foreach (GameObject o in a.objetos) if (o != null) Destroy(o);
        if (a.material != null) Destroy(a.material);
    }

    private void OnDestroy()
    {
        foreach (Aura a in auras.Values) Destruir(a);
        auras.Clear();
    }
}
