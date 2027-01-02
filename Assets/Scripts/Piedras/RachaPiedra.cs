using UnityEngine;
using TMPro;
using PiedrasIncr.Audio;

/// <summary>
/// Racha de patadas de una piedra: si la llevas a patadas sin que llegue a pararse, el desgaste que le haces
/// se multiplica (x2, x3, x4...). Si se para, la racha vuelve a x1.
/// Se añade sola a la piedra la primera vez que se patea o se empuja con el pulso de aire.
/// Para ajustar los valores, añadid este componente al prefab de la piedra y cambiadlos ahí.
/// También guarda el desgaste reducido de una piedra empujada por el pulso de aire (sin racha).
/// </summary>
[DisallowMultipleComponent]
public class RachaPiedra : MonoBehaviour
{
    /// <summary>Combos de patadas. Desactivados: patear no sube ninguna racha ni enseña el "x2".</summary>
    public static bool Activada = false;

    [Header("Reglas de la racha")]
    [Tooltip("Patadas seguidas (sin que la piedra se pare) que hacen falta para subir cada nivel. " +
             "1 = x2 en la 2ª patada, x3 en la 3ª y x4 en la 4ª.")]
    [Min(1)] public int patadasPorNivel = 1;
    [Tooltip("Multiplicador máximo del desgaste.")]
    [Range(2, 8)] public int nivelMaximo = 4;
    [Tooltip("Por debajo de esta velocidad (m/s) la piedra cuenta como parada.")]
    [Min(0f)] public float velocidadParada = 1f;
    [Tooltip("Segundos seguidos por debajo de esa velocidad para perder la racha.")]
    [Min(0f)] public float tiempoParada = 0.5f;
    [Tooltip("Segundos máximos entre dos patadas. Así una cinta o una cuesta larga no alargan la racha sin fin.")]
    [Min(0.5f)] public float ventanaEntrePatadas = 4f;

    [Header("Pulso de aire")]
    [Tooltip("Desgaste de una piedra empujada por el pulso (sin racha) comparado con una patada. 0,5 = la mitad.")]
    [Range(0f, 1f)] public float desgastePulso = 0.5f;
    [Tooltip("Un pulso sobre una piedra con racha la mantiene viva (no sube de nivel ni alarga la ventana entre patadas).")]
    public bool pulsoMantieneRacha = true;

    [Header("Feedback")]
    public bool mostrarTexto = true;
    public bool estela = true;
    public bool sonidos = true;
    [Range(0f, 1f)] public float volumen = 0.5f;
    [Tooltip("Tamaño del número sobre la piedra.")]
    [Min(0.1f)] public float tamanoTexto = 7f;
    [Tooltip("Usa la paleta neón del tema del juego (violeta → lila → lavanda) en vez de los colores de abajo.")]
    public bool usarColoresTema = true;
    [Tooltip("Texto pequeño encima del multiplicador (vacío = solo el número).")]
    public string etiqueta = "RACHA";
    public Color colorX2 = new Color(1f, 0.86f, 0.2f, 1f);
    public Color colorX3 = new Color(1f, 0.52f, 0.1f, 1f);
    public Color colorX4 = new Color(1f, 0.16f, 0.36f, 1f);
    [Tooltip("Opcional: sonido al subir de nivel (vacío = uno generado, más agudo en cada nivel).")]
    public AudioClip sonidoSubir;
    [Tooltip("Opcional: sonido al perder la racha (vacío = uno generado).")]
    public AudioClip sonidoPerder;

    /// <summary>Avisa cuando sube o se pierde la racha de alguna piedra (tutorial, HUD, logros...).</summary>
    public static event System.Action<RachaPiedra, int> OnNivelCambiado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEstaticos() { OnNivelCambiado = null; materialTexto = null; materialEstela = null; materialesNeon.Clear(); }

    public int Nivel { get; private set; } = 1;
    public bool Activa { get; private set; }
    public bool EmpujadaPorPulso { get; private set; }

