using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Edificio que empieza en ruinas (un cubo) y se construye y mejora LANZÁNDOLE MONEDAS,
/// como la diana, la ametralladora y la desgastadora:
///  - Cualquier moneda lanzada (fusil o mano) que toque las ruinas, el edificio o su zona de pago suma su valor.
///  - Al completar el precio: las ruinas desaparecen y aparece el edificio (nivel 1). Luego se mejora hasta el máximo.
///  - Un cartel flotante dice cuántas monedas faltan; las ruinas o el edificio hacen 'bloop' con cada moneda.
///  - Cada nivel puede cambiar piezas (viejas/nuevas) y lanzar un evento (Inspector).
///
/// Se monta solo (con valores por defecto) en el Generador de Arañas, el Fisionador y la tienda de edificios.
/// Para cambiar precios, niveles o efectos, añadid el componente a mano en esos objetos: se configura solo
/// al añadirlo y lo que cambiéis se guarda.
/// </summary>
[DisallowMultipleComponent]
public class ConstruccionConMonedas : MonoBehaviour
{
    [Serializable]
    public class Nivel
    {
        [Tooltip("Monedas para llegar a este nivel (el 1 es construirlo). Si hay Id Economia en el Excel, manda el Excel.")]
        [Min(1)] public int precio = 20;
        [Tooltip("Piezas que desaparecen al llegar a este nivel.")]
        public GameObject[] piezasViejas;
        [Tooltip("Piezas que aparecen al llegar a este nivel.")]
        public GameObject[] piezasNuevas;
        [Tooltip("Qué más pasa al llegar a este nivel (p. ej. activar algo, cambiar un valor).")]
        public UnityEvent alLlegar = new UnityEvent();
    }

    public enum Tipo { Personalizado, GeneradorAranas, Fisionador, TiendaEdificios }

    [Header("Qué es")]
    [Tooltip("Cambia cómo se monta solo (qué se desbloquea al construirlo). Personalizado: solo lo de abajo.")]
    public Tipo tipo = Tipo.Personalizado;
    public string nombre = "EDIFICIO";
    [Tooltip("Id del Excel (EconomiaDemo) para los precios. Vacío o sin esa fila = los precios de cada nivel.")]
    public string idEconomia = "";

    [Header("Niveles (el 1 es construirlo)")]
    public List<Nivel> niveles = new List<Nivel>();

    [Header("Ruinas y edificio")]
    [Tooltip("Lo que se ve antes de construirlo. Vacío = se crean las ruinas (las rocas de la ametralladora) del tamaño del edificio. " +
             "Si aquí hay un cubo gris, al jugar se cambia por esas ruinas en su sitio y con su huella.")]
    public GameObject[] partesRuinas;
    [Tooltip("Tamaño de las ruinas respecto al hueco del edificio (el cubo): 1 = las rocas ocupan la base del cubo.")]
    [Min(0.05f)] public float escalaRuinas = 1f;
    [Tooltip("Solo si no hay ruinas que copiar en la escena: material del cubo de ruinas. Vacío = el de otras ruinas de la escena.")]
    public Material materialRuinas;
    [Tooltip("Lo que aparece al construirlo. Vacío = lo maneja su propio script (Generador, Fisionador) o los hijos del objeto.")]
    public GameObject[] partesConstruidas;
    [Tooltip("Qué más pasa al construirlo (nivel 1).")]
    public UnityEvent alConstruir = new UnityEvent();

    [Header("Efectos por defecto de los niveles")]
    [Tooltip("Generador de Arañas: arañas extra que se pueden tener por cada nivel por encima del 1.")]
    [Min(0)] public int aranasExtraPorNivel = 2;

    [Header("Antena con el número (como los otros edificios)")]
    [Tooltip("Pone junto al edificio una copia de la antena de los otros edificios (poste, LED y pantalla con las " +
             "monedas que faltan). Se copia de la ametralladora, la diana o la desgastadora de la escena.")]
    public bool usarAntena = true;
    [Tooltip("Dónde va la antena. Puede ser un objeto vacío o la vista previa que crea Tools > PiedrasIncr > Colocar antenas y cubos " +
             "(se oculta al jugar y la antena de verdad sale en su sitio, con su giro y su escala). Vacío = a un lado del edificio, en el suelo.")]
    public Transform puntoAntena;
    [Tooltip("Metros de separación del edificio si no hay Punto Antena.")]
    public float separacionAntena = 1f;
    [Tooltip("Solo sin Punto Antena: grados que se gira la antena sobre su eje vertical (180 = la pantalla mira al otro lado).")]
    public float giroAntena = 0f;
    [Tooltip("Velocidad a la que baja el número de la pantalla.")]
    public float velocidadNumerosPantalla = 15f;

    [Header("Cartel de texto (desactivado: los edificios solo usan la antena)")]
    [HideInInspector] public bool mostrarCartel = false;
    [Tooltip("Metros por encima del edificio.")]
    public float alturaCartel = 1.2f;
    public float tamanoCartel = 2.2f;
    [Tooltip("Distancia a partir de la que el cartel no se ve.")]
    public float distanciaCartel = 35f;
    [Tooltip("{0} = nombre, {1} = monedas aportadas, {2} = precio. Construir.")]
    public string formatoConstruir = "{0}\nCONSTRUIR  {1} / {2}";
    [Tooltip("{0} = nombre, {1} = aportadas, {2} = precio, {3} = nivel siguiente.")]
    public string formatoMejorar = "{0}\nNIVEL {3}  {1} / {2}";
    public string formatoMaximo = "{0}\nNIVEL MAX";

    [Header("Respuesta a las monedas")]
    [Tooltip("Cuánto crece con cada moneda (0.08 = un 8 %).")]
    public float fuerzaBloop = 0.08f;
    public float velocidadBloop = 14f;
    public AudioClip sonidoMoneda;
    public AudioClip sonidoConstruir;
    [Range(0f, 1f)] public float volumen = 0.8f;

    // --- Estado ---
    [Header("Estado (solo lectura)")]
    [SerializeField] private int nivelActual;      // 0 = en ruinas
    [SerializeField] private int monedasAportadas; // para el siguiente nivel

    public event Action ProgresoActualizado;

    public bool Construida => nivelActual > 0;
    public int NivelActual => nivelActual;
    public int MonedasAportadas => monedasAportadas;

    /// <summary>Con qué nombre se guarda en la partida (no cambiarlo o las partidas viejas no lo encuentran).</summary>
    public string IdGuardado => tipo != Tipo.Personalizado ? tipo.ToString()
                              : !string.IsNullOrEmpty(idEconomia) ? idEconomia : gameObject.name;
    public int NivelMaximo => Mathf.Max(1, niveles.Count);
    public bool EnMaximo => nivelActual >= NivelMaximo;
    public int PrecioSiguiente => EnMaximo ? 0 : Precio(nivelActual + 1);
    public int MonedasRestantes => EnMaximo ? 0 : Mathf.Max(0, PrecioSiguiente - monedasAportadas);

    private readonly HashSet<ProyectilArma> cobradosEsteFrame = new HashSet<ProyectilArma>();
    private int frameCobro = -1;
    private readonly Dictionary<Transform, Vector3> escalas = new Dictionary<Transform, Vector3>();
    // Para escalar cada pieza desde el suelo: su posición original y el punto del suelo (base de la pieza), en el espacio del padre.
    private readonly Dictionary<Transform, Vector3> posiciones = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Vector3> anclasSuelo = new Dictionary<Transform, Vector3>();
    private float bloop;
    private TextMeshPro cartel;

    // Antena copiada (null si no hay ninguna en la escena que copiar).
    private Transform antena;
    private Transform antenaVisual;
    private ControladorNeon ledAntena;
    private TMP_Text textoPantalla;
    private Color colorLedInicio = Color.red, colorLedFinal = Color.green;
    private float intensidadLedInicio = 1f, intensidadLedFinal = 5f;
    private float progresoLed;
    private float numeroMostrado;
    private Vector3 escalaAntenaVisual;
    private float bloopAntena;
    private GameObject camaraPantalla;   // cámara y canvas propios de la pantalla (se destruyen con el edificio)
    private GameObject canvasPantalla;
    private RenderTexture texturaPantalla;
    private static int copiasAntena;     // para separar las cámaras de cada copia
    private AudioSource audioSource;
    private Bounds limitesEdificio;

