using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Menú del bot. Los textos, las opciones de las listas y los rangos de las barras
/// se cambian desde el Inspector (sección "TEXTOS Y ASPECTO DEL MENÚ") y se ven al
/// momento en la Scene/Game view, sin darle a Play.
/// </summary>
public class MenuBotUI : MonoBehaviour
{
    // =====================================================
    // TEXTO EDITABLE (texto + color y tamaño opcionales)
    // =====================================================

    [System.Serializable]
    public class TextoMenu
    {
        [Tooltip(
            "Lo que pone. Si aparece {valor}, ahí se escribe el número " +
            "o dato que cambia durante el juego."
        )]
        [TextArea(1, 3)]
        public string texto;

        [Tooltip("Marca la casilla para usar el color de abajo.")]
        public bool cambiarColor;

        public Color color = Color.white;

        [Tooltip("Tamaño de la letra. Déjalo en 0 para no tocarlo.")]
        [Min(0f)]
        public float tamanoLetra;

        public TextoMenu()
        {
        }

        public TextoMenu(string textoInicial)
        {
            texto = textoInicial;
        }

        public string Con(string valor)
        {
            return (texto ?? "").Replace("{valor}", valor);
        }
    }


    // =====================================================
    // PANEL
    // =====================================================

    [Header("Panel")]
    public GameObject panel;


    // =====================================================
    // INFORMACIÓN
    // =====================================================

    [Header("Información")]

    public TMP_Text textoNombre;

    public TMP_Text textoEstado;


    // =====================================================
    // ESTADÍSTICAS
    // =====================================================

    [Header("Estadísticas")]

    public TMP_Text textoPiedrasRecogidas;

    public TMP_Text textoEntregasAgujero;

    public TMP_Text textoPiedrasProcesadas;

    public TMP_Text textoPurezaMedia;

    public TMP_Text textoTiempoTrabajando;


    // =====================================================
    // BOTONES
    // =====================================================

    [Header("Botones")]

    public Button botonTrabajar;

    public Button botonPausa;

    public Button botonParking;

    public Button botonCerrar;


    // =====================================================
    // VELOCIDAD
    // =====================================================

    [Header("Velocidad")]

    public Slider sliderVelocidad;

    public TMP_Text textoVelocidad;


    // =====================================================
    // CONTROL DEL JUGADOR
    // =====================================================

    [Header("Control del jugador")]

    [Tooltip(
        "Arrastra aquí el script del jugador que controla " +
        "la cámara/mirada con el ratón."
    )]
    public MonoBehaviour controladorMiradaJugador;


    // =====================================================
    // MOVIMIENTO DE PIEDRAS
    // =====================================================

    [Header("Movimiento de piedras")]

    public Toggle toggleIgnorarMovimiento;


    [Tooltip("Texto que aparece al lado del Toggle.")]
    public TMP_Text textoToggleIgnorar;


    // =====================================================
    // PRIORIDAD
    // =====================================================

    [Header("Prioridad de recogida")]

    public TMP_Dropdown dropdownPrioridad;


    // =====================================================
    // PUREZA
    // =====================================================

    [Header("Filtro de Pureza")]

    public Slider sliderPurezaMin;

    public TMP_Text textoPurezaMin;


    public Slider sliderPurezaMax;

    public TMP_Text textoPurezaMax;


    // =====================================================
    // DESTINO
    // =====================================================

    [Header("Destino de la piedra")]

    public TMP_Dropdown dropdownDestino;


    [Tooltip(
        "En modo Automático, las piedras con esta pureza " +
        "o superior irán directamente al agujero."
    )]
    public Slider sliderPurezaAgujero;


    public TMP_Text textoPurezaAgujero;


    // =====================================================
    // TEXTOS Y ASPECTO DEL MENÚ (EDITABLES)
    // =====================================================

    [Header("═══ TEXTOS Y ASPECTO DEL MENÚ ═══")]

    [Header("Textos de los botones")]

    [Tooltip("Texto del botón que pone al bot a trabajar.")]
    public TextoMenu textoBotonTrabajar =
        new TextoMenu("TRABAJAR");

    [Tooltip("Texto del botón que pausa al bot.")]
    public TextoMenu textoBotonPausa =
        new TextoMenu("PAUSA");

    [Tooltip("Texto del botón que manda al bot al parking.")]
    public TextoMenu textoBotonParking =
        new TextoMenu("VOLVER AL PARKING");

    [Tooltip("Texto del botón que cierra el menú.")]
    public TextoMenu textoBotonCerrar =
        new TextoMenu("CERRAR");


