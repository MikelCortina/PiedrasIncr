using UnityEngine;

/// <summary>
/// Combustible del jetpack en el juego final: una barra bajo la mirilla que solo sale mientras se gasta o se recarga.
/// Provisional hasta el casco nuevo. La añade InventarioArmas.
/// </summary>
public class IndicadorJetpack : MonoBehaviour
{
    private const float SegundosApagarse = 0.4f;
    private static readonly Color Lleno = new Color(0.35f, 0.9f, 1f);
    private static readonly Color Poco = new Color(1f, 0.3f, 0.2f);

    private MovimientoPersonaje jugador;
    private float visible;
    private float avisoHasta;

    private bool TieneVuelo => jugador != null && jugador.CombustibleMaximo > 0f;

    private void Start() { jugador = FindAnyObjectByType<MovimientoPersonaje>(); }

    private void Update()
    {
        if (!TieneVuelo) { visible = 0f; return; }

        bool enUso = jugador.EstaPropulsandose || jugador.CombustibleActual < jugador.CombustibleMaximo - 0.01f;
        visible = enUso ? 1f : Mathf.MoveTowards(visible, 0f, Time.deltaTime / SegundosApagarse);

        // Sin combustible en el aire: que se note que la tecla sí funciona.
        if (Time.timeScale > 0f && !jugador.EnSuelo && !jugador.EstaLevitandoPorRescate &&
            jugador.CombustibleActual <= 0f && Input.GetKeyDown(jugador.teclaSalto))
        {
            avisoHasta = Time.time + 0.4f;
            SonidoProcedural.Reproducir(SonidoProcedural.ClicVacio(), 0.4f);
        }
    }

    private void OnGUI()
    {
        if (visible <= 0f || !TieneVuelo || ArmaBase.HayMenuAbierto || Event.current.type != EventType.Repaint) return;

        float e = Screen.height / 1080f;
        float parte = Mathf.Clamp01(jugador.CombustibleActual / jugador.CombustibleMaximo);
        bool aviso = Time.time < avisoHasta && Mathf.Repeat(Time.time * 10f, 1f) < 0.5f;

        // Debajo de la barra de calor o recarga del arma, para que no se tapen.
        Rect barra = new Rect(Screen.width * 0.5f - 60f * e, Screen.height * 0.5f + 48f * e, 120f * e, 8f * e);
        Color fondo = aviso ? Poco : Color.black;
        AimAssistVisual.Rectangulo(barra, EstiloNeonIMGUI.ConAlfa(fondo, (aviso ? 0.9f : 0.45f) * visible), 3f * e);
        if (parte <= 0f) return;
        barra.width *= parte;
        Color color = Color.Lerp(Poco, Lleno, Mathf.InverseLerp(0.15f, 0.45f, parte));
        AimAssistVisual.Rectangulo(barra, EstiloNeonIMGUI.ConAlfa(color, 0.95f * visible), 3f * e);
    }
}