    // Animación de construir: se copian los valores de la ametralladora / diana / desgastadora de la escena
    // (estos son sus valores por defecto, por si no hay ninguna).
    private bool enTransicion;
    private float escalaTransicionAntena = 1f;
    private float velocidadDesaparicion = 10f, velocidadAparicion = 15f;
    private float velocidadRebote = 12f, intensidadRebote = 0.15f;
    private float multiplicadorBloopAntena = 1.15f, velocidadBloopAntena = 15f;
    private float porcentajeCascada = 0.5f;
    private float EsperaCascada => Mathf.Lerp(0.01f, 0.2f, porcentajeCascada);
    private const string NombreModeloRuinas = "Modelo Ruinas";

    // =====================================================
    // MONTAJE AUTOMÁTICO
    // =====================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        AnadirATodos();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo) => AnadirATodos();

    private static void AnadirATodos()
    {
        foreach (GeneradorAranas g in FindObjectsByType<GeneradorAranas>(FindObjectsInactive.Include))
            if (g != null && !g.Desbloqueado && g.GetComponent<ConstruccionConMonedas>() == null)
                g.gameObject.AddComponent<ConstruccionConMonedas>();

        foreach (Fisionador f in FindObjectsByType<Fisionador>(FindObjectsInactive.Include))
            if (f != null && !f.desbloqueado && f.mostrarPrecio && f.GetComponent<ConstruccionConMonedas>() == null)
                f.gameObject.AddComponent<ConstruccionConMonedas>();

        foreach (TiendaEdificiosTrigger t in FindObjectsByType<TiendaEdificiosTrigger>(FindObjectsInactive.Include))
            if (t != null && t.GetComponent<ConstruccionConMonedas>() == null)
                t.gameObject.AddComponent<ConstruccionConMonedas>();
    }

    // Al añadirlo (a mano en el editor o solo al empezar) se configura según el objeto.
    private void Reset() => ConfigurarPorDefecto();

    private void ConfigurarPorDefecto()
    {
        GeneradorAranas generador = GetComponent<GeneradorAranas>();
        Fisionador fisionador = GetComponent<Fisionador>();
        TiendaEdificiosTrigger tiendaEdificios = GetComponent<TiendaEdificiosTrigger>();

        if (generador != null)
        {
            tipo = Tipo.GeneradorAranas;
            giroAntena = 180f; // copiada sale con la pantalla hacia atrás
            nombre = "GENERADOR DE ARAÑAS";
            idEconomia = EconomiaDemo.Ids.GeneradorAranas;
            CrearNiveles(30, 60, 120);
            if (partesRuinas == null || partesRuinas.Length == 0) partesRuinas = generador.objetosBloqueado;
        }
        else if (fisionador != null)
        {
            tipo = Tipo.Fisionador;
            giroAntena = 180f; // copiada sale con la pantalla hacia atrás
            nombre = "FISIONADOR";
            idEconomia = EconomiaDemo.Ids.Fisionador; // nivel 1 del Excel (300); 2 y 3 los de aquí
            CrearNiveles(300, 450, 600);
            if (partesRuinas == null || partesRuinas.Length == 0) partesRuinas = fisionador.objetosBloqueado;
        }
        else if (tiendaEdificios != null)
        {
            tipo = Tipo.TiendaEdificios;
            nombre = "TIENDA DE EDIFICIOS";
            idEconomia = EconomiaDemo.Ids.TiendaEdificios;
            CrearNiveles(15, 30, 60);
        }
    }

    private void CrearNiveles(params int[] precios)
    {
        if (niveles != null && niveles.Count > 0) return;
        niveles = new List<Nivel>();
        foreach (int p in precios) niveles.Add(new Nivel { precio = p });
    }

    // =====================================================
    // CICLO DE VIDA
    // =====================================================

    private bool iniciado;

    private void AsegurarConfiguracion()
    {
        if (niveles == null || niveles.Count == 0) ConfigurarPorDefecto();
        if (niveles == null || niveles.Count == 0) CrearNiveles(20, 40, 80);
    }

    private void Start()
    {
        // Fisionador sin precio (se desbloquea con la primera esfera perfecta, ObjetivosDemo): sin antena ni cobro;
        // solo las ruinas en vez del cubo y su animación al desbloquearse.
        Fisionador fisionadorSinPrecio = GetComponent<Fisionador>();
        if (fisionadorSinPrecio != null && !fisionadorSinPrecio.mostrarPrecio)
        {
            PrepararFisionadorSinPrecio(fisionadorSinPrecio);
            return;
        }

        AsegurarConfiguracion();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;

        // El edificio no se compra de otra forma mientras esté este componente.
        Fisionador fisionador = GetComponent<Fisionador>();
        if (fisionador != null) fisionador.compraConTecla = false;

        limitesEdificio = CalcularLimites();
        CopiarAnimacionDeOtrasRuinas();
        // Generador, Fisionador y Tienda: sin ruinas se generan; con el cubo gris, se cambia por el modelo de ruinas.
        if (tipo != Tipo.Personalizado)
        {
            if (!TieneRuinas()) CrearCuboRuinas();
            else CambiarCubosPorRuinas();
        }

        // Ya construido por otro lado (guardado, Inspector): empieza en nivel 1.
        if (YaDesbloqueadoPorSuScript()) nivelActual = Mathf.Max(nivelActual, 1);

        // Partida cargada antes de que este componente existiera: se aplica ahora.
        if (Pendientes.TryGetValue(IdGuardado, out Vector2Int pendiente))
        {
            Pendientes.Remove(IdGuardado);
            FijarEstadoGuardado(pendiente.x, pendiente.y);
        }

        AplicarEstado(false);
        PrepararCobro();
        // Sin textos (como los otros edificios): solo la antena con el LED y el número.
        if (usarAntena) CrearAntena();
        // Encima de la antena, el nombre de lo que se compra y qué pasa al pagar.
        EtiquetaAntena.Poner(this, () => antenaVisual, () => EtiquetaAntena.Formatear(nombre, Construida, EnMaximo, nivelActual + 1, MonedasRestantes));
        numeroMostrado = MonedasRestantes;
        ActualizarCartel();
        iniciado = true;
    }

    // ---------- Fisionador sin precio ----------

    private Fisionador fisionadorSinPrecio;

    private bool EsFisionadorSinPrecio()
    {
        Fisionador f = GetComponent<Fisionador>();
        return f != null && !f.mostrarPrecio;
    }

    private void PrepararFisionadorSinPrecio(Fisionador f)
    {
        tipo = Tipo.Fisionador;
        if (string.IsNullOrEmpty(nombre) || nombre == "EDIFICIO") nombre = "FISIONADOR";
        if (!TieneRuinas() && f.objetosBloqueado != null) partesRuinas = (GameObject[])f.objetosBloqueado.Clone();
        if (!TieneRuinas()) { Destroy(this); return; }

        limitesEdificio = CalcularLimites();
        CopiarAnimacionDeOtrasRuinas();
        CambiarCubosPorRuinas();

        // Las ruinas las esconde este componente (con la animación), no el fisionador de golpe.
        if (f.objetosBloqueado != null)
        {
            List<GameObject> quedan = new List<GameObject>();
            foreach (GameObject go in f.objetosBloqueado) if (go != null && !EsRuina(go)) quedan.Add(go);
            f.objetosBloqueado = quedan.ToArray();
        }
        foreach (GameObject p in partesRuinas) if (p != null) p.SetActive(!f.Desbloqueado);

        fisionadorSinPrecio = f;
        f.AlDesbloquear += AlDesbloquearFisionador;
    }

    private void AlDesbloquearFisionador()
    {
        if (this != null && isActiveAndEnabled) StartCoroutine(AnimarDesbloqueoSinPrecio());
    }