    [Header("Casilla de piedras en movimiento")]

    [Tooltip("Texto al lado de la casilla.")]
    public TextoMenu textoCasillaIgnorar =
        new TextoMenu("Ignorar piedras en movimiento");


    [Header("Estado del bot")]

    [Tooltip("Línea del estado. {valor} = el modo actual.")]
    public TextoMenu plantillaEstado =
        new TextoMenu("Modo: {valor}");

    [Tooltip("Cómo se llama el modo Trabajar.")]
    public string nombreModoTrabajando = "Trabajando";

    [Tooltip("Cómo se llama el modo Pausa.")]
    public string nombreModoPausa = "En pausa";

    [Tooltip("Cómo se llama el modo Parking.")]
    public string nombreModoParking = "En parking";


    [Header("Estadísticas (textos)")]

    [Tooltip("{valor} = número de piedras recogidas.")]
    public TextoMenu plantillaPiedrasRecogidas =
        new TextoMenu("Piedras recogidas: {valor}");

    [Tooltip("{valor} = número de entregas al agujero.")]
    public TextoMenu plantillaEntregasAgujero =
        new TextoMenu("Entregas al agujero: {valor}");

    [Tooltip("{valor} = número de piedras procesadas.")]
    public TextoMenu plantillaPiedrasProcesadas =
        new TextoMenu("Piedras procesadas: {valor}");

    [Tooltip("{valor} = pureza media (número sin el %).")]
    public TextoMenu plantillaPurezaMedia =
        new TextoMenu("Pureza media: {valor}%");

    [Tooltip("{valor} = tiempo trabajando (minutos:segundos).")]
    public TextoMenu plantillaTiempoTrabajando =
        new TextoMenu("Tiempo trabajando: {valor}");


    [Header("Barra de velocidad")]

    [Tooltip("{valor} = velocidad elegida.")]
    public TextoMenu plantillaVelocidad =
        new TextoMenu("Velocidad: {valor}");

    [Tooltip("Velocidad más baja que se puede elegir con la barra.")]
    public float velocidadMinima = 1f;

    [Tooltip("Velocidad más alta que se puede elegir con la barra.")]
    public float velocidadMaxima = 5f;


    [Header("Barras de pureza")]

    [Tooltip("{valor} = pureza mínima elegida (número sin el %).")]
    public TextoMenu plantillaPurezaMin =
        new TextoMenu("Pureza mínima: {valor}%");

    [Tooltip("{valor} = pureza máxima elegida (número sin el %).")]
    public TextoMenu plantillaPurezaMax =
        new TextoMenu("Pureza máxima: {valor}%");

    [Tooltip(
        "{valor} = pureza a partir de la cual la piedra va directa " +
        "al agujero (solo se ve en modo Automático)."
    )]
    public TextoMenu plantillaPurezaAgujero =
        new TextoMenu("Directa al agujero desde: {valor}%");

    [Tooltip("Valor más bajo de las tres barras de pureza.")]
    public float purezaBarraMinima = 0f;

    [Tooltip("Valor más alto de las tres barras de pureza.")]
    public float purezaBarraMaxima = 100f;


    [Header("Listas desplegables")]

    [Tooltip(
        "Opciones de la lista de prioridad. Puedes cambiar los " +
        "nombres, pero NO el orden ni cuántas hay: " +
        "1 Más cercana, 2 Mayor pureza, 3 Menor pureza, 4 Aleatoria."
    )]
    public List<string> opcionesPrioridad =
        new List<string>
        {
            "Más cercana",
            "Mayor pureza",
            "Menor pureza",
            "Aleatoria"
        };

    [Tooltip(
        "Opciones de la lista de destino. Puedes cambiar los " +
        "nombres, pero NO el orden ni cuántas hay: " +
        "1 Agujero, 2 Procesadora, 3 Zona Piedras, 4 Automático."
    )]
    public List<string> opcionesDestino =
        new List<string>
        {
            "Agujero",
            "Procesadora",
            "Zona Piedras",
            "Automático"
        };


    // =====================================================
    // VARIABLES INTERNAS
    // =====================================================

    private ConfiguracionBot botActual;

    private BotRecolector recolectorActual;

    private EstadisticasBot estadisticasActual;


    // =====================================================
    // START
    // =====================================================

