using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hace que una piedra dorada no se pierda: polvo de estrellas a su alrededor y por donde pasa.
/// De lejos hay más polvo, más grande y más alto, para encontrarla.
/// Al nacer, además, suena una campanilla y sale un aviso en el casco. Lo pone y lo quita PiedraConTipo.
/// </summary>
[DisallowMultipleComponent]
public class BrilloDorado : MonoBehaviour
{
    private const float SegundosEntreAvisos = 20f; // al 10 % caen varias por minuto: el cartel no sale con todas

    private static readonly Color Dorado = new Color(1f, 0.78f, 0.25f);
    private static readonly Color OroClaro = new Color(1f, 0.93f, 0.62f);
    private static readonly Color Lila = new Color(0.8f, 0.62f, 1f);
    private static float proximoAviso;

    private GameObject adornos;
    private ParticleSystem polvo;
    private float radio;
    private Transform camara;
    private Collider colisionador;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { proximoAviso = 0f; }

    public static void Poner(GameObject piedra, bool dorada)
    {
        bool tiene = piedra.TryGetComponent(out BrilloDorado brillo);
        if (dorada && !tiene) piedra.AddComponent<BrilloDorado>();
        else if (!dorada && tiene) Destroy(brillo);
    }

    /// <summary>Acaba de salir una: campanilla siempre, cartel de vez en cuando.</summary>
    public static void Avisar()
    {
        SonidoProcedural.Reproducir(SonidoProcedural.Campanilla(), 0.5f);
        if (Time.unscaledTime < proximoAviso) return;
        proximoAviso = Time.unscaledTime + SegundosEntreAvisos;
        HUDCasco.Aviso(Idioma.T("PIEDRA DORADA"), Idioma.F("PAGA {0} VECES MÁS: BUSCA SU BRILLO", JuegoFinal.Economia.multiplicadorDorada));
    }

    // En Start y no en Awake: al cargar partida el tamaño de la piedra se pone justo después de crearla.
    private void Start()
    {
        TryGetComponent(out colisionador);
        radio = colisionador != null ? Mathf.Max(0.3f, colisionador.bounds.extents.magnitude * 0.6f) : 0.6f;

        adornos = new GameObject("Brillo dorado");
        adornos.SetActive(false); // las partículas se preparan paradas y arrancan juntas
        adornos.transform.SetParent(transform, false);
        CrearEstela();
        CrearPolvo();
        Colocar();
        adornos.SetActive(true);
    }

    private void LateUpdate() { Colocar(); }

    // La piedra rueda, pero el polvo siempre sube en vertical.
    private void Colocar()
    {
        Vector3 centro = colisionador != null && colisionador.enabled ? colisionador.bounds.center : transform.position;
        adornos.transform.SetPositionAndRotation(centro, Quaternion.identity);

        if (camara == null)
        {
            if (Camera.main == null) return;
            camara = Camera.main.transform;
        }
        // De lejos, más y más grande para encontrarla; de cerca, poco y pequeño para no tapar la piedra.
        float lejos = Mathf.InverseLerp(5f, 50f, Vector3.Distance(camara.position, centro));
        ParticleSystem.MainModule principal = polvo.main;
        principal.startSizeMultiplier = Mathf.Lerp(0.13f, 0.9f, lejos);
        ParticleSystem.EmissionModule emision = polvo.emission;
        emision.rateOverTimeMultiplier = Mathf.Lerp(12f, 28f, lejos);
        ParticleSystem.VelocityOverLifetimeModule subida = polvo.velocityOverLifetime;
        subida.yMultiplier = Mathf.Lerp(0.25f, 2.2f, lejos);
    }

    private void CrearEstela()
    {
        TrailRenderer estela = adornos.AddComponent<TrailRenderer>();
        estela.sharedMaterial = MaterialLiso;
        estela.time = 0.7f;
        estela.minVertexDistance = 0.25f;
        estela.shadowCastingMode = ShadowCastingMode.Off;
        estela.widthCurve = AnimationCurve.Linear(0f, radio, 1f, 0f);
        estela.startColor = new Color(Dorado.r, Dorado.g, Dorado.b, 0.5f);
        estela.endColor = new Color(Dorado.r, Dorado.g, Dorado.b, 0f);
    }

