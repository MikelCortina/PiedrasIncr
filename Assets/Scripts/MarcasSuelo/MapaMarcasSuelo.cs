using System.Collections.Generic;
using UnityEngine;

/// <summary>Canal del mapa de marcas: cada uno se pinta y se recupera por separado.</summary>
public enum CanalMarcaSuelo
{
    Caminos = 0, // R: desgaste por pisadas (jugador, bots)
    Surcos = 1   // G: marcas finas de piedras que ruedan o se arrastran
}

/// <summary>
/// Mapa de marcas del suelo visto desde arriba (una textura que cubre la zona de juego).
/// Solo sabe pintar trazos, recuperarse con el tiempo y copiarse/leerse para el guardado.
/// No sabe quién pisa (EmisorMarcaSuelo) ni cómo se dibuja en el suelo (CapaMarcasSuelo).
/// </summary>
[DefaultExecutionOrder(-50)]
public class MapaMarcasSuelo : MonoBehaviour
{
    public static MapaMarcasSuelo Instancia { get; private set; }

    [Header("Zona cubierta (vista desde arriba)")]
    [Tooltip("Esquina mínima de la zona, en X/Z del mundo.")]
    public Vector2 esquinaMinima = new Vector2(-100f, -100f);
    [Tooltip("Tamaño de la zona en metros (X, Z). Usa 'Ajustar zona al suelo' en el menú del componente.")]
    public Vector2 tamano = new Vector2(200f, 200f);
    [Tooltip("Píxeles del lado mayor del mapa. Más = marcas más definidas, más memoria.")]
    [Range(128, 4096)] public int resolucion = 1024;

    [Header("Recuperación del suelo")]
    [Tooltip("Segundos para que un camino pierda la mitad de su desgaste si nadie lo pisa (0 = nunca se recupera).")]
    [Min(0f)] public float vidaMediaCaminos = 300f;
    [Tooltip("Segundos para que un surco de piedra pierda la mitad de su marca (0 = nunca se recupera).")]
    [Min(0f)] public float vidaMediaSurcos = 120f;
    [Tooltip("Cada cuántos segundos se aplica la recuperación (valores muy bajos pierden precisión).")]
    [Min(0.1f)] public float intervaloRecuperacion = 1f;

    [Header("Recursos")]
    [Tooltip("Hidden/PiedrasIncr/PincelMarcasSuelo")]
    public Shader shaderPincel;

    public RenderTexture Textura => textura;
    public bool Listo => textura != null;

    private struct Trazo
    {
        public Vector2 desde;
        public Vector2 hasta;
        public float radio;
        public float intensidad;
        public float dureza;
        public CanalMarcaSuelo canal;
    }

    private static readonly int IdTextura = Shader.PropertyToID("_MarcasSueloTex");
    private static readonly int IdArea = Shader.PropertyToID("_MarcasSueloArea");
    private static readonly int IdFactor = Shader.PropertyToID("_FactorRecuperacion");
    private static readonly Color ColorCaminos = new Color(1f, 0f, 0f, 0f);
    private static readonly Color ColorSurcos = new Color(0f, 1f, 0f, 0f);

    private readonly List<Trazo> pendientes = new List<Trazo>();
    private RenderTexture textura;
    private Material pincel;
    private float recuperacionAcumulada;