    private void Start()
    {
        // =================================================
        // TEXTOS, LISTAS Y RANGOS (desde el Inspector)
        // =================================================

        AplicarConfiguracion();


        // =================================================
        // BOTONES
        // =================================================

        if (botonTrabajar != null)
        {
            botonTrabajar.onClick.AddListener(
                BotonTrabajar
            );
        }


        if (botonPausa != null)
        {
            botonPausa.onClick.AddListener(
                BotonPausa
            );
        }


        if (botonParking != null)
        {
            botonParking.onClick.AddListener(
                BotonParking
            );
        }


        if (botonCerrar != null)
        {
            botonCerrar.onClick.AddListener(
                CerrarMenu
            );
        }


        // =================================================
        // BARRAS Y LISTAS
        // =================================================

        if (sliderVelocidad != null)
        {
            sliderVelocidad.onValueChanged.AddListener(
                CambiarVelocidad
            );
        }


        if (toggleIgnorarMovimiento != null)
        {
            toggleIgnorarMovimiento
                .onValueChanged
                .AddListener(
                    CambiarIgnorarMovimiento
                );
        }


        if (dropdownPrioridad != null)
        {
            dropdownPrioridad
                .onValueChanged
                .AddListener(
                    CambiarPrioridad
                );
        }


        if (sliderPurezaMin != null)
        {
            sliderPurezaMin
                .onValueChanged
                .AddListener(
                    CambiarPurezaMinima
                );
        }


        if (sliderPurezaMax != null)
        {
            sliderPurezaMax
                .onValueChanged
                .AddListener(
                    CambiarPurezaMaxima
                );
        }


        if (dropdownDestino != null)
        {
            dropdownDestino
                .onValueChanged
                .AddListener(
                    CambiarDestino
                );
        }


        if (sliderPurezaAgujero != null)
        {
            sliderPurezaAgujero
                .onValueChanged
                .AddListener(
                    CambiarPurezaAgujero
                );
        }


        // =================================================
        // CERRAR PANEL AL INICIAR
        // =================================================

        if (panel != null)
        {
            panel.SetActive(
                false
            );
        }
    }


    // =====================================================
    // UPDATE
    // =====================================================

    private void Update()
    {
        if (botActual == null)
            return;


        ActualizarEstado();

        ActualizarEstadisticas();


        if (Input.GetKeyDown(
                KeyCode.Escape))
        {
            CerrarMenu();
        }
    }


    // =====================================================
    // ABRIR MENÚ
    // =====================================================

    public void AbrirMenu(
        ConfiguracionBot bot)
    {
        if (bot == null)
            return;


        // =================================================
        // BOT ACTUAL
        // =================================================

        botActual =
            bot;


        recolectorActual =
            bot.GetComponent<BotRecolector>();


        estadisticasActual =
            bot.GetComponent<EstadisticasBot>();


        // =================================================
        // DETENER BOT Y MIRAR AL JUGADOR
        // =================================================

        if (recolectorActual != null)
        {
            Transform objetivoMirada =
                null;


            if (Camera.main != null)
            {
                objetivoMirada =
                    Camera.main.transform;
            }


            recolectorActual
                .IniciarInteraccion(
                    objetivoMirada
                );
        }


        // =================================================
        // ABRIR PANEL
        // =================================================

        if (panel != null)
        {
            panel.SetActive(
                true
            );

            HacerLegible();
        }


        // =================================================
        // BLOQUEAR CÁMARA
        // =================================================

        if (controladorMiradaJugador != null)
        {
            controladorMiradaJugador.enabled =
                false;
        }


        // =================================================
        // CURSOR
        // =================================================

        Cursor.lockState =
            CursorLockMode.None;


        Cursor.visible =
            true;


        // =================================================
        // NOMBRE
        // =================================================

        if (textoNombre != null)
        {
            textoNombre.text =
                botActual.nombreBot;
        }


        // =================================================
        // VELOCIDAD
        // =================================================

        if (sliderVelocidad != null)
        {
            sliderVelocidad
                .SetValueWithoutNotify(
                    botActual.velocidadMovimiento
                );
        }


        // =================================================
        // IGNORAR MOVIMIENTO
        // =================================================

        if (toggleIgnorarMovimiento != null)
        {
            toggleIgnorarMovimiento
                .SetIsOnWithoutNotify(
                    botActual
                        .ignorarPiedrasEnMovimiento
                );
        }


        // =================================================
        // PRIORIDAD
        // =================================================

        if (dropdownPrioridad != null)
        {
            dropdownPrioridad
                .SetValueWithoutNotify(
                    (int)botActual
                        .prioridadRecogida
                );


            dropdownPrioridad
                .RefreshShownValue();
        }


        // =================================================
        // PUREZA MÍNIMA
        // =================================================

        if (sliderPurezaMin != null)
        {
            sliderPurezaMin
                .SetValueWithoutNotify(
                    botActual.purezaMinima
                );
        }


        // =================================================
        // PUREZA MÁXIMA
        // =================================================

        if (sliderPurezaMax != null)
        {
            sliderPurezaMax
                .SetValueWithoutNotify(
                    botActual.purezaMaxima
                );
        }


        // =================================================
        // DESTINO
        // =================================================

        if (dropdownDestino != null)
        {
            dropdownDestino
                .SetValueWithoutNotify(
                    (int)botActual
                        .destinoTrabajo
                );


            dropdownDestino
                .RefreshShownValue();
        }


        // =================================================
        // PUREZA DIRECTA AL AGUJERO
        // =================================================

        if (sliderPurezaAgujero != null)
        {
            sliderPurezaAgujero
                .SetValueWithoutNotify(
                    botActual
                        .purezaDirectaAgujero
                );
        }


        // =================================================
        // ACTUALIZAR TODO
        // =================================================

        ActualizarTextos();

        ActualizarEstado();

        ActualizarEstadisticas();

        ActualizarVisibilidadDestino();
    }


