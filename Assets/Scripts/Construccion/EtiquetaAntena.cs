using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Nombre de lo que vas a comprar encima de la antena de precio de las construcciones que se pagan con monedas
/// (ametralladora, diana, desgastadora, generador de arañas, tienda de edificios...). La antena solo enseñaba
/// las monedas que faltan y en la demo no se sabía qué se estaba comprando.
///
/// Dos líneas: el nombre ("AMETRALLADORA") y, debajo, qué pasa al pagar ("CONSTRUIR", "MEJORA NIVEL 2", "NIVEL MAX").
/// Sigue a la antena (también cuando se esconde y renace al construir), mira siempre al jugador y solo se ve de cerca.
///
/// Lo añaden solas ConstruccionMonedasBase y ConstruccionConMonedas. Para ajustarlo, añadid este componente
/// al objeto de la construcción y cambiad los valores.
/// </summary>
[DisallowMultipleComponent]
public class EtiquetaAntena : MonoBehaviour
{
    public bool mostrar = true;
    [Tooltip("Alto de la línea del nombre, en fracción del alto de la antena.")]
    [Range(0.05f, 0.6f)] public float tamano = 0.16f;
    [Tooltip("Separación sobre la punta de la antena, en fracción de su alto.")]
    [Range(0f, 1f)] public float separacion = 0.12f;
    [Tooltip("Más lejos que esto (m) no se ve.")]
    public float distanciaMaxima = 40f;
    [Tooltip("De lejos crece un poco para que se siga leyendo (máximo, en veces).")]
    [Range(1f, 4f)] public float crecimientoLejos = 2f;

    private Func<Transform> antena;
    private Func<string> texto;
    private TextMeshPro etiqueta;
    private Renderer[] renders;
    private Transform antenaCacheada;
    private string ultimoTexto;
    private static Material materialContorno;

    /// <summary>Pone (o reutiliza) la etiqueta de una construcción. 'antena' y 'texto' se consultan cada frame.</summary>
    public static EtiquetaAntena Poner(Component construccion, Func<Transform> antena, Func<string> texto)
    {
        EtiquetaAntena e = construccion.GetComponent<EtiquetaAntena>();
        if (e == null) e = construccion.gameObject.AddComponent<EtiquetaAntena>();
        e.antena = antena;
        e.texto = texto;
        return e;
    }

    /// <summary>
    /// Texto estándar: nombre grande, la acción debajo (color de acento) y, si se puede comprar, una línea dorada
    /// con el icono de moneda, lo que falta y cómo se paga ("LANZA MONEDAS"). Sin eso no se sabía que se compraban.
    /// </summary>
    public static string Formatear(string nombre, bool construida, bool maximo, int nivelSiguiente, int monedasRestantes = -1)
    {
        string accion = !construida ? "CONSTRUIR" : maximo ? "NIVEL MAX" : "MEJORA NIVEL " + nivelSiguiente;
        return Componer(nombre, accion, maximo, monedasRestantes);
    }

    /// <summary>Igual que Formatear, con la segunda línea escrita a mano.</summary>
    public static string Componer(string nombre, string accion, bool maximo, int monedasRestantes)
    {
        TemaUINeon tema = TemaUINeon.Actual;
        string acento = tema != null ? ColorUtility.ToHtmlStringRGB(maximo ? tema.colorNeonMedio : tema.colorNeonAlto) : "E99DFD";
        string n = SinTildes.Quitar((nombre ?? "").ToUpperInvariant());
        string texto = n + "\n<size=55%><color=#" + acento + ">" + accion + "</color></size>";
        if (!maximo && monedasRestantes > 0)
            texto += "\n<size=60%><color=#" + ColorUtility.ToHtmlStringRGB(ColorMoneda) + "><space=" + HuecoIcono + "em>" +
                     monedasRestantes + "  LANZA MONEDAS</color></size>";
        return texto;
    }

    /// <summary>El mismo dorado que el contador de monedas del HUD.</summary>
    public static readonly Color ColorMoneda = new Color(1f, 0.78f, 0.16f, 1f);
    private const float HuecoIcono = 1.3f; // espacio reservado (em) delante del número para el icono