    // Como al construir los otros: las rocas desaparecen en cascada y el fisionador brota con rebote.
    private IEnumerator AnimarDesbloqueoSinPrecio()
    {
        enTransicion = true;
        List<Transform> aparecen = new List<Transform>();
        if (fisionadorSinPrecio != null && fisionadorSinPrecio.objetosDesbloqueado != null)
            foreach (GameObject go in fisionadorSinPrecio.objetosDesbloqueado)
                if (go != null && go.activeSelf) { aparecen.Add(go.transform); Escalar(go.transform, 0f); }

        yield return DesaparecerRuinas();
        if (aparecen.Count > 0) yield return AparecerEnCascada(aparecen);
        enTransicion = false;
    }

    private void OnDisable()
    {
        if (fisionadorSinPrecio != null) fisionadorSinPrecio.AlDesbloquear -= AlDesbloquearFisionador;
    }

    private void OnEnable()
    {
        if (fisionadorSinPrecio != null)
        {
            fisionadorSinPrecio.AlDesbloquear -= AlDesbloquearFisionador;
            fisionadorSinPrecio.AlDesbloquear += AlDesbloquearFisionador;
        }
    }

    private void Update()
    {
        if (fisionadorSinPrecio != null)
        {
            // Desbloqueado sin el evento (partida cargada): las ruinas se van sin animar.
            if (fisionadorSinPrecio.Desbloqueado && !enTransicion && partesRuinas != null)
                foreach (GameObject p in partesRuinas) if (p != null && p.activeSelf) p.SetActive(false);
            return;
        }

        if (bloop > 0f && !enTransicion)
        {
            bloop = Mathf.MoveTowards(bloop, 0f, Time.deltaTime * velocidadBloop * fuerzaBloop);
            AplicarBloop();
        }
        OrientarCartel();
        ActualizarAntena();
    }

    private void OnDestroy()
    {
        if (camaraPantalla != null) Destroy(camaraPantalla);
        if (canvasPantalla != null) Destroy(canvasPantalla);
        if (texturaPantalla != null) texturaPantalla.Release();
    }

    private bool YaDesbloqueadoPorSuScript()
    {
        GeneradorAranas generador = GetComponent<GeneradorAranas>();
        if (generador != null && generador.Desbloqueado) return true;
        Fisionador fisionador = GetComponent<Fisionador>();
        if (fisionador != null && fisionador.desbloqueado) return true;
        return false;
    }

    // =====================================================
    // PRECIOS
    // =====================================================

    private int Precio(int nivel)
    {
        if (nivel < 1 || nivel > niveles.Count) return 0;
        int respaldo = Mathf.Max(1, niveles[nivel - 1].precio);
        if (string.IsNullOrEmpty(idEconomia)) return respaldo;
        // Lo que diga la matriz de economía (mínimo 1: hay que lanzarle al menos una moneda).
        return Mathf.Max(1, ProveedorEconomia.Actual.CosteOPorDefecto(idEconomia, nivel, respaldo));
    }

    // =====================================================
    // COBRO
    // =====================================================

    // Las monedas pagan al tocar las ruinas, el edificio o cualquier collider de este objeto.
    private void PrepararCobro()
    {
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            AnadirReceptor(c);
        if (partesRuinas != null)
            foreach (GameObject pieza in partesRuinas)
                if (pieza != null)
                    foreach (Collider c in pieza.GetComponentsInChildren<Collider>(true))
                        AnadirReceptor(c);
    }

    private void AnadirReceptor(Collider c)
    {
        if (c == null) return;
        ReceptorMonedasConstruccion receptor = c.GetComponent<ReceptorMonedasConstruccion>();
        if (receptor == null) receptor = c.gameObject.AddComponent<ReceptorMonedasConstruccion>();
        receptor.construccion = this;
    }

    /// <summary>Si 'otro' es una moneda lanzada (fusil o mano), paga y la destruye.</summary>
    public void IntentarCobrar(Collider otro)
    {
        if (otro == null || EnMaximo) return;

        Rigidbody rb = otro.attachedRigidbody;
        ProyectilArma proyectil = rb != null ? rb.GetComponent<ProyectilArma>() : null;
        if (proyectil == null) proyectil = otro.GetComponentInParent<ProyectilArma>();
        if (proyectil == null) return;

        Moneda moneda = proyectil.GetComponent<Moneda>();
        if (moneda == null) moneda = proyectil.GetComponentInChildren<Moneda>();
        if (moneda == null) return;

        if (frameCobro != Time.frameCount)
        {
            cobradosEsteFrame.Clear();
            frameCobro = Time.frameCount;
        }
        if (!cobradosEsteFrame.Add(proyectil)) return;

        Aportar(CambioMonedas.Cobrar(moneda, MonedasRestantes));
        bloop = fuerzaBloop;
        bloopAntena = 1f;
        if (sonidoMoneda != null) audioSource.PlayOneShot(sonidoMoneda, volumen);
        Destroy(proyectil.gameObject);
    }

    private void Aportar(int cantidad)
    {
        monedasAportadas += cantidad;
        while (!EnMaximo && monedasAportadas >= PrecioSiguiente)
        {
            int precio = PrecioSiguiente;
            monedasAportadas -= precio;
            SubirNivel(precio);
        }
        if (EnMaximo) monedasAportadas = 0;

        ActualizarCartel();
        ProgresoActualizado?.Invoke();
    }

    // =====================================================
    // NIVELES
    // =====================================================

    private void SubirNivel(int precioPagado)
    {
        nivelActual++;
        string id = string.IsNullOrEmpty(idEconomia) ? "Construccion:" + nombre : idEconomia;
        EventosEconomia.NotificarCompra(id, nivelActual, precioPagado);
        if (sonidoConstruir != null) audioSource.PlayOneShot(sonidoConstruir, volumen);

        if (nivelActual == 1) StartCoroutine(Construir());
        else AplicarNivel(nivelActual, true);

        AplicarEfectoPorDefecto();
    }

    // Como la ametralladora, la diana y la desgastadora (ConstruccionMonedasBase):
    // 1. la antena hace bloop y se esconde, 2. las rocas desaparecen en cascada,
    // 3. la antena renace y 4. el edificio brota en cascada con rebote.
    private IEnumerator Construir()
    {
        enTransicion = true;
        bloop = 0f;

        yield return EsconderAntena();                                   // 1
        yield return DesaparecerRuinas();                                // 2
        yield return MostrarAntena();                                    // 3

        AplicarEstado(true);                                             // 4
        AplicarNivel(1, true);
        alConstruir?.Invoke();
        ActualizarCartel();
        enTransicion = false;
    }

    // Las rocas de las ruinas desaparecen en cascada y luego se apagan las ruinas.
    private IEnumerator DesaparecerRuinas()
    {
        // Las ruinas, a su tamaño normal (sin el bloop de la última moneda).
        List<GameObject> partes = new List<GameObject>();
        if (partesRuinas != null)
            foreach (GameObject p in partesRuinas)
                if (p != null && p.activeSelf) { partes.Add(p); Escalar(p.transform, 1f); }

        List<Transform> piezas = new List<Transform>();
        foreach (GameObject p in partes) piezas.AddRange(PiezasDeRuina(p));
        Dictionary<Transform, Vector3> escalasPiezas = new Dictionary<Transform, Vector3>();
        foreach (Transform pieza in piezas)
            if (pieza != null && pieza.gameObject.activeInHierarchy) escalasPiezas[pieza] = pieza.localScale;
        int animando = 0;
        foreach (Transform pieza in piezas)
        {
            if (pieza == null || !escalasPiezas.ContainsKey(pieza)) continue;
            animando++;
            StartCoroutine(DesaparecerPieza(pieza, escalasPiezas[pieza], () => animando--));
            yield return new WaitForSeconds(EsperaCascada);
        }
        for (float espera = 0f; animando > 0 && espera < 3f; espera += Time.deltaTime) yield return null;

        // Fuera las ruinas; sus piezas se quedan como estaban (por si se vuelve a cargar una partida sin construir).
        foreach (GameObject p in partes) if (p != null) p.SetActive(false);
        foreach (KeyValuePair<Transform, Vector3> kv in escalasPiezas)
            if (kv.Key != null) { kv.Key.localScale = kv.Value; kv.Key.gameObject.SetActive(true); }
    }

