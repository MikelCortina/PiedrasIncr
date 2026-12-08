using System.Collections;
using UnityEngine;
using System.Collections.Generic;

public class SistemaConstruccion : MonoBehaviour
{
    public static SistemaConstruccion Instancia;

    void Awake()
    {
        if (Instancia == null) Instancia = this;
        else { Destroy(gameObject); return; }

        if (inventarioEdificios == null)
            inventarioEdificios = GetComponent<InventarioEdificios>();
    }

    public enum TipoEdificio
    {
        Rampa,
        Pared,
        Libre,
        Procesadora,
        Ventilador
    }

    [System.Serializable]
    public struct InfoEdificio
    {
        public string nombre;
        public TipoEdificio tipo;
        public GameObject[] prefabsReales;
        public GameObject[] prefabsHologramas;

        [Tooltip("Genera el holograma a partir del prefab real (sin scripts ni física) en vez de usar Prefabs Hologramas. " +
                 "Así no hay que mantener una copia del edificio. Si Prefabs Hologramas está vacío se genera siempre. " +
                 "Ojo: el holograma generado no detecta choques (HologramaColision); deja los prefabs de holograma en las paredes.")]
        public bool hologramaAutomatico;

        [Header("Ajustes de Offset")]
        [Tooltip("Desplazamiento extra (Ej: subirlo un poco en Y)")]
        public Vector3 offsetPosicion;
        [Tooltip("Rotación extra (Ej: girarlo 90 grados por defecto)")]
        public Vector3 offsetRotacion;
    }

    [Header("Martillo")]
    public GameObject modeloMartillo;

    [Header("Tienda / inventario")]
    [Tooltip("Añade InventarioEdificios en este mismo GameObject, o arrástralo aquí.")]
    public InventarioEdificios inventarioEdificios;
    private bool tiendaEdificiosAbierta = false;


    [Header("Catálogo de Edificios")]
    public InfoEdificio[] edificios;
    private int indiceEdificioActual = 0;
    private int indiceVarianteActual = 0;

    // Índice del catálogo 'desde' llevado al rango (circular); -1 si el catálogo está vacío.
    int IndiceCircular(int desde)
    {
        if (edificios == null || edificios.Length == 0) return -1;
        return (desde % edificios.Length + edificios.Length) % edificios.Length;
    }

    [Header("Referencias")]
    public Camera camaraPrincipal;

    [Header("Capas (Layers)")]
    public LayerMask capaSuelo;
    public LayerMask capaConectores;
    public LayerMask capaEdificios;

    [Header("Estilo de Contornos (Holograma y Destrucción)")]
    public Color colorOutlineValido = Color.green;
    public float grosorOutlineValido = 2f;
    [Space(5)]
    public Color colorOutlineInvalido = Color.red;
    public float grosorOutlineInvalido = 2f;
    [Space(5)]
    public Color colorOutlineDestruccion = Color.red;
    public float grosorOutlineDestruccion = 4f;

    [Header("Preview holográfico (misma estética que la tienda)")]
    [Tooltip("Usa el color neón del tema común (el mismo que la tienda holográfica).")]
    public bool usarColorTemaNeon = true;
    [Tooltip("Color del holograma cuando se puede construir (si no se usa el tema).")]
    public Color colorHologramaValido = new Color(0.30f, 0.92f, 1f, 1f);
    [Tooltip("Color del holograma cuando no se puede construir.")]
    public Color colorHologramaInvalido = new Color(1f, 0.22f, 0.22f, 1f);
    [Range(0.05f, 1f)] public float opacidadPreview = 0.85f;
    public float intensidadHolograma = 1.4f;
    [Tooltip("Líneas de escaneo por metro.")]
    public float lineasHolograma = 18f;
    [Tooltip("Inclinación de las líneas: 0 = horizontales como en la tienda (no se ven en suelos planos), 90 = avanzan a lo largo de la pieza.")]
    [Range(0f, 90f)] public float inclinacionLineas = 45f;
    [Tooltip("Brillo de la banda de luz que sube.")]
    [Range(0f, 1f)] public float bandaHolograma = 0.6f;

    [Header("Animación de montaje")]
    [Tooltip("Al construir, el edificio se monta pieza a pieza. Si se desactiva, se usa el efecto bloop.")]
    public bool animarMontaje = true;
    [Min(0.05f)] public float duracionMontaje = 0.5f;
    [Min(0.05f)] public float duracionPiezaMontaje = 0.2f;
    public float alturaCaidaPiezas = 2f;
    [Min(1)] public int maxPiezasMontaje = 30;
    [Min(1)] public int piezasMinimasMontaje = 6;
    [Tooltip("Opcional: efecto (polvo, chispas...) al terminar de montarse.")]
    public GameObject efectoFinMontaje;

    [Header("Ajustes de Construcción")]
    public KeyCode teclaConstruccion = KeyCode.B;
    public KeyCode teclaCambiarTipo = KeyCode.Tab;
    public float velocidadRotacion = 10f;
    [Tooltip("Gira la estructura que estás colocando un paso fijo (cualquier tipo de estructura).")]
    public KeyCode teclaRotarPaso = KeyCode.R;
    [Tooltip("Grados que gira cada pulsación de la tecla de rotar.")]
    public float gradosRotacionPaso = 90f;
    [Tooltip("La siguiente estructura empieza con el mismo giro que la última (con R o el ratón). Si se desactiva, cada una empieza sin girar.")]
    public bool conservarRotacion = true;

    [Header("Inclinación según el suelo")]
    [Tooltip("Al colocar libremente, la estructura se inclina con la superficie que hay debajo (cuestas, rampas...).")]
    public bool inclinarSegunSuelo = true;
    [Tooltip("Superficies más inclinadas que esto (grados) no sirven para colocar: así no se pegan estructuras a las paredes.")]
    [Range(0f, 90f)] public float inclinacionMaximaColocacion = 45f;
    [Tooltip("Un conector que está por debajo del suelo más de esto (metros) no se puede usar para imantar.")]
    [Min(0f)] public float toleranciaAtravesarSuelo = 0.1f;
    [Tooltip("Rapidez con la que el holograma se adapta a la nueva inclinación (más alto = más inmediato).")]
    public float suavizadoInclinacion = 15f;
    [Tooltip("Permite colocar estructuras encima de otras de distinto tipo (p. ej. sobre una rampa), orientadas con su superficie.")]
    public bool colocarSobreEstructuras = true;

    [Header("Piedras bajo las estructuras")]
    [Tooltip("Al construir, las piedras que quedan dentro o debajo de la estructura se suben a su superficie.")]
    public bool subirPiedrasAlConstruir = true;
    public string tagPiedra = "Piedra";
    [Tooltip("Capas en las que se buscan piedras.")]
    public LayerMask capaPiedras = ~0;
    [Tooltip("Segundos tras construir en los que se repite la comprobación (la estructura crece con el efecto bloop).")]
    [Min(0f)] public float repetirSubidaPiedrasTras = 0.35f;
    public float distanciaMaximaConstruccion = 15f;
    public float tiempoEsperaConstruccion = 0.5f;

    [Header("Ajustes de Curvatura Dinámica (Eje X)")]
    [Tooltip("Mantén esta tecla para acceder a la geometría y curvar la rampa lateralmente (Puedes usar rueda del ratón)")]
    public KeyCode teclaCurvar = KeyCode.Space;
    public float velocidadCurvatura = 3f;
    public float curvaturaMaxima = 3f;

    [Header("Adaptación de rampas al terreno (eje Y)")]
    [Tooltip("Al enganchar una rampa a otra, el extremo libre se dobla hasta apoyarse en el suelo y acaba con su inclinación. " +
             "El extremo enganchado no se mueve y conserva la pendiente de la rampa anterior, así los cambios de cuesta a llano quedan unidos.")]
    public bool adaptarRampasAlTerreno = true;
    [Tooltip("Lo máximo (metros) que puede subir o bajar el extremo libre para buscar el suelo. Si el suelo está más lejos, la rampa queda recta.")]
    [Min(0f)] public float alturaMaximaAdaptacion = 4f;
    [Tooltip("Inclinación máxima (grados) con la que puede acabar el extremo libre respecto a la rampa.")]
    [Range(0f, 80f)] public float pendienteMaximaAdaptacion = 40f;
    [Tooltip("Metros que el conector del extremo libre queda por encima del suelo. Si queda a ras, el relieve lo entierra y no deja enganchar la siguiente rampa.")]
    [Min(0f)] public float margenSobreSueloAdaptacion = 0.05f;
    [Tooltip("Rapidez con la que el holograma se dobla hacia el terreno (más alto = más inmediato).")]
    public float suavizadoAdaptacion = 14f;