    // =====================================================
    // CERRAR MENÚ
    // =====================================================

    public void CerrarMenu()
    {
        // =================================================
        // REANUDAR BOT
        // =================================================

        if (recolectorActual != null)
        {
            recolectorActual
                .FinalizarInteraccion();
        }


        recolectorActual =
            null;


        estadisticasActual =
            null;


        botActual =
            null;


        // =================================================
        // CERRAR PANEL
        // =================================================

        if (panel != null)
        {
            panel.SetActive(
                false
            );
        }


        // =================================================
        // DEVOLVER CONTROL DE CÁMARA
        // =================================================

        if (controladorMiradaJugador != null)
        {
            controladorMiradaJugador.enabled =
                true;
        }


        // =================================================
        // CURSOR
        // =================================================

        Cursor.lockState =
            CursorLockMode.Locked;


        Cursor.visible =
            false;
    }


    // =====================================================
    // CONSULTA
    // =====================================================

    public bool EstaAbierto()
    {
        return panel != null &&
               panel.activeSelf;
    }


    // =====================================================
    // TRABAJAR
    // =====================================================

    public void BotonTrabajar()
    {
        if (botActual == null)
            return;


        botActual.SetModoTrabajar();


        ActualizarEstado();
    }


    // =====================================================
    // PAUSA
    // =====================================================

    public void BotonPausa()
    {
        if (botActual == null)
            return;


        botActual.SetModoPausa();


        ActualizarEstado();
    }


    // =====================================================
    // PARKING
    // =====================================================

    public void BotonParking()
    {
        if (botActual == null)
            return;


        botActual.SetModoParking();


        ActualizarEstado();
    }


    // =====================================================
    // VELOCIDAD
    // =====================================================


    private void CambiarVelocidad(float valor)
    {
        if (botActual == null)
            return;

        // BotRecolector controla la velocidad real.
        if (recolectorActual != null)
        {
            recolectorActual.EstablecerVelocidadBase(valor);
        }
        else
        {
            botActual.SetVelocidad(valor);
        }

        ActualizarTextos();
    }



    // =====================================================
    // IGNORAR MOVIMIENTO
    // =====================================================

    private void CambiarIgnorarMovimiento(
        bool valor)
    {
        if (botActual == null)
            return;


        botActual
            .SetIgnorarPiedrasEnMovimiento(
                valor
            );
    }


    // =====================================================
    // PRIORIDAD
    // =====================================================

    private void CambiarPrioridad(
        int indice)
    {
        if (botActual == null)
            return;


        ConfiguracionBot.PrioridadRecogida prioridad =
            (ConfiguracionBot.PrioridadRecogida)
            indice;


        botActual.SetPrioridadRecogida(
            prioridad
        );
    }


    // =====================================================
    // PUREZA MÍNIMA
    // =====================================================

    private void CambiarPurezaMinima(
        float valor)
    {
        if (botActual == null)
            return;


        botActual.SetPurezaMinima(
            valor
        );


        if (sliderPurezaMax != null)
        {
            sliderPurezaMax
                .SetValueWithoutNotify(
                    botActual.purezaMaxima
                );
        }


        if (sliderPurezaMin != null)
        {
            sliderPurezaMin
                .SetValueWithoutNotify(
                    botActual.purezaMinima
                );
        }


        ActualizarTextos();
    }