    // Las piezas que desaparecen en cascada: las rocas del modelo de ruinas, o la parte entera si no lo es.
    private static List<Transform> PiezasDeRuina(GameObject parte)
    {
        List<Transform> piezas = new List<Transform>();
        Transform modelo = parte.transform.Find(NombreModeloRuinas);
        if (modelo != null && modelo.childCount > 0)
        {
            foreach (Transform hijo in modelo) if (hijo.gameObject.activeSelf) piezas.Add(hijo);
        }
        else piezas.Add(parte.transform);
        return piezas;
    }

    private IEnumerator DesaparecerPieza(Transform pieza, Vector3 escalaOriginal, Action alTerminar)
    {
        float umbralCero = escalaOriginal.magnitude * 0.05f + 0.01f;
        float tiempo = 0f;
        while (pieza != null && pieza.localScale.magnitude > umbralCero && tiempo < 2f)
        {
            tiempo += Time.deltaTime;
            pieza.localScale = Vector3.Lerp(pieza.localScale, Vector3.zero, Time.deltaTime * velocidadDesaparicion);
            yield return null;
        }
        if (pieza != null) { pieza.localScale = Vector3.zero; pieza.gameObject.SetActive(false); }
        alTerminar?.Invoke();
    }

    // Lo que hay que activar o desactivar según esté construido o no.
    private void AplicarEstado(bool animar)
    {
        bool construida = Construida;

        if (partesRuinas != null)
            foreach (GameObject p in partesRuinas)
                if (p != null) p.SetActive(!construida);

        switch (tipo)
        {
            case Tipo.GeneradorAranas:
                GeneradorAranas generador = GetComponent<GeneradorAranas>();
                if (construida && generador != null) generador.Desbloquear();
                MostrarHijos(construida, animar); // el modelo sale del suelo al construirlo
                break;
            case Tipo.Fisionador:
                Fisionador fisionador = GetComponent<Fisionador>();
                if (construida && fisionador != null) fisionador.Desbloquear();
                MostrarHijos(construida, animar);
                break;
            case Tipo.TiendaEdificios:
                TiendaEdificiosTrigger tienda = GetComponent<TiendaEdificiosTrigger>();
                if (tienda != null) tienda.enabled = construida;
                MostrarHijos(construida, animar);
                break;
        }

        if (partesConstruidas != null)
            foreach (GameObject p in partesConstruidas)
                if (p != null)
                {
                    p.SetActive(construida);
                    if (construida && animar) StartCoroutine(Aparecer(p.transform));
                }

        for (int n = 2; n <= NivelMaximo; n++)
            AplicarPiezasNivel(n, nivelActual >= n, false);
    }

    private void AplicarNivel(int nivel, bool animar)
    {
        AplicarPiezasNivel(nivel, true, animar);
        if (nivel >= 1 && nivel <= niveles.Count) niveles[nivel - 1].alLlegar?.Invoke();
    }

    private void AplicarPiezasNivel(int nivel, bool alcanzado, bool animar)
    {
        if (nivel < 1 || nivel > niveles.Count) return;
        Nivel n = niveles[nivel - 1];
        if (n.piezasViejas != null)
            foreach (GameObject p in n.piezasViejas)
                if (p != null && alcanzado) p.SetActive(false);
        if (n.piezasNuevas != null)
            foreach (GameObject p in n.piezasNuevas)
                if (p != null)
                {
                    p.SetActive(alcanzado);
                    if (alcanzado && animar) StartCoroutine(Aparecer(p.transform));
                }
    }

    // Efectos que ya traen los niveles sin configurar nada (luego se pueden cambiar o ampliar con 'Al Llegar').
    private void AplicarEfectoPorDefecto()
    {
        if (tipo == Tipo.GeneradorAranas && nivelActual >= 2 && aranasExtraPorNivel > 0)
        {
            TiendaTrabajo tienda = FindAnyObjectByType<TiendaTrabajo>(FindObjectsInactive.Include);
            if (tienda != null) tienda.maximoBots += aranasExtraPorNivel;
        }
    }

    // =====================================================
    // TIENDA DE EDIFICIOS: CUBO Y MODELO
    // =====================================================

    // Hijos visibles del objeto (el modelo), sin contar el cubo ni el cartel.
    private readonly List<GameObject> hijosModelo = new List<GameObject>();

    private void MostrarHijos(bool mostrar, bool animar)
    {
        if (!mostrar)
        {
            if (hijosModelo.Count == 0)
                foreach (Transform hijo in transform)
                    if (hijo.gameObject.activeSelf && !EsRuina(hijo.gameObject) && !EsIndicador(hijo))
                        hijosModelo.Add(hijo.gameObject);
            foreach (GameObject hijo in hijosModelo)
                if (hijo != null) hijo.SetActive(false);
        }
        else
        {
            // Lo que se ocultó aquí y lo que haya vuelto a encender su propio script (el generador oculta su modelo él solo).
            List<Transform> aparecen = new List<Transform>();
            foreach (Transform hijo in transform)
            {
                if (EsRuina(hijo.gameObject) || EsIndicador(hijo)) continue;
                if (!hijo.gameObject.activeSelf && !hijosModelo.Contains(hijo.gameObject)) continue;
                hijo.gameObject.SetActive(true);
                aparecen.Add(hijo);
            }
            // Brotan en cascada, como las armas de los otros edificios (todas empiezan a cero para que no se vean antes de su turno).
            if (animar && aparecen.Count > 0)
            {
                foreach (Transform hijo in aparecen) Escalar(hijo, 0f);
                StartCoroutine(AparecerEnCascada(aparecen));
            }
        }

        // Los renderers del propio objeto raíz (si los tiene).
        foreach (Renderer r in GetComponents<Renderer>()) r.enabled = mostrar;
    }

    private bool TieneRuinas()
    {
        if (partesRuinas != null)
            foreach (GameObject p in partesRuinas) if (p != null) return true;
        return false;
    }

    private bool EsRuina(GameObject go)
    {
        if (partesRuinas == null) return false;
        foreach (GameObject p in partesRuinas) if (p == go) return true;
        return false;
    }

    // =====================================================
    // RUINAS: EL MODELO DE LAS OTRAS (ROCAS) EN VEZ DEL CUBO
    // =====================================================

    private void CopiarAnimacionDeOtrasRuinas()
    {
        ConstruccionMonedasBase otra = FindAnyObjectByType<ConstruccionAmetralladoraMonedas>(FindObjectsInactive.Include);
        if (otra == null) otra = FindAnyObjectByType<ConstruccionMonedasBase>(FindObjectsInactive.Include);
        if (otra == null) return;
        velocidadDesaparicion = otra.velocidadDesaparicion;
        velocidadAparicion = otra.velocidadAparicion;
        velocidadRebote = otra.velocidadReboteArma;
        intensidadRebote = otra.intensidadReboteArma;
        multiplicadorBloopAntena = otra.multiplicadorBloopAntena;
        velocidadBloopAntena = otra.velocidadBloopAntena;
        porcentajeCascada = otra.porcentajeCascada;
    }

    // El grupo de rocas de las ruinas de otro edificio (la ametralladora antes que nadie): el padre que
    // reúne más piezas de sus Partes Ruinas. 'dueno' es ese edificio (para copiar el giro relativo).
    private static Transform BuscarModeloRuinas(out Transform dueno)
    {
        dueno = null;
        Transform mejor = null;
        int mejorPuntos = 0;
        foreach (ConstruccionMonedasBase c in FindObjectsByType<ConstruccionMonedasBase>(FindObjectsInactive.Include))
        {
            if (c == null || c.partesRuinas == null) continue;
            Dictionary<Transform, int> cuenta = new Dictionary<Transform, int>();
            foreach (GameObject p in c.partesRuinas)
            {
                if (p == null) continue;
                Transform padre = p.transform.parent;
                if (padre == null || padre == c.transform) continue;
                cuenta.TryGetValue(padre, out int n);
                cuenta[padre] = n + 1;
            }
            foreach (KeyValuePair<Transform, int> kv in cuenta)
            {
                if (kv.Value < 2) continue;
                int puntos = kv.Value
                           + (kv.Key.name.StartsWith("Ruinas", StringComparison.OrdinalIgnoreCase) ? 100 : 0)
                           + (c is ConstruccionAmetralladoraMonedas ? 1000 : 0);
                if (puntos > mejorPuntos) { mejorPuntos = puntos; mejor = kv.Key; dueno = c.transform; }
            }
        }
        return mejor;
    }

