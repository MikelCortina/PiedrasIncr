using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Feedback inmediato al tirar una piedra por el agujero (AgujeroSimple). Antes solo sonaba un clip y las
/// monedas salían después por el PayZone: en la demo no se notaba que la piedra había "contado".
///
///  - Texto flotante sobre el agujero: valoración ("PERFECTA", "BUENA"...), % de desgaste y "+N" monedas
///    en el mismo dorado que el contador del HUD. Si no da nada: "SIN VALOR / DESGASTALA MAS" en rojo.
///  - Estallido de chispas hacia arriba y una onda en el suelo, más grandes cuanto mejor es la piedra.
///  - "Ding" que sube de tono con la calidad (o un "bloop" grave si no vale nada).
///  - Pequeño temblor de cámara, solo si el jugador está cerca (las piedras de los bots no lo molestan).
///
/// Se añade solo al AgujeroSimple; para ajustarlo, añadid este componente al agujero y cambiad los valores.
/// </summary>
[DisallowMultipleComponent]
public class FeedbackAgujero : MonoBehaviour
{
    [Header("Qué se muestra")]
    public bool textoFlotante = true;
    public bool particulas = true;
    public bool sonido = true;
    public bool temblorCamara = true;

    [Header("Texto flotante")]
    [Min(0.1f)] public float tamanoTexto = 8f;
    [Tooltip("Altura sobre el agujero a la que aparece (se multiplica por el tamaño de la piedra).")]
    public float alturaInicial = 1.2f;
    [Tooltip("Cuánto sube mientras se desvanece.")]
    public float subida = 1.6f;
    [Min(0.2f)] public float duracionTexto = 1.8f;

    [Header("Colores")]
    [Tooltip("El mismo dorado que las monedas del HUD.")]
    public Color colorMonedas = new Color(1f, 0.78f, 0.16f, 1f);
    public Color colorPerfecta = new Color(1f, 0.97f, 0.72f, 1f);
    public Color colorSinValor = new Color(0.95f, 0.18f, 0.2f, 1f);

    [Header("Valoración (% de desgaste)")]
    public float umbralPerfecta = 95f;
    public float umbralGenial = 80f;
    public float umbralBuena = 60f;

    [Header("Sonido y cámara")]
    [Range(0f, 1f)] public float volumen = 0.6f;
    [Tooltip("Más lejos que esto (m), ni sonido extra ni temblor: así no molestan las piedras que traen los bots.")]
    public float distanciaMaxima = 30f;
    public float magnitudTemblor = 0.12f;

    // ---------------------------------------------------------------- Uso desde AgujeroSimple

    public static FeedbackAgujero De(Component agujero)
    {
        FeedbackAgujero f = agujero.GetComponent<FeedbackAgujero>();
        return f != null ? f : agujero.gameObject.AddComponent<FeedbackAgujero>();
    }

    /// <summary>La piedra acaba de caer. 'tamano' = radio aproximado de la piedra; 'pureza' en % (0-100).</summary>
    public void Mostrar(Vector3 posicion, float tamano, float pureza, int monedas)
    {
        float escala = Mathf.Clamp(tamano, 0.4f, 6f);
        float calidad = monedas > 0 ? Mathf.InverseLerp(40f, 100f, pureza) : 0f;

        Camera cam = Camera.main;
        bool cerca = cam != null && Vector3.Distance(cam.transform.position, posicion) <= distanciaMaxima * Mathf.Max(1f, escala);

        if (textoFlotante) CrearTexto(posicion, escala, pureza, monedas);
        if (particulas) Estallido(posicion, escala, calidad, monedas);

        if (sonido && cerca)
        {
            if (monedas > 0)
            {
                int nivel = pureza >= umbralPerfecta ? 8 : pureza >= umbralGenial ? 6 : pureza >= umbralBuena ? 4 : 2;
                SonidoProcedural.Reproducir(SonidoProcedural.Subir(nivel), volumen);
                if (pureza >= umbralPerfecta) SonidoProcedural.Reproducir(SonidoProcedural.Lista(), volumen * 0.8f);
            }
            else
            {
                SonidoProcedural.Reproducir(SonidoProcedural.Perder(), volumen);
            }
        }

        if (temblorCamara && cerca && CameraShake.Instancia != null)
            CameraShake.Instancia.Temblar(0.12f + 0.12f * calidad, magnitudTemblor * (0.4f + 0.6f * calidad));
    }

