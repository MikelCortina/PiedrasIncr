using UnityEngine;

/// <summary>
/// Marca en pantalla una piedra concreta con un icono de piedra y la distancia (estilo neón del HUD).
/// Va aparte del rombo del tutorial: se ve aunque el tutorial esté señalando otra cosa.
/// Si la piedra no se ve, el icono se queda en el borde de la pantalla con una flecha hacia ella.
/// Lo usa HitosIntermedio: se pone en cada piedra que se cae al vacío hasta que alguien la recoge.
/// </summary>
public class MarcadorPiedraCaida : MonoBehaviour
{
    [Tooltip("Tamaño del icono (a 1080p).")]
    public float tamanoIcono = 34f;
    [Tooltip("Separación del icono con el borde cuando la piedra está fuera de pantalla (a 1080p).")]
    public float margenBorde = 70f;
    [Tooltip("Altura sobre la piedra a la que se dibuja el icono.")]
    public float alturaSobrePiedra = 1.2f;
    [Tooltip("Más cerca que esto (metros) el icono se oculta: ya la tienes delante.")]
    public float distanciaOcultar = 2.5f;
    [Tooltip("Segundos de juego que se ve el icono tras caerse la piedra (0 = hasta que se recoja). " +
             "Con el juego en pausa no cuenta.")]
    [Min(0f)] public float duracion = 15f;
    [Tooltip("Segundos del fundido al desaparecer.")]
    [Min(0.01f)] public float duracionFundidoSalida = 0.5f;

    private Transform objetivo;
    private float desde;
    private float desdeJuego;
    private GUIStyle estiloTexto;
    private static Texture2D iconoPiedra;

    public Transform Objetivo => objetivo;

    public void Marcar(Transform piedra)
    {
        objetivo = piedra;
        desde = Time.unscaledTime;
        desdeJuego = Time.time;
        enabled = piedra != null;
    }

    public void Quitar()
    {
        objetivo = null;
        enabled = false;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || objetivo == null) return;
        if (!objetivo.gameObject.activeInHierarchy) return;

        // Pasado su tiempo se apaga (un fundido corto al final).
        float salida = 1f;
        if (duracion > 0f)
        {
            float restante = duracion - (Time.time - desdeJuego);
            if (restante <= 0f) { enabled = false; return; }
            salida = Mathf.Clamp01(restante / duracionFundidoSalida);
        }
        Camera cam = Camera.main;
        if (cam == null) return;

        float distancia = Vector3.Distance(cam.transform.position, objetivo.position);
        if (distancia < distanciaOcultar) return;

        TemaUINeon tema = TemaUINeon.Actual;
        float e = Screen.height / 1080f;
        float a = Mathf.Clamp01((Time.unscaledTime - desde) / 0.3f) * salida;
        if (iconoPiedra == null) iconoPiedra = CrearIcono(tema);

        Vector3 punto = objetivo.position + Vector3.up * alturaSobrePiedra;
        Vector3 p = cam.WorldToScreenPoint(punto);
        float margen = margenBorde * e;
        bool enPantalla = p.z > 0f && p.x >= margen && p.x <= Screen.width - margen &&
                          p.y >= margen && p.y <= Screen.height - margen;

        Vector2 mitad = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 centro;
        Vector2 direccion = Vector2.zero;
        if (enPantalla)
        {
            centro = new Vector2(p.x, Screen.height - p.y);
        }
        else
        {
            // Delante: dirección en pantalla. Detrás: la del espacio de la cámara (la proyección sale invertida).
            Vector2 d;
            if (p.z > 0f) d = new Vector2(p.x, Screen.height - p.y) - mitad;
            else
            {
                Vector3 local = cam.transform.InverseTransformPoint(punto);
                d = new Vector2(local.x, -local.y);
                if (d.sqrMagnitude < 0.0001f) d = Vector2.up;
            }
            direccion = d.normalized;
            float limiteX = Mathf.Max(1f, mitad.x - margen);
            float limiteY = Mathf.Max(1f, mitad.y - margen);
            float t = Mathf.Min(limiteX / Mathf.Max(Mathf.Abs(direccion.x), 0.0001f),
                                limiteY / Mathf.Max(Mathf.Abs(direccion.y), 0.0001f));
            centro = mitad + direccion * t;
        }