    private void LateUpdate()
    {
        Transform a = antena != null ? antena() : null;
        Camera cam = Camera.main;
        if (!mostrar || a == null || !a.gameObject.activeInHierarchy || cam == null || texto == null)
        {
            Ocultar();
            return;
        }

        if (a != antenaCacheada || renders == null)
        {
            antenaCacheada = a;
            renders = a.GetComponentsInChildren<Renderer>();
        }

        // Caja de la antena (cambia de tamaño al esconderse y renacer).
        bool hay = false;
        Bounds b = new Bounds(a.position, Vector3.zero);
        foreach (Renderer r in renders)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
            if (etiqueta != null && r.transform == etiqueta.transform) continue;
            if (!hay) { b = r.bounds; hay = true; }
            else b.Encapsulate(r.bounds);
        }
        float alto = b.size.y;
        if (!hay || alto < 0.05f)
        {
            Ocultar();
            return;
        }

        Vector3 pos = new Vector3(b.center.x, b.max.y + alto * separacion, b.center.z);
        float distancia = Vector3.Distance(cam.transform.position, pos);
        if (distancia > distanciaMaxima)
        {
            Ocultar();
            return;
        }

        Asegurar();
        if (!etiqueta.gameObject.activeSelf) etiqueta.gameObject.SetActive(true);

        string t = texto();
        if (t != ultimoTexto) { ultimoTexto = t; etiqueta.text = t; ColocarIconoMoneda(); }