    // =====================================================
    // PUREZA MÁXIMA
    // =====================================================

    private void CambiarPurezaMaxima(
        float valor)
    {
        if (botActual == null)
            return;


        botActual.SetPurezaMaxima(
            valor
        );


        if (sliderPurezaMin != null)
        {
            sliderPurezaMin
                .SetValueWithoutNotify(
                    botActual.purezaMinima
                );
        }


        if (sliderPurezaMax != null)
        {
            sliderPurezaMax
                .SetValueWithoutNotify(
                    botActual.purezaMaxima
                );
        }


        ActualizarTextos();
    }


    // =====================================================
    // DESTINO
    // =====================================================

    private void CambiarDestino(
        int indice)
    {
        if (botActual == null)
            return;


        ConfiguracionBot.DestinoTrabajo destino =
            (ConfiguracionBot.DestinoTrabajo)
            indice;


        botActual.SetDestinoTrabajo(
            destino
        );


        ActualizarVisibilidadDestino();

        ActualizarTextos();
    }


    // =====================================================
    // PUREZA DIRECTA AL AGUJERO
    // =====================================================

    private void CambiarPurezaAgujero(
        float valor)
    {
        if (botActual == null)
            return;


        botActual
            .SetPurezaDirectaAgujero(
                valor
            );


        if (sliderPurezaAgujero != null)
        {
            sliderPurezaAgujero
                .SetValueWithoutNotify(
                    botActual
                        .purezaDirectaAgujero
                );
        }


        ActualizarTextos();
    }


    // =====================================================
    // VISIBILIDAD DESTINO AUTOMÁTICO
    // =====================================================

    private void ActualizarVisibilidadDestino()
    {
        if (botActual == null)
            return;


        bool automatico =
            botActual.destinoTrabajo ==
            ConfiguracionBot
                .DestinoTrabajo
                .Automatico;


        if (sliderPurezaAgujero != null)
        {
            sliderPurezaAgujero
                .gameObject
                .SetActive(
                    automatico
                );
        }


        if (textoPurezaAgujero != null)
        {
            textoPurezaAgujero
                .gameObject
                .SetActive(
                    automatico
                );
        }
    }


    // =====================================================
    // ACTUALIZAR TEXTOS
    // =====================================================

    private void ActualizarTextos()
    {
        if (botActual == null)
            return;


        if (textoNombre != null)
        {
            textoNombre.text =
                botActual.nombreBot;
        }


        PonerTexto(
            textoVelocidad,
            plantillaVelocidad,
            botActual.velocidadMovimiento.ToString("0.0")
        );


        PonerTexto(
            textoPurezaMin,
            plantillaPurezaMin,
            botActual.purezaMinima.ToString("0")
        );


        PonerTexto(
            textoPurezaMax,
            plantillaPurezaMax,
            botActual.purezaMaxima.ToString("0")
        );


        PonerTexto(
            textoPurezaAgujero,
            plantillaPurezaAgujero,
            botActual.purezaDirectaAgujero.ToString("0")
        );
    }


    // =====================================================
    // ACTUALIZAR ESTADÍSTICAS
    // =====================================================

    private void ActualizarEstadisticas()
    {
        if (estadisticasActual == null)
        {
            PonerEstadisticas(
                "0",
                "0",
                "0",
                "0",
                "00:00"
            );

            return;
        }


        PonerEstadisticas(
            estadisticasActual.PiedrasRecogidas.ToString(),
            estadisticasActual.EntregasAgujero.ToString(),
            estadisticasActual.PiedrasProcesadas.ToString(),
            estadisticasActual.PurezaMedia.ToString("0.0"),
            estadisticasActual.ObtenerTiempoFormateado()
        );
    }


    private void PonerEstadisticas(
        string recogidas,
        string entregas,
        string procesadas,
        string purezaMedia,
        string tiempo)
    {
        PonerTexto(textoPiedrasRecogidas, plantillaPiedrasRecogidas, recogidas);

        PonerTexto(textoEntregasAgujero, plantillaEntregasAgujero, entregas);

        PonerTexto(textoPiedrasProcesadas, plantillaPiedrasProcesadas, procesadas);

        PonerTexto(textoPurezaMedia, plantillaPurezaMedia, purezaMedia);

        PonerTexto(textoTiempoTrabajando, plantillaTiempoTrabajando, tiempo);
    }


    // =====================================================
    // ACTUALIZAR ESTADO
    // =====================================================

