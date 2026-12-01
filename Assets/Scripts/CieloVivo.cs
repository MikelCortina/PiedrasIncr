using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Da vida al cielo: estrellas que titilan, estrellas fugaces de vez en cuando y naves que cruzan a lo lejos.
/// Todo va en una esfera grande que acompaña a la cámara (solo su posición), así parece que está en el infinito.
/// Se crea con Herramientas > Ambiente > Crear cielo vivo. Crea sus propios hijos ("Estrellas", "Fugaces", naves).
/// </summary>
public class CieloVivo : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("Cámara a la que sigue el cielo (vacío = la cámara principal).")]
    public Transform camara;
    [Tooltip("Material aditivo para estrellas, fugaces y luces de las naves (p. ej. Materials/Ambiente/ParticulaDestello). Vacío = se crea uno.")]
    public Material materialBrillo;

    [Header("Cielo")]
    [Tooltip("Distancia a la que se dibuja el cielo. Se recorta solo si la cámara ve menos lejos.")]
    [Min(10f)] public float radioCielo = 450f;
    [Tooltip("Las estrellas solo salen por encima de esta altura (grados sobre el horizonte; negativo = también por debajo).")]
    [Range(-90f, 60f)] public float alturaMinimaEstrellas = -10f;

    [Header("Estrellas que titilan")]
    [Min(0)] public int cantidadEstrellas = 700;
    [Tooltip("Tamaño de las estrellas (fracción del radio del cielo).")]
    public Vector2 tamanoEstrellas = new Vector2(0.0018f, 0.0055f);
    [Tooltip("Segundos de cada ciclo de brillo (aparece, brilla y se apaga).")]
    public Vector2 cicloTitileo = new Vector2(3f, 9f);
    [ColorUsage(true, true)] public Color colorEstrellaA = new Color(1f, 1f, 1f, 1f);
    [ColorUsage(true, true)] public Color colorEstrellaB = new Color(0.7f, 0.85f, 1f, 1f);
    [ColorUsage(true, true)] public Color colorEstrellaC = new Color(1f, 0.8f, 1f, 1f);
    [Tooltip("Giro lento de todo el cielo (grados por minuto). Da sensación de que el mundo rota.")]
    public float giroCieloPorMinuto = 1.5f;

    [Header("Estrellas fugaces")]
    public bool fugaces = true;
    [Tooltip("Segundos entre una fugaz y la siguiente (al azar en este rango).")]
    public Vector2 esperaFugaces = new Vector2(8f, 25f);
    [Tooltip("Probabilidad de que en vez de una salgan varias seguidas (lluvia).")]
    [Range(0f, 1f)] public float probabilidadLluvia = 0.12f;
    [ColorUsage(true, true)] public Color colorFugaz = new Color(1f, 0.95f, 0.85f, 1f);
    public Vector2 duracionFugaz = new Vector2(0.7f, 1.3f);

    [Header("Naves a lo lejos")]
    public bool naves = true;
    [Tooltip("Modelo de la nave que cruza. Vacío = una nave sencilla hecha con piezas básicas.")]
    public GameObject modeloNave;
    [Tooltip("Giro extra del modelo para que su morro apunte hacia delante (depende de cómo se exportó).")]
    public Vector3 rotacionModeloNave = Vector3.zero;
    [Tooltip("Tamaño de la nave (lo más largo), en fracción del radio del cielo.")]
    public float tamanoNave = 0.035f;
    [Tooltip("Segundos entre una nave y la siguiente.")]
    public Vector2 esperaNaves = new Vector2(45f, 100f);
    [Tooltip("Segundos que tarda una nave en cruzar el cielo.")]
    public Vector2 duracionCruce = new Vector2(25f, 40f);
    [Tooltip("Probabilidad de que pase un convoy (varias naves en fila).")]
    [Range(0f, 1f)] public float probabilidadConvoy = 0.3f;
    [ColorUsage(true, true)] public Color colorLuzIzquierda = new Color(4f, 0.4f, 0.4f, 1f);
    [ColorUsage(true, true)] public Color colorLuzDerecha = new Color(0.4f, 4f, 0.6f, 1f);
    [ColorUsage(true, true)] public Color colorMotor = new Color(0.6f, 1.6f, 4f, 1f);

    private ParticleSystem estrellas;
    private ParticleSystem sistemaFugaces;
    private Transform pivoteGiro;
    private float Radio
    {
        get
        {
            Camera cam = ObtenerCamara();
            float limite = cam != null ? cam.farClipPlane * 0.9f : radioCielo;
            return Mathf.Min(radioCielo, limite);
        }
    }

    private void Start()
    {
        if (materialBrillo == null) materialBrillo = CrearMaterialPorDefecto();

        pivoteGiro = new GameObject("Giro cielo").transform;
        pivoteGiro.SetParent(transform, false);

        estrellas = CrearSistema("Estrellas", pivoteGiro);
        ConfigurarEstrellas();

        sistemaFugaces = CrearSistema("Fugaces", transform);
        ConfigurarFugaces();

        if (fugaces) StartCoroutine(BucleFugaces());
        if (naves) StartCoroutine(BucleNaves());
    }

    private void LateUpdate()
    {
        Camera cam = ObtenerCamara();
        if (cam != null) transform.position = cam.transform.position;

        if (pivoteGiro != null && giroCieloPorMinuto != 0f)
            pivoteGiro.Rotate(Vector3.up, giroCieloPorMinuto / 60f * Time.deltaTime, Space.World);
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

    // ==========================================================
    // ESTRELLAS
    // ==========================================================

    private void ConfigurarEstrellas()
    {
        float r = Radio;
        var principal = estrellas.main;
        principal.loop = true;
        principal.prewarm = true;
        principal.simulationSpace = ParticleSystemSimulationSpace.Local;
        principal.maxParticles = Mathf.Max(1, cantidadEstrellas);
        principal.startLifetime = new ParticleSystem.MinMaxCurve(cicloTitileo.x, cicloTitileo.y);
        principal.startSpeed = 0f;
        principal.startSize = new ParticleSystem.MinMaxCurve(tamanoEstrellas.x * r, tamanoEstrellas.y * r);
        principal.startColor = ColoresAlAzar(colorEstrellaA, colorEstrellaB, colorEstrellaC);
        principal.gravityModifier = 0f;

        var emision = estrellas.emission;
        emision.enabled = cantidadEstrellas > 0;
        emision.rateOverTime = cantidadEstrellas / Mathf.Max(0.1f, (cicloTitileo.x + cicloTitileo.y) * 0.5f);

        // Cáscara de una esfera: todas a la misma distancia. Se cortan las de debajo del horizonte.
        var forma = estrellas.shape;
        forma.enabled = true;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = r;
        forma.radiusThickness = 0f;

        // Aparecen, brillan y se apagan: con ciclos distintos parece que titilan.
        var colorVida = estrellas.colorOverLifetime;
        colorVida.enabled = true;
        Gradient degradado = new Gradient();
        degradado.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.55f, 0.5f),
                    new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        colorVida.color = degradado;

        var tamanoVida = estrellas.sizeOverLifetime;
        tamanoVida.enabled = true;
        AnimationCurve curva = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(0.5f, 0.7f),
                                                  new Keyframe(0.75f, 1f), new Keyframe(1f, 0.4f));
        tamanoVida.size = new ParticleSystem.MinMaxCurve(1f, curva);

        ConfigurarRender(estrellas);
        estrellas.Play();
        StartCoroutine(QuitarEstrellasBajoHorizonte());
    }

    // Las partículas nacen en toda la esfera; las que quedan por debajo del horizonte se recolocan arriba.
    private IEnumerator QuitarEstrellasBajoHorizonte()
    {
        if (alturaMinimaEstrellas <= -90f) yield break;
        ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[Mathf.Max(1, cantidadEstrellas)];
        float senoMinimo = Mathf.Sin(alturaMinimaEstrellas * Mathf.Deg2Rad);
        WaitForSeconds espera = new WaitForSeconds(0.25f);

        while (true)
        {
            int n = estrellas.GetParticles(buffer);
            bool cambio = false;
            Quaternion aMundo = pivoteGiro.rotation;
            Quaternion aLocal = Quaternion.Inverse(aMundo);
            for (int i = 0; i < n; i++)
            {
                Vector3 enMundo = aMundo * buffer[i].position;
                float radio = enMundo.magnitude;
                if (radio < 0.001f || enMundo.y / radio >= senoMinimo) continue;
                enMundo.y = Mathf.Abs(enMundo.y);
                if (enMundo.y / radio < senoMinimo) enMundo.y = senoMinimo * radio + Random.value * radio * 0.3f;
                buffer[i].position = aLocal * (enMundo.normalized * radio);
                cambio = true;
            }
            if (cambio) estrellas.SetParticles(buffer, n);
            yield return espera;
        }
    }

    // ==========================================================
    // ESTRELLAS FUGACES
    // ==========================================================

    private void ConfigurarFugaces()
    {
        var principal = sistemaFugaces.main;
        principal.loop = false;
        principal.playOnAwake = false;
        principal.simulationSpace = ParticleSystemSimulationSpace.Local;
        principal.maxParticles = 30;
        principal.startSpeed = 0f;
        principal.gravityModifier = 0f;

        var emision = sistemaFugaces.emission;
        emision.enabled = false; // se emiten a mano

        var forma = sistemaFugaces.shape;
        forma.enabled = false;

        // La cabeza se apaga al final.
        var colorVida = sistemaFugaces.colorOverLifetime;
        colorVida.enabled = true;
        Gradient degradado = new Gradient();
        degradado.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        colorVida.color = degradado;

        // Estela: se estrecha y se desvanece hacia atrás.
        var estela = sistemaFugaces.trails;
        estela.enabled = true;
        estela.mode = ParticleSystemTrailMode.PerParticle;
        estela.lifetime = 0.35f;
        estela.minVertexDistance = Radio * 0.004f;
        estela.dieWithParticles = false;
        estela.inheritParticleColor = true;
        estela.sizeAffectsWidth = true;
        estela.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        Gradient colorEstela = new Gradient();
        colorEstela.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        estela.colorOverTrail = colorEstela;

        ParticleSystemRenderer render = ConfigurarRender(sistemaFugaces);
        render.trailMaterial = materialBrillo;
    }

    private IEnumerator BucleFugaces()
    {
        yield return new WaitForSeconds(Random.Range(2f, 6f));
        while (true)
        {
            if (fugaces)
            {
                bool lluvia = Random.value < probabilidadLluvia;
                int cuantas = lluvia ? Random.Range(4, 9) : 1;
                Vector3 zonaLluvia = DireccionCielo(25f, 70f);
                for (int i = 0; i < cuantas; i++)
                {
                    LanzarFugaz(lluvia ? Vector3.Slerp(zonaLluvia, DireccionCielo(20f, 75f), 0.25f) : DireccionCielo(20f, 75f));
                    if (lluvia) yield return new WaitForSeconds(Random.Range(0.15f, 0.7f));
                }
            }
            yield return new WaitForSeconds(Random.Range(esperaFugaces.x, esperaFugaces.y));
        }
    }

    private void LanzarFugaz(Vector3 direccionInicio)
    {
        float r = Radio * 0.85f;
        Vector3 inicio = direccionInicio * r;

        // Cruza el cielo "hacia abajo" y de lado, tangente a la esfera.
        Vector3 lateral = Vector3.Cross(Vector3.up, direccionInicio).normalized;
        if (lateral.sqrMagnitude < 0.01f) lateral = Vector3.right;
        if (Random.value < 0.5f) lateral = -lateral;
        Vector3 haciaAbajo = Vector3.ProjectOnPlane(Vector3.down, direccionInicio).normalized;
        Vector3 direccion = (lateral + haciaAbajo * Random.Range(0.3f, 0.9f)).normalized;

        float duracion = Random.Range(duracionFugaz.x, duracionFugaz.y);
        float recorrido = r * Random.Range(0.35f, 0.6f);

        var parametros = new ParticleSystem.EmitParams
        {
            position = inicio,
            velocity = direccion * (recorrido / duracion),
            startLifetime = duracion,
            startSize = Radio * Random.Range(0.006f, 0.011f),
            startColor = colorFugaz,
            applyShapeToPosition = false
        };
        sistemaFugaces.Emit(parametros, 1);
    }

    // ==========================================================
    // NAVES
    // ==========================================================

    private IEnumerator BucleNaves()
    {
        yield return new WaitForSeconds(Random.Range(10f, 25f));
        while (true)
        {
            if (naves)
            {
                bool convoy = Random.value < probabilidadConvoy;
                int cuantas = convoy ? Random.Range(2, 5) : 1;
                float duracion = Random.Range(duracionCruce.x, duracionCruce.y);
                float altura = Random.Range(18f, 45f);
                float rumbo = Random.Range(0f, 360f);
                float distancia = Random.Range(0.55f, 0.75f);
                for (int i = 0; i < cuantas; i++)
                {
                    StartCoroutine(CruzarNave(rumbo, altura + i * 1.5f, distancia, duracion, i == 0 ? 1f : Random.Range(0.6f, 0.85f)));
                    yield return new WaitForSeconds(Random.Range(1.2f, 2.5f));
                }
            }
            yield return new WaitForSeconds(Random.Range(esperaNaves.x, esperaNaves.y));
        }
    }

    // La nave va en línea recta de un lado del cielo al otro, a una altura fija, y desaparece al llegar.
    private IEnumerator CruzarNave(float rumbo, float alturaGrados, float distancia, float duracion, float escala)
    {
        Transform nave = CrearNave(escala);
        float r = Radio * distancia;
        float alturaY = Mathf.Sin(alturaGrados * Mathf.Deg2Rad) * r;
        float horizontal = Mathf.Cos(alturaGrados * Mathf.Deg2Rad) * r;

        Quaternion giroRumbo = Quaternion.Euler(0f, rumbo, 0f);
        Vector3 desde = giroRumbo * new Vector3(-horizontal, alturaY, horizontal * 0.35f);
        Vector3 hasta = giroRumbo * new Vector3(horizontal, alturaY, horizontal * 0.35f);
        Vector3 direccion = (hasta - desde).normalized;
        nave.localRotation = Quaternion.LookRotation(direccion, Vector3.up);

        float t = 0f;
        while (t < duracion && nave != null)
        {
            t += Time.deltaTime;
            float p = t / duracion;
            nave.localPosition = Vector3.Lerp(desde, hasta, p);
            // Un leve cabeceo para que no parezca un objeto pegado al cielo.
            nave.localPosition += Vector3.up * Mathf.Sin(t * 0.8f) * r * 0.004f;
            yield return null;
        }
        if (nave != null) Destroy(nave.gameObject);
    }

    private Transform CrearNave(float escala)
    {
        GameObject raiz = new GameObject("Nave lejana");
        raiz.transform.SetParent(transform, false);

        GameObject cuerpo = modeloNave != null ? Instantiate(modeloNave) : CrearNaveSencilla();
        cuerpo.transform.SetParent(raiz.transform, false);
        cuerpo.transform.localPosition = Vector3.zero;
        // El giro de corrección va en el modelo; la raíz mira siempre hacia donde avanza (Z) con las alas en X.
        if (modeloNave != null) cuerpo.transform.localRotation = Quaternion.Euler(rotacionModeloNave);
        LimpiarNave(cuerpo);

        // Se escala para que mida 'tamanoNave' del radio, sea cual sea el tamaño del modelo.
        Bounds limites = LimitesRenderers(cuerpo, raiz.transform);
        float mayor = Mathf.Max(limites.size.x, limites.size.y, limites.size.z);
        float objetivo = Radio * tamanoNave * escala;
        if (mayor > 0.0001f) cuerpo.transform.localScale *= objetivo / mayor;
        cuerpo.transform.localPosition = -limites.center * (mayor > 0.0001f ? objetivo / mayor : 1f);

        // Luces de posición en las puntas y el brillo del motor detrás.
        float medio = objetivo * 0.5f;
        CrearLuz(raiz.transform, new Vector3(-medio * 0.8f, 0f, 0f), colorLuzIzquierda, objetivo * 0.12f, 1.1f, 0f);
        CrearLuz(raiz.transform, new Vector3(medio * 0.8f, 0f, 0f), colorLuzDerecha, objetivo * 0.12f, 1.1f, 0.55f);
        CrearLuz(raiz.transform, new Vector3(0f, 0f, -medio), colorMotor, objetivo * 0.25f, 0f, 0f);
        return raiz.transform;
    }

    // Nave de recambio: un fuselaje y dos alas (se ve a lo lejos, basta con la silueta y las luces).
    private GameObject CrearNaveSencilla()
    {
        GameObject nave = new GameObject("NaveSencilla");
        GameObject fuselaje = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        fuselaje.transform.SetParent(nave.transform, false);
        fuselaje.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        fuselaje.transform.localScale = new Vector3(0.35f, 0.6f, 0.35f);

        GameObject alas = GameObject.CreatePrimitive(PrimitiveType.Cube);
        alas.transform.SetParent(nave.transform, false);
        alas.transform.localPosition = new Vector3(0f, 0f, -0.15f);
        alas.transform.localScale = new Vector3(1.3f, 0.06f, 0.35f);

        GameObject cola = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cola.transform.SetParent(nave.transform, false);
        cola.transform.localPosition = new Vector3(0f, 0.15f, -0.5f);
        cola.transform.localScale = new Vector3(0.06f, 0.3f, 0.2f);
        return nave;
    }

    // Solo es decorado: sin colisiones, sin física y sin scripts (por si el modelo es un prefab con lógica).
    private static void LimpiarNave(GameObject nave)
    {
        foreach (Collider c in nave.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (Rigidbody rb in nave.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
        foreach (AudioSource a in nave.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
        foreach (MonoBehaviour mb in nave.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
        foreach (Renderer rend in nave.GetComponentsInChildren<Renderer>(true))
        {
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
    }

    private static Bounds LimitesRenderers(GameObject objeto, Transform espacio)
    {
        Bounds limites = new Bounds();
        bool hay = false;
        foreach (Renderer rend in objeto.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = rend.bounds;
            Vector3 centro = espacio.InverseTransformPoint(b.center);
            Vector3 tam = espacio.InverseTransformVector(b.size);
            Bounds local = new Bounds(centro, new Vector3(Mathf.Abs(tam.x), Mathf.Abs(tam.y), Mathf.Abs(tam.z)));
            if (!hay) { limites = local; hay = true; }
            else limites.Encapsulate(local);
        }
        return limites;
    }

    // Una luz es un ParticleSystem de una sola partícula: fija (motor) o parpadeando (periodo > 0).
    private void CrearLuz(Transform padre, Vector3 posicion, Color color, float tamano, float periodo, float desfase)
    {
        ParticleSystem luz = CrearSistema("Luz", padre);
        luz.transform.localPosition = posicion;

        var principal = luz.main;
        principal.loop = true;
        principal.simulationSpace = ParticleSystemSimulationSpace.Local;
        principal.startSpeed = 0f;
        principal.startSize = tamano;
        principal.startColor = color;
        principal.maxParticles = 2;

        var emision = luz.emission;
        emision.enabled = true;
        emision.rateOverTime = 0f;

        var forma = luz.shape;
        forma.enabled = false;

        if (periodo > 0f)
        {
            // Destello corto cada 'periodo' segundos.
            principal.duration = periodo;
            principal.startLifetime = periodo * 0.3f;
            principal.startDelay = desfase;
            emision.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var colorVida = luz.colorOverLifetime;
            colorVida.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorVida.color = g;
        }
        else
        {
            // Siempre encendida (el motor), con un leve pulso.
            principal.duration = 1f;
            principal.startLifetime = 1f;
            emision.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var tamanoVida = luz.sizeOverLifetime;
            tamanoVida.enabled = true;
            tamanoVida.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.85f)));
        }

        ConfigurarRender(luz);
        luz.Play();
    }

    // ==========================================================
    // UTILIDADES
    // ==========================================================

    private static ParticleSystem CrearSistema(string nombre, Transform padre)
    {
        GameObject objeto = new GameObject(nombre);
        objeto.transform.SetParent(padre, false);
        ParticleSystem sistema = objeto.AddComponent<ParticleSystem>();
        sistema.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var principal = sistema.main;
        principal.playOnAwake = false;
        return sistema;
    }

    private ParticleSystemRenderer ConfigurarRender(ParticleSystem sistema)
    {
        ParticleSystemRenderer render = sistema.GetComponent<ParticleSystemRenderer>();
        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
        render.lightProbeUsage = LightProbeUsage.Off;
        render.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // Que no desaparezcan por verse muy pequeñas en pantalla a esta distancia.
        render.minParticleSize = 0f;
        render.maxParticleSize = 1f;
        if (materialBrillo != null) render.sharedMaterial = materialBrillo;
        return render;
    }

    private static ParticleSystem.MinMaxGradient ColoresAlAzar(Color a, Color b, Color c)
    {
        Gradient g = new Gradient { mode = GradientMode.Fixed };
        g.SetKeys(new[] { new GradientColorKey(a, 0.5f), new GradientColorKey(b, 0.8f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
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