    private static bool EsCubo(Renderer r)
    {
        MeshFilter mf = r != null ? r.GetComponent<MeshFilter>() : null;
        return mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Cube";
    }

    // La pieza de ruinas que solo es un cubo gris (o un pivote con un cubo dentro): su renderer; si no, null.
    private static Renderer CuboDe(GameObject parte)
    {
        if (parte == null) return null;
        Renderer[] renders = parte.GetComponentsInChildren<Renderer>(true);
        return renders.Length == 1 && EsCubo(renders[0]) ? renders[0] : null;
    }

    private static Bounds LimitesRenderers(GameObject go, out bool hay)
    {
        hay = false;
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(false))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (!hay) { b = r.bounds; hay = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    /// <summary>
    /// Copia el modelo de ruinas de otro edificio, apoyado en 'baseMundo' (centro de abajo), girado 'giroY' grados
    /// y escalado (sin deformarlo) para que su huella quepa en 'hueco' (ancho x fondo del edificio) × escalaRuinas.
    /// Devuelve el pivote (en el suelo, con un BoxCollider para que las monedas paguen) o null si no hay modelo que copiar.
    /// </summary>
    private GameObject CrearModeloRuinas(Vector3 baseMundo, float giroY, Vector2 hueco, int capa)
    {
        Transform modelo = BuscarModeloRuinas(out Transform dueno);
        if (modelo == null || hueco.x <= 0.001f || hueco.y <= 0.001f) return null;

        GameObject copia = Instantiate(modelo.gameObject);
        copia.name = NombreModeloRuinas;
        // Que no cobre para el edificio del que se ha copiado (inmediato: luego se le ponen los receptores de este).
        foreach (ReceptorPagoConstruccion r in copia.GetComponentsInChildren<ReceptorPagoConstruccion>(true)) DestroyImmediate(r);
        foreach (ReceptorMonedasConstruccion r in copia.GetComponentsInChildren<ReceptorMonedasConstruccion>(true)) DestroyImmediate(r);

        // Si la original estaba a medio animar (encogida o apagada), sus rocas vuelven a verse con la escala de las demás.
        copia.SetActive(true);
        Vector3 escalaRoca = Vector3.zero;
        foreach (Transform roca in copia.transform)
            if (roca.localScale.sqrMagnitude > 0.0001f) { escalaRoca = roca.localScale; break; }
        foreach (Transform roca in copia.transform)
        {
            roca.gameObject.SetActive(true);
            if (roca.localScale.sqrMagnitude <= 0.0001f) roca.localScale = escalaRoca;
        }

        // Mismo giro respecto a su edificio que el de la ametralladora; tamaño de mundo igual que el original.
        Quaternion giroDueno = dueno != null ? Quaternion.Euler(0f, dueno.eulerAngles.y, 0f) : Quaternion.identity;
        copia.transform.SetPositionAndRotation(baseMundo, Quaternion.Inverse(giroDueno) * modelo.rotation);
        copia.transform.localScale = modelo.lossyScale;

        Bounds b = LimitesRenderers(copia, out bool hay);
        if (!hay || b.size.x <= 0.0001f || b.size.z <= 0.0001f)
        {
            DestroyImmediate(copia);
            return null;
        }

        // La huella de las rocas, al hueco del edificio (sin deformar: manda el lado que antes llena).
        float escala = Mathf.Min(hueco.x / b.size.x, hueco.y / b.size.z) * escalaRuinas;
        copia.transform.localScale *= escala;
        b = LimitesRenderers(copia, out _);
        copia.transform.position += baseMundo - new Vector3(b.center.x, b.min.y, b.center.z);
        b = LimitesRenderers(copia, out _);

        GameObject pivote = new GameObject("Ruinas " + nombre);
        pivote.layer = capa;
        pivote.transform.SetPositionAndRotation(baseMundo, Quaternion.identity);
        copia.transform.SetParent(pivote.transform, true);

        // Las rocas no tienen collider: una caja a su medida para que las monedas que le den paguen (como el cubo).
        BoxCollider caja = pivote.AddComponent<BoxCollider>();
        caja.center = b.center - baseMundo;
        caja.size = b.size;

        pivote.transform.rotation = Quaternion.Euler(0f, giroY, 0f);
        return pivote;
    }

    // Los cubos grises de Partes Ruinas (y de los Objetos Bloqueado del generador / fisionador) se cambian por el modelo.
    private void CambiarCubosPorRuinas()
    {
        GeneradorAranas generador = GetComponent<GeneradorAranas>();
        Fisionador fisionador = GetComponent<Fisionador>();

        for (int i = 0; i < partesRuinas.Length; i++)
        {
            GameObject parte = partesRuinas[i];
            if (CuboDe(parte) == null) continue;
            GameObject ruinas = CrearRuinasParaCubo(parte);
            if (ruinas == null) return; // no hay modelo que copiar: se queda el cubo

            partesRuinas[i] = ruinas;
            if (generador != null) Reemplazar(generador.objetosBloqueado, parte, ruinas);
            if (fisionador != null) Reemplazar(fisionador.objetosBloqueado, parte, ruinas);

            parte.SetActive(false);
            Destroy(parte);
        }
    }

    // Las ruinas en el sitio del cubo, con su huella y su giro, al lado de él en la jerarquía. No toca listas ni el cubo.
    private GameObject CrearRuinasParaCubo(GameObject parte)
    {
        Renderer cubo = CuboDe(parte);
        if (cubo == null) return null;

        Bounds bc = cubo.bounds;
        Vector3 tam = cubo.transform.lossyScale;
        GameObject ruinas = CrearModeloRuinas(new Vector3(bc.center.x, bc.min.y, bc.center.z), cubo.transform.eulerAngles.y,
                                              new Vector2(Mathf.Abs(tam.x), Mathf.Abs(tam.z)), parte.layer);
        if (ruinas == null) return null;

        ruinas.transform.SetParent(parte.transform.parent, true);
        ruinas.transform.SetSiblingIndex(parte.transform.GetSiblingIndex());
        ruinas.SetActive(parte.activeSelf);
        return ruinas;
    }

    private static void Reemplazar(GameObject[] lista, GameObject viejo, GameObject nuevo)
    {
        if (lista == null) return;
        for (int i = 0; i < lista.Length; i++) if (lista[i] == viejo) lista[i] = nuevo;
    }

    // Sin ruinas: el modelo de ruinas del tamaño del edificio (o, si no hay ninguno que copiar, un cubo gris).
    private void CrearCuboRuinas()
    {
        GameObject ruinas = CrearModeloRuinas(new Vector3(limitesEdificio.center.x, limitesEdificio.min.y, limitesEdificio.center.z),
                                              transform.eulerAngles.y, new Vector2(limitesEdificio.size.x, limitesEdificio.size.z),
                                              gameObject.layer);
        if (ruinas != null)
        {
            ruinas.transform.SetParent(transform, true);
            partesRuinas = new[] { ruinas };
            return;
        }


        // Pivote en el suelo (centro de la base), con el cubo dentro: crece y encoge desde el suelo.
        Vector3 tamano = limitesEdificio.size;
        GameObject pivote = new GameObject("Ruinas " + nombre);
        pivote.transform.SetPositionAndRotation(
            new Vector3(limitesEdificio.center.x, limitesEdificio.min.y, limitesEdificio.center.z),
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f));

        GameObject cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubo.name = "Cubo " + nombre;
        cubo.transform.SetParent(pivote.transform, false);
        cubo.transform.localPosition = new Vector3(0f, tamano.y * 0.5f, 0f);
        cubo.transform.localScale = tamano;

        pivote.transform.SetParent(transform, true);

        Material material = materialRuinas != null ? materialRuinas : MaterialDeOtroCubo();
        if (material != null) cubo.GetComponent<Renderer>().sharedMaterial = material;

        partesRuinas = new[] { pivote };
    }

