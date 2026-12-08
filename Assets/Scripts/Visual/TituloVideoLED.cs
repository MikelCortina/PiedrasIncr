using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// Reproduce el vídeo del título (WebM VP8 con transparencia) en la RawImage del Canvas.
// El vídeo va sin sonido: su pista (ruido de radio) se ignora y el audio de la intro lo pone
// CambioCamaraIntro con el AudioManager (Intro_Animacion), que empieza en cuanto este logo es visible.
[RequireComponent(typeof(RawImage))]
public class TituloVideoLED : MonoBehaviour
{
    [Tooltip("Vídeo del logo con canal alfa (WebM VP8)")]
    public VideoClip video;
    [Tooltip("Repite el vídeo mientras el título siga en pantalla")]
    public bool enBucle = true;

    private RawImage imagen;
    private VideoPlayer reproductor;

    /// <summary>True desde que el vídeo está en pantalla (primer fotograma listo).</summary>
    public bool Visible => imagen != null && imagen.enabled && imagen.texture != null;

    private void Awake()
    {
        imagen = GetComponent<RawImage>();

        // Sin textura la RawImage pintaría un recuadro blanco hasta que el vídeo esté listo.
        imagen.enabled = false;

        // Por si el objeto aún tiene la AudioSource que usaba antes el vídeo: que no suene nada.
        AudioSource fuenteAntigua = GetComponent<AudioSource>();
        if (fuenteAntigua != null)
        {
            fuenteAntigua.playOnAwake = false;
            fuenteAntigua.Stop();
        }

        reproductor = GetComponent<VideoPlayer>();
        if (reproductor == null)
            reproductor = gameObject.AddComponent<VideoPlayer>();

        reproductor.playOnAwake = false;
        reproductor.source = VideoSource.VideoClip;
        reproductor.clip = video;
        reproductor.isLooping = enBucle;
        reproductor.renderMode = VideoRenderMode.APIOnly;
        reproductor.audioOutputMode = VideoAudioOutputMode.None;
        reproductor.prepareCompleted += AlPrepararVideo;
    }

    private void OnEnable()
    {
        if (video == null)
        {
            Debug.LogWarning("TituloVideoLED: falta asignar el vídeo.", this);
            return;
        }

        reproductor.Prepare();
    }

    private void OnDestroy()
    {
        if (reproductor != null)
            reproductor.prepareCompleted -= AlPrepararVideo;
    }

    private void AlPrepararVideo(VideoPlayer preparado)
    {
        imagen.texture = preparado.texture;
        imagen.enabled = true;
        preparado.Play();
    }
}
