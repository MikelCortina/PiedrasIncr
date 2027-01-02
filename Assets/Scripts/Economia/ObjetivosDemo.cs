using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Objetivos de la demo y su progresión (doc «Rock It: economía, objetivos y mejoras», puntos 3, 4 y 5).
///
/// Cada línea va de uno en uno (en el HUD se ve el siguiente de cada línea). Todas están desde el principio
/// salvo las de estructuras, que salen tras el primer cohete o al reparar la mesa.
///   Patadas ....... 25 / 100 / 250 patadas ............... +5 % de desgaste por patada cada una
///   Esferas ....... 1.ª esfera (Fisionador), 2.ª esfera (lanzamisiles), primer cohete (meteoritos)
///   Agujero ....... mete 5 / 15 / 40 / 80 piedras ......... +10 / +10 / +15 % monedas (+ lluvia más rápida) / +15 % monedas
///   Calidad ....... 3 piedras al 80 %, 1 / 5 perfectas .... +10 / +10 / +15 % de desgaste del torbellino
///   Monedas ....... gana 50 / 200 / 500 en el agujero ..... +10 / +10 / +10 % monedas
///   Compras ....... compra 3 / 8 mejoras .................. +10 % patada / +10 % desgaste
///   Estructuras ... repara la mesa, 2 / 5 ventiladores .... ventilador / +10 % / +15 % fuerza de ventiladores
///
/// La luna: el primer cohete (3 esferas) agrieta la luna y empieza la lluvia constante de piedras normales;
/// el segundo (8 esferas) la rompe del todo y caen las piedras de nivel 2, que disparan el final (ControladorFinDemo).
/// Para eso, al empezar, la configuración de la fase 2 de la luna (piedra de nivel 2) pasa a la fase 3 y la fase 2
/// queda con piedras normales. Solo en memoria: la escena no se toca.
///
/// Los objetivos activos (uno por cada línea de objetivos) se ven en el HUD del casco, y al cumplir uno
/// sale un aviso con su recompensa. No hay que montar nada: se crea solo en las escenas de juego.
/// Para ajustar los números, añadid el componente a cualquier objeto de la escena y se usará ese.
/// </summary>
[DisallowMultipleComponent]
public class ObjetivosDemo : MonoBehaviour
{
    [Header("Activación")]
    [Tooltip("Desactivado: no se ven objetivos en el casco, no salen avisos de objetivo cumplido, no dan ninguna recompensa " +
             "y no sale la misión principal del Fisionador. La progresión sigue igual por debajo: la 1.ª esfera perfecta " +
             "desbloquea el Fisionador y la 2.ª el lanzamisiles (sin esto no se podría acabar la demo).")]
    public bool objetivosActivos = false;

    [Header("Inicio: patadas")]
    [Min(1)] public int patadasObjetivo1 = 25;
    [Min(1)] public int patadasObjetivo2 = 100;
    [Tooltip("Fuerza de patada que suma cada objetivo de patadas (0,10 = +10 %).")]
    [Range(0f, 1f)] public float fuerzaPatadaPorObjetivo = 0.05f; // (desgaste por patada)

    [Min(1)] public int patadasObjetivo3 = 250;

    [Header("Meteoritos (tras el primer cohete)")]
    [Tooltip("Segundos entre meteoritos al empezar la lluvia constante.")]
    [Min(1f)] public float segundosEntreMeteoritos = 25f;
    [Tooltip("Segundos entre meteoritos tras el objetivo de tirar 40 piedras por el agujero.")]
    [Min(1f)] public float segundosEntreMeteoritosMejorado = 15f;

    [Header("Agujero (desde el principio, cualquier piedra)")]
    [Min(1)] public int agujeroObjetivo1 = 5;
    [Min(1)] public int agujeroObjetivo2 = 15;
    [Min(1)] public int agujeroObjetivo3 = 40;
    [Min(1)] public int agujeroObjetivo4 = 80;
    [Range(0f, 1f)] public float bonusAgujero1 = 0.10f;
    [Range(0f, 1f)] public float bonusAgujero2 = 0.10f;
    [Range(0f, 1f)] public float bonusAgujero3 = 0.15f;
    [Range(0f, 1f)] public float bonusAgujero4 = 0.15f;

    [Header("Calidad de las piedras")]
    [Tooltip("% de desgaste mínimo para contar como 'piedra buena'.")]
    [Range(0f, 100f)] public float porcentajeBuena = 80f;
    [Min(1)] public int buenasObjetivo = 3;
    [Min(1)] public int perfectasObjetivo1 = 1;
    [Min(1)] public int perfectasObjetivo2 = 5;
    [Range(0f, 1f)] public float desgasteBuenas = 0.10f;
    [Range(0f, 1f)] public float desgastePerfectas1 = 0.10f;
    [Range(0f, 1f)] public float desgastePerfectas2 = 0.15f;

    [Header("Monedas ganadas en el agujero")]
    [Min(1)] public int monedasObjetivo1 = 50;
    [Min(1)] public int monedasObjetivo2 = 200;
    [Min(1)] public int monedasObjetivo3 = 500;
    [Range(0f, 1f)] public float bonusMonedas1 = 0.10f;
    [Range(0f, 1f)] public float bonusMonedas2 = 0.10f;
    [Range(0f, 1f)] public float bonusMonedas3 = 0.10f;

    [Header("Compras en la tienda")]
    [Min(1)] public int comprasObjetivo1 = 3;
    [Min(1)] public int comprasObjetivo2 = 8;
    [Range(0f, 1f)] public float patadaCompras1 = 0.05f;
    [Range(0f, 1f)] public float desgasteCompras2 = 0.10f;

    [Header("Extra")]
    [Min(1)] public int ventiladoresObjetivo = 2;
    [Range(0f, 1f)] public float fuerzaVentiladorExtra = 0.10f;
    [Min(1)] public int ventiladoresObjetivo2 = 5;
    [Range(0f, 1f)] public float fuerzaVentiladorExtra2 = 0.15f;

    [Header("Racha de patadas")]
    [Range(0f, 1f)] public float patadaRachaX3 = 0.05f;
    [Range(0f, 1f)] public float monedasRachaX4 = 0.10f;

    [Header("Pulso de aire (fuera de la demo: solo si TiendaTrabajo.pulsoAireEnDemo)")]
    [Min(1)] public int pulsosObjetivo = 20;
    [Min(1)] public int piedrasPulsoObjetivo = 25;
    [Tooltip("Cuánto baja el tiempo entre disparos (0,2 = un 20 % menos).")]
    [Range(0f, 0.8f)] public float recargaPulsoMenos = 0.20f;
    [Range(0f, 1f)] public float fuerzaPulsoExtra = 0.20f;