    void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Debug.LogWarning("[MARCAS SUELO] Hay más de un MapaMarcasSuelo; se desactiva el duplicado.", this);
            enabled = false;
            return;
        }

        Instancia = this;
        Crear();
    }

    void OnDestroy()
    {
        if (Instancia == this)
            Instancia = null;

        if (textura != null)
        {
            textura.Release();
            Destroy(textura);
        }

        if (pincel != null)
            Destroy(pincel);
    }

    void LateUpdate()
    {
        if (!Listo)
            return;

        DibujarPendientes();
        AplicarRecuperacion();
    }

    // =====================================
    // API
    // =====================================

    /// <summary>Pinta un trazo con forma de cápsula entre dos puntos del mundo (solo cuenta X/Z).</summary>
    public void PintarTrazo(Vector3 desde, Vector3 hasta, float radio, float intensidad, float dureza, CanalMarcaSuelo canal)
    {
        if (!Listo || !enabled || radio <= 0f || intensidad <= 0f)
            return;

        pendientes.Add(new Trazo
        {
            desde = new Vector2(desde.x, desde.z),
            hasta = new Vector2(hasta.x, hasta.z),
            radio = radio,
            intensidad = Mathf.Clamp01(intensidad),
            dureza = Mathf.Clamp01(dureza),
            canal = canal
        });
    }

    /// <summary>Deja el suelo como nuevo.</summary>
    public void Borrar()
    {
        if (!Listo)
            return;

        pendientes.Clear();
        RenderTexture previo = RenderTexture.active;
        RenderTexture.active = textura;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previo;
    }

    /// <summary>Sustituye el mapa por una imagen (se reescala si su tamaño no coincide).</summary>
    public void CopiarDesde(Texture origen)
    {
        if (!Listo || origen == null)
            return;

        pendientes.Clear();
        Graphics.Blit(origen, textura);
    }

    /// <summary>Copia el mapa a una textura de 8 bits lista para EncodeToPNG. Quien la pide la destruye.</summary>
    public Texture2D LeerComoTextura8Bits()
    {
        if (!Listo)
            return null;

        DibujarPendientes();

        int ancho = textura.width;
        int alto = textura.height;
        RenderTexture temporal = RenderTexture.GetTemporary(ancho, alto, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(textura, temporal);

        RenderTexture previo = RenderTexture.active;
        RenderTexture.active = temporal;
        var lectura = new Texture2D(ancho, alto, TextureFormat.RGB24, false, true);
        lectura.ReadPixels(new Rect(0, 0, ancho, alto), 0, 0);
        lectura.Apply(false);
        RenderTexture.active = previo;
        RenderTexture.ReleaseTemporary(temporal);

        return lectura;
    }

    /// <summary>Encaja la zona sobre unos límites del mundo, con un margen en metros.</summary>
    public void AjustarArea(Bounds limites, float margen)
    {
        esquinaMinima = new Vector2(limites.min.x - margen, limites.min.z - margen);
        tamano = new Vector2(limites.size.x + margen * 2f, limites.size.z + margen * 2f);
    }

    // =====================================
    // INTERNO
    // =====================================

    private void Crear()
    {
        if (shaderPincel == null)
            shaderPincel = Shader.Find("Hidden/PiedrasIncr/PincelMarcasSuelo");

        if (shaderPincel == null || tamano.x <= 0.01f || tamano.y <= 0.01f)
        {
            Debug.LogError("[MARCAS SUELO] Falta el shader del pincel o la zona tiene tamaño cero. " +
                           "Usa PiedrasIncr > Marcas del suelo > Configurar en la escena abierta.", this);
            enabled = false;
            return;
        }

        pincel = new Material(shaderPincel) { hideFlags = HideFlags.HideAndDontSave };

        float ladoMayor = Mathf.Max(tamano.x, tamano.y);
        int ancho = Mathf.Max(16, Mathf.RoundToInt(resolucion * tamano.x / ladoMayor));
        int alto = Mathf.Max(16, Mathf.RoundToInt(resolucion * tamano.y / ladoMayor));

        // Media precisión: los sellos suaves y la recuperación lenta no se pierden por redondeo.
        RenderTextureFormat formato = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
            ? RenderTextureFormat.RGHalf
            : RenderTextureFormat.ARGBHalf;

        textura = new RenderTexture(ancho, alto, 0, formato, RenderTextureReadWrite.Linear)
        {
            name = "MapaMarcasSuelo",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false
        };
        textura.Create();
        Borrar();

        Shader.SetGlobalTexture(IdTextura, textura);
        Shader.SetGlobalVector(IdArea, new Vector4(esquinaMinima.x, esquinaMinima.y, 1f / tamano.x, 1f / tamano.y));
    }

    private void DibujarPendientes()
    {
        if (pendientes.Count == 0)
            return;

        RenderTexture previo = RenderTexture.active;
        RenderTexture.active = textura;
        GL.PushMatrix();
        GL.LoadOrtho();
        pincel.SetPass(0);
        GL.Begin(GL.QUADS);

        for (int i = 0; i < pendientes.Count; i++)
        {
            Trazo t = pendientes[i];
            GL.Color(t.canal == CanalMarcaSuelo.Caminos ? ColorCaminos : ColorSurcos);

            Vector2 min = Vector2.Min(t.desde, t.hasta) - Vector2.one * t.radio;
            Vector2 max = Vector2.Max(t.desde, t.hasta) + Vector2.one * t.radio;
            Vertice(min.x, min.y, t);
            Vertice(min.x, max.y, t);
            Vertice(max.x, max.y, t);
            Vertice(max.x, min.y, t);
        }

        GL.End();
        GL.PopMatrix();
        RenderTexture.active = previo;
        pendientes.Clear();
    }

    private void Vertice(float x, float z, in Trazo t)
    {
        GL.MultiTexCoord(0, new Vector3(x, z, t.intensidad));
        GL.MultiTexCoord(1, new Vector3(t.desde.x, t.desde.y, t.radio));
        GL.MultiTexCoord(2, new Vector3(t.hasta.x, t.hasta.y, t.dureza));
        GL.Vertex3((x - esquinaMinima.x) / tamano.x, (z - esquinaMinima.y) / tamano.y, 0f);
    }

    private void AplicarRecuperacion()
    {
        recuperacionAcumulada += Time.deltaTime;
        if (recuperacionAcumulada < intervaloRecuperacion)
            return;

        float segundos = recuperacionAcumulada;
        recuperacionAcumulada = 0f;

        float factorCaminos = FactorVidaMedia(vidaMediaCaminos, segundos);
        float factorSurcos = FactorVidaMedia(vidaMediaSurcos, segundos);
        if (factorCaminos >= 1f && factorSurcos >= 1f)
            return;

        pincel.SetVector(IdFactor, new Vector4(factorCaminos, factorSurcos, 1f, 1f));

        RenderTexture previo = RenderTexture.active;
        RenderTexture.active = textura;
        GL.PushMatrix();
        GL.LoadOrtho();
        pincel.SetPass(1);
        GL.Begin(GL.QUADS);
        GL.Vertex3(0f, 0f, 0f);
        GL.Vertex3(0f, 1f, 0f);
        GL.Vertex3(1f, 1f, 0f);
        GL.Vertex3(1f, 0f, 0f);
        GL.End();
        GL.PopMatrix();
        RenderTexture.active = previo;
    }

    private static float FactorVidaMedia(float vidaMedia, float segundos)
    {
        return vidaMedia <= 0f ? 1f : Mathf.Pow(0.5f, segundos / vidaMedia);
    }
}