    /// <summary>Multiplicador del desgaste ahora mismo: el nivel de la racha, el del pulso o 1.</summary>
    public float MultiplicadorDesgaste => Activa ? Nivel : (EmpujadaPorPulso ? desgastePulso : 1f);

    private Rigidbody rb;
    private DesgastePiedra desgaste;
    private Collider colisionador;
    private int patadasSeguidas;
    private float tiempoQuieta;
    private float ultimaPatada = -999f;

    private TextMeshPro texto;
    private TrailRenderer trail;
    private float pop;
    private float fundidoPerdida;
    private int nivelPerdido;

    private static Material materialTexto;
    private static Material materialEstela;

    /// <summary>La racha de esa piedra (se crea si no la tiene).</summary>
    public static RachaPiedra De(Rigidbody piedra)
    {
        if (piedra == null) return null;
        RachaPiedra racha = piedra.GetComponent<RachaPiedra>();
        if (racha == null) racha = piedra.gameObject.AddComponent<RachaPiedra>();
        return racha;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        desgaste = GetComponent<DesgastePiedra>();
        colisionador = GetComponent<Collider>();
    }

    // =====================================================
    // REGLAS
    // =====================================================

    public void RegistrarPatada()
    {
        if (!Activada) return;
        bool seguia = Activa && Time.time - ultimaPatada <= ventanaEntrePatadas;
        patadasSeguidas = seguia ? patadasSeguidas + 1 : 1;
        Activa = true;
        EmpujadaPorPulso = false;
        tiempoQuieta = 0f;
        ultimaPatada = Time.time;

        int nuevo = Mathf.Clamp(1 + (patadasSeguidas - 1) / Mathf.Max(1, patadasPorNivel), 1, Mathf.Max(1, nivelMaximo));
        CambiarNivel(nuevo);
        AplicarMultiplicador();
    }

    public void RegistrarPulso()
    {
        tiempoQuieta = 0f;
        if (Activa)
        {
            if (!pulsoMantieneRacha) Terminar();
            return;
        }
        EmpujadaPorPulso = true;
        AplicarMultiplicador();
    }

    private void FixedUpdate()
    {
        if (!Activa && !EmpujadaPorPulso) return;

        bool parar = rb == null || rb.isKinematic;
        if (!parar)
        {
            tiempoQuieta = rb.linearVelocity.magnitude < velocidadParada ? tiempoQuieta + Time.fixedDeltaTime : 0f;
            parar = tiempoQuieta >= tiempoParada;
        }
        if (Activa && Time.time - ultimaPatada > ventanaEntrePatadas) parar = true;
        if (desgaste != null && desgaste.EnTorbellino) parar = true;

        if (parar) Terminar();
    }

    private void Terminar()
    {
        int nivelAntes = Activa ? Nivel : 1;
        Activa = false;
        EmpujadaPorPulso = false;
        patadasSeguidas = 0;
        tiempoQuieta = 0f;
        CambiarNivel(1);
        AplicarMultiplicador();

        if (nivelAntes >= 2)
        {
            nivelPerdido = nivelAntes;
            fundidoPerdida = 1f;
            if (sonidos) SonidoProcedural.Reproducir(sonidoPerder != null ? sonidoPerder : SonidoProcedural.Perder(), volumen * 0.8f);
        }
    }

    private void CambiarNivel(int nuevo)
    {
        if (nuevo == Nivel) return;
        bool sube = nuevo > Nivel;
        Nivel = nuevo;

        if (sube && Nivel >= 2)
        {
            pop = 1f;
            fundidoPerdida = 0f;
            if (sonidos) SonidoProcedural.Reproducir(sonidoSubir != null ? sonidoSubir : SonidoProcedural.Subir(Nivel), volumen);
            if (Nivel >= nivelMaximo && CameraShake.Instancia != null) CameraShake.Instancia.Temblar(0.12f, 0.04f);
        }

        ActualizarEstela();
        OnNivelCambiado?.Invoke(this, Nivel);
    }