    /// <summary>
    /// La piedra no estaba al 100 % y el agujero la ha escupido. 'pureza' en % (0-100);
    /// 'patadasQueFaltan' = patadas que le faltan (0 = no se sabe).
    /// </summary>
    public void MostrarRechazo(Vector3 posicion, float tamano, float pureza, int patadasQueFaltan)
    {
        float escala = Mathf.Clamp(tamano, 0.4f, 6f);
        Camera cam = Camera.main;
        bool cerca = cam != null && Vector3.Distance(cam.transform.position, posicion) <= distanciaMaxima * Mathf.Max(1f, escala);

        if (textoFlotante)
        {
            string pista = patadasQueFaltan == 1 ? "FALTA 1 PATADA"
                         : patadasQueFaltan > 1 ? "FALTAN " + patadasQueFaltan + " PATADAS"
                         : "DALE MAS PATADAS";
            CrearTextoCon(posicion, escala,
                "<size=45%><cspace=0.12em>AUN NO  " + Mathf.FloorToInt(pureza + 0.001f) + "%</cspace></size>\n<size=60%>" + pista + "</size>",
                colorSinValor);
        }
        if (particulas) Estallido(posicion, escala, 0f, 0);
        if (sonido && cerca) SonidoProcedural.Reproducir(SonidoProcedural.Perder(), volumen);
        if (temblorCamara && cerca && CameraShake.Instancia != null)
            CameraShake.Instancia.Temblar(0.1f, magnitudTemblor * 0.4f);
    }

    // ---------------------------------------------------------------- Texto flotante

    private class Flotante
    {
        public TextMeshPro texto;
        public Vector3 origen;
        public float inicio;
        public float escala;
        public Color color;
    }

    private readonly List<Flotante> flotantes = new List<Flotante>();
    private static Material materialTexto;

    private void CrearTexto(Vector3 posicion, float escala, float pureza, int monedas)
    {
        string etiqueta;
        string principal;
        Color color;

        if (monedas <= 0)
        {
            etiqueta = "SIN VALOR";
            principal = "<size=55%>DESGASTALA MAS</size>";
            color = colorSinValor;
        }
        else
        {
            etiqueta = pureza >= umbralPerfecta ? "PERFECTA" : pureza >= umbralGenial ? "GENIAL" : pureza >= umbralBuena ? "BUENA" : "VALE";
            principal = "+" + monedas;
            color = pureza >= umbralPerfecta ? colorPerfecta : colorMonedas;
        }

        CrearTextoCon(posicion, escala,
            "<size=45%><cspace=0.12em>" + etiqueta + "  " + Mathf.RoundToInt(pureza) + "%</cspace></size>\n" + principal,
            color);
    }