    private void ActualizarEstado()
    {
        if (botActual == null ||
            textoEstado == null)
        {
            return;
        }


        string modo;


        switch (botActual.modoActual)
        {
            case ConfiguracionBot.ModoBot.Trabajar:
                modo = nombreModoTrabajando;
                break;

            case ConfiguracionBot.ModoBot.Pausa:
                modo = nombreModoPausa;
                break;

            case ConfiguracionBot.ModoBot.Parking:
                modo = nombreModoParking;
                break;

            default:
                modo = botActual.modoActual.ToString();
                break;
        }


        PonerTexto(
            textoEstado,
            plantillaEstado,
            modo
        );
    }


    // =====================================================
    // APLICAR LO DEL INSPECTOR (textos fijos, listas, rangos)
    // Se usa al empezar la partida y, en el editor, cada vez
    // que se cambia algo en el Inspector.
    // =====================================================

    // =====================================================
    // LEGIBILIDAD
    // =====================================================

    [Header("Legibilidad")]
    [Tooltip("Al abrir el menú: lo agranda para que ocupe buena parte de la pantalla, lo centra, " +
             "sube las letras pequeñas y oscurece la placa para que no se transparente el fondo.")]
    public bool forzarLegibilidad = true;
    [Tooltip("Parte de la pantalla (alto) que ocupa el contenido del menú.")]
    [Range(0.4f, 1f)] public float altoEnPantalla = 0.85f;
    [Tooltip("Parte de la pantalla (ancho) que puede ocupar como mucho.")]
    [Range(0.4f, 1f)] public float anchoMaximoEnPantalla = 0.92f;
    [Tooltip("Tamaño mínimo de letra (en unidades del menú, como el Font Size de los textos).")]
    [Min(0f)] public float letraMinima = 20f;
    [Tooltip("Opacidad de la placa del menú (1 = no se ve nada detrás).")]
    [Range(0f, 1f)] public float opacidadPlaca = 0.96f;

    private bool posicionPanelGuardada;
    private Vector2 posicionPanelOriginal;
    private Vector3 escalaPanelOriginal;
    private TemaUINeon temaLegible;
    private static readonly Vector3[] esquinasLegibilidad = new Vector3[4];

    private void HacerLegible()
    {
        if (!forzarLegibilidad || panel == null) return;
        RectTransform rect = panel.transform as RectTransform;
        Canvas canvas = panel.GetComponentInParent<Canvas>();
        if (rect == null || canvas == null) return;
        canvas = canvas.rootCanvas;
        Camera camaraCanvas = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        PanelNeonUI panelNeon = panel.GetComponent<PanelNeonUI>();
        if (!posicionPanelGuardada)
        {
            posicionPanelGuardada = true;
            posicionPanelOriginal = rect.anchoredPosition;
            escalaPanelOriginal = panelNeon != null ? panelNeon.EscalaBase : rect.localScale;
        }

        // Letras: ninguna por debajo del mínimo (las estadísticas y las etiquetas de pureza eran diminutas).
        foreach (TMP_Text texto in panel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (texto.enableAutoSizing)
            {
                texto.fontSizeMin = Mathf.Max(texto.fontSizeMin, letraMinima);
                texto.fontSizeMax = Mathf.Max(texto.fontSizeMax, letraMinima);
            }
            else if (texto.fontSize < letraMinima)
            {
                texto.fontSize = letraMinima;
            }
        }

        // Tamaño: se parte de la escala original y de la posición original (abrir varias veces no acumula).
        rect.anchoredPosition = posicionPanelOriginal;
        PonerEscalaPanel(rect, panelNeon, escalaPanelOriginal);
        float factorAnimacion = rect.localScale.x != 0f ? escalaPanelOriginal.x / rect.localScale.x : 1f;

        if (LimitesContenidoEnPantalla(rect, camaraCanvas, out Rect contenido) && contenido.height > 1f && contenido.width > 1f)
        {
            // Tamaño en pantalla con la escala ya abierta (puede estar empezando la animación de apertura).
            Vector2 tamano = contenido.size * factorAnimacion;
            float factor = Mathf.Min(Screen.height * altoEnPantalla / tamano.y, Screen.width * anchoMaximoEnPantalla / tamano.x);
            PonerEscalaPanel(rect, panelNeon, escalaPanelOriginal * factor);

            // Centrar el contenido en la pantalla (donde quedará al acabar la animación de apertura,
            // que escala desde el pivote del panel).
            if (LimitesContenidoEnPantalla(rect, camaraCanvas, out contenido) && rect.parent is RectTransform padre)
            {
                Vector2 pivote = RectTransformUtility.WorldToScreenPoint(camaraCanvas, rect.position);
                Vector2 centroFinal = pivote + (contenido.center - pivote) * factorAnimacion;
                Vector2 centroPantalla = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(padre, centroFinal, camaraCanvas, out Vector2 desde) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(padre, centroPantalla, camaraCanvas, out Vector2 hasta))
                    rect.anchoredPosition += hasta - desde;
            }
        }

