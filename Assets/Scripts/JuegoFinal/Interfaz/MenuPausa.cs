using PiedrasIncr.Options;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pausa del juego final (Esc): seguir, opciones, guardar y salir. Se crea sola; en la demo no hace nada.
/// Va antes que todos los demás scripts: con la pausa abierta borra el teclado y el ratón de cada frame, así ningún
/// arma, patada o palanca reacciona al clic de un botón y no hay que avisar a cada una.
/// </summary>
[DefaultExecutionOrder(-10000)]
public class MenuPausa : MonoBehaviour
{
    private const string EscenaMenu = "MenuPrincipal";

    private bool abierta;
    private bool falloAlGuardar;
    private PiedrasOptionsMenu opciones;
    private GUIStyle estilo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        GameObject go = new GameObject("Menú de pausa (Esc)");
        DontDestroyOnLoad(go);
        go.AddComponent<MenuPausa>();
    }

    private void OnEnable() { SceneManager.sceneLoaded += AlCargarEscena; }
    private void OnDisable() { SceneManager.sceneLoaded -= AlCargarEscena; }

    // Si algo cambia de escena con la pausa puesta (cargar partida), no se queda abierta.
    private void AlCargarEscena(Scene escena, LoadSceneMode modo) { if (modo == LoadSceneMode.Single) Seguir(); }

    private bool EnOpciones => opciones != null && opciones.IsOpen;

    private void Update()
    {
        bool escape = Input.GetKeyDown(KeyCode.Escape);
        if (!abierta)
        {
            if (escape && SePuedeAbrir()) Abrir();
            return;
        }
        if (EnOpciones) return; // las opciones necesitan el ratón y cierran ellas con Esc

        if (escape)
        {
            if (falloAlGuardar) falloAlGuardar = false;
            else Seguir();
        }
        Input.ResetInputAxes();
    }

    // Con otro menú delante, Esc es para cerrar ese menú.
    private bool SePuedeAbrir()
    {
        if (!JuegoFinal.Activo || SceneManager.GetActiveScene().name == EscenaMenu) return false;
        if (opciones == null) opciones = FindAnyObjectByType<PiedrasOptionsMenu>();
        return !EnOpciones && !MenuTienda.HayMenuAbierto && Time.timeScale > 0f;
    }

    private void Abrir()
    {
        abierta = true;
        falloAlGuardar = false;
        MenuTienda.Abrir();
        Input.ResetInputAxes();
    }

    private void Seguir()
    {
        if (!abierta) return;
        abierta = false;
        MenuTienda.Cerrar();
        Input.ResetInputAxes(); // el clic en "Seguir" no dispara
    }

    private void GuardarYSalir()
    {
        GuardadoPartidaJuego guardado = FindAnyObjectByType<GuardadoPartidaJuego>();
        if (guardado != null && guardado.GuardarAhora()) Salir();
        else falloAlGuardar = true;
    }

    private void Salir()
    {
        Seguir();
        SceneManager.LoadScene(EscenaMenu);
    }

    // ---------------------------------------------------------------- Dibujo

    private void OnGUI()
    {
        if (!abierta || EnOpciones) return;
        GUI.depth = -1000;
        float e = Screen.height / 1080f;

        TemaUINeon tema = TemaUINeon.Actual;
        Font fuente = TemaUINeon.FuenteHUD();
        if (estilo == null || estilo.font != fuente)
        {
            estilo = new GUIStyle { font = fuente, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            estilo.normal.textColor = Color.white;
        }

        Rect panel = new Rect((Screen.width - 520f * e) * 0.5f, (Screen.height - 440f * e) * 0.5f, 520f * e, 440f * e);
        if (Event.current.type == EventType.Repaint)
        {
            EstiloNeonIMGUI.Rectangulo(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f), 0f);
            EstiloNeonIMGUI.Rectangulo(panel, tema.colorPlaca, 6f * e);
            EstiloNeonIMGUI.BordeNeon(panel, EstiloNeonIMGUI.ConAlfa(tema.colorNeon, 0.75f), e, 6f * e);
            EstiloNeonIMGUI.EsquinasHUD(panel, tema.colorNeonAlto, e);
            Texto(new Rect(panel.x, panel.y + 30f * e, panel.width, 60f * e), Idioma.T(falloAlGuardar ? "NO SE HA GUARDADO" : "PAUSA"), (falloAlGuardar ? 34f : 48f) * e, tema.colorNeonAlto);
            if (falloAlGuardar)
                Texto(new Rect(panel.x, panel.y + 100f * e, panel.width, 60f * e), Idioma.T("Si sales ahora pierdes lo que has\nhecho desde el último guardado."), 20f * e, tema.colorNeon);
        }

        if (falloAlGuardar)
        {
            if (Boton(panel, 1, "VOLVER", tema.colorNeonAlto, e)) falloAlGuardar = false;
            if (Boton(panel, 2, "SALIR SIN GUARDAR", tema.colorNeon, e)) Salir();
            return;
        }
        if (Boton(panel, 0, "SEGUIR", tema.colorNeonAlto, e)) Seguir();
        if (opciones != null && Boton(panel, 1, "OPCIONES", tema.colorNeon, e)) opciones.Open();
        if (Boton(panel, 2, "GUARDAR Y SALIR", tema.colorNeon, e)) GuardarYSalir();
    }

    private bool Boton(Rect panel, int fila, string texto, Color color, float e)
    {
        Rect r = new Rect(panel.x + 60f * e, panel.y + (125f + 95f * fila) * e, panel.width - 120f * e, 72f * e);
        bool encima = r.Contains(Event.current.mousePosition);
        if (Event.current.type == EventType.Repaint)
        {
            EstiloNeonIMGUI.Rectangulo(r, EstiloNeonIMGUI.ConAlfa(color, encima ? 0.28f : 0.07f), 4f * e);
            EstiloNeonIMGUI.BordeNeon(r, EstiloNeonIMGUI.ConAlfa(color, encima ? 1f : 0.65f), e, 4f * e);
            Texto(r, Idioma.T(texto), 26f * e, color);
        }
        if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !encima) return false;
        Event.current.Use();
        return true;
    }

    private void Texto(Rect r, string texto, float tamano, Color color) =>
        EstiloNeonIMGUI.TextoNeon(estilo, r, texto, tamano, TextAnchor.MiddleCenter, color, 0.5f);
}