    [Header("Misión principal: esfera al Fisionador")]
    [Tooltip("La primera vez que una piedra llega al 100 %, sale arriba (como en el tutorial) la misión principal de llevar " +
             "una esfera al Fisionador. Si hay una esfera en el mundo, el rombo señala el Fisionador. Sigue hasta que metes una.")]
    public bool misionPrincipalEsfera = true;

    [Header("Guía del primer misil grande")]
    [Tooltip("Cuadro arriba (como en el tutorial) y rombo que señala adónde ir con el primer misil grande.")]
    public bool guiaPrimerMisil = true;

    [Header("HUD")]
    [Tooltip("Segundos que se ve tachado un objetivo recién cumplido antes de dar paso al siguiente.")]
    [Min(0f)] public float segundosTachado = 3.5f;
    [Tooltip("Cuántas misiones se ven a la vez en el casco. Las demás siguen contando aunque no se vean.")]
    [Min(1)] public int maxObjetivosVisibles = 4;
    [Tooltip("Orden de preferencia de las líneas al elegir cuáles se ven: 0 patadas, 1 esferas, 2 agujero, " +
             "3 estructuras, 4 calidad, 5 monedas, 6 compras, 7 racha, 8 pulso de aire.")]
    public int[] prioridadLineas = { 1, 2, 0, 8, 7, 3, 4, 5, 6 };

    [Header("Luna")]
    [Tooltip("La piedra de nivel 2 (que lleva al final) pasa a la fase 3 de la luna y la fase 2 tiene la lluvia constante de " +
             "piedras normales. Desactivado = las fases quedan como están en la escena.")]
    public bool reordenarFasesLuna = true;

    // ---------------------------------------------------------------- Recompensas (las leen otros scripts)

    /// <summary>Multiplica el desgaste de cada patada (SistemaPatada → DesgastePiedra).</summary>
    public static float MultiplicadorDesgastePatada { get; private set; } = 1f;
    /// <summary>Fracción extra de monedas al meter cualquier piedra en el agujero (AgujeroSimple). 0,2 = +20 %.</summary>
    public static float BonusMonedas { get; private set; }
    /// <summary>Multiplica la velocidad al andar (MovimientoPersonaje).</summary>
    public static float MultiplicadorVelocidad { get; private set; } = 1f;
    /// <summary>Multiplica el desgaste que hace el torbellino (HerramientaTorbellino).</summary>
    public static float MultiplicadorTorbellino { get; private set; } = 1f;
    /// <summary>Multiplica el tiempo entre disparos del pulso de aire (HerramientaPulsoAire).</summary>
    public static float MultiplicadorRecargaPulso { get; private set; } = 1f;
    /// <summary>Multiplica la fuerza del pulso de aire sobre las piedras (HerramientaPulsoAire).</summary>
    public static float MultiplicadorFuerzaPulso { get; private set; } = 1f;

    private static float restoBonusMonedas; // decimales que sobran del bonus, para que con pocas monedas también cuente

    /// <summary>Aplica el bonus de monedas de los objetivos. Guarda los decimales para la siguiente piedra.</summary>
    public static int AplicarBonusMonedas(int monedas)
    {
        if (monedas <= 0 || BonusMonedas <= 0f) return monedas;
        float extra = monedas * BonusMonedas + restoBonusMonedas;
        int entero = Mathf.FloorToInt(extra);
        restoBonusMonedas = extra - entero;
        return monedas + entero;
    }
    /// <summary>Multiplica la fuerza de los ventiladores (VentiladorPiedras).</summary>
    public static float MultiplicadorVentilador { get; private set; } = 1f;

    public static ObjetivosDemo Instancia { get; private set; }
    public static event Action<Objetivo> OnObjetivoCompletado;

    public class Objetivo
    {
        public string id;
        public int linea;            // objetivos de la misma línea van uno detrás de otro
        public string recompensa;
        public Func<int> progreso;
        public Func<bool> visible;   // null = siempre
        public Action alCompletar;
        public bool completado;
        public float completadoEn = -999f; // para enseñarlo tachado unos segundos

        // Texto, meta y condición pueden cambiar con el juego (p. ej. el cohete: esferas cargadas en el Fisionador).
        public Func<string> textoVivo;
        public Func<int> metaViva;
        public Func<bool> cumplido;   // null = progreso >= meta
        private string textoFijo;
        private int metaFija = 1;

        public string texto { get => textoVivo != null ? textoVivo() : textoFijo; set => textoFijo = value; }
        public int meta { get => metaViva != null ? Mathf.Max(1, metaViva()) : metaFija; set => metaFija = Mathf.Max(1, value); }

        public int Progreso => Mathf.Min(meta, progreso != null ? progreso() : 0);
        public bool Cumplido => cumplido != null ? cumplido() : Progreso >= meta;
    }

    private readonly List<Objetivo> objetivos = new List<Objetivo>();
    public IReadOnlyList<Objetivo> Objetivos => objetivos;

    // Contadores.
    private int patadas;
    private int ultimoFramePatada = -1;
    private int esferas;
    private int piedrasAgujero;
    private int piedrasBuenas;
    private int piedrasPerfectas;
    private int monedasAgujero;
    private int compras;
    private int ventiladores;
    private int rachaMaxima;
    private int pulsos;
    private int piedrasPulso;
    private bool primerCohete;
    private bool mesaReparada;
    private bool lanzamisilesDesbloqueado;

    // Referencias.
    private Fisionador fisionador;
    private GestorFasesLunares luna;
    private PalancaTirador palancaLanzamisiles;
    private CargadorMisil cargadorMisil;
    private ConstruccionAmetralladoraMonedas obraLanzamisiles; // ruinas + antena de precio del lanzamisiles (Arma Lunar)
    private GestorEquipamiento equipo;
    private AgarreLanzamiento agarre;
    private LluviaMeteoritos lluvia;
    private float siguienteRevision;

    // Al cargar una partida, hasta que llega el progreso guardado: lo que pase mientras se restaura el mundo
    // (p. ej. piedras que al colocarse llegan al 100 %) no cuenta como esfera nueva ni saca avisos.
    private bool progresoListo = true;

    // =====================================================
    // CREACIÓN AUTOMÁTICA
    // =====================================================

    private static void ReiniciarRecompensas()
    {
        MultiplicadorDesgastePatada = 1f;
        BonusMonedas = 0f;
        MultiplicadorVentilador = 1f;
        MultiplicadorVelocidad = 1f;
        MultiplicadorTorbellino = 1f;
        MultiplicadorRecargaPulso = 1f;
        MultiplicadorFuerzaPulso = 1f;
        restoBonusMonedas = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        Instancia = null;
        OnObjetivoCompletado = null;
        ReiniciarRecompensas();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Arrancar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        CrearSiHaceFalta();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo) => CrearSiHaceFalta();