    // --- Estructura para guardar el estado original de TODOS los conectores ---
    private struct ConectorCache
    {
        public Transform transform;
        public Vector3 originalRootPos;
        public Quaternion originalRootRot;
    }

    // --- Variables Internas de Curvatura ---
    private float curvaturaActual = 0f;
    private float tiempoCurvado = 0f;
    private MeshFilter[] hologramMeshFilters;
    private Vector3[][] hologramOriginalVerts;
    private List<ConectorCache> conectoresHologramaCache = new List<ConectorCache>();
    private float hologramaMinZ, hologramaMaxZ;

    // --- Doblez vertical (adaptación al terreno) ---
    // y += doblezAltura·(3u²−2u³) + doblezPendiente·(u³−u²), con u = (z − doblezZFijo) / (doblezZLibre − doblezZFijo).
    // En el extremo fijo (u=0) no mueve ni gira nada; en el libre (u=1) sube doblezAltura y acaba con pendiente doblezPendiente/L.
    private float doblezAltura, doblezPendiente;
    private float doblezZFijo, doblezZLibre = 1f;
    private float doblezAlturaAplicada, doblezPendienteAplicada;
    private float doblezZFijoAplicado = float.NaN;

    // --- Pared sobre el raíl de una rampa deformada ---
    // El holograma de la pared se coloca donde iría con la rampa recta y su malla se deforma con la forma de la rampa.
    private Transform railParedObjetivo;
    private MeshFilter[] paredMeshFilters;
    private Vector3[][] paredVertsOriginales;
    private bool paredDeformada;

    // --- Apariencia del preview ---
    private Material materialHoloValido;
    private Material materialHoloInvalido;
    private readonly List<Renderer> renderersPreview = new List<Renderer>();
    private bool? estadoPreviewAplicado;

    // --- Variables Internas del Sistema ---
    private GameObject hologramaActual;
    public bool modoConstruccion = false;
    private bool estaImantado = false;
    private Collider imanApuntado = null;
    private float rotacionManualOffset = 0f;
    // Normal de la superficie donde se coloca (objetivo) y la que se aplica, suavizada.
    private Vector3 normalSueloObjetivo = Vector3.up;
    private Vector3 normalSueloActual = Vector3.up;
    public GameObject edificioApuntado = null;
    private GameObject edificioApuntadoAnterior = null;
    private float cooldownHolograma = 0f;
    private Collider slotBloqueado = null;
    private Vector3? posicionSueloBloqueada = null;
    private float timerBloqueoSlot = 0f;

    void Update()
    {
        // La tienda tiene prioridad: no cambiar piezas, rotar ni construir detrás de la UI.
        if (tiendaEdificiosAbierta) return;

        if (modoConstruccion && Input.GetKeyDown(teclaCambiarTipo))
        {
            CambiarEdificioActual();
        }

        if (timerBloqueoSlot > 0f)
        {
            timerBloqueoSlot -= Time.deltaTime;

            if (timerBloqueoSlot <= 0f)
            {
                slotBloqueado = null;
                posicionSueloBloqueada = null;
            }
        }

        if (modoConstruccion)
        {
            if (cooldownHolograma > 0f)
            {
                if (hologramaActual != null && hologramaActual.activeSelf)
                {
                    hologramaActual.SetActive(false);
                }

                cooldownHolograma -= Time.deltaTime;

                if (cooldownHolograma <= 0f && hologramaActual == null)
                {
                    CrearHolograma();
                }

                return;
            }
            else if (hologramaActual != null)
            {
                // ==========================================
                // LÓGICA DE CURVATURA DINÁMICA (SOLO RAMPAS)
                // ==========================================
                if (edificios[indiceEdificioActual].tipo == TipoEdificio.Rampa)
                {
                    ManejarCurvaturaRampa();
                }

                // 1. Calculamos la posición y rotación base (Imán o Suelo)
                ManejarPosicionamientoYMagnetismo();

                // 2. Calculamos la rotación manual (Clic derecho)
                ManejarRotacionLibre();

                // 3. APLICAMOS EL OFFSET (Posición y Rotación extra desde el Inspector)
                if (hologramaActual.activeSelf)
                {
                    InfoEdificio actual = edificios[indiceEdificioActual];
                    hologramaActual.transform.Rotate(actual.offsetRotacion, Space.Self);
                    hologramaActual.transform.Translate(actual.offsetPosicion, Space.Self);
                }

                // 3b. Las rampas enganchadas doblan su extremo libre hasta el suelo.
                if (edificios[indiceEdificioActual].tipo == TipoEdificio.Rampa)
                {
                    ActualizarAdaptacionTerreno();
                }
                // Las paredes en el raíl de una rampa curvada o doblada siguen su forma.
                else if (edificios[indiceEdificioActual].tipo == TipoEdificio.Pared)
                {
                    ActualizarParedSobreRampa();
                }

                // 4. Validamos colores y colocamos
                ActualizarColorYValidacion();
                ManejarColocacionODestruccion();
            }
        }
    }

    public void BloquearPorTienda(bool bloquear)
    {
        tiendaEdificiosAbierta = bloquear;
        if (hologramaActual != null)
            hologramaActual.SetActive(!bloquear && modoConstruccion);
    }

    public void SetModoConstruccion(bool activar)
    {
        if (modoConstruccion == activar) return;

        modoConstruccion = activar;

        if (modeloMartillo != null)
        {
            modeloMartillo.SetActive(modoConstruccion);
        }

        if (modoConstruccion)
        {
            if (cooldownHolograma <= 0f) CrearHolograma();
            LogJuego.Info("Modo construcción ACTIVADO");
        }
        else
        {
            DestruirHolograma();
            LogJuego.Info("Modo construcción DESACTIVADO");
        }
    }

    void CambiarEdificioActual()
    {
        int siguiente = IndiceCircular(indiceEdificioActual + 1);
        if (siguiente < 0) return;
        indiceEdificioActual = siguiente;
        DestruirHolograma();

        cooldownHolograma = 0f;
        CrearHolograma();
    }

    void CrearHolograma()
    {
        if (!conservarRotacion) rotacionManualOffset = 0f;

        int indice = IndiceCircular(indiceEdificioActual);
        if (indice < 0) return;
        indiceEdificioActual = indice;

        InfoEdificio edificioActual = edificios[indiceEdificioActual];

        bool hayHologramas = edificioActual.prefabsHologramas != null && edificioActual.prefabsHologramas.Length > 0;
        bool hayReales = edificioActual.prefabsReales != null && edificioActual.prefabsReales.Length > 0;

        if ((edificioActual.hologramaAutomatico || !hayHologramas) && hayReales)
        {
            indiceVarianteActual = Random.Range(0, edificioActual.prefabsReales.Length);
            hologramaActual = CrearHologramaDesdeReal(edificioActual.prefabsReales[indiceVarianteActual]);
        }
        else if (hayHologramas)
        {
            indiceVarianteActual = Random.Range(0, edificioActual.prefabsHologramas.Length);
            hologramaActual = Instantiate(edificioActual.prefabsHologramas[indiceVarianteActual]);
        }

        if (hologramaActual != null)
        {
            PrepararAparienciaPreview();
        }
        else
        {
            Debug.LogError("No hay hologramas ni prefabs reales asignados para el edificio: " + edificioActual.nombre);
            return;
        }

        slotBloqueado = null;
        posicionSueloBloqueada = null;
        timerBloqueoSlot = 0f;

        // Si es una rampa, preparamos las cachés de los vértices para curvarla
        if (edificioActual.tipo == TipoEdificio.Rampa)
        {
            curvaturaActual = 0f;
            tiempoCurvado = 0f;
            InicializarCurvaturaHolograma();
        }
    }