    private void AplicarMultiplicador()
    {
        if (desgaste == null) desgaste = GetComponent<DesgastePiedra>();
        if (desgaste != null) desgaste.MultiplicadorRacha = MultiplicadorDesgaste;
    }

    // =====================================================
    // FEEDBACK: número sobre la piedra y estela de color
    // =====================================================

    public Color ColorNivel(int nivel)
    {
        TemaUINeon tema = usarColoresTema ? TemaUINeon.Actual : null;
        if (tema != null)
        {
            // Como la barra de desgaste del escáner: cuanto más alta la racha, más encendido el neón.
            if (nivel >= nivelMaximo) return tema.colorNeonListo;
            if (nivel >= 3) return tema.colorNeonAlto;
            return tema.colorNeonMedio;
        }
        if (nivel >= 4) return colorX4;
        if (nivel == 3) return colorX3;
        return colorX2;
    }

    private void LateUpdate()
    {
        if (fundidoPerdida > 0f) fundidoPerdida = Mathf.Max(0f, fundidoPerdida - Time.deltaTime / 0.6f);
        pop = Mathf.MoveTowards(pop, 0f, Time.deltaTime * 4f);

        bool visible = mostrarTexto && ((Activa && Nivel >= 2) || fundidoPerdida > 0f);
        if (!visible)
        {
            if (texto != null && texto.gameObject.activeSelf) texto.gameObject.SetActive(false);
            return;
        }

        Camera cam = Camera.main;
        if (cam == null) return;
        AsegurarTexto();
        if (!texto.gameObject.activeSelf) texto.gameObject.SetActive(true);

        Bounds b = colisionador != null ? colisionador.bounds : new Bounds(transform.position, Vector3.one);
        Vector3 posicion = b.center + Vector3.up * (b.extents.y + 0.7f);

        int nivelMostrado = fundidoPerdida > 0f && !(Activa && Nivel >= 2) ? nivelPerdido : Nivel;
        Color color = ColorNivel(nivelMostrado);
        float escalaPop = 1f + 0.7f * pop * pop;

        TemaUINeon tema = usarColoresTema ? TemaUINeon.Actual : null;
        bool perdiendo = fundidoPerdida > 0f && !(Activa && Nivel >= 2);
        if (perdiendo)
        {
            // Al perderla: pasa al rojo neón de aviso, parpadea como un LED que falla, cae un poco y se apaga.
            float t = 1f - fundidoPerdida;
            posicion += Vector3.down * 0.6f * t + cam.transform.right * Mathf.Sin(Time.time * 60f) * 0.06f * fundidoPerdida;
            Color perdida = tema != null ? tema.colorNeonBajo : new Color(0.55f, 0.55f, 0.55f, 1f);
            color = Color.Lerp(color, perdida, Mathf.Clamp01(t * 3f));
            float fallo = tema != null && Mathf.Repeat(Time.unscaledTime * 14f, 1f) < 0.3f ? 0.4f : 1f;
            color.a = fundidoPerdida * fallo;
            escalaPop = 1f;
        }
        else if (tema != null && Nivel >= nivelMaximo)
        {
            // En el máximo parpadea como los LED del juego.
            color.a *= tema.Parpadeo(true);
        }

        float distancia = Vector3.Distance(cam.transform.position, posicion);
        float escalaDistancia = Mathf.Clamp(distancia / 8f, 0.6f, 3f);

        string numero = "X" + nivelMostrado;
        texto.text = tema != null && !string.IsNullOrEmpty(etiqueta)
            ? "<size=38%><cspace=0.15em>" + etiqueta + "</cspace></size>\n" + numero
            : numero;
        texto.color = color;
        if (tema != null)
        {
            Material neon = MaterialNeon(tema, perdiendo ? -1 : Mathf.Min(nivelMostrado, nivelMaximo),
                                         perdiendo ? tema.colorNeonBajo : ColorNivel(nivelMostrado));
            if (neon != null && texto.fontSharedMaterial != neon) texto.fontSharedMaterial = neon;
        }
        texto.transform.position = posicion;
        texto.transform.rotation = Quaternion.LookRotation(posicion - cam.transform.position, cam.transform.up);
        texto.transform.localScale = Vector3.one * escalaDistancia * escalaPop;
    }