    private static void CrearSiHaceFalta()
    {
        if (FindAnyObjectByType<ObjetivosDemo>(FindObjectsInactive.Include) != null) return;
        if (FindAnyObjectByType<GestorEquipamiento>() == null && FindAnyObjectByType<Cartera>() == null) return;
        new GameObject("ObjetivosDemo").AddComponent<ObjetivosDemo>();
    }

    // =====================================================
    // CICLO DE VIDA
    // =====================================================

    private void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Destroy(this);
            return;
        }
        Instancia = this;
        ReiniciarRecompensas();

        progresoListo = GuardadoPartidaJuego.InicioActual != GuardadoPartidaJuego.TipoInicio.PartidaCargada;
        luna = FindAnyObjectByType<GestorFasesLunares>();
        if (reordenarFasesLuna) ReordenarFasesLuna();
        if (!objetivosActivos) misionPrincipalEsfera = false;
        DefinirObjetivos();
    }

    private void OnEnable()
    {
        SistemaPatada.OnPiedraPateada += AlPatear;
        DesgastePiedra.OnAlgunaEsferaPerfecta += AlConseguirEsfera;
        AgujeroSimple.OnPiedraRecibida += AlTragarPiedra;
        EventosEconomia.OnCompraRealizada += AlComprar;
        InventarioEdificios.OnEstructuraColocada += AlColocarEstructura;
        RachaPiedra.OnNivelCambiado += AlCambiarRacha;
        HerramientaPulsoAire.OnPulso += AlDispararPulso;
        GuardadoPartidaJuego.PartidaGuardada += GuardarProgreso;
        GuardadoPartidaJuego.PartidaCargada += CargarProgreso;
    }

    private void OnDisable()
    {
        SistemaPatada.OnPiedraPateada -= AlPatear;
        DesgastePiedra.OnAlgunaEsferaPerfecta -= AlConseguirEsfera;
        AgujeroSimple.OnPiedraRecibida -= AlTragarPiedra;
        EventosEconomia.OnCompraRealizada -= AlComprar;
        InventarioEdificios.OnEstructuraColocada -= AlColocarEstructura;
        RachaPiedra.OnNivelCambiado -= AlCambiarRacha;
        HerramientaPulsoAire.OnPulso -= AlDispararPulso;
        GuardadoPartidaJuego.PartidaGuardada -= GuardarProgreso;
        GuardadoPartidaJuego.PartidaCargada -= CargarProgreso;
        QuitarMarcaGuia();
    }

    private void Start()
    {
        fisionador = FindAnyObjectByType<Fisionador>();
        lluvia = FindAnyObjectByType<LluviaMeteoritos>();
        equipo = FindAnyObjectByType<GestorEquipamiento>();
        agarre = FindAnyObjectByType<AgarreLanzamiento>();
        BuscarPalancaLanzamisiles();
        if (luna != null) luna.OnFaseCambiada += AlCambiarFaseLuna;

        // El lanzamisiles ya no se paga con monedas: aparece con la segunda esfera perfecta.
        obraLanzamisiles = FindAnyObjectByType<ConstruccionAmetralladoraMonedas>(FindObjectsInactive.Include);
        if (obraLanzamisiles != null) obraLanzamisiles.aceptarMonedas = false;

        // Partida cargada desde el menú: puede que la carga terminase antes de que existiera este objeto.
        if (GuardadoPartidaJuego.InicioActual == GuardadoPartidaJuego.TipoInicio.PartidaCargada)
        {
            GuardadoPartidaJuego guardado = FindAnyObjectByType<GuardadoPartidaJuego>();
            if (guardado != null) CargarProgreso(guardado.RanuraSeleccionada, false);
        }

        RevisarEstado();
    }

    private void OnDestroy()
    {
        if (luna != null) luna.OnFaseCambiada -= AlCambiarFaseLuna;
        if (Instancia == this) Instancia = null;
    }

    private void Update()
    {
        if (!progresoListo && Time.timeSinceLevelLoad > 8f) progresoListo = true; // por si la carga no avisó
        AvisarSiPalancaBloqueada();
        ActualizarGuia();
        if (Time.unscaledTime < siguienteRevision) return;
        siguienteRevision = Time.unscaledTime + 1f;
        RevisarEstado();
    }

    // Lo que se deduce del mundo (partida cargada, pruebas con teclas de depuración...) y la palanca bloqueada.
    private void RevisarEstado()
    {
        if (luna != null && luna.FaseActual >= 1 && !primerCohete) MarcarPrimerCohete(true);
        // Juego final: el lanzamisiles sale de las ruinas cuando el Fisionador fabrica el primer misil.
        if (JuegoFinal.Activo && !lanzamisilesDesbloqueado && PrimerMisilFabricado) DesbloquearLanzamisiles();
        if (fisionador != null && fisionador.Desbloqueado) esferas = Mathf.Max(esferas, 1);
        Comprobar(true);

        // Partida cargada con esferas ya conseguidas pero ninguna metida: la misión principal sigue.
        if (misionPrincipalEsfera && !misionEsferaActiva && !misionEsferaTerminada && esferas >= 1 && !MisionEsferaHecha)
            misionEsferaActiva = true;

        if (palancaLanzamisiles == null) BuscarPalancaLanzamisiles();
        if (palancaLanzamisiles != null && !lanzamisilesDesbloqueado && !palancaLanzamisiles.EstaBloqueada)
            palancaLanzamisiles.SetBloqueada(true);
        if (palancaLanzamisiles != null && lanzamisilesDesbloqueado && palancaLanzamisiles.EstaBloqueada)
            palancaLanzamisiles.SetBloqueada(false);

        if (obraLanzamisiles != null)
        {
            if (lanzamisilesDesbloqueado && !obraLanzamisiles.EstaConstruida) obraLanzamisiles.ConstruirGratis();
            // La torreta del lanzamisiles no dispara hasta lanzar el primer cohete.
            if (obraLanzamisiles.ametralladora != null && obraLanzamisiles.ametralladora.enabled != primerCohete)
                obraLanzamisiles.ametralladora.enabled = primerCohete;

            obraLanzamisiles.aceptarMonedas = SeMejoraLaTorreta;
            if (SeMejoraLaTorreta && obraLanzamisiles.antenaVisual != null && !obraLanzamisiles.antenaVisual.gameObject.activeSelf)
                obraLanzamisiles.antenaVisual.gameObject.SetActive(true);
        }
    }

    // Juego final: con el primer misil empieza el disparo automático y desde entonces se mejora lanzándole monedas.
    private bool SeMejoraLaTorreta => JuegoFinal.Activo && primerCohete;

    // El cartel de precio (antena) del lanzamisiles no se enseña: se desbloquea con esferas. En la demo, nunca.
    // En LateUpdate, después de las animaciones de la construcción, que la vuelven a sacar.
    private void LateUpdate()
    {
        if (!SeMejoraLaTorreta && obraLanzamisiles != null && obraLanzamisiles.antenaVisual != null && obraLanzamisiles.antenaVisual.gameObject.activeSelf)
            obraLanzamisiles.antenaVisual.gameObject.SetActive(false);
    }

    private void BuscarPalancaLanzamisiles()
    {
        cargadorMisil = FindAnyObjectByType<CargadorMisil>(FindObjectsInactive.Include);
        if (cargadorMisil != null) palancaLanzamisiles = cargadorMisil.palancaAsociada;
    }

    private float siguienteAvisoPalanca;

    // Se deduce del mundo (vale también al cargar partida): un misil suelto, uno ya lanzado o el Fisionador va por el segundo.
    private bool PrimerMisilFabricado =>
        primerCohete || MisilSuelto != null || (fisionador != null && fisionador.NumeroMisilSiguiente > 1);

    // Si intentas usar la palanca del lanzamisiles antes de tiempo, el casco te dice qué falta.
    private void AvisarSiPalancaBloqueada()
    {
        if (lanzamisilesDesbloqueado || palancaLanzamisiles == null || !Input.GetMouseButtonDown(0)) return;
        if (Time.unscaledTime < siguienteAvisoPalanca) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        Ray rayo = new Ray(cam.transform.position, cam.transform.forward);
        if (!Physics.Raycast(rayo, out RaycastHit hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) return;
        if (hit.collider.GetComponentInParent<PalancaTirador>() != palancaLanzamisiles) return;

        siguienteAvisoPalanca = Time.unscaledTime + 2.5f;
        if (JuegoFinal.Activo)
        {
            HUDCasco.Aviso("LANZAMISILES BLOQUEADO", "Fabrica un misil en el Fisionador");
            return;
        }
        int faltan = Mathf.Max(1, 2 - esferas);
        HUDCasco.Aviso("LANZAMISILES BLOQUEADO", "Consigue " + Unidades(faltan, "esfera perfecta más", "esferas perfectas más"));
    }

    // =====================================================
    // OBJETIVOS
    // =====================================================

    private void DefinirObjetivos()
    {
        objetivos.Clear();

        // Línea 0: patadas.
        Anadir("patadas1", 0, "Da " + patadasObjetivo1 + " patadas", "+" + Pct(fuerzaPatadaPorObjetivo) + " de desgaste por patada",
               () => patadas, patadasObjetivo1, null, () => MultiplicadorDesgastePatada += fuerzaPatadaPorObjetivo);
        Anadir("patadas2", 0, "Da " + patadasObjetivo2 + " patadas", "+" + Pct(fuerzaPatadaPorObjetivo) + " de desgaste por patada",
               () => patadas, patadasObjetivo2, null, () => MultiplicadorDesgastePatada += fuerzaPatadaPorObjetivo);
        Anadir("patadas3", 0, "Da " + patadasObjetivo3 + " patadas", "+" + Pct(fuerzaPatadaPorObjetivo) + " de desgaste por patada",
               () => patadas, patadasObjetivo3, null, () => MultiplicadorDesgastePatada += fuerzaPatadaPorObjetivo);

        // Línea 1: esferas y primer cohete.
        Anadir("esfera1", 1, "Consigue tu primera esfera perfecta", "Fisionador desbloqueado",
               () => esferas, 1, null, DesbloquearFisionador);
        Anadir("esfera2", 1, "Consigue una segunda esfera perfecta", "Lanzamisiles desbloqueado",
               () => esferas, 2, null, () => { if (!JuegoFinal.Activo) DesbloquearLanzamisiles(); });
        Anadir("cohete", 1, "Lanza el primer cohete", "Empiezan a caer meteoritos",
               () => ProgresoCohete(primerCohete), 1, null, null);
        Objetivo cohete = objetivos[objetivos.Count - 1];
        cohete.textoVivo = () => TextoCohete("Lanza el primer cohete");
        cohete.metaViva = () => MetaCohete(primerCohete);
        cohete.cumplido = () => primerCohete;

        Anadir("cohete2", 1, "Lanza el último cohete", "¡La luna se rompe!",
               () => ProgresoCohete(LunaRota), 1, null, null);
        Objetivo cohete2 = objetivos[objetivos.Count - 1];
        cohete2.textoVivo = () => TextoCohete("Lanza el último cohete");
        cohete2.metaViva = () => MetaCohete(LunaRota);
        cohete2.cumplido = () => LunaRota;

        // Línea 2: piedras en el agujero (desde el principio, cualquier piedra).
        Anadir("agujero1", 2, "Tira " + Unidades(agujeroObjetivo1, "piedra", "piedras") + " por el agujero",
               "+" + Pct(bonusAgujero1) + " de monedas por piedra",
               () => piedrasAgujero, agujeroObjetivo1, null, () => BonusMonedas += bonusAgujero1);
        Anadir("agujero2", 2, "Tira " + Unidades(agujeroObjetivo2, "piedra", "piedras") + " por el agujero",
               "+" + Pct(bonusAgujero2) + " de monedas por piedra",
               () => piedrasAgujero, agujeroObjetivo2, null, () => BonusMonedas += bonusAgujero2);
        Anadir("agujero3", 2, "Tira " + Unidades(agujeroObjetivo3, "piedra", "piedras") + " por el agujero",
               "+" + Pct(bonusAgujero3) + " de monedas y más meteoritos",
               () => piedrasAgujero, agujeroObjetivo3, null, () =>
               {
                   BonusMonedas += bonusAgujero3;
                   AcelerarLluvia();
               });
        Anadir("agujero4", 2, "Tira " + Unidades(agujeroObjetivo4, "piedra", "piedras") + " por el agujero",
               "+" + Pct(bonusAgujero4) + " de monedas por piedra",
               () => piedrasAgujero, agujeroObjetivo4, null, () => BonusMonedas += bonusAgujero4);

        // Línea 4: calidad de las piedras que entran en el agujero.
        Anadir("buenas", 4, "Tira " + Unidades(buenasObjetivo, "piedra", "piedras") + " al " + Mathf.RoundToInt(porcentajeBuena) + " % o más",
               "+" + Pct(desgasteBuenas) + " de desgaste del torbellino",
               () => piedrasBuenas, buenasObjetivo, null, () => MultiplicadorTorbellino += desgasteBuenas);
        Anadir("perfectas1", 4, "Tira " + Unidades(perfectasObjetivo1, "piedra perfecta", "piedras perfectas") + " por el agujero",
               "+" + Pct(desgastePerfectas1) + " de desgaste del torbellino",
               () => piedrasPerfectas, perfectasObjetivo1, null, () => MultiplicadorTorbellino += desgastePerfectas1);
        Anadir("perfectas2", 4, "Tira " + Unidades(perfectasObjetivo2, "piedra perfecta", "piedras perfectas") + " por el agujero",
               "+" + Pct(desgastePerfectas2) + " de desgaste del torbellino",
               () => piedrasPerfectas, perfectasObjetivo2, null, () => MultiplicadorTorbellino += desgastePerfectas2);

        // Línea 5: monedas ganadas en el agujero.
        // (Sin recompensas de velocidad: la velocidad ya va con las botas.)
        Anadir("monedas1", 5, "Gana " + monedasObjetivo1 + " monedas en el agujero", "+" + Pct(bonusMonedas1) + " de monedas por piedra",
               () => monedasAgujero, monedasObjetivo1, null, () => BonusMonedas += bonusMonedas1);
        Anadir("monedas2", 5, "Gana " + monedasObjetivo2 + " monedas en el agujero", "+" + Pct(bonusMonedas2) + " de monedas por piedra",
               () => monedasAgujero, monedasObjetivo2, null, () => BonusMonedas += bonusMonedas2);
        Anadir("monedas3", 5, "Gana " + monedasObjetivo3 + " monedas en el agujero", "+" + Pct(bonusMonedas3) + " de monedas por piedra",
               () => monedasAgujero, monedasObjetivo3, null, () => BonusMonedas += bonusMonedas3);

        // Línea 6: compras en la tienda.
        Anadir("compras1", 6, "Compra " + Unidades(comprasObjetivo1, "mejora", "mejoras"), "+" + Pct(patadaCompras1) + " de desgaste por patada",
               () => compras, comprasObjetivo1, null, () => MultiplicadorDesgastePatada += patadaCompras1);
        Anadir("compras2", 6, "Compra " + Unidades(comprasObjetivo2, "mejora", "mejoras"), "+" + Pct(desgasteCompras2) + " de desgaste del torbellino",
               () => compras, comprasObjetivo2, null, () => MultiplicadorTorbellino += desgasteCompras2);

        // Línea 7: racha de patadas (RachaPiedra).
        Anadir("racha3", 7, "Consigue una racha de patadas x3", "+" + Pct(patadaRachaX3) + " de desgaste por patada",
               () => rachaMaxima >= 3 ? 1 : 0, 1, null, () => MultiplicadorDesgastePatada += patadaRachaX3);
        Anadir("racha4", 7, "Consigue una racha de patadas x4", "+" + Pct(monedasRachaX4) + " de monedas por piedra",
               () => rachaMaxima >= 4 ? 1 : 0, 1, null, () => BonusMonedas += monedasRachaX4);

        // Línea 8: pulso de aire (en cuanto se compra).
        Anadir("pulsos", 8, "Dispara el pulso de aire " + pulsosObjetivo + " veces", "-" + Pct(recargaPulsoMenos) + " de recarga del pulso",
               () => pulsos, pulsosObjetivo, PulsoComprado, () => MultiplicadorRecargaPulso = Mathf.Max(0.2f, MultiplicadorRecargaPulso - recargaPulsoMenos));
        Anadir("pulsoPiedras", 8, "Empuja " + piedrasPulsoObjetivo + " piedras con el pulso", "+" + Pct(fuerzaPulsoExtra) + " de fuerza del pulso",
               () => piedrasPulso, piedrasPulsoObjetivo, PulsoComprado, () => MultiplicadorFuerzaPulso += fuerzaPulsoExtra);

        // Línea 3: extra (estructuras).
        Anadir("mesa", 3, "Repara la mesa de estructuras", "Ventilador desbloqueado",
               () => mesaReparada ? 1 : 0, 1, () => primerCohete || mesaReparada, null);
        Anadir("ventiladores", 3, "Construye " + Unidades(ventiladoresObjetivo, "ventilador", "ventiladores"),
               "+" + Pct(fuerzaVentiladorExtra) + " de fuerza de los ventiladores",
               () => ventiladores, ventiladoresObjetivo, () => mesaReparada, () => MultiplicadorVentilador += fuerzaVentiladorExtra);
        Anadir("ventiladores2", 3, "Construye " + Unidades(ventiladoresObjetivo2, "ventilador", "ventiladores"),
               "+" + Pct(fuerzaVentiladorExtra2) + " de fuerza de los ventiladores",
               () => ventiladores, ventiladoresObjetivo2, () => mesaReparada, () => MultiplicadorVentilador += fuerzaVentiladorExtra2);
    }

    private void Anadir(string id, int linea, string texto, string recompensa, Func<int> progreso, int meta, Func<bool> visible, Action alCompletar)
    {
        objetivos.Add(new Objetivo
        {
            id = id, linea = linea, texto = texto, recompensa = recompensa,
            progreso = progreso, meta = Mathf.Max(1, meta), visible = visible, alCompletar = alCompletar
        });
    }

    private readonly List<Objetivo> candidatos = new List<Objetivo>();

    private Objetivo RecienCumplido(int linea)
    {
        Objetivo mejor = null;
        foreach (Objetivo o in objetivos)
        {
            if (o.linea != linea || !o.completado || Time.unscaledTime - o.completadoEn > segundosTachado) continue;
            if (mejor == null || o.completadoEn > mejor.completadoEn) mejor = o;
        }
        return mejor;
    }

    /// <summary>Objetivos que se enseñan ahora: el primero sin cumplir de cada línea, si ya está a la vista,
    /// hasta 'maxObjetivosVisibles' y por orden de 'prioridadLineas'.</summary>
    public void ObjetivosActivos(List<Objetivo> salida)
    {
        salida.Clear();
        candidatos.Clear();
        if (!objetivosActivos) return; // sin objetivos: el casco no enseña nada
        int lineaAnterior = int.MinValue;
        bool lineaResuelta = false;
        foreach (Objetivo o in objetivos)
        {
            if (o.linea != lineaAnterior)
            {
                lineaAnterior = o.linea;
                lineaResuelta = false;
                // Uno recién cumplido de esta línea se queda unos segundos (tachado) antes que el siguiente.
                Objetivo reciente = RecienCumplido(o.linea);
                if (reciente != null)
                {
                    candidatos.Add(reciente);
                    lineaResuelta = true;
                }
            }
            if (lineaResuelta || o.completado) continue;
            lineaResuelta = true;
            if (o.visible == null || o.visible()) candidatos.Add(o);
        }

        int maximo = Mathf.Max(1, maxObjetivosVisibles);
        if (prioridadLineas != null)
            foreach (int linea in prioridadLineas)
                for (int i = 0; i < candidatos.Count && salida.Count < maximo; i++)
                    if (candidatos[i].linea == linea && !salida.Contains(candidatos[i])) salida.Add(candidatos[i]);

        // Líneas que no estén en la lista de prioridad: al final.
        for (int i = 0; i < candidatos.Count && salida.Count < maximo; i++)
            if (!salida.Contains(candidatos[i])) salida.Add(candidatos[i]);
    }

    // Fisionador (1.ª esfera) y lanzamisiles (2.ª esfera): no son premios, son pasos de la demo.
    private static bool EsDesbloqueoDeProgresion(Objetivo o) => o.id == "esfera1" || o.id == "esfera2";

    // Completa los objetivos que ya llegaron a su meta, en orden dentro de cada línea.
    private void Comprobar(bool silencioso = false)
    {
        if (!progresoListo) silencioso = true;
        if (!objetivosActivos) silencioso = true; // sin avisos de objetivo cumplido
        bool cambio = true;
        while (cambio)
        {
            cambio = false;
            int lineaBloqueada = -1;
            foreach (Objetivo o in objetivos)
            {
                if (o.completado) continue;
                if (o.linea == lineaBloqueada) continue;
                bool aLaVista = o.visible == null || o.visible();
                if (!aLaVista || !o.Cumplido)
                {
                    lineaBloqueada = o.linea; // el resto de esta línea espera
                    continue;
                }

                string textoCumplido = o.texto; // el del momento (el del cohete cambia)
                o.completado = true;
                cambio = true;
                // Objetivos desactivados: ninguna recompensa, solo lo que hace falta para avanzar en la demo.
                if (objetivosActivos || EsDesbloqueoDeProgresion(o)) o.alCompletar?.Invoke();
                if (!silencioso)
                {
                    o.completadoEn = Time.unscaledTime;
                    o.texto = textoCumplido;
                    o.textoVivo = null;
                    OnObjetivoCompletado?.Invoke(o);
                    HUDCasco.Aviso("OBJETIVO CUMPLIDO · " + textoCumplido, o.recompensa, true);
                }
            }
        }
    }

    // =====================================================
    // EVENTOS DEL JUEGO
    // =====================================================

    private void AlPatear(Rigidbody piedra)
    {
        // Una patada puede mover varias piedras: cuenta una por fotograma.
        if (Time.frameCount == ultimoFramePatada) return;
        ultimoFramePatada = Time.frameCount;
        patadas++;
        Comprobar();
    }

    private void AlConseguirEsfera(DesgastePiedra piedra)
    {
        if (!progresoListo) return; // piedra restaurada al cargar, no una esfera nueva
        if (misionPrincipalEsfera && !MisionEsferaHecha) misionEsferaActiva = true;
        esferas++;
        Comprobar();
    }

    private void AlTragarPiedra(GameObject piedra, float pureza, int monedas)
    {
        piedrasAgujero++;
        monedasAgujero += Mathf.Max(0, monedas);
        float porcentaje = pureza * 100f + 0.01f; // pureza llega de 0 a 1
        if (porcentaje >= porcentajeBuena) piedrasBuenas++;
        if (porcentaje >= DesgastePiedra.UmbralEsferaPerfecta * 100f) piedrasPerfectas++;
        Comprobar();
    }

    private void AlComprar(string id, int nivel, int coste)
    {
        compras++;
        Comprobar();
        if (id != EconomiaDemo.Ids.TiendaEdificios) return;
        mesaReparada = true;
        Comprobar();
    }

    private void AlColocarEstructura(SistemaConstruccion.TipoEdificio tipo)
    {
        if (tipo != SistemaConstruccion.TipoEdificio.Ventilador) return;
        ventiladores++;
        Comprobar();
    }

    private void AlCambiarFaseLuna(int fase)
    {
        if (fase >= 1 && !primerCohete) MarcarPrimerCohete(false);
    }

    // 'silencioso' = deducido al cargar una partida: sin avisos.
    private void MarcarPrimerCohete(bool silencioso)
    {
        primerCohete = true;
        if (JuegoFinal.Activo && !silencioso)
            HUDCasco.Aviso(Idioma.T("DISPARO AUTOMATICO"), Idioma.T("LANZALE MONEDAS PARA QUE TRAIGA MAS PIEDRAS"), true);
        esferas = Mathf.Max(esferas, 2); // si se llegó aquí, las dos primeras esferas ya se hicieron
        Comprobar(silencioso);
    }

    // =====================================================
    // RECOMPENSAS
    // =====================================================

    private void DesbloquearFisionador()
    {
        if (fisionador == null) fisionador = FindAnyObjectByType<Fisionador>();
        if (fisionador != null && !fisionador.Desbloqueado) fisionador.Desbloquear();
    }

    /// <summary>Quita las ruinas, saca el lanzamisiles y libera su palanca. Lo usa también el menú de pruebas.</summary>
    public void DesbloquearLanzamisiles()
    {
        lanzamisilesDesbloqueado = true;
        if (obraLanzamisiles != null) obraLanzamisiles.ConstruirGratis(); // fuera escombros, aparece el lanzamisiles
        if (palancaLanzamisiles != null) palancaLanzamisiles.SetBloqueada(false);
    }

    private void AcelerarLluvia()
    {
        if (luna == null || luna.fases == null || luna.fases.Length < 2) return;
        GestorFasesLunares.FaseLunar fase = luna.fases[1];
        fase.tiempoEntreSpawns = segundosEntreMeteoritosMejorado;
        if (luna.FaseActual == 1 && lluvia != null)
            lluvia.ConfigurarLluvia(fase.tiempoEntreSpawns, fase.cantidadPorOleada, fase.prefabPiedraFase);
    }

    // La piedra de nivel 2 (y con ella el final) pasa de la fase 2 a la 3; la fase 2 llueve piedras normales.
    private void ReordenarFasesLuna()
    {
        if (luna == null || luna.fases == null || luna.fases.Length < 3) return;
        GestorFasesLunares.FaseLunar segunda = luna.fases[1];
        GestorFasesLunares.FaseLunar tercera = luna.fases[2];
        if (tercera.prefabPiedraFase != null) return; // ya está montado así en la escena

        tercera.prefabPiedraFase = segunda.prefabPiedraFase;
        tercera.lluviaActiva = true;
        tercera.tiempoEntreSpawns = segunda.tiempoEntreSpawns;
        tercera.cantidadPorOleada = segunda.cantidadPorOleada;

        segunda.prefabPiedraFase = null; // la piedra normal del LluviaMeteoritos
        segunda.lluviaActiva = true;
        segunda.tiempoEntreSpawns = segundosEntreMeteoritos;
        segunda.cantidadPorOleada = 1;
    }

    // =====================================================
    // COHETES (texto y progreso que cambian con el Fisionador)
    // =====================================================

    private bool LunaRota => luna != null && luna.FaseActual >= 2;
    // El pulso de aire está fuera de la demo (TiendaTrabajo.pulsoAireEnDemo): sus misiones no salen.
    private bool PulsoComprado()
    {
        if (tiendaTrabajo == null) tiendaTrabajo = FindAnyObjectByType<TiendaTrabajo>(FindObjectsInactive.Include);
        if (tiendaTrabajo != null && !tiendaTrabajo.pulsoAireEnDemo) return false;
        return equipo != null && equipo.PulsoAireDesbloqueado();
    }

    private TiendaTrabajo tiendaTrabajo;
    private GameObject MisilSuelto => fisionador != null ? fisionador.PrimerMisilSuelto : null;
    private bool CargandoEsferas => fisionador != null && fisionador.Desbloqueado && !fisionador.Completado && MisilSuelto == null;

    private string TextoCohete(string porDefecto)
    {
        if (MisilSuelto != null) return "Lleva el misil grande al lanzamisiles";
        if (CargandoEsferas) return "Mete esferas perfectas en el Fisionador";
        return porDefecto;
    }

    private int MetaCohete(bool hecho) => !hecho && CargandoEsferas ? fisionador.EsferasNecesarias : 1;

    private int ProgresoCohete(bool hecho)
    {
        if (hecho) return int.MaxValue / 2;
        return CargandoEsferas ? fisionador.EsferasActuales : 0;
    }

    // =====================================================
    // RACHA Y PULSO
    // =====================================================

    private void AlCambiarRacha(RachaPiedra racha, int nivel)
    {
        if (nivel <= rachaMaxima) return;
        rachaMaxima = nivel;
        Comprobar();
    }

    private void AlDispararPulso(int empujadas)
    {
        pulsos++;
        piedrasPulso += Mathf.Max(0, empujadas);
        Comprobar();
    }

    // =====================================================
    // GUARDADO (archivo aparte junto a la partida: slot_N_objetivos.json, como las marcas del suelo)
    // =====================================================

    [Serializable]
    private class DatosGuardados
    {
        public int patadas, esferas, piedrasAgujero, piedrasBuenas, piedrasPerfectas, monedasAgujero, compras, ventiladores;
        public int rachaMaxima, pulsos, piedrasPulso;
        public bool primerCohete, mesaReparada;
    }

    private const string ArchivoGuardado = "objetivos.json";

    private void GuardarProgreso(int ranura)
    {
        try
        {
            DatosGuardados d = new DatosGuardados
            {
                patadas = patadas, esferas = esferas, piedrasAgujero = piedrasAgujero, piedrasBuenas = piedrasBuenas,
                piedrasPerfectas = piedrasPerfectas, monedasAgujero = monedasAgujero, compras = compras, ventiladores = ventiladores,
                rachaMaxima = rachaMaxima, pulsos = pulsos, piedrasPulso = piedrasPulso,
                primerCohete = primerCohete, mesaReparada = mesaReparada
            };
            string ruta = new SaveStorage().GetAttachmentPath(ranura, ArchivoGuardado);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ruta));
            string temporal = ruta + ".tmp";
            System.IO.File.WriteAllText(temporal, JsonUtility.ToJson(d));
            System.IO.File.Copy(temporal, ruta, true);
            System.IO.File.Delete(temporal);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[OBJETIVOS] No se ha podido guardar el progreso de los objetivos: " + ex.Message);
        }
    }

    private void CargarProgreso(int ranura) => CargarProgreso(ranura, true);

    // 'finDeCarga': viene del evento de partida cargada (el mundo ya está restaurado).
    private void CargarProgreso(int ranura, bool finDeCarga)
    {
        if (finDeCarga) progresoListo = true;
        DatosGuardados d;
        try
        {
            string ruta = new SaveStorage().GetAttachmentPath(ranura, ArchivoGuardado);
            if (!System.IO.File.Exists(ruta)) return; // partida de antes de los objetivos: se deduce del mundo
            d = JsonUtility.FromJson<DatosGuardados>(System.IO.File.ReadAllText(ruta));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[OBJETIVOS] No se ha podido cargar el progreso de los objetivos: " + ex.Message);
            return;
        }
        if (d == null) return;

        // Se rehace todo desde cero con los contadores guardados (así las recompensas no se suman dos veces).
        ReiniciarRecompensas();
        foreach (Objetivo o in objetivos) o.completado = false;
        lanzamisilesDesbloqueado = false;

        patadas = d.patadas; esferas = d.esferas; piedrasAgujero = d.piedrasAgujero; piedrasBuenas = d.piedrasBuenas;
        piedrasPerfectas = d.piedrasPerfectas; monedasAgujero = d.monedasAgujero; compras = d.compras; ventiladores = d.ventiladores;
        rachaMaxima = d.rachaMaxima; pulsos = d.pulsos; piedrasPulso = d.piedrasPulso;
        primerCohete = d.primerCohete; mesaReparada = d.mesaReparada;

        Comprobar(true);
        RevisarEstado();
    }

    // =====================================================
    // GUÍA DEL PRIMER MISIL GRANDE (cuadro arriba como el del tutorial + rombo hacia el destino)
    // =====================================================

    private string textoGuia = "";
    private string cabeceraGuia = "";

    // Misión principal de la esfera: se activa con la primera piedra al 100 % y termina al meter una en el Fisionador.
    // Lo "hecho" se deduce del mundo (esferas dentro del Fisionador, misil fuera o cohete lanzado): no hace falta guardarlo.
    private bool misionEsferaActiva;
    private bool misionEsferaTerminada;
    private DesgastePiedra esferaEnElMundo;
    private float siguienteBusquedaEsfera;

    private bool MisionEsferaHecha =>
        misionEsferaTerminada || primerCohete || MisilSuelto != null || (fisionador != null && fisionador.EsferasActuales > 0);

    // La esfera perfecta suelta más cercana a la cámara (null = ninguna).
    private DesgastePiedra BuscarEsferaEnElMundo()
    {
        if (Time.unscaledTime < siguienteBusquedaEsfera &&
            (esferaEnElMundo == null || (esferaEnElMundo.isActiveAndEnabled && esferaEnElMundo.EsEsferaPerfecta)))
            return esferaEnElMundo;
        siguienteBusquedaEsfera = Time.unscaledTime + 0.5f;

        esferaEnElMundo = null;
        Camera cam = Camera.main;
        Vector3 desde = cam != null ? cam.transform.position : Vector3.zero;
        float mejor = float.MaxValue;
        foreach (DesgastePiedra d in FindObjectsByType<DesgastePiedra>(FindObjectsSortMode.None))
        {
            if (d == null || !d.isActiveAndEnabled || !d.EsEsferaPerfecta) continue;
            float dist = (d.transform.position - desde).sqrMagnitude;
            if (dist < mejor) { mejor = dist; esferaEnElMundo = d; }
        }
        return esferaEnElMundo;
    }
    private float guiaDesde;
    private Transform marcaGuia;
    private GUIStyle estiloGuiaLED, estiloGuiaTexto;

    private void ActualizarGuia()
    {
        string texto = "";
        Transform destino = null;

        GameObject misil = guiaPrimerMisil && !primerCohete ? MisilSuelto : null;
        if (misil != null)
        {
            Rigidbody rbMisil = misil.GetComponent<Rigidbody>();
            bool enLaMano = agarre != null && rbMisil != null && agarre.EstaSosteniendoPiedra(rbMisil);
            bool abierto = palancaLanzamisiles == null || palancaLanzamisiles.EstanPuertasAbiertas;
            Transform boca = cargadorMisil != null ? (cargadorMisil.puntoDestinoMisil != null ? cargadorMisil.puntoDestinoMisil : cargadorMisil.transform) : null;
            bool entrando = boca != null && Vector3.Distance(misil.transform.position, boca.position) < 2.5f && !enLaMano;

            if (entrando) { }
            else if (!enLaMano)
            {
                texto = "¡Misil listo! Cógelo junto al Fisionador (mantén el clic derecho)";
                destino = misil.transform;
            }
            else if (!abierto && palancaLanzamisiles != null)
            {
                texto = "Baja la palanca del lanzamisiles para abrir las compuertas";
                destino = palancaLanzamisiles.objetoTirador != null ? palancaLanzamisiles.objetoTirador : palancaLanzamisiles.transform;
            }
            else
            {
                texto = JuegoFinal.Activo ? "Acerca el misil a las puertas del lanzamisiles: entra solo"
                                          : "Lleva el misil al lanzamisiles y suelta el clic derecho dentro";
                destino = boca;
            }
        }

        string cabecera = (BotroDice.Instancia != null ? BotroDice.Instancia.nombre : "BOTRO") + "  ·  OBJETIVO";

        // Misión principal: llevar una esfera perfecta al Fisionador (si no hay guía del misil).
        if (string.IsNullOrEmpty(texto) && misionEsferaActiva && !misionEsferaTerminada)
        {
            if (MisionEsferaHecha)
            {
                misionEsferaTerminada = true;
                misionEsferaActiva = false;
                if (progresoListo) HUDCasco.Aviso("MISIÓN PRINCIPAL CUMPLIDA", "Esfera perfecta en el Fisionador", true);
            }
            else
            {
                cabecera = "MISIÓN PRINCIPAL";
                if (BuscarEsferaEnElMundo() != null && fisionador != null)
                {
                    texto = "Lleva la esfera perfecta (100 %) al Fisionador";
                    destino = fisionador.transform;
                }
                else
                {
                    texto = "Pule una piedra hasta el 100 % y llévala al Fisionador";
                }
            }
        }

        if (texto != textoGuia)
        {
            textoGuia = texto;
            guiaDesde = Time.unscaledTime;
        }
        cabeceraGuia = cabecera;
        if (destino != marcaGuia)
        {
            QuitarMarcaGuia();
            marcaGuia = destino;
            if (marcaGuia != null) SecuenciaIntro.SenalarObjetivo(marcaGuia);
        }
    }

    private void QuitarMarcaGuia()
    {
        if (marcaGuia != null) SecuenciaIntro.QuitarObjetivo(marcaGuia);
        marcaGuia = null;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(textoGuia) || Event.current.type != EventType.Repaint) return;

        AimAssistVisual estilo = AimAssistVisual.Instancia;
        Color placa = estilo != null ? estilo.colorPlaca : new Color(0.035f, 0.025f, 0.09f, 0.88f);
        Color neon = estilo != null ? estilo.colorNeon : new Color(0.926f, 0.887f, 1f, 1f);
        Color alto = estilo != null ? estilo.colorNeonAlto : new Color(0.914f, 0.616f, 0.992f, 1f);
        Font fuenteLED = estilo != null ? estilo.FuentePanel : TemaUINeon.FuenteHUD();
        Font fuenteCuerpo = TemaUINeon.FuenteHUD();

        if (estiloGuiaLED == null || estiloGuiaLED.font != fuenteLED)
        {
            estiloGuiaLED = new GUIStyle { font = fuenteLED, clipping = TextClipping.Overflow };
            estiloGuiaLED.normal.textColor = Color.white;
        }
        if (estiloGuiaTexto == null || estiloGuiaTexto.font != fuenteCuerpo)
        {
            estiloGuiaTexto = new GUIStyle { font = fuenteCuerpo, fontStyle = FontStyle.Bold, wordWrap = true, clipping = TextClipping.Overflow };
            estiloGuiaTexto.normal.textColor = Color.white;
        }

        // Mismo cuadro que el objetivo del tutorial (SecuenciaIntro): arriba en el centro, aparece con un pequeño pop.
        float e = Screen.height / 1080f;
        float aparicion = Mathf.Clamp01((Time.unscaledTime - guiaDesde) / 0.25f);
        float k = e * (1f + (1f - aparicion) * 0.12f);

        float ancho = 560f * k;
        estiloGuiaTexto.fontSize = Mathf.Max(8, Mathf.RoundToInt(21f * k));
        float altoTexto = estiloGuiaTexto.CalcHeight(new GUIContent(textoGuia), ancho - 32f * k);
        float altoPanel = Mathf.Max(62f * k, 30f * k + altoTexto + 8f * k);
        Rect r = new Rect((Screen.width - ancho) * 0.5f, 28f * e, ancho, altoPanel);

        AimAssistVisual.Rectangulo(r, AimAssistVisual.ConAlfa(placa, placa.a * aparicion), 4f * k);
        AimAssistVisual.BordeNeon(r, AimAssistVisual.ConAlfa(neon, 0.7f * aparicion), k, 4f * k);
        AimAssistVisual.EsquinasHUD(r, AimAssistVisual.ConAlfa(alto, aparicion), k);

        float m = 16f * k;
        string cabecera = cabeceraGuia;
        AimAssistVisual.TextoNeon(estiloGuiaLED, new Rect(r.x + m, r.y + 6f * k, r.width - 2f * m, 16f * k), cabecera, 14f * k, TextAnchor.UpperLeft, AimAssistVisual.ConAlfa(alto, aparicion), 0.5f);
        AimAssistVisual.TextoNeon(estiloGuiaTexto, new Rect(r.x + m, r.y + 24f * k, r.width - 2f * m, altoTexto + 4f * k), textoGuia, 21f * k, TextAnchor.MiddleCenter, AimAssistVisual.ConAlfa(neon, aparicion), 0.3f);
    }

    // =====================================================
    // AYUDAS
    // =====================================================

    private static string Pct(float fraccion) => Mathf.RoundToInt(fraccion * 100f) + " %";

    private static string Unidades(int n, string singular, string plural) => n + " " + (n == 1 ? singular : plural);
}
