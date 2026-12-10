using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Arma de pulso de aire: cada disparo lanza una explosión de aire en cono que empuja las piedras (y arañas)
/// que tiene delante y empuja al jugador hacia atrás.
/// - Moverse rápido: disparar hacia atrás o al suelo te impulsa (en el aire, como mucho pulsosEnAireMax veces).
/// - Cooldown entre disparos, con un aro en la mirilla que se va llenando.
/// - Llevar piedras a distancia: las piedras empujadas se desgastan menos que a patadas (RachaPiedra.desgastePulso).
/// La equipa GestorEquipamiento (tecla 5) y se compra en la tienda del ATM.
/// Sin modelo asignado, crea uno provisional delante de la cámara.
/// </summary>
public class HerramientaPulsoAire : MonoBehaviour
{
    [Header("Modelo")]
    public bool equipada = false;
    [Tooltip("Modelo del arma ya colocado en la escena (hijo de la cámara). Vacío = se usa 'Prefab Modelo' o uno provisional.")]
    public GameObject modeloHerramienta;
    [Tooltip("Modelo (FBX o prefab) que se crea al empezar como hijo de la cámara, en 'Posicion Modelo'. " +
             "Su material con 'Neon' en el nombre brilla con el cooldown y su hijo 'Boca' marca la salida del aire.")]
    public GameObject prefabModelo;
    [Tooltip("Giro del modelo respecto a la cámara (grados).")]
    public Vector3 rotacionModelo = Vector3.zero;
    [Min(0.01f)] public float escalaModelo = 1.2f;
    [Tooltip("Punto de salida del aire. Vacío = un hijo del modelo llamado 'Boca' o la punta del modelo provisional.")]
    public Transform boca;
    [Tooltip("Dónde se ve el arma respecto a la cámara, en metros reales (x derecha, y arriba, z delante). " +
             "Se compensa la escala de la cámara (la Main Camera está a 0,1). Más de 0,3 en z para que no la corte el plano cercano.")]
    public Vector3 posicionEnPantalla = new Vector3(0.3f, -0.3f, 0.8f);
    [ColorUsage(true, true)] public Color colorNeon = new Color(0.35f, 0.9f, 1f, 1f);

    [Header("Disparo")]
    public KeyCode teclaDisparo = KeyCode.Mouse0;
    [Tooltip("Cooldown: segundos de espera entre un disparo y el siguiente.")]
    [Min(0.05f)] public float cooldown = 1.5f;
    [Tooltip("Monedas que gasta cada disparo (0 = gratis).")]
    [Min(0)] public int costeMonedas = 0;
    [Tooltip("Vacío = se busca sola (solo hace falta si el disparo cuesta monedas).")]
    public Cartera cartera;

    [Header("Empuje a las piedras")]
    [Tooltip("Distancia máxima a la que llega el aire (metros).")]
    [Min(0.5f)] public float alcance = 9f;
    [Tooltip("Medio ángulo del cono de aire (grados).")]
    [Range(5f, 90f)] public float anguloCono = 35f;
    [Tooltip("Fuerza en la boca del arma (la patada es 10).")]
    [Min(0f)] public float fuerzaPiedras = 9f;
    [Tooltip("Parte de la fuerza que queda al final del alcance.")]
    [Range(0f, 1f)] public float fuerzaEnElBorde = 0.35f;
    [Tooltip("Cuánto levanta las piedras (0 = las arrastra por el suelo).")]
    [Range(0f, 1f)] public float elevacion = 0.2f;
    [Min(1)] public int maxPiedras = 6;
    public string tagPiedra = "Piedra";
    [Tooltip("El aire también tumba a las arañas que tiene delante (como una patada).")]
    public bool empujaAranas = true;

    [Header("Retroceso al jugador")]
    [Tooltip("Velocidad (m/s) con la que te empuja hacia atrás cada disparo.")]
    [Min(0f)] public float fuerzaRetroceso = 11f;
    [Tooltip("Parte del retroceso horizontal cuando estás en el suelo (así no molesta al empujar piedras).")]
    [Range(0f, 1f)] public float retrocesoEnSuelo = 0.5f;
    [Tooltip("Impulso extra hacia arriba al disparar al suelo (salto con el pulso).")]
    [Min(0f)] public float extraVerticalAlSuelo = 4f;
    [Tooltip("Disparos que te impulsan antes de volver a tocar el suelo (los demás solo empujan piedras).")]
    [Min(0)] public int pulsosEnAireMax = 2;
    [Tooltip("Vacío = se busca solo.")]
    public MovimientoPersonaje movimiento;