    private void AsegurarTexto()
    {
        if (texto != null) return;

        GameObject go = new GameObject("Racha_" + name);
        texto = go.AddComponent<TextMeshPro>();
        texto.alignment = TextAlignmentOptions.Center;
        texto.fontSize = tamanoTexto;
        texto.rectTransform.sizeDelta = new Vector2(8f, 4f);
        texto.lineSpacing = -20f;

        // Con el tema: la fuente del HUD (Digital-7) y un halo de neón (ver MaterialNeon).
        TemaUINeon tema = usarColoresTema ? TemaUINeon.Actual : null;
        if (tema != null && tema.fuenteTMP != null)
        {
            texto.font = tema.fuenteTMP;
            return;
        }
        texto.fontStyle = FontStyles.Bold;

        // Un solo material con contorno negro para todas las piedras (así no se crea uno por piedra).
        if (materialTexto == null && texto.fontSharedMaterial != null)
        {
            materialTexto = new Material(texto.fontSharedMaterial) { name = "RachaTexto (contorno)" };
            materialTexto.EnableKeyword(ShaderUtilities.Keyword_Outline);
            materialTexto.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
            materialTexto.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            materialTexto.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
        }
        if (materialTexto != null) texto.fontSharedMaterial = materialTexto;
    }

    // Un material por nivel (y uno para la racha perdida), compartido por todas las piedras: la fuente del tema
    // con halo del color del nivel y un contorno fino del violeta oscuro de las placas, como los carteles.
    private static readonly System.Collections.Generic.Dictionary<int, Material> materialesNeon =
        new System.Collections.Generic.Dictionary<int, Material>();

    private static Material MaterialNeon(TemaUINeon tema, int clave, Color color)
    {
        if (materialesNeon.TryGetValue(clave, out Material m) && m != null) return m;
        if (tema.fuenteTMP == null || tema.fuenteTMP.material == null) return null;

        m = new Material(tema.fuenteTMP.material) { name = "RachaNeon " + clave, hideFlags = HideFlags.DontSave };
        m.EnableKeyword(ShaderUtilities.Keyword_Glow);
        m.SetColor(ShaderUtilities.ID_GlowColor, new Color(color.r, color.g, color.b, 0.6f));
        m.SetFloat(ShaderUtilities.ID_GlowOuter, 0.6f);
        m.SetFloat(ShaderUtilities.ID_GlowPower, 0.6f);
        m.EnableKeyword(ShaderUtilities.Keyword_Outline);
        m.SetColor(ShaderUtilities.ID_OutlineColor, new Color(tema.colorPlaca.r, tema.colorPlaca.g, tema.colorPlaca.b, 1f));
        m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.12f);
        materialesNeon[clave] = m;
        return m;
    }

    private void ActualizarEstela()
    {
        bool encender = estela && Activa && Nivel >= 2;
        if (!encender)
        {
            if (trail != null) trail.emitting = false;
            return;
        }

        if (trail == null)
        {
            if (materialEstela == null)
            {
                // Neón aditivo (brilla sobre el suelo oscuro, como los demás efectos de luz); si no, el de sprites.
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader != null)
                {
                    materialEstela = new Material(shader) { name = "RachaEstela" };
                    materialEstela.SetFloat("_Surface", 1f);
                    materialEstela.SetFloat("_Blend", 2f);
                    materialEstela.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    materialEstela.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    materialEstela.SetFloat("_ZWrite", 0f);
                    materialEstela.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    materialEstela.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                else
                {
                    shader = Shader.Find("Sprites/Default");
                    if (shader == null) return;
                    materialEstela = new Material(shader) { name = "RachaEstela" };
                }
            }

            GameObject go = new GameObject("RachaEstela");
            go.transform.SetParent(transform, false);
            trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = materialEstela;
            trail.time = 0.35f;
            trail.minVertexDistance = 0.15f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            float ancho = colisionador != null ? Mathf.Max(0.2f, colisionador.bounds.extents.x * 0.9f) : 0.6f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, ancho), new Keyframe(1f, 0f));
        }

        Color c = ColorNivel(Nivel);
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.emitting = true;
    }

    // Piedra desactivada (procesada, guardada en una piscina...): se apaga todo y vuelve a x1.
    private void OnDisable()
    {
        Activa = false;
        EmpujadaPorPulso = false;
        patadasSeguidas = 0;
        Nivel = 1;
        fundidoPerdida = 0f;
        AplicarMultiplicador();
        if (texto != null) texto.gameObject.SetActive(false);
        if (trail != null) { trail.emitting = false; trail.Clear(); }
    }

    private void OnDestroy()
    {
        if (texto != null) Destroy(texto.gameObject);
    }
}