    // Copia del prefab real que solo sirve para ver dónde va: sin scripts, sin física y sin sonido.
    // Se monta dentro de un contenedor desactivado para que ningún script llegue a ejecutar su Awake
    // (Unity llama a Awake aunque el componente esté desactivado, así que hay que quitarlos antes de activarla).
    GameObject CrearHologramaDesdeReal(GameObject prefabReal)
    {
        if (prefabReal == null) return null;

        GameObject contenedor = new GameObject("ContenedorHolograma");
        contenedor.SetActive(false);

        GameObject copia = Instantiate(prefabReal, contenedor.transform);
        copia.name = prefabReal.name + " (Holograma)";

        QuitarScripts(copia);

        foreach (Collider c in copia.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Rigidbody rb in copia.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.detectCollisions = false; }
        foreach (AudioSource a in copia.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
        foreach (Animator an in copia.GetComponentsInChildren<Animator>(true)) an.enabled = false;
        foreach (UnityEngine.AI.NavMeshObstacle o in copia.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true)) o.enabled = false;
        foreach (ParticleSystem ps in copia.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.playOnAwake = false;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // Fuera de los raycasts: el ratón no debe "ver" el propio holograma ni sus conectores.
        int capaIgnorar = LayerMask.NameToLayer("Ignore Raycast");
        if (capaIgnorar >= 0)
            foreach (Transform t in copia.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = capaIgnorar;

        copia.transform.SetParent(null, false);
        Destroy(contenedor);
        return copia;
    }

    // Borra todos los scripts. Si uno depende de otro (RequireComponent) se reintenta hasta que no quede ninguno.
    static void QuitarScripts(GameObject raiz)
    {
        for (int intento = 0; intento < 5; intento++)
        {
            MonoBehaviour[] scripts = raiz.GetComponentsInChildren<MonoBehaviour>(true);
            if (scripts.Length == 0) return;

            for (int i = scripts.Length - 1; i >= 0; i--)
            {
                if (scripts[i] == null) continue;
                // Se comprueba antes si otro componente lo requiere, para no provocar errores en consola.
                if (EsRequerido(scripts[i])) continue;
                DestroyImmediate(scripts[i]);
            }
        }

        // Lo que no se haya podido borrar, al menos desactivado.
        foreach (MonoBehaviour mb in raiz.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) mb.enabled = false;
    }

    static bool EsRequerido(Component componente)
    {
        System.Type tipo = componente.GetType();
        foreach (Component otro in componente.GetComponents<Component>())
        {
            if (otro == null || otro == componente) continue;
            foreach (RequireComponent req in otro.GetType().GetCustomAttributes(typeof(RequireComponent), true))
            {
                if ((req.m_Type0 != null && req.m_Type0.IsAssignableFrom(tipo)) ||
                    (req.m_Type1 != null && req.m_Type1.IsAssignableFrom(tipo)) ||
                    (req.m_Type2 != null && req.m_Type2.IsAssignableFrom(tipo)))
                    return true;
            }
        }
        return false;
    }

    void DestruirHolograma()
    {
        if (hologramaActual != null) Destroy(hologramaActual);
        hologramaActual = null;

        railParedObjetivo = null;
        paredMeshFilters = null;
        paredVertsOriginales = null;
        paredDeformada = false;

        renderersPreview.Clear();
        estadoPreviewAplicado = null;

        if (edificioApuntadoAnterior != null)
        {
            VariacionAlbedo[] variacionesAnt = edificioApuntadoAnterior.GetComponentsInChildren<VariacionAlbedo>();
            foreach (VariacionAlbedo va in variacionesAnt) va.RestaurarContorno();

            edificioApuntadoAnterior = null;
            edificioApuntado = null;
        }
    }

    // ========================================================
    // DEFORMADOR MATEMÁTICO DE RAMPAS (EJE X)
    // ========================================================
    void InicializarCurvaturaHolograma()
    {
        hologramMeshFilters = hologramaActual.GetComponentsInChildren<MeshFilter>();
        hologramOriginalVerts = new Vector3[hologramMeshFilters.Length][];
        Transform rootTransform = hologramaActual.transform;

        for (int i = 0; i < hologramMeshFilters.Length; i++)
        {
            Mesh clon = Instantiate(hologramMeshFilters[i].sharedMesh);
            hologramMeshFilters[i].mesh = clon;
            hologramOriginalVerts[i] = clon.vertices;
        }

        // Cada holograma nuevo empieza recto: el doblez se recalcula al engancharlo.
        doblezAltura = 0f;
        doblezPendiente = 0f;
        doblezAlturaAplicada = 0f;
        doblezPendienteAplicada = 0f;
        doblezZFijoAplicado = float.NaN;

        conectoresHologramaCache.Clear();
        Transform conectorEntrada = null;
        Transform conectorSalida = null;

        Transform[] hijos = hologramaActual.GetComponentsInChildren<Transform>();
        foreach (Transform t in hijos)
        {
            if (t.CompareTag("ConectorEntrada")) conectorEntrada = t;
            if (t.CompareTag("ConectorSalida")) conectorSalida = t;

            if (t.CompareTag("ConectorSalida") || t.CompareTag("ConectorEntrada") ||
                t.CompareTag("RailRampa") || t.CompareTag("ConectorParedSalida") ||
                t.CompareTag("ConectorParedEntrada") || t.name.Contains("PuntoConexion"))
            {
                ConectorCache cache = new ConectorCache();
                cache.transform = t;
                cache.originalRootPos = rootTransform.InverseTransformPoint(t.position);
                cache.originalRootRot = Quaternion.Inverse(rootTransform.rotation) * t.rotation;
                conectoresHologramaCache.Add(cache);
            }
        }

        if (conectorEntrada != null && conectorSalida != null)
        {
            hologramaMinZ = rootTransform.InverseTransformPoint(conectorEntrada.position).z;
            hologramaMaxZ = rootTransform.InverseTransformPoint(conectorSalida.position).z;
        }
        else
        {
            hologramaMinZ = float.MaxValue;
            hologramaMaxZ = float.MinValue;
            foreach (var cache in conectoresHologramaCache)
            {
                if (cache.originalRootPos.z < hologramaMinZ) hologramaMinZ = cache.originalRootPos.z;
                if (cache.originalRootPos.z > hologramaMaxZ) hologramaMaxZ = cache.originalRootPos.z;
            }
        }

        // Suelta, la curva queda fija en la Salida (MaxZ) como siempre; al engancharla, el extremo fijo pasa a ser el enganchado.
        doblezZFijo = hologramaMaxZ;
        doblezZLibre = hologramaMinZ;
    }

    void ManejarCurvaturaRampa()
    {
        if (Input.GetKey(teclaCurvar))
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel") * 10f;
            float teclado = 0f;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.UpArrow)) teclado = 1f;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.DownArrow)) teclado = -1f;

            float inputTotal = scroll + (teclado * Time.deltaTime * velocidadCurvatura);

            if (inputTotal == 0f)
            {
                tiempoCurvado += Time.deltaTime * velocidadCurvatura * 0.5f;
                curvaturaActual = Mathf.Sin(tiempoCurvado) * curvaturaMaxima;
            }
            else
            {
                curvaturaActual += inputTotal;
                curvaturaActual = Mathf.Clamp(curvaturaActual, -curvaturaMaxima, curvaturaMaxima);
                tiempoCurvado = Mathf.Asin(curvaturaActual / curvaturaMaxima);
            }

            AplicarCurvaturaHolograma();
        }
    }

    // --- Deformación de un punto de la rampa (espacio de la raíz): la matemática está en FormaRampa ---

    // Forma que tiene ahora el holograma (la misma que se dará a la rampa real y se guardará en la partida).
    FormaRampa FormaActual()
    {
        return new FormaRampa
        {
            escala = hologramaActual != null ? hologramaActual.transform.lossyScale : Vector3.one,
            curvatura = curvaturaActual,
            minZ = hologramaMinZ,
            maxZ = hologramaMaxZ,
            doblezAltura = doblezAltura,
            doblezPendiente = doblezPendiente,
            doblezZFijo = doblezZFijo,
            doblezZLibre = doblezZLibre
        };
    }

    Vector3 CurvarLateral(Vector3 pRoot) => FormaActual().CurvarLateral(pRoot);
    Vector3 DeformarPuntoRampa(Vector3 pRoot) => FormaActual().Deformar(pRoot);
    Quaternion GiroExtraRampa(float z) => FormaActual().GiroExtra(z);
    bool HayDoblez() => FormaActual().TieneDoblez;

    // ========================================================
    // ADAPTACIÓN DE RAMPAS AL TERRENO (EJE Y)
    // ========================================================
    // Con la rampa enganchada, el conector enganchado queda fijo (misma posición y pendiente que la rampa anterior)
    // y el extremo libre baja o sube hasta el suelo, acabando con la inclinación del terreno.
    void ActualizarAdaptacionTerreno()
    {
        if (hologramMeshFilters == null || hologramaActual == null) return;

        float alturaObjetivo = 0f, pendienteObjetivo = 0f;
        bool hayObjetivo = false;

        // Extremo fijo: el conector enganchado (así la junta con la rampa anterior no se mueve ni gira, ni con la
        // curva lateral ni con el doblez). Suelta, la Salida, como siempre.
        float zFijo = hologramaMaxZ, zLibre = hologramaMinZ;
        ConectorCache? libre = null;

        if (estaImantado && imanApuntado != null && hologramaActual.activeSelf)
        {
            bool fijoEsEntrada = imanApuntado.CompareTag("ConectorSalida");
            string nombreFijo = fijoEsEntrada ? "PuntoConexion_Entrada" : "PuntoConexion_Salida";
            string nombreLibre = fijoEsEntrada ? "PuntoConexion_Salida" : "PuntoConexion_Entrada";

            ConectorCache? fijo = null;
            foreach (ConectorCache c in conectoresHologramaCache)
            {
                if (c.transform == null) continue;
                if (c.transform.name == nombreFijo) fijo = c;
                else if (c.transform.name == nombreLibre) libre = c;
            }

            if (fijo.HasValue && libre.HasValue)
            {
                zFijo = fijo.Value.originalRootPos.z;
                zLibre = libre.Value.originalRootPos.z;
            }
            else
            {
                libre = null;
            }
        }

        // Otro extremo fijo (se ha enganchado por el otro lado o se ha soltado): se empieza sin doblar para no dar un salto.
        if (!Mathf.Approximately(zFijo, doblezZFijo) || !Mathf.Approximately(zLibre, doblezZLibre))
        {
            doblezZFijo = zFijo;
            doblezZLibre = zLibre;
            doblezAltura = 0f;
            doblezPendiente = 0f;
        }

        if (adaptarRampasAlTerreno && libre.HasValue)
        {
            hayObjetivo = CalcularDoblezTerreno(libre.Value.originalRootPos, zLibre - zFijo, out alturaObjetivo, out pendienteObjetivo);
        }

        if (!hayObjetivo) { alturaObjetivo = 0f; pendienteObjetivo = 0f; }

        float k = 1f - Mathf.Exp(-suavizadoAdaptacion * Time.deltaTime);
        doblezAltura = Mathf.Lerp(doblezAltura, alturaObjetivo, k);
        doblezPendiente = Mathf.Lerp(doblezPendiente, pendienteObjetivo, k);
        if (Mathf.Abs(doblezAltura - alturaObjetivo) < 0.002f) doblezAltura = alturaObjetivo;
        if (Mathf.Abs(doblezPendiente - pendienteObjetivo) < 0.002f) doblezPendiente = pendienteObjetivo;

        if (doblezAltura != doblezAlturaAplicada || doblezPendiente != doblezPendienteAplicada || doblezZFijo != doblezZFijoAplicado)
        {
            AplicarCurvaturaHolograma();
        }
    }

    // Altura y pendiente final (en unidades de u) que llevan el extremo libre al suelo. False si no hay suelo al alcance.
    bool CalcularDoblezTerreno(Vector3 libreOriginalRoot, float L, out float altura, out float pendiente)
    {
        altura = 0f;
        pendiente = 0f;
        if (Mathf.Abs(L) < 0.01f) return false;

        Transform raiz = hologramaActual.transform;
        // La raíz está escalada: el doblez va en unidades locales. Esto son los metros (en mundo) de una unidad local hacia arriba.
        Vector3 arribaLocal = raiz.TransformVector(Vector3.up);
        if (arribaLocal.y < 0.05f) return false;

        // Dónde quedaría el extremo libre sin doblar (con la curva lateral ya aplicada).
        Vector3 extremo = raiz.TransformPoint(CurvarLateral(libreOriginalRoot));
        // Al colocarla suelta, la raíz se apoya en el suelo: el conector queda a esta altura sobre él.
        // Se le suma un margen para que el conector no quede a ras (o enterrado por el relieve) y se pueda seguir enganchando.
        float holgura = libreOriginalRoot.y * arribaLocal.magnitude + margenSobreSueloAdaptacion;

        // Al doblar, el extremo también se desplaza en horizontal (la rampa puede venir inclinada):
        // se repite el rayo bajo la posición resultante para apoyarlo en el suelo que de verdad tendrá debajo.
        float margen = alturaMaximaAdaptacion + Mathf.Abs(holgura) + 1f;
        float h = 0f;
        RaycastHit suelo = default;
        for (int i = 0; i < 3; i++)
        {
            Vector3 punto = extremo + arribaLocal * h;
            if (!Physics.Raycast(punto + Vector3.up * margen, Vector3.down, out suelo, margen * 2f, capaSuelo, QueryTriggerInteraction.Ignore))
                return false;
            h = (suelo.point.y + holgura - extremo.y) / arribaLocal.y;
        }
        if (!SuperficieColocable(suelo.normal)) return false;
        if (Mathf.Abs(h * arribaLocal.y) > alturaMaximaAdaptacion) return false;

        // Inclinación del terreno en el sentido de la rampa, en unidades locales de la raíz.
        Vector3 sentido = raiz.InverseTransformVector(Vector3.ProjectOnPlane(raiz.forward, suelo.normal));
        float k = Mathf.Abs(sentido.z) > 0.05f ? sentido.y / sentido.z : 0f;
        float kMax = Mathf.Tan(pendienteMaximaAdaptacion * Mathf.Deg2Rad);
        k = Mathf.Clamp(k, -kMax, kMax);

        altura = h;
        pendiente = k * L;
        return true;
    }

    void AplicarCurvaturaHolograma()
    {
        doblezAlturaAplicada = doblezAltura;
        doblezPendienteAplicada = doblezPendiente;
        doblezZFijoAplicado = doblezZFijo;

        if (hologramMeshFilters == null) return;
        float lengthZ = hologramaMaxZ - hologramaMinZ;
        if (Mathf.Abs(lengthZ) <= 0.001f) return;

        Transform rootTransform = hologramaActual.transform;
        FormaRampa forma = FormaActual();

        for (int i = 0; i < hologramMeshFilters.Length; i++)
        {
            Mesh m = hologramMeshFilters[i].mesh;
            Vector3[] verts = m.vertices;
            Vector3[] orig = hologramOriginalVerts[i];
            Transform mfTransform = hologramMeshFilters[i].transform;

            for (int j = 0; j < verts.Length; j++)
            {
                Vector3 vRoot = rootTransform.InverseTransformPoint(mfTransform.TransformPoint(orig[j]));
                verts[j] = mfTransform.InverseTransformPoint(rootTransform.TransformPoint(forma.Deformar(vRoot)));
            }
            m.vertices = verts;
            m.RecalculateNormals();
            m.RecalculateBounds();
        }

        foreach (ConectorCache cache in conectoresHologramaCache)
        {
            if (cache.transform == null) continue;

            cache.transform.position = rootTransform.TransformPoint(forma.Deformar(cache.originalRootPos));
            cache.transform.rotation = rootTransform.rotation * (forma.GiroExtra(cache.originalRootPos.z) * cache.originalRootRot);
        }
    }

    void AplicarCurvaturaAObjetoReal(GameObject estructuraReal)
    {
        // Misma deformación que el holograma (y que al cargar la partida): mallas, colisiones y conectores.
        CurvaturaRampa.Aplicar(estructuraReal, FormaActual());
    }
    // ========================================================

    // ========================================================
    // PAREDES SOBRE RAMPAS DEFORMADAS
    // ========================================================
    // El holograma ya está en la pose que tendría con la rampa recta (ColocarEnConector): se deforma su malla con la
    // misma forma que la rampa. Al soltarlo del raíl vuelve a su malla recta.
    void ActualizarParedSobreRampa()
    {
        if (hologramaActual == null) return;

        CurvaturaRampa rampa = railParedObjetivo != null && hologramaActual.activeSelf
            ? railParedObjetivo.GetComponentInParent<CurvaturaRampa>()
            : null;

        if (rampa == null || rampa.forma.EsRecta)
        {
            if (paredDeformada) RestaurarMallasPared();
            return;
        }

        if (paredMeshFilters == null)
        {
            paredMeshFilters = hologramaActual.GetComponentsInChildren<MeshFilter>(true);
            paredVertsOriginales = new Vector3[paredMeshFilters.Length][];
            for (int i = 0; i < paredMeshFilters.Length; i++)
            {
                if (paredMeshFilters[i].sharedMesh == null) continue;
                // Subdividida en todas direcciones (puede acabar en raíles de rampas que van hacia cualquier lado).
                Mesh clon = CurvaturaRampa.Subdividir(paredMeshFilters[i].sharedMesh, paredMeshFilters[i].transform,
                                                      Vector3.zero, CurvaturaRampa.pasoSubdivision);
                paredMeshFilters[i].mesh = clon;
                paredVertsOriginales[i] = clon.vertices;
            }
        }

        Transform raiz = rampa.transform;
        FormaRampa forma = rampa.forma;

        for (int i = 0; i < paredMeshFilters.Length; i++)
        {
            MeshFilter mf = paredMeshFilters[i];
            Vector3[] orig = paredVertsOriginales[i];
            if (mf == null || orig == null) continue;

            Transform mfTransform = mf.transform;
            Vector3[] verts = new Vector3[orig.Length];
            for (int j = 0; j < orig.Length; j++)
            {
                Vector3 vRampa = raiz.InverseTransformPoint(mfTransform.TransformPoint(orig[j]));
                verts[j] = mfTransform.InverseTransformPoint(raiz.TransformPoint(forma.Deformar(vRampa)));
            }

            Mesh m = mf.mesh;
            m.vertices = verts;
            m.RecalculateNormals();
            m.RecalculateBounds();
        }

        paredDeformada = true;
    }

    void RestaurarMallasPared()
    {
        paredDeformada = false;
        if (paredMeshFilters == null) return;

        for (int i = 0; i < paredMeshFilters.Length; i++)
        {
            MeshFilter mf = paredMeshFilters[i];
            if (mf == null || paredVertsOriginales[i] == null) continue;
            Mesh m = mf.mesh;
            m.vertices = paredVertsOriginales[i];
            m.RecalculateNormals();
            m.RecalculateBounds();
        }
    }

    void ManejarPosicionamientoYMagnetismo()
    {
        railParedObjetivo = null;
        Ray rayo = camaraPrincipal.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        bool apuntandoValido = false;

        InfoEdificio actual = edificios[indiceEdificioActual];
        HologramaColision detector = hologramaActual.GetComponent<HologramaColision>();

        edificioApuntado = null;

        bool chocaConector = Physics.Raycast(rayo, out RaycastHit hitConector, distanciaMaximaConstruccion, capaConectores, QueryTriggerInteraction.Collide);
        bool conectorValido = false;

        if (chocaConector)
        {
            if (actual.tipo == TipoEdificio.Rampa && (hitConector.collider.CompareTag("ConectorSalida") || hitConector.collider.CompareTag("ConectorEntrada")))
                conectorValido = true;
            else if (actual.tipo == TipoEdificio.Pared && (hitConector.collider.CompareTag("RailRampa") || hitConector.collider.CompareTag("ConectorParedSalida") || hitConector.collider.CompareTag("ConectorParedEntrada")))
                conectorValido = true;
        }

        // Un conector enterrado no se puede usar: se sigue con la colocación normal (suelo, estructuras...).
        if (conectorValido && ConectorBajoSuelo(hitConector.transform.position)) conectorValido = false;

        if (conectorValido)
        {
            posicionSueloBloqueada = null;

            if (hitConector.collider == slotBloqueado)
            {
                apuntandoValido = false;
                estaImantado = false;
                imanApuntado = null;
                if (detector != null) detector.rampaAIgnorar = null;
            }
            else
            {
                slotBloqueado = null;
                timerBloqueoSlot = 0f;
                estaImantado = true;
                apuntandoValido = true;
                imanApuntado = hitConector.collider;

                if (detector != null) detector.rampaAIgnorar = hitConector.collider.transform.root.gameObject;

                ColocarEnConector(hitConector, actual);
            }
        }
        else if (Physics.Raycast(rayo, out hit, distanciaMaximaConstruccion, capaEdificios))
        {
            EdificioConstruido infoEdificio = hit.transform.root.GetComponent<EdificioConstruido>();

            slotBloqueado = null;
            posicionSueloBloqueada = null;
            timerBloqueoSlot = 0f;

            if (infoEdificio != null && infoEdificio.tipo == actual.tipo)
            {
                edificioApuntado = hit.transform.root.gameObject;
                estaImantado = false;
                apuntandoValido = false;
                imanApuntado = null;
                if (detector != null) detector.rampaAIgnorar = null;
            }
            else if (colocarSobreEstructuras && SuperficieColocable(hit.normal))
            {
                // Se apoya en la superficie de la otra estructura y no cuenta como choque con ella.
                hologramaActual.transform.position = hit.point;
                normalSueloObjetivo = hit.normal;
                estaImantado = false;
                apuntandoValido = true;
                imanApuntado = null;
                if (detector != null) detector.rampaAIgnorar = hit.transform.root.gameObject;
            }
            else
            {
                apuntandoValido = false;
                imanApuntado = null;
                if (detector != null) detector.rampaAIgnorar = null;
            }
        }
        else if (Physics.Raycast(rayo, out hit, distanciaMaximaConstruccion, capaSuelo, QueryTriggerInteraction.Collide))
        {
            slotBloqueado = null;

            if ((posicionSueloBloqueada.HasValue && Vector3.Distance(hit.point, posicionSueloBloqueada.Value) < 2.0f)
                || !SuperficieColocable(hit.normal))
            {
                apuntandoValido = false;
                estaImantado = false;
                imanApuntado = null;
                if (detector != null) detector.rampaAIgnorar = null;
            }
            else
            {
                posicionSueloBloqueada = null;
                timerBloqueoSlot = 0f;

                hologramaActual.transform.position = hit.point;
                normalSueloObjetivo = hit.normal;
                estaImantado = false;
                apuntandoValido = true;
                imanApuntado = null;
                if (detector != null) detector.rampaAIgnorar = null;
            }
        }
        else
        {
            slotBloqueado = null;
            posicionSueloBloqueada = null;
            timerBloqueoSlot = 0f;

            apuntandoValido = false;
            imanApuntado = null;
            if (detector != null) detector.rampaAIgnorar = null;
        }

        hologramaActual.SetActive(apuntandoValido);
    }

    // Pone el holograma en la posición y rotación que le da el conector.
    void ColocarEnConector(RaycastHit hitConector, InfoEdificio actual)
    {
        if (actual.tipo == TipoEdificio.Rampa)
        {
            hologramaActual.transform.rotation = hitConector.transform.rotation;
            if (hitConector.collider.CompareTag("ConectorSalida")) AlinearPiezas("PuntoConexion_Entrada", hitConector.transform.position);
            else if (hitConector.collider.CompareTag("ConectorEntrada")) AlinearPiezas("PuntoConexion_Salida", hitConector.transform.position);
        }
        else if (actual.tipo == TipoEdificio.Pared)
        {
            if (hitConector.collider.CompareTag("RailRampa"))
            {
                // En una rampa deformada, la pared se pone donde estaría el raíl con la rampa recta
                // y después se deforma con la misma forma (ActualizarParedSobreRampa), así sigue la curva entera.
                Transform rail = hitConector.transform;
                Vector3 posicionRail = rail.position;
                Quaternion rotacionRail = rail.rotation;
                CurvaturaRampa rampa = rail.GetComponentInParent<CurvaturaRampa>();
                if (rampa != null && !rampa.forma.EsRecta && rampa.PoseRecta(rail, out posicionRail, out rotacionRail))
                    railParedObjetivo = rail;

                hologramaActual.transform.position = posicionRail;
                hologramaActual.transform.rotation = rotacionRail * Quaternion.Euler(-90f, 0f, 0f);
            }
            else
            {
                hologramaActual.transform.rotation = hitConector.transform.root.rotation;

                if (hitConector.collider.CompareTag("ConectorParedSalida")) AlinearPiezas("PuntoConexionPared_Entrada", hitConector.transform.position);
                else if (hitConector.collider.CompareTag("ConectorParedEntrada")) AlinearPiezas("PuntoConexionPared_Salida", hitConector.transform.position);
            }
        }
    }

    // Ahora (con la estructura a tamaño completo, antes de que el bloop la encoja) y otra vez al terminar de crecer.
    IEnumerator RutinaSubirPiedras(GameObject estructura, float repetirTras)
    {
        SubirPiedrasEncima(estructura);

        if (repetirTras <= 0f) yield break;
        yield return new WaitForSeconds(repetirTras);

        if (estructura != null) SubirPiedrasEncima(estructura);
    }

    // Las piedras que han quedado dentro o debajo de la estructura se colocan sobre su superficie.
    void SubirPiedrasEncima(GameObject estructura)
    {
        Physics.SyncTransforms();

        List<Collider> propios = new List<Collider>();
        foreach (Collider col in estructura.GetComponentsInChildren<Collider>())
            if (col.enabled && !col.isTrigger) propios.Add(col);

        HashSet<Rigidbody> revisadas = new HashSet<Rigidbody>();
        foreach (Collider col in propios)
        {
            Bounds limites = col.bounds;
            foreach (Collider otro in Physics.OverlapBox(limites.center, limites.extents, Quaternion.identity, capaPiedras, QueryTriggerInteraction.Ignore))
            {
                Rigidbody rb = otro.attachedRigidbody;
                if (rb == null || rb.isKinematic || !revisadas.Add(rb) || !rb.CompareTag(tagPiedra)) continue;
                if (rb.transform.IsChildOf(estructura.transform)) continue;

                SubirPiedra(rb, otro, propios);
            }
        }
    }

    void SubirPiedra(Rigidbody rb, Collider colPiedra, List<Collider> superficies)
    {
        Vector3 posicion = rb.position;
        float radio = colPiedra.bounds.extents.y;

        // Superficie más alta de la estructura justo encima/debajo de la piedra.
        float alturaSuperficie = float.NegativeInfinity;
        foreach (Collider superficie in superficies)
        {
            Bounds b = superficie.bounds;
            Ray rayo = new Ray(new Vector3(posicion.x, b.max.y + 1f, posicion.z), Vector3.down);
            if (superficie.Raycast(rayo, out RaycastHit hit, b.size.y + 2f) && hit.point.y > alturaSuperficie)
                alturaSuperficie = hit.point.y;
        }

        if (float.IsNegativeInfinity(alturaSuperficie)) return;
        // Ya está encima (o apoyada): no se toca.
        if (posicion.y - radio >= alturaSuperficie - 0.02f) return;

        Vector3 nuevaPosicion = new Vector3(posicion.x, alturaSuperficie + radio + 0.05f, posicion.z);
        rb.position = nuevaPosicion;
        rb.transform.position = nuevaPosicion;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.WakeUp();
    }

    bool SuperficieColocable(Vector3 normal)
    {
        return Vector3.Angle(Vector3.up, normal) <= inclinacionMaximaColocacion;
    }

    // True si el punto del conector está por debajo del suelo que tiene encima.
    bool ConectorBajoSuelo(Vector3 posicionConector)
    {
        return Physics.Raycast(posicionConector + Vector3.up * 100f, Vector3.down, out RaycastHit suelo, 200f, capaSuelo, QueryTriggerInteraction.Ignore)
               && posicionConector.y < suelo.point.y - toleranciaAtravesarSuelo;
    }

    void AlinearPiezas(string nombreConectorMio, Vector3 posicionDestino)
    {
        Transform miConector = null;
        Transform[] todosLosHijos = hologramaActual.GetComponentsInChildren<Transform>();
        foreach (Transform hijo in todosLosHijos)
        {
            if (hijo.name == nombreConectorMio) { miConector = hijo; break; }
        }

        if (miConector != null)
        {
            Vector3 diferencia = miConector.position - hologramaActual.transform.position;
            hologramaActual.transform.position = posicionDestino - diferencia;
        }
    }

    void ManejarRotacionLibre()
    {
        // Paso fijo con la tecla: primero encaja al múltiplo más cercano (por si se giró con el ratón) y luego suma un paso.
        if (Input.GetKeyDown(teclaRotarPaso) && gradosRotacionPaso > 0f)
        {
            float pasos = Mathf.Round(rotacionManualOffset / gradosRotacionPaso) + 1f;
            rotacionManualOffset = Mathf.Repeat(pasos * gradosRotacionPaso, 360f);
        }

        if (!estaImantado && edificioApuntado == null)
        {
            if (Input.GetMouseButton(1)) rotacionManualOffset += Input.GetAxis("Mouse X") * velocidadRotacion;

            Vector3 direccionCamara = camaraPrincipal.transform.forward;
            direccionCamara.y = 0f;

            if (direccionCamara.sqrMagnitude > 0.001f)
            {
                // Giro de la estructura según la cámara, inclinado después con la superficie de debajo.
                Quaternion rotacionBase = InclinacionSuelo() * Quaternion.LookRotation(direccionCamara.normalized);

                if (edificios[indiceEdificioActual].tipo == TipoEdificio.Pared)
                {
                    hologramaActual.transform.rotation = rotacionBase * Quaternion.Euler(-90f, rotacionManualOffset, 0f);
                }
                else
                {
                    hologramaActual.transform.rotation = rotacionBase * Quaternion.Euler(0f, rotacionManualOffset, 0f);
                }
            }
        }
    }

    // Rotación que lleva el "arriba" de la estructura a la normal de la superficie (limitada y suavizada).
    Quaternion InclinacionSuelo()
    {
        if (!inclinarSegunSuelo) return Quaternion.identity;

        Vector3 objetivo = normalSueloObjetivo.sqrMagnitude > 0.0001f ? normalSueloObjetivo.normalized : Vector3.up;
        float angulo = Vector3.Angle(Vector3.up, objetivo);
        if (angulo > inclinacionMaximaColocacion)
            objetivo = Vector3.Slerp(Vector3.up, objetivo, inclinacionMaximaColocacion / angulo);

        normalSueloActual = Vector3.Slerp(normalSueloActual, objetivo, 1f - Mathf.Exp(-suavizadoInclinacion * Time.deltaTime));
        return Quaternion.FromToRotation(Vector3.up, normalSueloActual);
    }

    bool PuedeColocarActual()
    {
        if (inventarioEdificios == null || edificios == null || edificios.Length == 0)
            return false;

        // Una estructura solo puede colocarse si antes se ha comprado.
        if (!inventarioEdificios.TieneUnidad(edificios[indiceEdificioActual].tipo))
            return false;

        HologramaColision detector = hologramaActual.GetComponent<HologramaColision>();
        return detector == null || !detector.HayColision;
    }

    void ActualizarColorYValidacion()
    {
        if (edificioApuntadoAnterior != null && edificioApuntadoAnterior != edificioApuntado)
        {
            VariacionAlbedo[] variacionesAnt = edificioApuntadoAnterior.GetComponentsInChildren<VariacionAlbedo>();
            foreach (VariacionAlbedo va in variacionesAnt) va.RestaurarContorno();
        }

        if (edificioApuntado != null)
        {
            if (edificioApuntado != edificioApuntadoAnterior)
            {
                VariacionAlbedo[] variacionesAct = edificioApuntado.GetComponentsInChildren<VariacionAlbedo>();
                foreach (VariacionAlbedo va in variacionesAct) va.ForzarContorno(colorOutlineDestruccion, grosorOutlineDestruccion);
            }
        }
        else if (hologramaActual.activeSelf)
        {
            bool puedeColocar = PuedeColocarActual();
            Color colorOutlineActual = puedeColocar ? colorOutlineValido : colorOutlineInvalido;
            float grosorOutlineActual = puedeColocar ? grosorOutlineValido : grosorOutlineInvalido;

            AplicarAparienciaPreview(puedeColocar);

            VariacionAlbedo[] variaciones = hologramaActual.GetComponentsInChildren<VariacionAlbedo>();
            foreach (VariacionAlbedo va in variaciones) va.ForzarContorno(colorOutlineActual, grosorOutlineActual);
        }

        edificioApuntadoAnterior = edificioApuntado;
    }

    // El preview usa el shader holográfico de la tienda: borde brillante, líneas de escaneo y banda que sube.
    void PrepararAparienciaPreview()
    {
        renderersPreview.Clear();
        estadoPreviewAplicado = null;
        CrearMaterialesHolograma();

        // El holograma es solo una vista: se apaga la lógica que hereda del edificio real
        // (cinta transportadora, ventilador...), que si no movería piedras o tocaría el material.
        foreach (MonoBehaviour mb in hologramaActual.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || mb is HologramaColision || mb is VariacionAlbedo) continue;
            mb.enabled = false;
        }

        foreach (Renderer r in hologramaActual.GetComponentsInChildren<Renderer>(true))
        {
            // Las partículas (humo, viento...) no forman parte del holograma.
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
            {
                r.enabled = false;
                continue;
            }

            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            renderersPreview.Add(r);
        }

        if (materialHoloValido != null) AplicarAparienciaPreview(true);
    }

    void CrearMaterialesHolograma()
    {
        if (materialHoloValido == null)
        {
            Shader shader = Shader.Find("PiedrasIncr/HologramaTienda");
            if (shader == null) shader = Resources.Load<Shader>("HologramaTienda");
            if (shader == null)
            {
                Debug.LogWarning("SistemaConstruccion: no encuentro el shader PiedrasIncr/HologramaTienda.", this);
                return;
            }

            materialHoloValido = new Material(shader) { name = "HologramaConstruccion (valido)" };
            materialHoloInvalido = new Material(shader) { name = "HologramaConstruccion (invalido)" };
        }

        Color valido = colorHologramaValido;
        if (usarColorTemaNeon && TemaUINeon.Actual != null) valido = TemaUINeon.Actual.colorNeonAlto;

        ConfigurarMaterialHolograma(materialHoloValido, valido);
        ConfigurarMaterialHolograma(materialHoloInvalido, colorHologramaInvalido);
    }

    void ConfigurarMaterialHolograma(Material m, Color color)
    {
        m.SetColor("_Color", color);
        m.SetFloat("_Alpha", opacidadPreview);
        m.SetFloat("_Intensidad", intensidadHolograma);
        m.SetFloat("_Lineas", lineasHolograma);
        m.SetFloat("_Banda", bandaHolograma);
        m.SetFloat("_Plano", 0f);
        m.SetFloat("_AlfaVertice", 0f); // los colores de vértice de los modelos no deben recortar el holograma
    }

    // Cambia todo el holograma al material de "se puede" o "no se puede" construir.
    void AplicarAparienciaPreview(bool puedeColocar)
    {
        // El shader anima las líneas con este tiempo (la tienda lo pone igual, sin escalar).
        Shader.SetGlobalFloat("_HoloTiempo", Time.unscaledTime);

        // Líneas en diagonal (arriba + a lo largo de la pieza): así cruzan también las superficies planas.
        if (materialHoloValido != null && hologramaActual != null)
        {
            Vector3 largo = Vector3.ProjectOnPlane(hologramaActual.transform.forward, Vector3.up);
            if (largo.sqrMagnitude < 0.0001f) largo = Vector3.ProjectOnPlane(hologramaActual.transform.up, Vector3.up);
            if (largo.sqrMagnitude < 0.0001f) largo = Vector3.forward;
            Vector3 eje = Vector3.Slerp(Vector3.up, largo.normalized, inclinacionLineas / 90f);
            materialHoloValido.SetVector("_EjeLineas", eje);
            materialHoloInvalido.SetVector("_EjeLineas", eje);
        }

        if (materialHoloValido == null || estadoPreviewAplicado == puedeColocar) return;
        estadoPreviewAplicado = puedeColocar;

        Material m = puedeColocar ? materialHoloValido : materialHoloInvalido;
        foreach (Renderer r in renderersPreview)
        {
            if (r == null) continue;
            Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            r.sharedMaterials = mats;
        }
    }

    void OnDestroy()
    {
        if (materialHoloValido != null) Destroy(materialHoloValido);
        if (materialHoloInvalido != null) Destroy(materialHoloInvalido);
    }

    void ManejarColocacionODestruccion()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (edificioApuntado != null)
            {
                EdificioConstruido infoEdificio = edificioApuntado.GetComponent<EdificioConstruido>();

                if (infoEdificio != null)
                {
                    if (infoEdificio.conectorUsado != null)
                    {
                        infoEdificio.conectorUsado.enabled = true;
                        slotBloqueado = infoEdificio.conectorUsado;
                        posicionSueloBloqueada = null;
                    }
                    else
                    {
                        slotBloqueado = null;
                        posicionSueloBloqueada = edificioApuntado.transform.position;
                    }

                    foreach (GameObject dep in infoEdificio.edificiosDependientes)
                    {
                        if (dep != null) dep.AddComponent<EfectoBloopDestruccion>();
                    }

                    foreach (Collider colHijo in infoEdificio.conectoresHijosBloqueados)
                    {
                        if (colHijo != null) colHijo.enabled = true;
                    }
                }

                edificioApuntado.AddComponent<EfectoBloopDestruccion>();

                edificioApuntadoAnterior = null;
                edificioApuntado = null;

                cooldownHolograma = tiempoEsperaConstruccion;
                timerBloqueoSlot = 1.0f;

                DestruirHolograma();
                return;
            }

            if (PuedeColocarActual() && hologramaActual.activeSelf)
            {
                InfoEdificio actual = edificios[indiceEdificioActual];

                // Evita perder unidades si falta un prefab de la variante.
                if (actual.prefabsReales == null || indiceVarianteActual < 0 ||
                    indiceVarianteActual >= actual.prefabsReales.Length ||
                    actual.prefabsReales[indiceVarianteActual] == null)
                {
                    Debug.LogWarning("No hay prefab real para la variante de " + actual.nombre, this);
                    return;
                }

                GameObject nuevaEstructura = Instantiate(actual.prefabsReales[indiceVarianteActual], hologramaActual.transform.position, hologramaActual.transform.rotation);

                // Se consume exactamente UNA unidad, solo tras crear la estructura.
                if (!inventarioEdificios.ConsumirUnidad(actual.tipo))
                {
                    Destroy(nuevaEstructura);
                    return;
                }

                // APLICAR LA CURVA A LA ESTRUCTURA REAL Y AL MESH COLLIDER
                if (actual.tipo == TipoEdificio.Rampa && (curvaturaActual != 0f || HayDoblez()))
                {
                    AplicarCurvaturaAObjetoReal(nuevaEstructura);
                }

                // Pared en el raíl de una rampa deformada: misma forma que la rampa (el holograma ya estaba en la pose recta).
                if (actual.tipo == TipoEdificio.Pared && estaImantado && imanApuntado != null && imanApuntado.CompareTag("RailRampa"))
                {
                    CurvaturaRampa.AdaptarPared(nuevaEstructura, imanApuntado.transform);
                }

                float finAnimacion = repetirSubidaPiedrasTras;
                if (animarMontaje)
                {
                    AnimacionMontaje montaje = nuevaEstructura.AddComponent<AnimacionMontaje>();
                    montaje.duracionTotal = duracionMontaje;
                    montaje.duracionPieza = Mathf.Min(duracionPiezaMontaje, duracionMontaje);
                    montaje.alturaCaida = alturaCaidaPiezas;
                    montaje.maxPiezas = maxPiezasMontaje;
                    montaje.piezasMinimas = piezasMinimasMontaje;
                    montaje.efectoFinal = efectoFinMontaje;
                    finAnimacion = Mathf.Max(finAnimacion, duracionMontaje);
                }
                else
                {
                    nuevaEstructura.AddComponent<EfectoBloop>();
                }

                if (subirPiedrasAlConstruir)
                    StartCoroutine(RutinaSubirPiedras(nuevaEstructura, finAnimacion));

                EdificioConstruido id = nuevaEstructura.AddComponent<EdificioConstruido>();
                id.tipo = actual.tipo;

                id.RegistrarComoNuevo(
                    indiceVarianteActual,
                    actual.tipo == TipoEdificio.Rampa
                        ? curvaturaActual
                        : 0f
                );

                // El doblez vertical (adaptación al terreno) y el extremo fijo de la curva también se guardan en la partida.
                if (actual.tipo == TipoEdificio.Rampa)
                    id.AsignarDoblez(doblezAltura, doblezPendiente, doblezZFijo, doblezZLibre);


                if (estaImantado && imanApuntado != null)
                {
                    id.conectorUsado = imanApuntado;
                    imanApuntado.enabled = false;

                    if (actual.tipo == TipoEdificio.Rampa)
                    {
                        string nombreConectorAQuemar = imanApuntado.CompareTag("ConectorSalida") ? "PuntoConexion_Entrada" : "PuntoConexion_Salida";

                        Collider miConectorApagado = null;
                        Transform[] hijosNuevaRampa = nuevaEstructura.GetComponentsInChildren<Transform>();
                        foreach (Transform hijo in hijosNuevaRampa)
                        {
                            if (hijo.name == nombreConectorAQuemar)
                            {
                                miConectorApagado = hijo.GetComponent<Collider>();
                                if (miConectorApagado != null) miConectorApagado.enabled = false;
                                break;
                            }
                        }

                        EdificioConstruido rampaPadre = imanApuntado.transform.root.GetComponent<EdificioConstruido>();
                        if (rampaPadre != null && miConectorApagado != null)
                        {
                            rampaPadre.conectoresHijosBloqueados.Add(miConectorApagado);
                        }
                    }
                    else if (actual.tipo == TipoEdificio.Pared)
                    {
                        if (imanApuntado.CompareTag("RailRampa"))
                        {
                            EdificioConstruido rampaPadre = imanApuntado.transform.root.GetComponent<EdificioConstruido>();
                            if (rampaPadre != null) rampaPadre.edificiosDependientes.Add(nuevaEstructura);

                            Collider[] collidersPared = nuevaEstructura.GetComponentsInChildren<Collider>();
                            foreach (Collider col in collidersPared)
                            {
                                if (col.CompareTag("ConectorParedSalida") || col.CompareTag("ConectorParedEntrada"))
                                {
                                    col.enabled = false;
                                }
                            }
                        }
                        else
                        {
                            string nombreConectorAQuemar = imanApuntado.CompareTag("ConectorParedSalida") ? "PuntoConexionPared_Entrada" : "PuntoConexionPared_Salida";

                            Collider miConectorApagado = null;
                            Transform[] hijosNuevaPared = nuevaEstructura.GetComponentsInChildren<Transform>();
                            foreach (Transform hijo in hijosNuevaPared)
                            {
                                if (hijo.name == nombreConectorAQuemar)
                                {
                                    miConectorApagado = hijo.GetComponent<Collider>();
                                    if (miConectorApagado != null) miConectorApagado.enabled = false;
                                    break;
                                }
                            }

                            EdificioConstruido paredPadre = imanApuntado.transform.root.GetComponent<EdificioConstruido>();
                            if (paredPadre != null && miConectorApagado != null)
                            {
                                paredPadre.conectoresHijosBloqueados.Add(miConectorApagado);
                            }
                        }
                    }
                }

                cooldownHolograma = tiempoEsperaConstruccion;

                DestruirHolograma();
            }
        }
    }
}