    // El material de los cubos de las otras ruinas, para que se vean igual.
    private static Material MaterialDeOtroCubo()
    {
        foreach (GeneradorAranas g in FindObjectsByType<GeneradorAranas>(FindObjectsInactive.Include))
            if (g.objetosBloqueado != null)
                foreach (GameObject o in g.objetosBloqueado)
                    if (o != null && o.GetComponentInChildren<Renderer>(true) != null)
                        return o.GetComponentInChildren<Renderer>(true).sharedMaterial;
        foreach (Fisionador f in FindObjectsByType<Fisionador>(FindObjectsInactive.Include))
            if (f.objetosBloqueado != null)
                foreach (GameObject o in f.objetosBloqueado)
                    if (o != null && o.GetComponentInChildren<Renderer>(true) != null)
                        return o.GetComponentInChildren<Renderer>(true).sharedMaterial;
        return null;
    }

    private Bounds CalcularLimites()
    {
        // El generador apaga su modelo en Awake: para medirlo hay que contar también lo inactivo.
        Renderer[] renders = GetComponentsInChildren<Renderer>(tipo == Tipo.GeneradorAranas);
        bool hay = false;
        Bounds b = new Bounds(transform.position, Vector3.one * 2f);
        foreach (Renderer r in renders)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (!hay) { b = r.bounds; hay = true; }
            else b.Encapsulate(r.bounds);
        }
        if (partesRuinas != null)
            foreach (GameObject p in partesRuinas)
                if (p != null)
                    foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!hay) { b = r.bounds; hay = true; }
                        else b.Encapsulate(r.bounds);
                    }
        return b;
    }

    // =====================================================
    // ANIMACIONES
    // =====================================================

    private void GuardarEscala(Transform t)
    {
        if (t == null || escalas.ContainsKey(t)) return;
        escalas[t] = t.localScale;
        posiciones[t] = t.localPosition;

        // Base de la pieza (centro de abajo de lo que se ve): crece y encoge pegada al suelo, como con el pivote abajo.
        bool hay = false;
        Bounds b = default;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (!hay) { b = r.bounds; hay = true; }
            else b.Encapsulate(r.bounds);
        }
        Vector3 baseMundo = hay ? new Vector3(b.center.x, b.min.y, b.center.z) : t.position;
        anclasSuelo[t] = t.parent != null ? t.parent.InverseTransformPoint(baseMundo) : baseMundo;
    }

    // Escala la pieza respecto a su tamaño original, dejando su base quieta en el suelo.
    private void Escalar(Transform t, float factor)
    {
        if (t == null) return;
        GuardarEscala(t);
        Vector3 ancla = anclasSuelo[t];
        t.localScale = escalas[t] * factor;
        t.localPosition = ancla + (posiciones[t] - ancla) * factor;
    }

    // Crece desde el suelo hasta pasarse un poco y vuelve a su tamaño (como AnimarAparicionPieza de los otros edificios).
    private IEnumerator Aparecer(Transform t)
    {
        GuardarEscala(t);
        float rebote = 1f + intensidadRebote;
        float factor = 0f, tiempo = 0f;
        Escalar(t, 0f);
        while (t != null && Mathf.Abs(rebote - factor) > rebote * 0.02f && tiempo < 2f)
        {
            tiempo += Time.deltaTime;
            factor = Mathf.Lerp(factor, rebote, Time.deltaTime * velocidadAparicion);
            Escalar(t, factor);
            yield return null;
        }
        factor = rebote;
        tiempo = 0f;
        while (t != null && Mathf.Abs(factor - 1f) > 0.02f && tiempo < 2f)
        {
            tiempo += Time.deltaTime;
            factor = Mathf.Lerp(factor, 1f, Time.deltaTime * velocidadRebote);
            Escalar(t, factor);
            yield return null;
        }
        Escalar(t, 1f);
    }

    private IEnumerator AparecerEnCascada(List<Transform> piezas)
    {
        foreach (Transform pieza in piezas)
        {
            if (pieza == null) continue;
            StartCoroutine(Aparecer(pieza));
            yield return new WaitForSeconds(EsperaCascada);
        }
    }

    // ---------- La antena se esconde y renace (EsconderAntena / MostrarAntena de los otros edificios) ----------

    private IEnumerator EsconderAntena()
    {
        if (antenaVisual == null) yield break;
        yield return LlevarEscalaAntena(multiplicadorBloopAntena, velocidadBloopAntena * 2f);
        yield return LlevarEscalaAntena(0f, velocidadDesaparicion);
    }

    private IEnumerator MostrarAntena()
    {
        if (antenaVisual == null) yield break;
        progresoLed = 0f;
        yield return LlevarEscalaAntena(multiplicadorBloopAntena, velocidadAparicion);
        yield return LlevarEscalaAntena(1f, velocidadBloopAntena);
    }

    private IEnumerator LlevarEscalaAntena(float destino, float velocidad)
    {
        float tiempo = 0f;
        while (Mathf.Abs(escalaTransicionAntena - destino) > 0.02f && tiempo < 2f)
        {
            tiempo += Time.deltaTime;
            escalaTransicionAntena = Mathf.Lerp(escalaTransicionAntena, destino, Time.deltaTime * velocidad);
            yield return null;
        }
        escalaTransicionAntena = destino;
    }

    // Crece un poco con cada moneda: las ruinas si está sin construir, el edificio si ya está.
    private void AplicarBloop()
    {
        float factor = 1f + bloop;
        if (!Construida)
        {
            if (partesRuinas == null) return;
            foreach (GameObject p in partesRuinas)
                if (p != null) Escalar(p.transform, factor);
        }
        else
        {
            foreach (Transform hijo in transform)
            {
                if (EsIndicador(hijo)) continue;
                if (!hijo.gameObject.activeSelf || EsRuina(hijo.gameObject)) continue;
                Escalar(hijo, factor);
            }
        }
    }

    // =====================================================
    // CARTEL
    // =====================================================

    private bool EsIndicador(Transform t)
    {
        return (cartel != null && t == cartel.transform) || (antena != null && t == antena);
    }

    // =====================================================
    // ANTENA (copia de la de los otros edificios)
    // =====================================================

    // Antena de un edificio de la escena que se pueda copiar: su modelo, su LED, el texto de su pantalla y sus colores.
    private struct FuenteAntena
    {
        public Transform raizEdificio, antenaVisual;
        public ControladorNeon led;
        public TMP_Text texto;
        public Color colorInicio, colorFinal;
        public float intensidadInicio, intensidadFinal;
    }

    private static bool BuscarFuenteAntena(out FuenteAntena f)
    {
        f = default;
        foreach (ConstruccionAmetralladoraMonedas c in FindObjectsByType<ConstruccionAmetralladoraMonedas>(FindObjectsInactive.Include))
            if (c.antenaVisual != null && c.textoPantallaAntena != null)
            {
                f = new FuenteAntena { raizEdificio = c.transform.root, antenaVisual = c.antenaVisual, led = c.ledAntena, texto = c.textoPantallaAntena,
                                       colorInicio = c.colorInicio, colorFinal = c.colorFinal, intensidadInicio = c.intensidadInicio, intensidadFinal = c.intensidadFinal };
                return true;
            }
        foreach (ConstruccionDianaBloopMonedas c in FindObjectsByType<ConstruccionDianaBloopMonedas>(FindObjectsInactive.Include))
            if (c.antenaVisual != null && c.textoPantallaAntena != null)
            {
                f = new FuenteAntena { raizEdificio = c.transform.root, antenaVisual = c.antenaVisual, led = c.ledAntena, texto = c.textoPantallaAntena,
                                       colorInicio = c.colorInicio, colorFinal = c.colorFinal, intensidadInicio = c.intensidadInicio, intensidadFinal = c.intensidadFinal };
                return true;
            }
        foreach (DesbloqueoProcesadoraMonedas c in FindObjectsByType<DesbloqueoProcesadoraMonedas>(FindObjectsInactive.Include))
            if (c.antenaVisual != null && c.textoPantallaAntena != null)
            {
                f = new FuenteAntena { raizEdificio = c.transform.root, antenaVisual = c.antenaVisual, led = c.ledAntena, texto = c.textoPantallaAntena,
                                       colorInicio = c.colorInicio, colorFinal = c.colorFinal, intensidadInicio = c.intensidadInicio, intensidadFinal = c.intensidadFinal };
                return true;
            }
        return false;
    }

    private bool CrearAntena()
    {
        FuenteAntena f;
        if (!BuscarFuenteAntena(out f))
        {
            Debug.LogWarning("[" + nombre + "] No hay ninguna antena en la escena que copiar (ametralladora, diana o desgastadora): este edificio no tendrá indicador.", this);
            return false;
        }

        // 1. El modelo: desde la antena hacia arriba hasta colgar del edificio, incluyendo el LED si está dentro.
        Transform raiz = RaizAntena(f);

        Canvas canvasOriginal = f.texto.canvas != null ? f.texto.canvas.rootCanvas : null;
        Camera camaraOriginal = canvasOriginal != null ? canvasOriginal.worldCamera : null;
        RenderTexture texturaOriginal = camaraOriginal != null ? camaraOriginal.targetTexture : null;
        if (texturaOriginal == null)
        {
            Debug.LogWarning("[" + nombre + "] La pantalla de la antena que se iba a copiar no usa una cámara con textura: este edificio no tendrá indicador.", this);
            return false;
        }

        GameObject copia = Instantiate(raiz.gameObject);
        copia.name = "Antena " + nombre;
        // Que no cobre para el edificio del que se ha copiado.
        // (Inmediato: más abajo se le ponen los receptores de este edificio y no deben encontrarse los viejos.)
        foreach (ReceptorPagoConstruccion r in copia.GetComponentsInChildren<ReceptorPagoConstruccion>(true)) DestroyImmediate(r);
        foreach (ReceptorMonedasConstruccion r in copia.GetComponentsInChildren<ReceptorMonedasConstruccion>(true)) DestroyImmediate(r);
        copia.transform.localScale = raiz.lossyScale;
        antena = copia.transform;

        if (puntoAntena != null)
        {
            antena.SetPositionAndRotation(puntoAntena.position, puntoAntena.rotation);
            // Vista previa colocada en la escena: manda también su escala, y se oculta (la antena de verdad va en su sitio).
            if (puntoAntena.GetComponentInChildren<Renderer>(true) != null)
            {
                antena.localScale = puntoAntena.lossyScale;
                puntoAntena.gameObject.SetActive(false);
            }
        }
        else
        {
            PoseAutomaticaAntena(f, raiz, out Vector3 posicion, out Quaternion rotacion);
            antena.SetPositionAndRotation(posicion, rotacion);
        }
        antena.SetParent(transform, true);

        // Las piezas que se corresponden en la copia (mismo camino desde la raíz).
        antenaVisual = Correspondiente(raiz, antena, f.antenaVisual);
        Transform ledCopia = f.led != null && f.led.transform.IsChildOf(raiz) ? Correspondiente(raiz, antena, f.led.transform) : null;
        ledAntena = ledCopia != null ? ledCopia.GetComponent<ControladorNeon>() : null;
        if (antenaVisual != null) escalaAntenaVisual = antenaVisual.localScale;

        // 2. La pantalla: cámara y canvas propios, pintando en una textura propia (si no, saldría el número del otro).
        texturaPantalla = new RenderTexture(texturaOriginal.descriptor) { name = "Pantalla " + nombre };
        texturaPantalla.Create();

        camaraPantalla = Instantiate(camaraOriginal.gameObject);
        camaraPantalla.name = "Camara Pantalla " + nombre;
        copiasAntena++;
        // Lejos de la original: cada cámara solo ve su canvas.
        camaraPantalla.transform.position = camaraOriginal.transform.position + Vector3.up * (300f * copiasAntena);
        Camera camara = camaraPantalla.GetComponent<Camera>();
        camara.targetTexture = texturaPantalla;
        foreach (AudioListener oido in camaraPantalla.GetComponentsInChildren<AudioListener>(true)) Destroy(oido);

        canvasPantalla = Instantiate(canvasOriginal.gameObject);
        canvasPantalla.name = "Canvas Pantalla " + nombre;
        Canvas canvas = canvasPantalla.GetComponent<Canvas>();
        canvas.worldCamera = camara;
        Transform textoCopia = Correspondiente(canvasOriginal.transform, canvasPantalla.transform, f.texto.transform);
        textoPantalla = textoCopia != null ? textoCopia.GetComponent<TMP_Text>() : null;

        // La pantalla del modelo copiado muestra la textura nueva.
        foreach (Renderer r in copia.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materiales = r.sharedMaterials;
            bool cambia = false;
            for (int i = 0; i < materiales.Length; i++)
            {
                Material m = materiales[i];
                if (m == null) continue;
                foreach (int id in m.GetTexturePropertyNameIDs())
                {
                    if (m.GetTexture(id) != texturaOriginal) continue;
                    if (!cambia) { materiales = r.materials; m = materiales[i]; cambia = true; }
                    else m = materiales[i];
                    m.SetTexture(id, texturaPantalla);
                }
            }
            if (cambia) r.materials = materiales;
        }

        colorLedInicio = f.colorInicio; colorLedFinal = f.colorFinal;
        intensidadLedInicio = f.intensidadInicio; intensidadLedFinal = f.intensidadFinal;

        // Las monedas que le den a la antena también pagan.
        foreach (Collider c in copia.GetComponentsInChildren<Collider>(true)) AnadirReceptor(c);
        return true;
    }

    private static Transform RaizAntena(FuenteAntena f)
    {
        Transform raiz = f.antenaVisual;
        while (raiz.parent != null && raiz.parent != f.raizEdificio &&
               (f.led == null || !f.led.transform.IsChildOf(raiz)))
            raiz = raiz.parent;
        return raiz;
    }

    // Sin Punto Antena: a la derecha del edificio, en el suelo, girada como la original respecto a su edificio (+ giroAntena).
    private void PoseAutomaticaAntena(FuenteAntena f, Transform raiz, out Vector3 posicion, out Quaternion rotacion)
    {
        Quaternion rotacionRelativa = Quaternion.Inverse(f.raizEdificio.rotation) * raiz.rotation;
        Vector3 derecha = transform.right; derecha.y = 0f;
        if (derecha.sqrMagnitude < 0.001f) derecha = Vector3.right;
        derecha.Normalize();
        float ancho = Mathf.Abs(Vector3.Dot(limitesEdificio.extents, new Vector3(Mathf.Abs(derecha.x), 0f, Mathf.Abs(derecha.z))));
        posicion = limitesEdificio.center + derecha * (ancho + separacionAntena);
        posicion.y = limitesEdificio.min.y;
        rotacion = Quaternion.AngleAxis(giroAntena, Vector3.up) * (transform.rotation * rotacionRelativa);
    }