    [Header("Indicador de cooldown")]
    [Tooltip("Aro alrededor de la mirilla que se va llenando mientras el arma recarga.")]
    public bool mostrarIndicador = true;
    [Tooltip("Diámetro del aro en píxeles (a 1080p).")]
    [Min(8f)] public float tamanoIndicador = 54f;
    public Color colorIndicador = new Color(0.55f, 0.95f, 1f, 0.9f);
    [Tooltip("Sonido corto cuando el arma vuelve a estar lista, y 'clic' si disparas antes de tiempo.")]
    public bool sonidosCooldown = true;

    [Header("Efectos")]
    [Tooltip("Opcional: sonido del disparo (vacío = uno generado).")]
    public AudioClip sonidoDisparo;
    [Range(0f, 1f)] public float volumen = 0.8f;
    [Min(0f)] public float temblorCamara = 0.05f;
    [Tooltip("Retroceso visual del modelo en cada disparo.")]
    [Min(0f)] public float retrocesoModelo = 0.12f;

    /// <summary>Se lanza en cada disparo (tutorial, logros...). Da cuántas piedras ha empujado.</summary>
    public static event System.Action<int> OnPulso;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEstaticos() { OnPulso = null; texturaSoplo = null; materialSoplo = null; spriteAro = null; }

    public float RecargaRestante => Mathf.Max(0f, siguienteDisparo - Time.time);
    /// <summary>0 = recién disparada, 1 = lista para disparar.</summary>
    public float Carga => CooldownReal <= 0f ? 1f : 1f - Mathf.Clamp01(RecargaRestante / CooldownReal);

    // Tiempo entre disparos con la mejora de los objetivos (ObjetivosDemo).
    private float CooldownReal => cooldown * ObjetivosDemo.MultiplicadorRecargaPulso;
    public bool Lista => RecargaRestante <= 0f;

    private float siguienteDisparo;
    private int pulsosEnAire;
    private Camera camara;
    private Vector3 posicionBaseModelo;
    private float animRetroceso;
    private bool modeloProvisional;
    private bool modeloDePrefab;
    private float escalaPadre = 1f;
    private Material materialNeon;
    private bool listaAntes = true;
    private float destelloListo;
    private float ultimoClicVacio = -999f;

    private Canvas lienzoIndicador;
    private UnityEngine.UI.Image aroFondo, aroCarga;
    private static Sprite spriteAro;

    private ParticleSystem soplo;
    private LineRenderer anillo;
    private float tAnillo = -1f;
    private Vector3 origenAnillo, direccionAnillo;

    private readonly Collider[] buffer = new Collider[128];
    private readonly HashSet<Rigidbody> vistas = new HashSet<Rigidbody>();
    private readonly HashSet<AranaPateable> aranasVistas = new HashSet<AranaPateable>();
    private readonly List<Rigidbody> candidatas = new List<Rigidbody>();

    private static Texture2D texturaSoplo;
    private static Material materialSoplo;

    private void Start()
    {
        if (movimiento == null) movimiento = GetComponentInParent<MovimientoPersonaje>();
        if (movimiento == null) movimiento = FindAnyObjectByType<MovimientoPersonaje>();
        if (cartera == null) cartera = FindAnyObjectByType<Cartera>();
        AsegurarModelo();
        if (modeloHerramienta != null) modeloHerramienta.SetActive(equipada);
    }

    public void SetEquipada(bool estado)
    {
        equipada = estado;
        AsegurarModelo();
        if (modeloHerramienta != null)
        {
            modeloHerramienta.SetActive(equipada);
            if (equipada)
            {
                animRetroceso = 0f;
                modeloHerramienta.transform.localPosition = posicionBaseModelo;
            }
        }
    }