public class EdificioConstruido : MonoBehaviour
{
    public SistemaConstruccion.TipoEdificio tipo;

    public Collider conectorUsado;

    public List<GameObject> edificiosDependientes =
        new List<GameObject>();

    [Tooltip("Conectores de otras rampas/paredes acopladas")]
    public List<Collider> conectoresHijosBloqueados =
        new List<Collider>();

    // IDENTIDAD PERMANENTE

    [SerializeField, HideInInspector]
    private string idPersistente;

    [SerializeField, HideInInspector]
    private int variantePrefab = -1;

    [SerializeField, HideInInspector]
    private float curvaturaRampa;

    public string IdPersistente => idPersistente;
    public int VariantePrefab => variantePrefab;
    public float CurvaturaRampa => curvaturaRampa;

    // Doblez vertical de una rampa adaptada al terreno (ver FormaRampa). Todo a 0 = rampa sin doblar.
    [SerializeField, HideInInspector] private float doblezAltura;
    [SerializeField, HideInInspector] private float doblezPendiente;
    [SerializeField, HideInInspector] private float doblezZFijo;
    [SerializeField, HideInInspector] private float doblezZLibre;

    public float DoblezAltura => doblezAltura;
    public float DoblezPendiente => doblezPendiente;
    public float DoblezZFijo => doblezZFijo;
    public float DoblezZLibre => doblezZLibre;
    public bool TieneDoblez => doblezAltura != 0f || doblezPendiente != 0f;

