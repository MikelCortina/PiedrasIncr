using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Cielo toon mínimo:
///  - Pocas estrellas planas que titilan, pintadas por el shader PiedrasIncr/CieloEspacial en una esfera
///    que acompaña a la cámara. Solo suman luz: el degradado del skybox de la escena se sigue viendo detrás
///    y la iluminación no cambia.
///  - De vez en cuando, una estrella fugaz discreta. Si el jugador se queda mirando al cielo,
///    pasan más a menudo y por donde está mirando.
/// Se crea con Herramientas > Ambiente > Crear cielo vivo. Las estrellas se ajustan en su material.
/// </summary>
public class CieloVivo : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("Cámara a la que sigue el cielo (vacío = la cámara principal).")]
    public Transform camara;
    [Tooltip("Material del cielo (shader PiedrasIncr/CieloEspacial). Ahí se ajustan las estrellas y el planeta.")]
    public Material materialCielo;
    [Tooltip("Material aditivo para las estrellas fugaces (p. ej. Materials/Ambiente/ParticulaDestello). Vacío = se crea uno.")]
    public Material materialBrillo;

    [Header("Estrellas fugaces")]
    public bool estrellasFugaces = true;
    [Tooltip("Segundos entre una estrella fugaz y la siguiente (al azar en este rango).")]
    public Vector2 segundosEntreFugaces = new Vector2(18f, 45f);
    [Tooltip("Color de la fugaz (un poco por encima de 1 para que brille suave con el Bloom).")]
    [ColorUsage(true, true)] public Color colorFugaz = new Color(1.3f, 1.3f, 1.25f, 1f);
    [Tooltip("Segundos que tarda en cruzar.")]
    public Vector2 duracionFugaz = new Vector2(0.6f, 1f);
    [Tooltip("Distancia a la que pasan. Se recorta sola si la cámara ve menos lejos.")]
    [Min(10f)] public float distanciaFugaces = 400f;

    [Header("Premio por mirar al cielo")]
    [Tooltip("Si el jugador se queda un rato mirando hacia arriba, pasan fugaces más a menudo y por donde mira.")]
    public bool premioMirarCielo = true;
    [Tooltip("Grados por encima del horizonte a partir de los que se considera que mira al cielo.")]
    [Range(5f, 80f)] public float anguloMirarArriba = 25f;
    [Tooltip("Segundos mirando al cielo hasta que empiezan a pasar.")]
    [Min(0f)] public float segundosParaEmpezar = 3f;
    [Tooltip("Segundos entre fugaces mientras sigue mirando.")]
    public Vector2 segundosEntreFugacesMirando = new Vector2(2.5f, 6f);
    [Tooltip("Probabilidad de que salgan dos casi seguidas mientras mira.")]
    [Range(0f, 1f)] public float probabilidadPareja = 0.25f;

    private ParticleSystem sistemaFugaces;
    private float proximaFugaz;
    private float segundosMirando;

    private float Distancia
    {
        get
        {
            Camera cam = ObtenerCamara();
            float limite = cam != null ? cam.farClipPlane * 0.9f : distanciaFugaces;
            return Mathf.Min(distanciaFugaces, limite);
        }
    }

    private void Start()
    {
        if (materialCielo == null)
        {
            Shader shader = Shader.Find("PiedrasIncr/CieloEspacial");
            if (shader != null) materialCielo = new Material(shader);
        }
        CrearEsferaCielo();

        if (materialBrillo == null) materialBrillo = CrearMaterialPorDefecto();
        sistemaFugaces = CrearSistemaFugaces();
        proximaFugaz = Time.time + Random.Range(6f, 15f);
    }

    private void Update()
    {
        if (sistemaFugaces == null || !estrellasFugaces) return;
        Camera cam = ObtenerCamara();

        // ¿Está mirando al cielo? Se cuenta cuánto rato lleva.
        bool mirando = premioMirarCielo && cam != null &&
                       cam.transform.forward.y >= Mathf.Sin(anguloMirarArriba * Mathf.Deg2Rad);
        bool premioAntes = segundosMirando >= segundosParaEmpezar;
        segundosMirando = mirando ? segundosMirando + Time.deltaTime : 0f;
        bool premio = segundosMirando >= segundosParaEmpezar;

        // Justo al cumplir el tiempo mirando, la primera llega enseguida.
        if (premio && !premioAntes)
            proximaFugaz = Mathf.Min(proximaFugaz, Time.time + Random.Range(0.4f, 1.2f));
        // Deja de mirar: se vuelve al ritmo normal (no sigue saliendo una cada pocos segundos).
        if (!premio && premioAntes)
            proximaFugaz = Mathf.Max(proximaFugaz, Time.time + Random.Range(segundosEntreFugaces.x, segundosEntreFugaces.y));

        if (Time.time < proximaFugaz) return;

        if (premio)
        {
            LanzarFugaz(DireccionDondeMira(cam));
            if (Random.value < probabilidadPareja) StartCoroutine(FugazRetrasada(Random.Range(0.25f, 0.8f), cam));
            proximaFugaz = Time.time + Random.Range(segundosEntreFugacesMirando.x, segundosEntreFugacesMirando.y);
        }
        else
        {
            LanzarFugaz(DireccionCielo(25f, 65f));
            proximaFugaz = Time.time + Random.Range(segundosEntreFugaces.x, segundosEntreFugaces.y);
        }
    }

    private IEnumerator FugazRetrasada(float segundos, Camera cam)
    {
        yield return new WaitForSeconds(segundos);
        LanzarFugaz(DireccionDondeMira(cam));
    }

    // Un punto al azar dentro de lo que ve la cámara (sin pegarse a los bordes), por encima del horizonte.
    private static Vector3 DireccionDondeMira(Camera cam)
    {
        if (cam == null) return DireccionCielo(25f, 65f);
        Transform t = cam.transform;
        float mitadVertical = cam.fieldOfView * 0.5f;
        float mitadHorizontal = Camera.VerticalToHorizontalFieldOfView(cam.fieldOfView, cam.aspect) * 0.5f;
        Quaternion desvio = Quaternion.AngleAxis(Random.Range(-mitadHorizontal, mitadHorizontal) * 0.6f, t.up) *
                            Quaternion.AngleAxis(Random.Range(-mitadVertical, mitadVertical) * 0.5f - mitadVertical * 0.15f, t.right);
        Vector3 dir = desvio * t.forward;
        if (dir.y < 0.25f) dir = new Vector3(dir.x, 0.25f, dir.z);
        return dir.normalized;
    }

    private void LateUpdate()
    {
        Camera cam = ObtenerCamara();
        if (cam != null) transform.position = cam.transform.position;
        transform.rotation = Quaternion.identity;
    }

    private Camera ObtenerCamara()
    {
        if (camara != null)
        {
            Camera propia = camara.GetComponent<Camera>();
            if (propia != null) return propia;
        }
        return Camera.main;
    }

    // Esfera pequeña alrededor de la cámara: el shader la pinta pegada al plano lejano.
    private void CrearEsferaCielo()
    {
        if (materialCielo == null)
        {
            Debug.LogWarning("CieloVivo: falta el material del cielo (shader PiedrasIncr/CieloEspacial).", this);
            return;
        }

        GameObject esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera.name = "Cielo";
        Destroy(esfera.GetComponent<Collider>());
        esfera.transform.SetParent(transform, false);
        esfera.transform.localScale = Vector3.one * 20f;

        MeshRenderer render = esfera.GetComponent<MeshRenderer>();
        render.sharedMaterial = materialCielo;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
        render.lightProbeUsage = LightProbeUsage.Off;
        render.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // ==========================================================
    // ESTRELLAS FUGACES
    // ==========================================================

    private ParticleSystem CrearSistemaFugaces()
    {
        GameObject objeto = new GameObject("Fugaces");
        objeto.transform.SetParent(transform, false);
        ParticleSystem sistema = objeto.AddComponent<ParticleSystem>();
        sistema.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var principal = sistema.main;
        principal.playOnAwake = false;
        principal.loop = false;
        principal.simulationSpace = ParticleSystemSimulationSpace.Local;
        principal.maxParticles = 5;
        principal.startSpeed = 0f;
        principal.gravityModifier = 0f;

        var emision = sistema.emission;
        emision.enabled = false; // se emiten a mano

        var forma = sistema.shape;
        forma.enabled = false;

        // Aparece, cruza y se apaga.
        var colorVida = sistema.colorOverLifetime;
        colorVida.enabled = true;
        Gradient degradado = new Gradient();
        degradado.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorVida.color = degradado;

        // Estela fina que se estrecha y desaparece.
        var estela = sistema.trails;
        estela.enabled = true;
        estela.mode = ParticleSystemTrailMode.PerParticle;
        estela.lifetime = new ParticleSystem.MinMaxCurve(0.3f);
        estela.minVertexDistance = Distancia * 0.003f;
        estela.dieWithParticles = false;
        estela.inheritParticleColor = true;
        estela.sizeAffectsWidth = true;
        estela.widthOverTrail = new ParticleSystem.MinMaxCurve(0.6f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        Gradient colorEstela = new Gradient();
        colorEstela.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        estela.colorOverTrail = colorEstela;

        ParticleSystemRenderer render = sistema.GetComponent<ParticleSystemRenderer>();
        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
        render.lightProbeUsage = LightProbeUsage.Off;
        render.reflectionProbeUsage = ReflectionProbeUsage.Off;
        render.sharedMaterial = materialBrillo;
        render.trailMaterial = materialBrillo;
        return sistema;
    }

    private void LanzarFugaz(Vector3 haciaInicio)
    {
        if (sistemaFugaces == null) return;
        float r = Distancia;

        // Cruza de lado y algo hacia abajo, tangente a la esfera del cielo.
        Vector3 lateral = Vector3.Cross(Vector3.up, haciaInicio).normalized;
        if (lateral.sqrMagnitude < 0.01f) lateral = Vector3.right;
        if (Random.value < 0.5f) lateral = -lateral;
        Vector3 haciaAbajo = Vector3.ProjectOnPlane(Vector3.down, haciaInicio).normalized;
        Vector3 direccion = (lateral + haciaAbajo * Random.Range(0.3f, 0.8f)).normalized;

        float duracion = Random.Range(duracionFugaz.x, duracionFugaz.y);
        float recorrido = r * Random.Range(0.25f, 0.4f);

        sistemaFugaces.Emit(new ParticleSystem.EmitParams
        {
            position = haciaInicio * r,
            velocity = direccion * (recorrido / duracion),
            startLifetime = duracion,
            startSize = r * 0.005f,
            startColor = colorFugaz,
            applyShapeToPosition = false
        }, 1);
    }

    // Dirección al azar en el cielo, entre dos alturas (grados sobre el horizonte).
    private static Vector3 DireccionCielo(float alturaMin, float alturaMax)
    {
        float altura = Random.Range(alturaMin, alturaMax) * Mathf.Deg2Rad;
        float rumbo = Random.Range(0f, Mathf.PI * 2f);
        return new Vector3(Mathf.Cos(altura) * Mathf.Cos(rumbo), Mathf.Sin(altura), Mathf.Cos(altura) * Mathf.Sin(rumbo));
    }

    // Por si no se ha asignado material: partícula aditiva de URP con un círculo suave.
    private static Material CrearMaterialPorDefecto()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material mat = new Material(shader) { name = "CieloVivo (auto)" };

        const int tam = 32;
        Texture2D tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < tam; y++)
            for (int x = 0; x < tam; x++)
            {
                float dx = (x + 0.5f) / tam * 2f - 1f, dy = (y + 0.5f) / tam * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(1f - d, 2f)));
            }
        tex.Apply();

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }
}