    private void CrearTextoCon(Vector3 posicion, float escala, string contenido, Color color)
    {
        GameObject go = new GameObject("FeedbackAgujero_Texto");
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = tamanoTexto;
        t.rectTransform.sizeDelta = new Vector2(14f, 6f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.lineSpacing = -15f;
        t.fontStyle = FontStyles.Bold;

        TemaUINeon tema = TemaUINeon.Actual;
        if (tema != null && tema.fuenteTMP != null) t.font = tema.fuenteTMP;
        Material m = MaterialTexto(t);
        if (m != null) t.fontSharedMaterial = m;

        t.text = contenido;
        t.color = color;

        // Si caen varias seguidas, cada texto un poco más arriba para que no se pisen.
        float apilado = 0f;
        foreach (Flotante f in flotantes)
            if (Time.time - f.inicio < duracionTexto * 0.5f) apilado += 0.9f;

        flotantes.Add(new Flotante
        {
            texto = t,
            origen = posicion + Vector3.up * (alturaInicial + apilado) * escala,
            inicio = Time.time,
            escala = escala,
            color = color
        });
        ActualizarFlotante(flotantes[flotantes.Count - 1], Camera.main);
    }

    // Una copia del material de la fuente con contorno oscuro, para que se lea sobre cualquier fondo.
    private static Material MaterialTexto(TextMeshPro t)
    {
        if (materialTexto != null) return materialTexto;
        Material baseMat = t.font != null ? t.font.material : t.fontSharedMaterial;
        if (baseMat == null) return null;
        materialTexto = new Material(baseMat) { name = "FeedbackAgujero (contorno)" };
        materialTexto.EnableKeyword(ShaderUtilities.Keyword_Outline);
        materialTexto.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
        materialTexto.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.04f, 0.02f, 0f, 1f));
        materialTexto.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
        return materialTexto;
    }

    private void LateUpdate()
    {
        if (flotantes.Count == 0) return;
        Camera cam = Camera.main;
        for (int i = flotantes.Count - 1; i >= 0; i--)
        {
            Flotante f = flotantes[i];
            if (f.texto == null || Time.time - f.inicio >= duracionTexto)
            {
                if (f.texto != null) Destroy(f.texto.gameObject);
                flotantes.RemoveAt(i);
                continue;
            }
            ActualizarFlotante(f, cam);
        }
    }

    private void ActualizarFlotante(Flotante f, Camera cam)
    {
        float t = Mathf.Clamp01((Time.time - f.inicio) / duracionTexto);

        // Sube rápido al principio y se frena; "pop" de escala al aparecer; se apaga en el último tercio.
        float subidaT = 1f - (1f - t) * (1f - t);
        Vector3 pos = f.origen + Vector3.up * subida * f.escala * subidaT;
        float pop = t < 0.12f ? Mathf.Lerp(0.3f, 1.35f, t / 0.12f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((t - 0.12f) / 0.15f));
        float alfa = t < 0.66f ? 1f : 1f - (t - 0.66f) / 0.34f;

        float escalaDistancia = 1f;
        if (cam != null)
        {
            escalaDistancia = Mathf.Clamp(Vector3.Distance(cam.transform.position, pos) / 10f, 0.6f, 3f);
            f.texto.transform.rotation = Quaternion.LookRotation(pos - cam.transform.position, cam.transform.up);
        }

        f.texto.transform.position = pos;
        f.texto.transform.localScale = Vector3.one * pop * escalaDistancia * Mathf.Sqrt(f.escala);
        Color c = f.color;
        c.a = alfa;
        f.texto.color = c;
    }

    private void OnDestroy()
    {
        foreach (Flotante f in flotantes)
            if (f.texto != null) Destroy(f.texto.gameObject);
        flotantes.Clear();
    }

    // ---------------------------------------------------------------- Partículas

    private ParticleSystem chispas;
    private ParticleSystem onda;
    private static Material materialParticulas;

    private void Estallido(Vector3 posicion, float escala, float calidad, int monedas)
    {
        if (!AsegurarParticulas()) return;

        Color colorBase = monedas > 0 ? Color.Lerp(colorMonedas, colorPerfecta, calidad) : colorSinValor;

        // Chispas hacia arriba: más y más rápidas cuanto mejor es la piedra.
        int cuantas = monedas > 0 ? 14 + Mathf.Min(monedas, 20) * 3 : 8;
        var emitir = new ParticleSystem.EmitParams { applyShapeToPosition = true };
        chispas.transform.position = posicion;
        for (int i = 0; i < cuantas; i++)
        {
            Vector3 dir = (Vector3.up + Random.insideUnitSphere * 0.55f).normalized;
            emitir.velocity = dir * Random.Range(5f, 9f + 5f * calidad) * Mathf.Sqrt(escala);
            emitir.startSize = Random.Range(0.12f, 0.3f) * escala;
            emitir.startLifetime = Random.Range(0.5f, 0.9f + 0.4f * calidad);
            emitir.startColor = Color.Lerp(colorBase, Color.white, Random.Range(0f, 0.35f));
            chispas.Emit(emitir, 1);
        }

        // Onda: un anillo de puntos que se abre a ras del agujero.
        onda.transform.position = posicion;
        int puntos = 36;
        float velocidad = (4f + 5f * calidad) * escala;
        var emitirOnda = new ParticleSystem.EmitParams();
        for (int i = 0; i < puntos; i++)
        {
            float a = i * Mathf.PI * 2f / puntos;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            emitirOnda.position = posicion + dir * 0.3f * escala;
            emitirOnda.velocity = dir * velocidad;
            emitirOnda.startSize = 0.35f * escala;
            emitirOnda.startLifetime = 0.45f;
            emitirOnda.startColor = colorBase;
            onda.Emit(emitirOnda, 1);
        }
    }

    private bool AsegurarParticulas()
    {
        if (chispas != null && onda != null) return true;
        Material m = MaterialParticulas();
        if (m == null) return false;

        chispas = CrearSistema("FeedbackAgujero_Chispas", m, 1.6f, ParticleSystemSimulationSpace.World);
        var forma = chispas.shape;
        forma.enabled = true;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = 0.2f;

        onda = CrearSistema("FeedbackAgujero_Onda", m, 0f, ParticleSystemSimulationSpace.World);
        var formaOnda = onda.shape;
        formaOnda.enabled = false;
        var friccion = onda.limitVelocityOverLifetime;
        friccion.enabled = true;
        friccion.drag = 3f;
        return true;
    }

    private ParticleSystem CrearSistema(string nombre, Material m, float gravedad, ParticleSystemSimulationSpace espacio)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = espacio;
        main.gravityModifier = gravedad;
        main.maxParticles = 400;
        var emision = ps.emission;
        emision.enabled = false;

        // Se encogen y se apagan al final de su vida.
        var tam = ps.sizeOverLifetime;
        tam.enabled = true;
        tam.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = g;

        ParticleSystemRenderer render = go.GetComponent<ParticleSystemRenderer>();
        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.sharedMaterial = m;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = false;
        return ps;
    }

    // Neón aditivo con un punto suave (como la estela de la racha).
    private static Material MaterialParticulas()
    {
        if (materialParticulas != null) return materialParticulas;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        bool urp = shader != null;
        if (!urp) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[FeedbackAgujero] No encuentro un shader para las partículas.");
            return null;
        }

        materialParticulas = new Material(shader) { name = "FeedbackAgujero_Particulas" };
        Texture2D punto = TexturaPunto();
        materialParticulas.mainTexture = punto;
        if (urp)
        {
            materialParticulas.SetTexture("_BaseMap", punto);
            materialParticulas.SetColor("_BaseColor", Color.white);
            materialParticulas.SetFloat("_Surface", 1f);
            materialParticulas.SetFloat("_Blend", 2f); // aditivo
            materialParticulas.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            materialParticulas.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            materialParticulas.SetFloat("_ZWrite", 0f);
            materialParticulas.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            materialParticulas.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        return materialParticulas;
    }

    private static Texture2D TexturaPunto()
    {
        const int lado = 32;
        Texture2D tex = new Texture2D(lado, lado, TextureFormat.RGBA32, false)
        {
            name = "PuntoSuave",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        Color[] px = new Color[lado * lado];
        for (int y = 0; y < lado; y++)
            for (int x = 0; x < lado; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(lado * 0.5f, lado * 0.5f)) / (lado * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                px[y * lado + x] = new Color(1f, 1f, 1f, a * a);
            }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }
}