    // Guarda el doblez con el que se construyó (o se cargó) la rampa. Solo las rampas pueden tenerlo.
    public void AsignarDoblez(float altura, float pendiente, float zFijo, float zLibre)
    {
        if (!EsFinito(altura) || !EsFinito(pendiente) || !EsFinito(zFijo) || !EsFinito(zLibre))
            throw new System.ArgumentException("Doblez de rampa invalido.");

        bool hayDoblez = altura != 0f || pendiente != 0f;
        if (hayDoblez && tipo != SistemaConstruccion.TipoEdificio.Rampa)
            throw new System.ArgumentException("Un edificio que no es rampa no puede tener doblez.");
        if (hayDoblez && Mathf.Abs(zLibre - zFijo) < 0.0001f)
            throw new System.ArgumentException("Doblez de rampa sin longitud.");

        doblezAltura = altura;
        doblezPendiente = pendiente;
        doblezZFijo = zFijo;
        doblezZLibre = zLibre;
    }

    static bool EsFinito(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

    // Forma completa de la rampa (los límites en z salen de sus conectores).
    public FormaRampa CalcularForma()
    {
        global::CurvaturaRampa.CalcularLimitesZ(gameObject, out float minZ, out float maxZ);
        return new FormaRampa
        {
            curvatura = curvaturaRampa,
            minZ = minZ,
            maxZ = maxZ,
            doblezAltura = doblezAltura,
            doblezPendiente = doblezPendiente,
            doblezZFijo = doblezZFijo,
            doblezZLibre = doblezZLibre
        };
    }

    // =========================================
    // REGISTRAR EDIFICIO NUEVO
    // =========================================

    public void RegistrarComoNuevo(
        int variante,
        float curvatura)
    {
        if (!string.IsNullOrEmpty(idPersistente))
        {
            throw new System.InvalidOperationException(
                "Este edificio ya tiene una identidad."
            );
        }

        if (variante < 0)
        {
            throw new System.ArgumentOutOfRangeException(
                nameof(variante)
            );
        }

        if (float.IsNaN(curvatura) ||
            float.IsInfinity(curvatura))
        {
            throw new System.ArgumentException(
                "Curvatura invalida."
            );
        }

        idPersistente =
            System.Guid.NewGuid().ToString("N");

        variantePrefab = variante;
        curvaturaRampa = curvatura;
    }

    // =========================================
    // RESTAURAR IDENTIDAD DESDE UN GUARDADO
    // =========================================

    public void RestaurarIdentidadGuardada(
        string idGuardado,
        SistemaConstruccion.TipoEdificio tipoGuardado,
        int varianteGuardada,
        float curvaturaGuardada)
    {
        // Impedir modificar un edificio ya registrado.
        if (!string.IsNullOrEmpty(idPersistente))
        {
            throw new System.InvalidOperationException(
                "No se puede sobrescribir la identidad " +
                "de un edificio existente."
            );
        }

        // Validar el identificador.
        System.Guid identificador;

        if (string.IsNullOrEmpty(idGuardado) ||
            !System.Guid.TryParseExact(
                idGuardado,
                "N",
                out identificador))
        {
            throw new System.ArgumentException(
                "ID de edificio invalido."
            );
        }

        // Validar el tipo.
        if (!System.Enum.IsDefined(
            typeof(SistemaConstruccion.TipoEdificio),
            tipoGuardado))
        {
            throw new System.ArgumentException(
                "Tipo de edificio desconocido."
            );
        }

        // Validar la variante.
        if (varianteGuardada < 0)
        {
            throw new System.ArgumentOutOfRangeException(
                nameof(varianteGuardada)
            );
        }

        // Validar la curvatura.
        if (float.IsNaN(curvaturaGuardada) ||
            float.IsInfinity(curvaturaGuardada))
        {
            throw new System.ArgumentException(
                "Curvatura guardada invalida."
            );
        }

        if (tipoGuardado !=
                SistemaConstruccion.TipoEdificio.Rampa &&
            curvaturaGuardada != 0f)
        {
            throw new System.ArgumentException(
                "Un edificio que no es rampa " +
                "no puede tener curvatura."
            );
        }

        // Aplicar todos los datos una vez validados.
        idPersistente = idGuardado;
        tipo = tipoGuardado;
        variantePrefab = varianteGuardada;
        curvaturaRampa = curvaturaGuardada;
    }
}