    // Polvo de estrellas: titila y se queda flotando por donde ha pasado la piedra.
    private void CrearPolvo()
    {
        polvo = CrearSistema("Polvo", ParticleSystemSimulationSpace.World, 0.9f, 2f, 0.13f, 160);
        ParticleSystem.MainModule principal = polvo.main;
        principal.startColor = new ParticleSystem.MinMaxGradient(OroClaro, Lila);

        ParticleSystem.EmissionModule emision = polvo.emission;
        emision.rateOverTime = 12f;
        emision.rateOverDistance = 2.5f;

        ParticleSystem.ShapeModule forma = polvo.shape;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = radio * 1.5f;

        ParticleSystem.VelocityOverLifetimeModule subida = polvo.velocityOverLifetime;
        subida.enabled = true;
        subida.space = ParticleSystemSimulationSpace.World;
        subida.x = subida.z = 0f;
        subida.y = 0.25f;

        ParticleSystem.NoiseModule ruido = polvo.noise;
        ruido.enabled = true;
        ruido.strength = 0.5f;
        ruido.frequency = 0.6f;

        ParticleSystemRenderer dibujo = polvo.GetComponent<ParticleSystemRenderer>();
        dibujo.renderMode = ParticleSystemRenderMode.Billboard;
        dibujo.sharedMaterial = MaterialDestello;
    }

    private ParticleSystem CrearSistema(string nombre, ParticleSystemSimulationSpace espacio, float vidaMin, float vidaMax, float tamano, int maximo)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(adornos.transform, false);
        ParticleSystem sistema = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule principal = sistema.main;
        principal.simulationSpace = espacio;
        principal.scalingMode = ParticleSystemScalingMode.Local; // sin contar la escala de la piedra
        principal.startLifetime = new ParticleSystem.MinMaxCurve(vidaMin, vidaMax);
        principal.startSpeed = 0f;
        principal.startSize = tamano;
        principal.maxParticles = maximo;

        ParticleSystem.ColorOverLifetimeModule color = sistema.colorOverLifetime;
        color.enabled = true;
        Gradient fundido = new Gradient();
        fundido.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = fundido;

        ParticleSystem.SizeOverLifetimeModule talla = sistema.sizeOverLifetime;
        talla.enabled = true;
        talla.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.2f), new Keyframe(0.2f, 1f), new Keyframe(0.45f, 0.65f), new Keyframe(0.65f, 0.95f), new Keyframe(1f, 0f)));

        sistema.GetComponent<ParticleSystemRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return sistema;
    }

    // ---------------------------------------------------------------- Materiales (se hacen una vez)

    private static Material materialLiso;
    private static Material materialDestello;

    // Color por encima de 1 para que el resplandor de la cámara (bloom) los haga brillar.
    private static Material MaterialLiso => materialLiso != null ? materialLiso : materialLiso = CrearMaterial(1.5f, null);
    private static Material MaterialDestello => materialDestello != null ? materialDestello : materialDestello = CrearMaterial(2f, CrearDestello());

    private static Material CrearMaterial(float brillo, Texture2D textura)
    {
        Material m = new Material(Shader.Find("Sprites/Default")) { color = new Color(brillo, brillo, brillo, 1f) };
        if (textura != null) m.mainTexture = textura;
        return m;
    }

    // Destello de cuatro puntas.
    private static Texture2D CrearDestello()
    {
        const int Lado = 64;
        Texture2D t = new Texture2D(Lado, Lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < Lado; y++)
            for (int x = 0; x < Lado; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / Lado * 2f - 1f), v = Mathf.Abs((y + 0.5f) / Lado * 2f - 1f);
                float nucleo = Mathf.Exp(-(u * u + v * v) * 22f);
                float puntas = Mathf.Exp(-u * 4f - v * 26f) + Mathf.Exp(-v * 4f - u * 26f);
                float borde = Mathf.Clamp01((1f - Mathf.Max(u, v)) * 4f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(nucleo + puntas) * borde));
            }
        t.Apply();
        return t;
    }

    private void OnDestroy() { if (adornos != null) Destroy(adornos); }
}