    private void Update()
    {
        if (movimiento != null && movimiento.EnSuelo) pulsosEnAire = 0;

        AnimarModelo();
        AnimarAnillo();
        ActualizarCooldown();

        if (!equipada || Time.timeScale <= 0f) return;
        if (!Input.GetKeyDown(teclaDisparo)) return;
        if (GolpeadorCentroPantalla.ClicReservadoParaDiana) return;
        if (Cursor.visible && Cursor.lockState != CursorLockMode.Locked) return; // hay un menú abierto
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject() && Cursor.lockState != CursorLockMode.Locked) return;
        if (Time.time < siguienteDisparo)
        {
            // Aún en cooldown: "clic" en vacío (como mucho uno cada 0,2 s).
            if (sonidosCooldown && Time.time - ultimoClicVacio > 0.2f)
            {
                ultimoClicVacio = Time.time;
                SonidoProcedural.Reproducir(SonidoProcedural.ClicVacio(), volumen * 0.6f);
            }
            return;
        }

        if (costeMonedas > 0)
        {
            if (cartera == null || !cartera.GastarMonedas(costeMonedas))
            {
                LogJuego.Info("No tienes monedas para el pulso de aire.");
                siguienteDisparo = Time.time + 0.25f;
                return;
            }
        }

        Disparar();
        siguienteDisparo = Time.time + CooldownReal;
        listaAntes = false;
    }

    // =====================================================
    // COOLDOWN: aro en la mirilla, neón del arma y aviso de "lista"
    // =====================================================

    private void ActualizarCooldown()
    {
        bool lista = Lista;
        if (lista && !listaAntes)
        {
            destelloListo = 1f;
            if (equipada && sonidosCooldown) SonidoProcedural.Reproducir(SonidoProcedural.Lista(), volumen * 0.5f);
        }
        listaAntes = lista;
        destelloListo = Mathf.MoveTowards(destelloListo, 0f, Time.deltaTime * 3f);

        float carga = Carga;

        // Neón del modelo provisional: apagado al disparar, se enciende al recargar y destella al estar listo.
        if (materialNeon != null)
            materialNeon.SetColor("_EmissionColor", colorNeon * (Mathf.Lerp(0.15f, 2.5f, carga * carga) + destelloListo * 3f));

        ActualizarIndicador(carga);
    }

    private void ActualizarIndicador(float carga)
    {
        bool visible = mostrarIndicador && equipada && Time.timeScale > 0f && (carga < 1f || destelloListo > 0f);
        if (!visible)
        {
            if (lienzoIndicador != null && lienzoIndicador.enabled) lienzoIndicador.enabled = false;
            return;
        }

        if (lienzoIndicador == null) CrearIndicador();
        if (!lienzoIndicador.enabled) lienzoIndicador.enabled = true;

        aroCarga.fillAmount = carga;
        float escala = 1f + 0.35f * destelloListo;
        Color c = carga < 1f ? colorIndicador : Color.Lerp(colorIndicador, Color.white, destelloListo);
        c.a = carga < 1f ? colorIndicador.a : colorIndicador.a * destelloListo;
        aroCarga.color = c;
        aroCarga.rectTransform.localScale = Vector3.one * escala;
        aroFondo.color = new Color(0f, 0f, 0f, carga < 1f ? 0.35f : 0f);
    }

    private void CrearIndicador()
    {
        GameObject go = new GameObject("PulsoAire_Cooldown");
        go.transform.SetParent(transform, false);
        lienzoIndicador = go.AddComponent<Canvas>();
        lienzoIndicador.renderMode = RenderMode.ScreenSpaceOverlay;
        lienzoIndicador.sortingOrder = 500;
        UnityEngine.UI.CanvasScaler escalador = go.AddComponent<UnityEngine.UI.CanvasScaler>();
        escalador.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 1f;

        aroFondo = CrearAro(go.transform, "Fondo");
        aroFondo.type = UnityEngine.UI.Image.Type.Simple;
        aroCarga = CrearAro(go.transform, "Carga");
        aroCarga.type = UnityEngine.UI.Image.Type.Filled;
        aroCarga.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        aroCarga.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
        aroCarga.fillClockwise = true;
    }

    private UnityEngine.UI.Image CrearAro(Transform padre, string nombre)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
        img.sprite = SpriteAro();
        img.raycastTarget = false;
        RectTransform r = img.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = Vector2.one * tamanoIndicador;
        return img;
    }

    private static Sprite SpriteAro()
    {
        if (spriteAro != null) return spriteAro;
        const int lado = 128;
        Texture2D tex = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PulsoAire_Aro" };
        for (int y = 0; y < lado; y++)
        {
            for (int x = 0; x < lado; x++)
            {
                float dx = (x + 0.5f) / lado * 2f - 1f, dy = (y + 0.5f) / lado * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // Aro de grosor ~10 % del radio, con borde suave.
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.1f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a)));
            }
        }
        tex.Apply();
        spriteAro = Sprite.Create(tex, new Rect(0, 0, lado, lado), new Vector2(0.5f, 0.5f));
        return spriteAro;
    }

    // =====================================================
    // DISPARO
    // =====================================================

    private void Disparar()
    {
        if (camara == null) camara = Camera.main;
        if (camara == null) return;

        Transform cam = camara.transform;
        Vector3 origen = cam.position;
        Vector3 adelante = cam.forward;

        int empujadas = EmpujarPiedras(origen, adelante);
        if (empujaAranas) EmpujarAranas(origen, adelante);
        Retroceso(adelante);

        // Efectos.
        SonidoProcedural.Reproducir(sonidoDisparo != null ? sonidoDisparo : SonidoProcedural.Pulso(), volumen);
        if (temblorCamara > 0f && CameraShake.Instancia != null) CameraShake.Instancia.Temblar(0.1f, temblorCamara);
        animRetroceso = 1f;
        Vector3 salida = boca != null ? boca.position : origen + adelante * 0.8f;
        LanzarSoplo(salida, adelante);
        LanzarAnillo(salida, adelante);

        OnPulso?.Invoke(empujadas);
    }

    private int EmpujarPiedras(Vector3 origen, Vector3 adelante)
    {
        vistas.Clear();
        candidatas.Clear();

        int n = Physics.OverlapSphereNonAlloc(origen, alcance, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider col = buffer[i];
            Rigidbody rb = col.attachedRigidbody;
            if (rb == null || !vistas.Add(rb)) continue;
            if (!EsPiedra(rb)) continue;
            if (!EnCono(origen, adelante, rb.worldCenterOfMass, out _)) continue;
            if (HayAlgoEnMedio(origen, rb)) continue;
            candidatas.Add(rb);
        }

        candidatas.Sort((a, b) => (a.worldCenterOfMass - origen).sqrMagnitude.CompareTo((b.worldCenterOfMass - origen).sqrMagnitude));

        int empujadas = 0;
        for (int i = 0; i < candidatas.Count && empujadas < maxPiedras; i++)
        {
            Rigidbody rb = candidatas[i];
            Vector3 hacia = rb.worldCenterOfMass - origen;
            float distancia = hacia.magnitude;

            DeformacionPiedra deformacion = rb.GetComponent<DeformacionPiedra>();
            if (deformacion != null) deformacion.Despertar();
            if (rb.isKinematic) continue; // la tiene una máquina u otro sistema

            // Menos desgaste que una patada (o mantiene la racha si ya la tenía).
            RachaPiedra.De(rb).RegistrarPulso();

            float caida = Mathf.Lerp(1f, fuerzaEnElBorde, Mathf.Clamp01(distancia / alcance));
            Vector3 direccion = Vector3.Lerp(adelante, hacia.normalized, 0.5f);
            direccion = new Vector3(direccion.x, 0f, direccion.z).normalized + Vector3.up * elevacion;
            if (adelante.y < -0.3f) direccion = (direccion + adelante).normalized; // disparando hacia abajo: la aplasta y la escupe
            rb.AddForce(direccion.normalized * fuerzaPiedras * ObjetivosDemo.MultiplicadorFuerzaPulso * caida, ForceMode.Impulse); // + recompensas de objetivos
            rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
            empujadas++;
        }

        return empujadas;
    }

    private void EmpujarAranas(Vector3 origen, Vector3 adelante)
    {
        aranasVistas.Clear();
        int n = Physics.OverlapSphereNonAlloc(origen, alcance * 0.7f, buffer, ~0, QueryTriggerInteraction.Ignore);
        int tumbadas = 0;
        for (int i = 0; i < n && tumbadas < 3; i++)
        {
            AranaPateable arana = buffer[i].GetComponentInParent<AranaPateable>();
            if (arana == null || !aranasVistas.Add(arana)) continue;
            if (!EnCono(origen, adelante, buffer[i].bounds.center, out _)) continue;
            if (arana.IntentarPatear(adelante)) tumbadas++;
        }
    }

    private void Retroceso(Vector3 adelante)
    {
        if (movimiento == null || fuerzaRetroceso <= 0f) return;

        bool enSuelo = movimiento.EnSuelo;
        if (!enSuelo)
        {
            if (pulsosEnAire >= pulsosEnAireMax) return;
            pulsosEnAire++;
        }

        Vector3 impulso = -adelante * fuerzaRetroceso;
        if (enSuelo)
        {
            impulso.x *= retrocesoEnSuelo;
            impulso.z *= retrocesoEnSuelo;
        }
        // Mirando al suelo: salto con el pulso.
        if (adelante.y < -0.4f) impulso.y += extraVerticalAlSuelo * -adelante.y;
        // En el suelo no te hunde contra él.
        if (enSuelo && impulso.y < 0f) impulso.y = 0f;

        movimiento.AplicarImpulso(impulso);
    }

    private bool EsPiedra(Rigidbody rb)
    {
        if (!rb.gameObject.activeInHierarchy) return false;
        bool piedra = (!string.IsNullOrEmpty(tagPiedra) && rb.CompareTag(tagPiedra)) || rb.GetComponent<DesgastePiedra>() != null;
        if (!piedra) return false;
        if (rb.GetComponentInParent<AranaPateable>() != null) return false;
        if (rb.GetComponent<Moneda>() != null) return false;
        RescateVacioPiedra rescate = rb.GetComponent<RescateVacioPiedra>();
        if (rescate != null && rescate.ProtegidaContraGolpes) return false;
        return true;
    }

    private bool EnCono(Vector3 origen, Vector3 adelante, Vector3 punto, out float distancia)
    {
        Vector3 hacia = punto - origen;
        distancia = hacia.magnitude;
        if (distancia > alcance) return false;
        if (distancia < 1.2f) return Vector3.Dot(hacia, adelante) > 0f; // pegada al jugador: basta con que esté delante
        return Vector3.Angle(adelante, hacia) <= anguloCono;
    }

    // Una pared o edificio entre el arma y la piedra para el aire.
    private bool HayAlgoEnMedio(Vector3 origen, Rigidbody piedra)
    {
        Vector3 destino = piedra.worldCenterOfMass;
        if (!Physics.Linecast(origen, destino, out RaycastHit golpe, ~0, QueryTriggerInteraction.Ignore)) return false;
        Collider c = golpe.collider;
        if (c.attachedRigidbody == piedra) return false;
        if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return false; // otra piedra suelta: no tapa
        if (c.CompareTag("Player") || (movimiento != null && c.transform.IsChildOf(movimiento.transform.root))) return false;
        return true;
    }

    // =====================================================
    // MODELO PROVISIONAL Y EFECTOS
    // =====================================================

    private void AsegurarModelo()
    {
        if (modeloHerramienta != null)
        {
            if (posicionBaseModelo == Vector3.zero) posicionBaseModelo = modeloHerramienta.transform.localPosition;
            if (boca == null) boca = BuscarHijo(modeloHerramienta.transform, "Boca");
            if (materialNeon == null) materialNeon = BuscarMaterialNeon(modeloHerramienta);
            return;
        }
        if (camara == null) camara = Camera.main;
        if (camara == null) return;

        if (prefabModelo != null)
        {
            escalaPadre = Mathf.Max(0.0001f, camara.transform.lossyScale.x);
            modeloHerramienta = Instantiate(prefabModelo, camara.transform, false);
            modeloHerramienta.name = "PulsoAire_Modelo";
            modeloDePrefab = true;
            Transform t = modeloHerramienta.transform;
            t.localPosition = posicionEnPantalla / escalaPadre;
            t.localRotation = Quaternion.Euler(rotacionModelo);
            t.localScale = Vector3.one * escalaModelo / escalaPadre;
            posicionBaseModelo = t.localPosition;
            foreach (Collider c in modeloHerramienta.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (Renderer r in modeloHerramienta.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            boca = BuscarHijo(t, "Boca");
            materialNeon = BuscarMaterialNeon(modeloHerramienta);
            modeloHerramienta.SetActive(equipada);
            return;
        }

        modeloProvisional = true;
        escalaPadre = Mathf.Max(0.0001f, camara.transform.lossyScale.x);
        modeloHerramienta = new GameObject("PulsoAire_Modelo");
        Transform raiz = modeloHerramienta.transform;
        raiz.SetParent(camara.transform, false);
        raiz.localPosition = posicionEnPantalla / escalaPadre;
        raiz.localRotation = Quaternion.Euler(0f, -4f, 0f);
        raiz.localScale = Vector3.one * 1.4f / escalaPadre;
        posicionBaseModelo = raiz.localPosition;

        Material cuerpo = MaterialSimple(new Color(0.16f, 0.17f, 0.2f), Color.black);
        Material neon = MaterialSimple(colorNeon * 0.4f, colorNeon * 2.5f);
        materialNeon = neon;

        Pieza(raiz, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.12f), new Vector3(0.085f, 0.2f, 0.085f), new Vector3(90f, 0f, 0f), cuerpo);  // cañón
        Pieza(raiz, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.33f), new Vector3(0.15f, 0.02f, 0.15f), new Vector3(90f, 0f, 0f), neon);    // aro de la boca
        Pieza(raiz, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.22f), new Vector3(0.11f, 0.012f, 0.11f), new Vector3(90f, 0f, 0f), neon);   // aro medio
        Pieza(raiz, PrimitiveType.Sphere, new Vector3(0f, 0.01f, -0.08f), new Vector3(0.16f, 0.16f, 0.2f), Vector3.zero, cuerpo);              // depósito
        Pieza(raiz, PrimitiveType.Cube, new Vector3(0f, -0.1f, -0.04f), new Vector3(0.045f, 0.13f, 0.06f), new Vector3(-12f, 0f, 0f), cuerpo); // empuñadura

        boca = new GameObject("Boca").transform;
        boca.SetParent(raiz, false);
        boca.localPosition = new Vector3(0f, 0f, 0.36f);

        modeloHerramienta.SetActive(equipada);
    }

    private static void Pieza(Transform padre, PrimitiveType tipo, Vector3 posicion, Vector3 escala, Vector3 rotacion, Material material)
    {
        GameObject p = GameObject.CreatePrimitive(tipo);
        Collider c = p.GetComponent<Collider>();
        if (c != null) Destroy(c);
        p.transform.SetParent(padre, false);
        p.transform.localPosition = posicion;
        p.transform.localRotation = Quaternion.Euler(rotacion);
        p.transform.localScale = escala;
        Renderer r = p.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (material != null) r.sharedMaterial = material;
    }

    private static Material MaterialSimple(Color baseColor, Color emision)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;
        Material m = new Material(shader);
        m.SetColor("_BaseColor", baseColor);
        m.SetColor("_Color", baseColor);
        if (emision.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emision);
        }
        return m;
    }

    private void AnimarModelo()
    {
        if (modeloHerramienta == null || !equipada) return;

        // Posición, giro y tamaño se leen en cada frame: se pueden ajustar en el Inspector jugando.
        if (modeloDePrefab)
        {
            Transform t = modeloHerramienta.transform;
            posicionBaseModelo = posicionEnPantalla / escalaPadre;
            t.localRotation = Quaternion.Euler(rotacionModelo);
            t.localScale = Vector3.one * escalaModelo / escalaPadre;
        }

        animRetroceso = Mathf.MoveTowards(animRetroceso, 0f, Time.deltaTime * 6f);
        float k = animRetroceso * animRetroceso;
        if (modeloProvisional || retrocesoModelo > 0f)
            modeloHerramienta.transform.localPosition = posicionBaseModelo + new Vector3(0f, 0.03f, -retrocesoModelo) * k / escalaPadre;
    }

    private void LanzarSoplo(Vector3 posicion, Vector3 direccion)
    {
        if (soplo == null) CrearSoplo();
        if (soplo == null) return;
        soplo.transform.SetPositionAndRotation(posicion, Quaternion.LookRotation(direccion));
        var forma = soplo.shape;
        forma.angle = anguloCono * 0.7f;
        var main = soplo.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(alcance * 1.6f, alcance * 3f);
        soplo.Emit(45);
    }

    private void CrearSoplo()
    {
        if (materialSoplo == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            materialSoplo = new Material(shader) { name = "PulsoAire_Soplo", mainTexture = TexturaSoplo() };
        }

        GameObject go = new GameObject("PulsoAire_Soplo");
        soplo = go.AddComponent<ParticleSystem>();
        soplo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = soplo.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
        main.startColor = new Color(0.85f, 0.97f, 1f, 0.45f);
        main.maxParticles = 300;

        var emision = soplo.emission;
        emision.enabled = false; // solo ráfagas con Emit()

        var forma = soplo.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.radius = 0.08f;

        var tamano = soplo.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 2.2f)));

        var color = soplo.colorOverLifetime;
        color.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(colorNeon, 1f) },
                  new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = g;

        var limite = soplo.limitVelocityOverLifetime;
        limite.enabled = true;
        limite.dampen = 0.25f;
        limite.limit = 2f;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = materialSoplo;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static Texture2D TexturaSoplo()
    {
        if (texturaSoplo != null) return texturaSoplo;
        const int lado = 32;
        texturaSoplo = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PulsoAire_Puff" };
        for (int y = 0; y < lado; y++)
        {
            for (int x = 0; x < lado; x++)
            {
                float dx = (x + 0.5f) / lado * 2f - 1f, dy = (y + 0.5f) / lado * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                texturaSoplo.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        texturaSoplo.Apply();
        return texturaSoplo;
    }

    // Onda de choque: un aro que sale disparado y se abre hasta el ancho del cono.
    private void LanzarAnillo(Vector3 posicion, Vector3 direccion)
    {
        if (anillo == null)
        {
            if (materialSoplo == null) CrearSoplo();
            GameObject go = new GameObject("PulsoAire_Onda");
            anillo = go.AddComponent<LineRenderer>();
            anillo.loop = true;
            anillo.useWorldSpace = true;
            anillo.positionCount = 32;
            anillo.widthMultiplier = 0.06f;
            anillo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            anillo.receiveShadows = false;
            if (materialSoplo != null) anillo.sharedMaterial = materialSoplo;
        }
        origenAnillo = posicion;
        direccionAnillo = direccion;
        tAnillo = 0f;
        anillo.enabled = true;
    }

    private void AnimarAnillo()
    {
        if (anillo == null || tAnillo < 0f) return;
        const float duracion = 0.28f;
        tAnillo += Time.deltaTime;
        float t = tAnillo / duracion;
        if (t >= 1f)
        {
            anillo.enabled = false;
            tAnillo = -1f;
            return;
        }

        float avance = Mathf.Lerp(0.3f, alcance * 0.8f, 1f - (1f - t) * (1f - t));
        float radio = Mathf.Max(0.1f, Mathf.Tan(anguloCono * Mathf.Deg2Rad) * avance * 0.8f);
        Vector3 centro = origenAnillo + direccionAnillo * avance;
        Quaternion giro = Quaternion.LookRotation(direccionAnillo);
        for (int i = 0; i < anillo.positionCount; i++)
        {
            float a = i / (float)anillo.positionCount * Mathf.PI * 2f;
            anillo.SetPosition(i, centro + giro * new Vector3(Mathf.Cos(a) * radio, Mathf.Sin(a) * radio, 0f));
        }
        Color c = new Color(0.9f, 1f, 1f, 0.6f * (1f - t));
        anillo.startColor = c;
        anillo.endColor = c;
        anillo.widthMultiplier = Mathf.Lerp(0.08f, 0.02f, t);
    }

    // En un modelo importado, el material cuyo nombre contiene "Neon" es el que brilla y marca el cooldown.
    private Material BuscarMaterialNeon(GameObject modelo)
    {
        foreach (Renderer r in modelo.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materiales = r.materials; // copia propia: no se toca el material del proyecto
            for (int i = 0; i < materiales.Length; i++)
            {
                if (materiales[i] == null || materiales[i].name.IndexOf("Neon", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                materiales[i].EnableKeyword("_EMISSION");
                materiales[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                materiales[i].SetColor("_EmissionColor", colorNeon * 2.5f);
                r.materials = materiales;
                return materiales[i];
            }
        }
        return null;
    }

    private static Transform BuscarHijo(Transform raiz, string nombre)
    {
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (t.name == nombre) return t;
        return null;
    }

    private void OnDisable()
    {
        if (anillo != null) anillo.enabled = false;
        tAnillo = -1f;
        if (lienzoIndicador != null) lienzoIndicador.enabled = false;
    }

    private void OnDestroy()
    {
        if (soplo != null) Destroy(soplo.gameObject);
        if (anillo != null) Destroy(anillo.gameObject);
    }
}