        // Mira al jugador (solo gira en horizontal, como un cartel) y crece algo de lejos.
        Vector3 hacia = pos - cam.transform.position;
        hacia.y = 0f;
        if (hacia.sqrMagnitude > 0.0001f) etiqueta.transform.rotation = Quaternion.LookRotation(hacia, Vector3.up);
        float lejos = Mathf.Clamp(distancia / Mathf.Max(0.5f, alto * 4f), 1f, crecimientoLejos);
        etiqueta.transform.position = pos;
        etiqueta.transform.localScale = Vector3.one * alto * tamano * lejos;
    }

    private void Asegurar()
    {
        if (etiqueta != null) return;

        // Sin padre: así la escala del edificio no deforma el texto (se destruye con el edificio en OnDestroy).
        GameObject go = new GameObject("EtiquetaAntena " + name);
        etiqueta = go.AddComponent<TextMeshPro>();
        etiqueta.alignment = TextAlignmentOptions.Bottom; // crece hacia arriba desde la punta de la antena
        etiqueta.rectTransform.pivot = new Vector2(0.5f, 0f);
        etiqueta.rectTransform.sizeDelta = new Vector2(20f, 3f);
        etiqueta.fontSize = 10f;
        etiqueta.textWrappingMode = TextWrappingModes.NoWrap;
        etiqueta.overflowMode = TextOverflowModes.Overflow;
        etiqueta.lineSpacing = -10f;
        etiqueta.characterSpacing = 4f;
        etiqueta.fontStyle = FontStyles.Bold;

        TemaUINeon tema = TemaUINeon.Actual;
        etiqueta.color = tema != null ? tema.colorNeon : Color.white;
        if (tema != null && tema.fuenteTMP != null) etiqueta.font = tema.fuenteTMP;

        // Contorno oscuro (como las placas del tema) para que se lea sobre el cielo y las rocas.
        if (materialContorno == null)
        {
            Material baseMat = etiqueta.font != null ? etiqueta.font.material : etiqueta.fontSharedMaterial;
            if (baseMat != null)
            {
                materialContorno = new Material(baseMat) { name = "EtiquetaAntena (contorno)" };
                materialContorno.EnableKeyword(ShaderUtilities.Keyword_Outline);
                materialContorno.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                materialContorno.SetColor(ShaderUtilities.ID_OutlineColor,
                    tema != null ? new Color(tema.colorPlaca.r, tema.colorPlaca.g, tema.colorPlaca.b, 1f) : Color.black);
                materialContorno.SetFloat(ShaderUtilities.ID_FaceDilate, 0.1f);
            }
        }
        if (materialContorno != null) etiqueta.fontSharedMaterial = materialContorno;
    }

    // ---------------------------------------------------------------- Icono de moneda

    private Transform iconoMoneda;
    private static Material materialMoneda;

    // El icono va en el hueco reservado delante del número de la línea de las monedas (la tercera).
    private void ColocarIconoMoneda()
    {
        etiqueta.ForceMeshUpdate();
        TMP_TextInfo info = etiqueta.textInfo;
        bool hayLinea = info.lineCount >= 3;
        if (!hayLinea)
        {
            if (iconoMoneda != null) iconoMoneda.gameObject.SetActive(false);
            return;
        }

        TMP_LineInfo linea = info.lineInfo[2];
        int primero = -1;
        for (int i = linea.firstCharacterIndex; i <= linea.lastCharacterIndex && i < info.characterCount; i++)
            if (info.characterInfo[i].isVisible) { primero = i; break; }
        if (primero < 0) return;

        if (iconoMoneda == null) iconoMoneda = CrearIconoMoneda();
        if (iconoMoneda == null) return;
        iconoMoneda.gameObject.SetActive(true);

        TMP_CharacterInfo c = info.characterInfo[primero];
        float alto = (c.ascender - c.descender) * 1.05f;
        float centroY = (c.ascender + c.descender) * 0.5f;
        float x = c.bottomLeft.x - alto * 0.65f;
        iconoMoneda.localPosition = new Vector3(x, centroY, -0.01f);
        iconoMoneda.localRotation = Quaternion.identity;
        iconoMoneda.localScale = new Vector3(alto, alto, 1f);
    }

    private Transform CrearIconoMoneda()
    {
        Material m = MaterialMoneda();
        if (m == null) return null;

        GameObject go = new GameObject("IconoMoneda");
        go.transform.SetParent(etiqueta.transform, false);
        Mesh malla = new Mesh { name = "QuadMoneda" };
        malla.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        malla.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        // Se ve desde el lado de la cámara (la etiqueta mira en su misma dirección).
        malla.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        malla.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    private static Material MaterialMoneda()
    {
        if (materialMoneda != null) return materialMoneda;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        bool urp = shader != null;
        if (!urp) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        Texture2D tex = TexturaMoneda();
        materialMoneda = new Material(shader) { name = "EtiquetaAntena_Moneda", mainTexture = tex };
        if (urp)
        {
            materialMoneda.SetTexture("_BaseMap", tex);
            materialMoneda.SetColor("_BaseColor", Color.white);
            materialMoneda.SetFloat("_Surface", 1f);
            materialMoneda.SetFloat("_Blend", 0f);
            materialMoneda.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            materialMoneda.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            materialMoneda.SetFloat("_ZWrite", 0f);
            materialMoneda.SetFloat("_Cull", 0f);
            materialMoneda.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            materialMoneda.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
        }
        return materialMoneda;
    }

    // Moneda dorada plana, como el icono del HUD: borde oscuro, canto claro, anillo interior y un brillo.
    private static Texture2D TexturaMoneda()
    {
        const int lado = 64;
        Texture2D tex = new Texture2D(lado, lado, TextureFormat.RGBA32, false)
        {
            name = "IconoMoneda", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        Color oro = ColorMoneda;
        Color oscuro = new Color(0.25f, 0.13f, 0.02f, 1f);
        Color claro = new Color(1f, 0.95f, 0.65f, 1f);
        Color[] px = new Color[lado * lado];
        for (int y = 0; y < lado; y++)
            for (int x = 0; x < lado; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - lado * 0.5f, y + 0.5f - lado * 0.5f) / (lado * 0.5f);
                float d = p.magnitude;
                Color c;
                if (d > 1f) c = Color.clear;
                else if (d > 0.86f) c = oscuro;                                  // contorno
                else if (d > 0.74f) c = Color.Lerp(oro, claro, 0.35f);           // canto
                else if (d > 0.62f) c = oro * 0.82f;                             // surco
                else if (d > 0.52f) c = Color.Lerp(oro, claro, 0.25f);           // anillo interior
                else c = oro;
                // Brillo arriba a la izquierda.
                float brillo = Mathf.Clamp01(1f - Vector2.Distance(p, new Vector2(-0.35f, 0.35f)) / 0.3f);
                if (d <= 0.86f) c = Color.Lerp(c, Color.white, brillo * 0.6f);
                c.a = d > 1f ? 0f : Mathf.Clamp01((1f - d) * lado * 0.5f); // borde suave
                px[y * lado + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }

    private void Ocultar()
    {
        if (etiqueta != null && etiqueta.gameObject.activeSelf) etiqueta.gameObject.SetActive(false);
    }

    private void OnDisable() => Ocultar();

    private void OnDestroy()
    {
        if (etiqueta != null) Destroy(etiqueta.gameObject);
    }
}