        // Placa casi opaca: el bot de detrás se veía a través y no se distinguía nada.
        MarcoNeonUI marco = panelNeon != null ? panelNeon.Marco : panel.GetComponentInChildren<MarcoNeonUI>(true);
        if (marco != null && TemaUINeon.Actual != null)
        {
            if (temaLegible == null)
            {
                temaLegible = Instantiate(TemaUINeon.Actual);
                Color placa = temaLegible.colorPlaca;
                placa.a = Mathf.Max(placa.a, opacidadPlaca);
                temaLegible.colorPlaca = placa;
                temaLegible.alfaScanlines *= 0.5f;
            }
            marco.temaPropio = temaLegible;
            marco.Refrescar();
        }
    }

    private static void PonerEscalaPanel(RectTransform rect, PanelNeonUI panelNeon, Vector3 escala)
    {
        if (panelNeon != null) panelNeon.EscalaBase = escala;
        else rect.localScale = escala;
    }

    // Caja en píxeles de pantalla de los hijos visibles del panel (sin la placa del tema).
    private static bool LimitesContenidoEnPantalla(RectTransform rect, Camera camaraCanvas, out Rect limites)
    {
        limites = new Rect();
        bool hay = false;
        Vector2 min = Vector2.zero, max = Vector2.zero;
        for (int i = 0; i < rect.childCount; i++)
        {
            if (!(rect.GetChild(i) is RectTransform hijo) || !hijo.gameObject.activeSelf) continue;
            if (hijo.name == PanelNeonUI.NombreMarco) continue;
            hijo.GetWorldCorners(esquinasLegibilidad);
            for (int k = 0; k < 4; k++)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(camaraCanvas, esquinasLegibilidad[k]);
                if (!hay) { min = max = p; hay = true; }
                else { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            }
        }
        if (hay) limites = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return hay;
    }

    private void AplicarConfiguracion()
    {
        // Botones
        PonerTexto(TextoDeBoton(botonTrabajar), textoBotonTrabajar, "");

        PonerTexto(TextoDeBoton(botonPausa), textoBotonPausa, "");

        PonerTexto(TextoDeBoton(botonParking), textoBotonParking, "");

        PonerTexto(TextoDeBoton(botonCerrar), textoBotonCerrar, "");


        // Casilla
        PonerTexto(textoToggleIgnorar, textoCasillaIgnorar, "");


        // Listas desplegables
        PonerOpciones(dropdownPrioridad, opcionesPrioridad);

        PonerOpciones(dropdownDestino, opcionesDestino);


        // Rangos de las barras
        PonerRango(sliderVelocidad, velocidadMinima, velocidadMaxima);

        PonerRango(sliderPurezaMin, purezaBarraMinima, purezaBarraMaxima);

        PonerRango(sliderPurezaMax, purezaBarraMinima, purezaBarraMaxima);

        PonerRango(sliderPurezaAgujero, purezaBarraMinima, purezaBarraMaxima);
    }


    // =====================================================
    // AYUDANTES
    // =====================================================

    private static TMP_Text TextoDeBoton(
        Button boton)
    {
        if (boton == null)
            return null;


        return boton.GetComponentInChildren<TMP_Text>(
            true
        );
    }


    private void PonerTexto(
        TMP_Text destino,
        TextoMenu origen,
        string valor)
    {
        if (destino == null ||
            origen == null)
        {
            return;
        }


        string texto =
            origen.Con(valor);


        bool cambiaTexto =
            destino.text != texto;

        bool cambiaColor =
            origen.cambiarColor &&
            destino.color != origen.color;

        bool cambiaTamano =
            origen.tamanoLetra > 0f &&
            !Mathf.Approximately(destino.fontSize, origen.tamanoLetra);


        // Si no cambia nada, no se toca (así no se ensucia la escena).
        if (!cambiaTexto &&
            !cambiaColor &&
            !cambiaTamano)
        {
            return;
        }


        RegistrarCambio(destino);


        if (cambiaTexto)
            destino.text = texto;

        if (cambiaColor)
            destino.color = origen.color;

        if (cambiaTamano)
            destino.fontSize = origen.tamanoLetra;
    }


    private void PonerOpciones(
        TMP_Dropdown lista,
        List<string> opciones)
    {
        if (lista == null ||
            opciones == null)
        {
            return;
        }


        bool iguales =
            lista.options.Count == opciones.Count;


        for (int i = 0; iguales && i < opciones.Count; i++)
        {
            iguales =
                lista.options[i].text == opciones[i];
        }


        if (iguales)
            return;


        RegistrarCambio(lista);


        int elegido =
            lista.value;


        lista.ClearOptions();

        lista.AddOptions(
            new List<string>(opciones)
        );


        lista.SetValueWithoutNotify(
            Mathf.Clamp(elegido, 0, Mathf.Max(0, opciones.Count - 1))
        );

        lista.RefreshShownValue();
    }


    private void PonerRango(
        Slider barra,
        float minimo,
        float maximo)
    {
        if (barra == null)
            return;


        if (maximo < minimo)
            maximo = minimo;


        if (Mathf.Approximately(barra.minValue, minimo) &&
            Mathf.Approximately(barra.maxValue, maximo) &&
            !barra.wholeNumbers)
        {
            return;
        }


        RegistrarCambio(barra);


        barra.wholeNumbers = false;

        barra.minValue = minimo;

        barra.maxValue = maximo;
    }


    // En el editor (sin Play) guarda el cambio para poder deshacerlo
    // con Ctrl+Z y que la escena lo recuerde al guardar.
    private static void RegistrarCambio(
        Object objeto)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.Undo.RecordObject(
                objeto,
                "Cambiar menú del bot"
            );
        }