#if UNITY_EDITOR
    // ---------- Para la herramienta del editor (Tools > PiedrasIncr > Colocar antenas y cubos) ----------

    /// <summary>Rellena tipo, nombre, niveles y ruinas como al jugar, si aún no están.</summary>
    public void EditorConfigurar() => AsegurarConfiguracion();

    /// <summary>Sin ruinas: crea el cubo gris (con su pivote en el suelo) y lo deja en Partes Ruinas.</summary>
    public GameObject EditorCrearCubo()
    {
        if (tipo == Tipo.Personalizado || TieneRuinas()) return null;
        limitesEdificio = CalcularLimites();
        CrearCuboRuinas();
        return partesRuinas[0];
    }

    /// <summary>¿Esta pieza de ruinas es solo un cubo gris (o un pivote con un cubo dentro)?</summary>
    public static bool EditorEsCubo(GameObject parte) => CuboDe(parte) != null;

    /// <summary>Crea las ruinas (modelo de la ametralladora) en el sitio del cubo. No toca listas ni el cubo (eso, con Undo, la herramienta).</summary>
    public GameObject EditorRuinasParaCubo(GameObject cubo) => CrearRuinasParaCubo(cubo);

    /// <summary>Sin Punto Antena: pone una vista previa de la antena donde saldría al jugar y la deja como Punto Antena.</summary>
    public GameObject EditorCrearVistaAntena()
    {
        if (!usarAntena || puntoAntena != null || !BuscarFuenteAntena(out FuenteAntena f)) return null;
        Transform raiz = RaizAntena(f);
        limitesEdificio = CalcularLimites();
        PoseAutomaticaAntena(f, raiz, out Vector3 posicion, out Quaternion rotacion);

        GameObject vista = Instantiate(raiz.gameObject);
        vista.name = "Antena " + nombre;
        vista.transform.localScale = raiz.lossyScale;
        vista.transform.SetPositionAndRotation(posicion, rotacion);
        // Solo el modelo: sin scripts ni física (no debe cobrar ni hacer nada; al jugar se oculta).
        for (int pasada = 0; pasada < 3; pasada++)
        {
            foreach (MonoBehaviour mb in vista.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
            foreach (Joint j in vista.GetComponentsInChildren<Joint>(true)) DestroyImmediate(j);
            foreach (Rigidbody rb in vista.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
            foreach (Collider c in vista.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (AudioSource a in vista.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        }
        // Al lado del edificio, no dentro: así no cuenta para su tamaño ni para el trigger de la tienda.
        vista.transform.SetParent(transform.parent, true);
        vista.transform.SetSiblingIndex(transform.GetSiblingIndex() + 1);
        puntoAntena = vista.transform;
        return vista;
    }
#endif

    // El objeto de 'copiaRaiz' que está en el mismo sitio (camino de hijos) que 'original' dentro de 'originalRaiz'.
    private static Transform Correspondiente(Transform originalRaiz, Transform copiaRaiz, Transform original)
    {
        if (original == null) return null;
        List<int> camino = new List<int>();
        for (Transform t = original; t != null && t != originalRaiz; t = t.parent) camino.Insert(0, t.GetSiblingIndex());
        Transform actual = copiaRaiz;
        foreach (int indice in camino)
        {
            if (indice >= actual.childCount) return null;
            actual = actual.GetChild(indice);
        }
        return actual;
    }

    // Número de monedas que faltan (baja poco a poco, sube de golpe), LED según el progreso y bloop con cada moneda.
    private void ActualizarAntena()
    {
        if (antena == null) return;

        float faltan = EnMaximo ? 0f : MonedasRestantes;
        float progreso = EnMaximo ? 1f : (PrecioSiguiente > 0 ? (float)monedasAportadas / PrecioSiguiente : 0f);

        if (textoPantalla != null)
        {
            if (numeroMostrado < faltan) numeroMostrado = faltan;
            numeroMostrado = Mathf.MoveTowards(numeroMostrado, faltan, velocidadNumerosPantalla * Time.deltaTime);
            textoPantalla.text = EnMaximo && numeroMostrado <= 0.01f ? "MAX" : Mathf.CeilToInt(numeroMostrado).ToString();
        }

        if (ledAntena != null)
        {
            progresoLed = Mathf.Lerp(progresoLed, progreso, Time.deltaTime * 5f);
            ledAntena.colorNeon = Color.Lerp(colorLedInicio, colorLedFinal, progresoLed);
            ledAntena.intensidad = Mathf.Lerp(intensidadLedInicio, intensidadLedFinal, progresoLed);
        }

        if (antenaVisual != null)
        {
            bloopAntena = Mathf.MoveTowards(bloopAntena, 0f, Time.deltaTime * 6f);
            antenaVisual.localScale = escalaAntenaVisual * ((1f + 0.15f * bloopAntena) * escalaTransicionAntena);
        }
    }

    private void CrearCartel()
    {
        if (!mostrarCartel) return;

        GameObject go = new GameObject("Cartel " + nombre);
        go.transform.SetParent(transform, true);
        go.transform.position = new Vector3(limitesEdificio.center.x, limitesEdificio.max.y + alturaCartel, limitesEdificio.center.z);
        go.transform.localScale = Vector3.one;
        Vector3 escalaPadre = go.transform.lossyScale;
        go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, escalaPadre.x), 1f / Mathf.Max(0.0001f, escalaPadre.y),
                                              1f / Mathf.Max(0.0001f, escalaPadre.z)) * tamanoCartel * 0.1f;

        cartel = go.AddComponent<TextMeshPro>();
        cartel.alignment = TextAlignmentOptions.Center;
        cartel.fontSize = 10f;
        cartel.textWrappingMode = TextWrappingModes.NoWrap;

        TemaUINeon tema = TemaUINeon.Actual;
        if (tema != null)
        {
            if (tema.fuenteTMP != null) cartel.font = tema.fuenteTMP;
            if (tema.MaterialTexto != null) cartel.fontSharedMaterial = tema.MaterialTexto;
            cartel.color = tema.colorNeon;
        }
    }

    private void ActualizarCartel()
    {
        if (cartel == null) return;
        string texto;
        try
        {
            if (EnMaximo) texto = string.Format(formatoMaximo, nombre);
            else if (!Construida) texto = string.Format(formatoConstruir, nombre, monedasAportadas, PrecioSiguiente);
            else texto = string.Format(formatoMejorar, nombre, monedasAportadas, PrecioSiguiente, nivelActual + 1);
        }
        catch (FormatException)
        {
            texto = nombre;
        }
        cartel.text = texto;
    }

    private void OrientarCartel()
    {
        if (cartel == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        bool visible = (cam.transform.position - cartel.transform.position).sqrMagnitude <= distanciaCartel * distanciaCartel;
        if (cartel.enabled != visible) cartel.enabled = visible;
        if (!visible) return;

        Vector3 hacia = cartel.transform.position - cam.transform.position;
        hacia.y = 0f;
        if (hacia.sqrMagnitude > 0.0001f) cartel.transform.rotation = Quaternion.LookRotation(hacia, Vector3.up);
    }

    // =====================================================
    // GUARDADO
    // =====================================================

    // Estados de la partida cargada para edificios que aún no se han montado (id → nivel, monedas).
    private static readonly Dictionary<string, Vector2Int> Pendientes = new Dictionary<string, Vector2Int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarPendientes() => Pendientes.Clear();

    /// <summary>
    /// Carga de partida (DemoSaveAdapter): restaura el edificio con ese id. Si aún no existe
    /// (se monta solo al empezar), se aplica en cuanto aparezca.
    /// </summary>
    public static void RestaurarPorId(string id, int nivel, int aportadas)
    {
        if (string.IsNullOrEmpty(id)) return;

        bool encontrado = false;
        foreach (ConstruccionConMonedas c in FindObjectsByType<ConstruccionConMonedas>(FindObjectsInactive.Include))
        {
            if (c == null || c.IdGuardado != id) continue;
            c.RestaurarEstado(nivel, aportadas);
            encontrado = true;
        }

        if (!encontrado) Pendientes[id] = new Vector2Int(nivel, aportadas);
    }

    /// <summary>Restaura nivel y monedas aportadas sin cobrar ni animar ni avisar de compras (cargar partida).</summary>
    public void RestaurarEstado(int nivel, int aportadas)
    {
        if (EsFisionadorSinPrecio()) return; // lo guarda y restaura el propio Fisionador
        AsegurarConfiguracion();
        FijarEstadoGuardado(nivel, aportadas);
        if (!iniciado) return; // Start lo aplica todo

        AplicarEstado(false);
        ActualizarCartel();
    }

    // Nivel y monedas guardados + los efectos de los niveles alcanzados (no se guardan aparte).
    private void FijarEstadoGuardado(int nivel, int aportadas)
    {
        int anterior = nivelActual;
        nivelActual = Mathf.Clamp(nivel, 0, NivelMaximo);
        monedasAportadas = EnMaximo ? 0 : Mathf.Clamp(aportadas, 0, Mathf.Max(0, PrecioSiguiente - 1));

        for (int n = Mathf.Max(1, anterior + 1); n <= nivelActual; n++)
        {
            if (n >= 2 && tipo == Tipo.GeneradorAranas && aranasExtraPorNivel > 0)
            {
                TiendaTrabajo tienda = FindAnyObjectByType<TiendaTrabajo>(FindObjectsInactive.Include);
                if (tienda != null) tienda.maximoBots += aranasExtraPorNivel;
            }
            if (n <= niveles.Count) niveles[n - 1].alLlegar?.Invoke();
            if (n == 1) alConstruir?.Invoke();
        }
    }
}