        // Icono de piedra que late un poco, con un halo detrás para que destaque sobre cualquier fondo.
        float lado = tamanoIcono * e * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.08f);
        Rect halo = new Rect(centro.x - lado * 0.75f, centro.y - lado * 0.75f, lado * 1.5f, lado * 1.5f);
        EstiloNeonIMGUI.Rectangulo(halo, EstiloNeonIMGUI.ConAlfa(tema.colorPlaca, tema.colorPlaca.a * 0.75f * a), lado * 0.75f);
        EstiloNeonIMGUI.BordeNeon(halo, EstiloNeonIMGUI.ConAlfa(tema.colorNeonAlto, 0.8f * a), e, lado * 0.75f);

        Color previo = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, a);
        GUI.DrawTexture(new Rect(centro.x - lado * 0.5f, centro.y - lado * 0.5f, lado, lado), iconoPiedra, ScaleMode.ScaleToFit, true);
        GUI.color = previo;

        if (estiloTexto == null || estiloTexto.font != TemaUINeon.FuenteHUD())
        {
            estiloTexto = new GUIStyle { font = TemaUINeon.FuenteHUD(), clipping = TextClipping.Overflow };
            estiloTexto.normal.textColor = Color.white;
        }

        string texto = "PIEDRA  " + Mathf.RoundToInt(distancia) + " M";
        Rect etiqueta;
        if (enPantalla)
        {
            etiqueta = new Rect(centro.x - 80f * e, centro.y + lado * 0.85f, 160f * e, 20f * e);
        }
        else
        {
            DibujarFlecha(centro + direccion * (lado * 1.05f), direccion, lado * 0.45f, 2.5f * e,
                          EstiloNeonIMGUI.ConAlfa(tema.colorNeonAlto, a));
            Vector2 pos = centro - direccion * (lado * 1.3f + 14f * e);
            etiqueta = new Rect(pos.x - 80f * e, pos.y - 10f * e, 160f * e, 20f * e);
        }
        EstiloNeonIMGUI.TextoNeon(estiloTexto, etiqueta, texto, 15f * e,
            enPantalla ? TextAnchor.UpperCenter : TextAnchor.MiddleCenter, EstiloNeonIMGUI.ConAlfa(tema.colorNeon, a), 0.5f);
    }

    // Flecha ">" con la punta en 'punta', apuntando en 'direccion' (coordenadas de GUI).
    private static void DibujarFlecha(Vector2 punta, Vector2 direccion, float largo, float grosor, Color color)
    {
        float angulo = Mathf.Atan2(direccion.y, direccion.x) * Mathf.Rad2Deg;
        Matrix4x4 matriz = GUI.matrix;
        Rect brazo = new Rect(punta.x - largo, punta.y - grosor * 0.5f, largo, grosor);
        foreach (float abertura in new[] { 40f, -40f })
        {
            GUI.matrix = matriz;
            GUIUtility.RotateAroundPivot(angulo + abertura, punta);
            EstiloNeonIMGUI.Rectangulo(brazo, color, grosor * 0.5f);
        }
        GUI.matrix = matriz;
    }

    // Piedra dibujada a mano: un contorno irregular con borde de neón, relleno gris violáceo
    // con la parte de arriba más clara (luz) y una arista que la cruza.
    private static Texture2D CrearIcono(TemaUINeon tema)
    {
        const int tam = 96;
        // Radio del contorno en 9 direcciones: siempre la misma forma de piedra.
        float[] radios = { 0.86f, 0.74f, 0.9f, 0.8f, 0.68f, 0.84f, 0.92f, 0.72f, 0.82f };
        Color borde = tema.colorNeonAlto;
        Color oscuro = new Color(0.27f, 0.25f, 0.34f, 1f);
        Color claro = new Color(0.62f, 0.6f, 0.72f, 1f);
        const float grosorBorde = 0.09f;

        Texture2D tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < tam; y++)
        {
            for (int x = 0; x < tam; x++)
            {
                float dx = (x + 0.5f) / tam * 2f - 1f;
                float dy = (y + 0.5f) / tam * 2f - 1f;
                dy *= 1.18f; // un poco achatada, como una piedra apoyada
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float radio = RadioEn(radios, ang);

                Color c = Color.clear;
                if (dist <= radio)
                {
                    // Luz desde arriba a la izquierda (en la textura la Y crece hacia arriba).
                    float luz = Mathf.Clamp01(0.5f + (dy * 0.6f - dx * 0.3f));
                    c = Color.Lerp(oscuro, claro, luz);
                    // Arista diagonal que separa dos caras.
                    float arista = Mathf.Abs(dy - (dx * 0.55f + 0.1f));
                    if (arista < 0.035f && dist < radio - grosorBorde) c = Color.Lerp(c, claro * 1.15f, 0.7f);
                    if (dist > radio - grosorBorde) c = borde;
                    // Suavizado del contorno.
                    c.a = Mathf.Clamp01((radio - dist) * tam * 0.5f);
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        return tex;
    }

    private static float RadioEn(float[] radios, float angulo)
    {
        float t = (angulo / (Mathf.PI * 2f) + 1f) % 1f * radios.Length;
        int i = Mathf.FloorToInt(t) % radios.Length;
        int j = (i + 1) % radios.Length;
        return Mathf.Lerp(radios[i], radios[j], Mathf.SmoothStep(0f, 1f, t - Mathf.Floor(t)));
    }
}