#endif
    }


    // =====================================================
    // VISTA PREVIA EN EL EDITOR
    // =====================================================

#if UNITY_EDITOR

    // Se llama cada vez que cambias algo en el Inspector.
    // No se aplica aquí mismo (Unity no deja tocar otros objetos
    // en ese momento): se espera un instante.
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall -= AplicarDesdeInspector;

        UnityEditor.EditorApplication.delayCall += AplicarDesdeInspector;
    }


    private void AplicarDesdeInspector()
    {
        // El objeto se ha borrado o es un prefab guardado en disco.
        if (this == null ||
            UnityEditor.EditorUtility.IsPersistent(this))
        {
            return;
        }


        AplicarConfiguracion();


        if (Application.isPlaying)
        {
            // Jugando: refrescar con los datos reales del bot abierto.
            ActualizarTextos();

            ActualizarEstado();

            ActualizarEstadisticas();

            return;
        }


        // Sin Play: textos de ejemplo para ver cómo quedan.
        PonerTexto(textoEstado, plantillaEstado, nombreModoTrabajando);

        PonerEstadisticas("0", "0", "0", "0", "00:00");

        if (sliderVelocidad != null)
            PonerTexto(textoVelocidad, plantillaVelocidad, sliderVelocidad.value.ToString("0.0"));

        if (sliderPurezaMin != null)
            PonerTexto(textoPurezaMin, plantillaPurezaMin, sliderPurezaMin.value.ToString("0"));

        if (sliderPurezaMax != null)
            PonerTexto(textoPurezaMax, plantillaPurezaMax, sliderPurezaMax.value.ToString("0"));

        if (sliderPurezaAgujero != null)
            PonerTexto(textoPurezaAgujero, plantillaPurezaAgujero, sliderPurezaAgujero.value.ToString("0"));


        // Aviso si se ha cambiado cuántas opciones hay en las listas.
        AvisarSiFaltanOpciones(opcionesPrioridad, System.Enum.GetValues(typeof(ConfiguracionBot.PrioridadRecogida)).Length, "Opciones Prioridad");

        AvisarSiFaltanOpciones(opcionesDestino, System.Enum.GetValues(typeof(ConfiguracionBot.DestinoTrabajo)).Length, "Opciones Destino");
    }


    private void AvisarSiFaltanOpciones(
        List<string> opciones,
        int necesarias,
        string nombre)
    {
        int hay =
            opciones != null ? opciones.Count : 0;


        if (hay != necesarias)
        {
            Debug.LogWarning(
                "MenuBotUI: '" + nombre + "' tiene " + hay +
                " opciones y deben ser " + necesarias +
                " (en el mismo orden). Si no, el bot hará algo distinto a lo elegido.",
                this
            );
        }
    }

#endif
}