/// <summary>
/// Sonidos cortos generados por código (racha y pulso de aire), para no depender de archivos de audio.
/// Suenan en 2D por el grupo SFX del mezclador, así respetan el volumen de opciones.
/// </summary>
public static class SonidoProcedural
{
    private const int Frecuencia = 44100;
    private static AudioSource fuente;
    private static AudioClip[] subir;
    private static AudioClip perder;
    private static AudioClip pulso;
    private static AudioClip clicVacio;
    private static AudioClip lista;
    private static AudioClip campanilla;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { fuente = null; }

    public static void Reproducir(AudioClip clip, float volumen)
    {
        if (clip == null) return;
        if (fuente == null)
        {
            GameObject go = new GameObject("SonidoProcedural");
            Object.DontDestroyOnLoad(go);
            fuente = go.AddComponent<AudioSource>();
            fuente.playOnAwake = false;
            fuente.spatialBlend = 0f;
            SoundLibrary libreria = Resources.Load<SoundLibrary>("SoundLibrary");
            if (libreria != null) fuente.outputAudioMixerGroup = libreria.ObtenerGrupo(AudioBus.SFX);
        }
        fuente.PlayOneShot(clip, volumen);
    }

    /// <summary>"Ding" que sube de tono con cada nivel de la racha.</summary>
    public static AudioClip Subir(int nivel)
    {
        if (subir == null) subir = new AudioClip[9];
        nivel = Mathf.Clamp(nivel, 0, subir.Length - 1);
        if (subir[nivel] != null) return subir[nivel];

        float f0 = 620f * Mathf.Pow(2f, (nivel - 2) * 4f / 12f);
        float duracion = 0.28f;
        float[] d = new float[Mathf.CeilToInt(Frecuencia * duracion)];
        float fase1 = 0f, fase2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Frecuencia;
            float f = f0 * (1f + 0.25f * Mathf.Clamp01(t / 0.05f)); // sube un poco al principio
            fase1 += 2f * Mathf.PI * f / Frecuencia;
            fase2 += 2f * Mathf.PI * f * 2f / Frecuencia;
            float env = Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-t * 14f);
            d[i] = (Mathf.Sin(fase1) + 0.35f * Mathf.Sin(fase2)) * env * 0.6f;
        }
        subir[nivel] = Crear("RachaSubir" + nivel, d);
        return subir[nivel];
    }

    /// <summary>"Bloop" que baja al perder la racha.</summary>
    public static AudioClip Perder()
    {
        if (perder != null) return perder;
        float duracion = 0.3f;
        float[] d = new float[Mathf.CeilToInt(Frecuencia * duracion)];
        float fase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Frecuencia;
            float f = Mathf.Lerp(420f, 150f, t / duracion);
            fase += 2f * Mathf.PI * f / Frecuencia;
            float tri = Mathf.PingPong(fase / Mathf.PI, 2f) - 1f;
            float env = Mathf.Clamp01(t / 0.01f) * (1f - t / duracion);
            d[i] = tri * env * 0.5f;
        }
        perder = Crear("RachaPerder", d);
        return perder;
    }

    /// <summary>Golpe de aire: soplido de ruido que se apaga más un golpe grave.</summary>
    public static AudioClip Pulso()
    {
        if (pulso != null) return pulso;
        float duracion = 0.45f;
        float[] d = new float[Mathf.CeilToInt(Frecuencia * duracion)];
        System.Random azar = new System.Random(7);
        float filtrado = 0f, fase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Frecuencia;
            float corte = Mathf.Lerp(0.55f, 0.04f, Mathf.Clamp01(t / 0.35f)); // el soplido se oscurece
            float ruido = (float)(azar.NextDouble() * 2.0 - 1.0);
            filtrado += corte * (ruido - filtrado);
            float envRuido = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 7f);
            fase += 2f * Mathf.PI * Mathf.Lerp(110f, 45f, Mathf.Clamp01(t / 0.15f)) / Frecuencia;
            float golpe = Mathf.Sin(fase) * Mathf.Exp(-t * 22f);
            d[i] = Mathf.Clamp(filtrado * envRuido * 1.6f + golpe * 0.8f, -1f, 1f);
        }
        pulso = Crear("PulsoAire", d);
        return pulso;
    }

    /// <summary>"Clic" seco de gatillo en vacío (arma aún en cooldown).</summary>
    public static AudioClip ClicVacio()
    {
        if (clicVacio != null) return clicVacio;
        float duracion = 0.06f;
        float[] d = new float[Mathf.CeilToInt(Frecuencia * duracion)];
        System.Random azar = new System.Random(3);
        float fase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Frecuencia;
            fase += 2f * Mathf.PI * 1800f / Frecuencia;
            float ruido = (float)(azar.NextDouble() * 2.0 - 1.0);
            d[i] = (Mathf.Sin(fase) * 0.5f + ruido * 0.5f) * Mathf.Exp(-t * 90f) * 0.7f;
        }
        clicVacio = Crear("ClicVacio", d);
        return clicVacio;
    }

    /// <summary>Doble "pip" corto: el arma vuelve a estar lista.</summary>
    public static AudioClip Lista()
    {
        if (lista != null) return lista;
        float duracion = 0.16f;
        float[] d = new float[Mathf.CeilToInt(Frecuencia * duracion)];
        float fase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Frecuencia;
            bool segundo = t >= 0.07f;
            float tLocal = segundo ? t - 0.07f : t;
            fase += 2f * Mathf.PI * (segundo ? 1320f : 990f) / Frecuencia;
            float env = Mathf.Clamp01(tLocal / 0.004f) * Mathf.Exp(-tLocal * 45f);
            d[i] = Mathf.Sin(fase) * env * 0.45f;
        }
        lista = Crear("PulsoLista", d);
        return lista;
    }

    /// <summary>Tres notas de campanilla que suben: ha caído una piedra dorada.</summary>
    public static AudioClip Campanilla()
    {
        if (campanilla != null) return campanilla;
        float[] notas = { 1318.5f, 1568f, 2093f };
        const float Separacion = 0.11f;
        float[] d = new float[Mathf.CeilToInt(Frecuencia * 1.3f)];
        for (int n = 0; n < notas.Length; n++)
        {
            int inicio = Mathf.RoundToInt(n * Separacion * Frecuencia);
            for (int i = inicio; i < d.Length; i++)
            {
                float t = (i - inicio) / (float)Frecuencia;
                float w = 2f * Mathf.PI * notas[n] * t;
                // El segundo armónico no es exacto: es lo que lo hace sonar a metal.
                float onda = Mathf.Sin(w) * Mathf.Exp(-t * 4f) + 0.35f * Mathf.Sin(w * 2.76f) * Mathf.Exp(-t * 11f);
                d[i] += onda * Mathf.Clamp01(t / 0.003f) * Mathf.Clamp01((d.Length - i) / 2000f) * 0.22f;
            }
        }
        campanilla = Crear("Campanilla", d);
        return campanilla;
    }

    private static AudioClip Crear(string nombre, float[] datos)
    {
        AudioClip clip = AudioClip.Create(nombre, datos.Length, 1, Frecuencia, false);
        clip.SetData(datos, 0);
        return clip;
    }
}
