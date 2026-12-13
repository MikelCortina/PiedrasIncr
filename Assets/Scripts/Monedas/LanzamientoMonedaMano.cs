using UnityEngine;

/// <summary>
/// Sin el Fusil de monedas: con la tecla del fusil (3) sacas una moneda en la mano y la lanzas despacio (clic izquierdo).
/// La moneda lanzada es un proyectil igual que el del fusil (Moneda + ProyectilArma), así que paga construcciones
/// como el generador de meteoritos. La activa GestorEquipamiento (la crea solo si no está en la escena).
/// </summary>
public class LanzamientoMonedaMano : MonoBehaviour
{
    [Header("Referencias (vacío = se buscan solas)")]
    public Cartera cartera;
    public Camera camara;
    [Tooltip("Moneda que se lanza. Vacío = el proyectil del Fusil de monedas.")]
    public GameObject prefabMoneda;
    [Tooltip("El Fusil de monedas: la moneda aparece donde va su modelo y sale por su punto de disparo. Vacío = se busca.")]
    public ArmaLanzadora fusil;
    [Tooltip("Usa el crecimiento, la vida y la inmunidad del proyectil del fusil (en vez de los de abajo).")]
    public bool usarAjustesDelFusil = true;

    [Header("Lanzamiento")]
    public KeyCode teclaLanzar = KeyCode.Mouse0;
    [Tooltip("Velocidad de la moneda (el fusil dispara mucho más fuerte).")]
    public float fuerzaLanzamiento = 12f;
    [Tooltip("Cuánto sube la moneda al lanzarla (0 = recta).")]
    [Range(0f, 1f)] public float elevacion = 0.2f;
    [Tooltip("Segundos entre una moneda y la siguiente.")]
    public float esperaEntreLanzamientos = 0.8f;
    [Min(1)] public int valorMoneda = 1;
    public float escalaProyectil = 1.5f;
    public float velocidadCrecimiento = 8f;
    public float vidaProyectil = 15f;
    [Tooltip("Segundos en los que la moneda lanzada no se puede volver a recoger.")]
    public float tiempoInmunidad = 1.5f;

    [Header("Moneda en la mano (como un arma)")]
    [Tooltip("Pone la moneda justo donde se ve el modelo del Fusil de monedas (si existe), en vez de usar 'Posicion En Mano'.")]
    public bool usarPosicionDelFusil = false;
    [Tooltip("Ajuste fino sobre la posición del fusil (X derecha, Y arriba, Z delante).")]
    public Vector3 ajusteSobreFusil = Vector3.zero;
    [Tooltip("Posición respecto a la cámara (X derecha, Y arriba, Z delante). Se usa si 'Usar Posicion Del Fusil' está apagado o no hay fusil.")]
    public Vector3 posicionEnMano = new Vector3(4.93f, -2.67f, 7.98f);
    [Tooltip("Tamaño de la moneda en la mano, en metros (lo más ancho). No depende de la escala del prefab ni del padre.")]
    public float tamanoEnMano = 0.43f;
    [Tooltip("Inclinación de la moneda (grados). Con 0,0,0 se ve de frente, con la cara hacia la cámara. X+ = la tumba hacia atrás, Y+ = gira la cara hacia el centro de la pantalla.")]
    public Vector3 inclinacionEnMano = new Vector3(152.9f, 9.9f, -10f);
    [Tooltip("Brillo de la moneda en la mano respecto al material original (1 = igual; menos = más oscura). Se puede ajustar en Play.")]
    [Range(0f, 2f)] public float brilloEnMano = 0.75f;
    [Tooltip("Cuánto se balancea al mover la vista (se queda un poco atrás y vuelve).")]
    public float balanceoMirada = 32.83f;
    [Tooltip("Respiración: subida y bajada suave en reposo (metros).")]
    public float respiracion = 0.008f;
    [Tooltip("Segundos que tarda en subir la siguiente moneda a la mano después de lanzar.")]
    public float duracionAparicion = 0.25f;
    [Tooltip("Lo que se retira la mano hacia abajo cuando no hay moneda (metros).")]
    public float bajadaSinMoneda = 0.18f;

    private bool equipada;
    private GameObject visual;
    private Transform modeloVisual;
    private float proximoLanzamiento;
    private float presencia;          // 0 = mano bajada (sin moneda), 1 = moneda en la mano
    private Vector2 balanceo;
    private Quaternion rotacionCamaraAnterior;
    private float empujon;            // pequeño golpe hacia delante al lanzar

    public bool Equipada => equipada;

    /// <summary>No queda ni una moneda para la mano y la última ya ha salido (la animación de lanzar ha terminado).</summary>
    public bool SinMonedas
    {
        get
        {
            BuscarReferencias();
            return cartera != null && cartera.Monedas < valorMoneda && Time.time >= proximoLanzamiento - esperaEntreLanzamientos + 0.35f;
        }
    }

    public bool TieneMonedas
    {
        get
        {
            BuscarReferencias();
            return cartera == null || cartera.Monedas >= valorMoneda;
        }
    }

    public void SetEquipada(bool valor)
    {
        equipada = valor;
        if (equipada) CrearVisual();
        if (visual != null) visual.SetActive(equipada);
    }

    private void BuscarReferencias()
    {
        if (camara == null) camara = Camera.main;
        if (cartera == null) cartera = FindAnyObjectByType<Cartera>();
        if (fusil == null) fusil = FindAnyObjectByType<ArmaLanzadora>(FindObjectsInactive.Include);
        if (prefabMoneda == null && fusil != null) prefabMoneda = fusil.prefabProyectil;
    }

    private void Update()
    {
        if (!equipada) return;
        BuscarReferencias();
        if (camara == null) return;

        bool lista = Time.time >= proximoLanzamiento && cartera != null && cartera.Monedas >= valorMoneda;
        if (visual != null) AnimarVisual(lista);

        // Golpear la diana tiene prioridad: ese clic no lanza la moneda.
        // Si apuntas a una moneda del suelo, el clic la recoge en vez de lanzar la de la mano.
        if (Input.GetKeyDown(teclaLanzar) && Time.time >= proximoLanzamiento &&
            !GolpeadorCentroPantalla.ClicReservadoParaDiana && !RecogeMonedaDelSuelo()) Lanzar();
    }

    private RecolectorMagnetico recolector;

    private bool RecogeMonedaDelSuelo()
    {
        if (teclaLanzar != KeyCode.Mouse0) return false;
        if (recolector == null) recolector = FindAnyObjectByType<RecolectorMagnetico>();
        return recolector != null && recolector.IntentarRecogerMonedaConClick();
    }

    // La moneda va como un arma: abajo a la derecha, con balanceo al mirar y respiración.
    // Sin monedas (o recién lanzada) baja fuera de la vista y vuelve a subir cuando hay otra.
    private void AnimarVisual(bool lista)
    {
        float dt = Time.deltaTime;
        presencia = Mathf.MoveTowards(presencia, lista ? 1f : 0f, dt / Mathf.Max(0.01f, duracionAparicion));
        float subida = 1f - (1f - presencia) * (1f - presencia); // sale rápido y frena al llegar
        visual.SetActive(presencia > 0.01f);

        // Balanceo: la moneda se queda un poco atrás cuando giras la vista y vuelve a su sitio.
        Quaternion rotacionCamara = camara.transform.rotation;
        Quaternion giro = Quaternion.Inverse(rotacionCamaraAnterior) * rotacionCamara;
        rotacionCamaraAnterior = rotacionCamara;
        Vector3 euler = giro.eulerAngles;
        Vector2 delta = new Vector2(Mathf.DeltaAngle(0f, euler.y), Mathf.DeltaAngle(0f, euler.x));
        balanceo = Vector2.Lerp(balanceo, Vector2.ClampMagnitude(-delta * balanceoMirada, 0.06f), 1f - Mathf.Exp(-12f * dt));
        balanceo = Vector2.Lerp(balanceo, Vector2.zero, 1f - Mathf.Exp(-6f * dt));

        empujon = Mathf.MoveTowards(empujon, 0f, dt * 6f);

        Vector3 posicion = posicionEnMano
                           + new Vector3(balanceo.x, -balanceo.y, 0f)
                           + Vector3.up * (Mathf.Sin(Time.time * 2f) * respiracion - (1f - subida) * bajadaSinMoneda)
                           + Vector3.forward * empujon * 0.12f;
        visual.transform.localPosition = posicion;
        visual.transform.localRotation = Quaternion.Euler(inclinacionEnMano + new Vector3(-balanceo.y * 300f, balanceo.x * 300f, 0f));
        visual.transform.localScale = Vector3.one * (tamanoEnMano * escalaPorMetro);
        IluminarComoEnElSuelo();

        // Un leve vaivén de la moneda sobre sí misma para que brille y se note que es 3D.
        if (modeloVisual != null)
            modeloVisual.localRotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * 1.3f) * 12f, Vector3.up) * rotacionBaseModelo;
    }

    private Quaternion rotacionBaseModelo = Quaternion.identity;
    private float escalaPorMetro = 1f;

    private void Lanzar()
    {
        if (prefabMoneda == null)
        {
            Debug.LogWarning("LanzamientoMonedaMano: no hay prefab de moneda (asígnalo o pon el Fusil de monedas en la escena).", this);
            return;
        }
        if (cartera == null || !cartera.GastarMonedas(valorMoneda))
        {
            LogJuego.Info("No tienes monedas para lanzar.");
            return;
        }

        Transform cam = camara.transform;
        // Sale por el punto de disparo del fusil (o desde la mano si no hay fusil).
        Vector3 origen = fusil != null && fusil.puntoDisparo != null ? fusil.puntoDisparo.position
                       : visual != null ? visual.transform.position : cam.position + cam.rotation * posicionEnMano;
        Vector3 direccion = (cam.forward + Vector3.up * elevacion).normalized;

        GameObject proyectil = Instantiate(prefabMoneda, origen, Quaternion.LookRotation(direccion, cam.up));
        Moneda moneda = proyectil.GetComponent<Moneda>();
        if (moneda == null) moneda = proyectil.AddComponent<Moneda>();
        moneda.valor = valorMoneda;
        if (proyectil.GetComponent<ProyectilArma>() == null) proyectil.AddComponent<ProyectilArma>();

        Rigidbody rb = proyectil.GetComponent<Rigidbody>();
        if (rb == null) rb = proyectil.AddComponent<Rigidbody>();
        rb.linearVelocity = direccion * fuerzaLanzamiento;
        rb.AddRelativeTorque(new Vector3(0f, Random.Range(-8f, 8f), 0f), ForceMode.Impulse);

        bool delFusil = usarAjustesDelFusil && fusil != null;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        proyectil.AddComponent<CrecimientoProyectil>().Configurar(delFusil ? fusil.escalaMaxima : escalaProyectil,
                                                                  delFusil ? fusil.velocidadCrecimiento : velocidadCrecimiento);
        proyectil.AddComponent<ProteccionMagnetica>().Configurar(delFusil ? fusil.tiempoInmunidad : tiempoInmunidad);
        Destroy(proyectil, delFusil ? Mathf.Max(fusil.vidaProyectil, vidaProyectil) : vidaProyectil);

        proximoLanzamiento = Time.time + esperaEntreLanzamientos;

        // La moneda ha salido de la mano: desaparece de golpe y la siguiente subirá desde abajo.
        presencia = 0f;
        empujon = 1f;
    }

    // Copia solo las mallas del prefab de la moneda (sin física ni scripts) y la cuelga de la cámara,
    // girada para que se vea de cara (no de canto).
    private void CrearVisual()
    {
        BuscarReferencias();
        if (visual != null || prefabMoneda == null || camara == null) return;

        if (usarPosicionDelFusil && PosicionDelFusil(out Vector3 posFusil))
            posicionEnMano = posFusil + ajusteSobreFusil;

        visual = new GameObject("MonedaEnMano");
        visual.transform.SetParent(camara.transform, false);
        visual.transform.localPosition = posicionEnMano;
        visual.transform.localScale = Vector3.one;
        rotacionCamaraAnterior = camara.transform.rotation;

        modeloVisual = new GameObject("Modelo").transform;
        modeloVisual.SetParent(visual.transform, false);

        Transform raiz = prefabMoneda.transform;
        Bounds limitesLocales = new Bounds();
        bool hayLimites = false;
        foreach (MeshFilter mf in prefabMoneda.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null) continue;

            // Límites de la moneda en el espacio del prefab, para saber cuál es su eje "fino" (la cara).
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 esquina = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 local = raiz.InverseTransformPoint(mf.transform.TransformPoint(esquina));
                if (!hayLimites) { limitesLocales = new Bounds(local, Vector3.zero); hayLimites = true; }
                else limitesLocales.Encapsulate(local);
            }

            GameObject pieza = new GameObject(mf.name);
            pieza.transform.SetParent(modeloVisual, false);
            pieza.transform.localPosition = raiz.InverseTransformPoint(mf.transform.position);
            pieza.transform.localRotation = Quaternion.Inverse(raiz.rotation) * mf.transform.rotation;
            pieza.transform.localScale = mf.transform.lossyScale;
            pieza.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            MeshRenderer copia = pieza.AddComponent<MeshRenderer>();
            copia.sharedMaterials = MaterialesParaMano(mr.sharedMaterials, mr.GetComponent<VariacionAlbedo>());
            copia.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Centrada en la mano y con la cara (su eje más fino) mirando a la cámara.
        if (hayLimites)
        {
            Vector3 s = limitesLocales.size;
            ejeFino = s.x <= s.y && s.x <= s.z ? Vector3.right : (s.y <= s.z ? Vector3.up : Vector3.forward);
            rotacionBaseModelo = Quaternion.FromToRotation(ejeFino, Vector3.back);
            modeloVisual.localRotation = rotacionBaseModelo;
            foreach (Transform pieza in modeloVisual)
                pieza.localPosition -= limitesLocales.center;
        }

        AjustarTamano();
        presencia = 0f;
        visual.SetActive(equipada);
    }

    // Centro de las mallas del modelo del fusil, en el espacio de la cámara: ahí es donde el arma se ve bien en pantalla.
    // Se calcula con las mallas (no con Renderer.bounds) porque el modelo está apagado mientras no llevas el fusil.
    private bool PosicionDelFusil(out Vector3 posicion)
    {
        posicion = Vector3.zero;
        if (fusil == null || fusil.modeloArma == null || camara == null) return false;

        Transform cam = camara.transform;
        Bounds limites = new Bounds();
        bool hay = false;
        foreach (MeshFilter mf in fusil.modeloArma.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Vector3 centro = cam.InverseTransformPoint(mf.transform.TransformPoint(mf.sharedMesh.bounds.center));
            if (!hay) { limites = new Bounds(centro, Vector3.zero); hay = true; }
            else limites.Encapsulate(centro);
        }
        foreach (SkinnedMeshRenderer smr in fusil.modeloArma.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            Vector3 centro = cam.InverseTransformPoint(smr.transform.TransformPoint(smr.sharedMesh.bounds.center));
            if (!hay) { limites = new Bounds(centro, Vector3.zero); hay = true; }
            else limites.Encapsulate(centro);
        }
        if (!hay) return false;

        posicion = limites.center;
        // Que no quede pegada a la cámara (se recortaría con el plano cercano).
        posicion.z = Mathf.Max(posicion.z, camara.nearClipPlane + 0.15f);
        return true;
    }

    // Escala la moneda de la mano para que mida 'tamanoEnMano' metros (el proyectil nace pequeño y crece al lanzarse).
    private void AjustarTamano()
    {
        Renderer[] piezas = visual.GetComponentsInChildren<Renderer>();
        if (piezas.Length == 0) return;
        Bounds limites = piezas[0].bounds;
        foreach (Renderer r in piezas) limites.Encapsulate(r.bounds);
        float mayor = Mathf.Max(limites.size.x, limites.size.y, limites.size.z);
        escalaPorMetro = mayor > 0.0001f ? visual.transform.localScale.x / mayor : 1f;
        visual.transform.localScale = Vector3.one * (tamanoEnMano * escalaPorMetro);
    }

    private void OnDisable()
    {
        if (visual != null) visual.SetActive(false);
    }

    // Copias de los materiales solo para la moneda de la mano (los del prefab no se tocan).
    private readonly System.Collections.Generic.Dictionary<Material, Material> materialesMano =
        new System.Collections.Generic.Dictionary<Material, Material>();

    private static readonly string[] PropiedadesColor = { "_BaseColor", "_ColorDim", "_ColorDimSteps", "_ColorDimCurve", "_ColorDimExtra" };
    private readonly System.Collections.Generic.Dictionary<Material, Color[]> coloresOriginales =
        new System.Collections.Generic.Dictionary<Material, Color[]>();
    private Vector3 ejeFino = Vector3.up; // eje de la cara de la moneda, en el espacio del prefab
    private Light sol;

    // Copia exacta del material de la moneda (mismos colores, degradado y contorno). Lo único que cambia
    // es que la dirección de la luz la marcamos nosotros cada frame (ver IluminarComoEnElSuelo).
    // Si la pieza del prefab lleva VariacionAlbedo (textura, colores, contorno...), se aplica igual a la copia:
    // ese script pinta encima del material y la moneda de la mano no lo lleva.
    private Material[] MaterialesParaMano(Material[] originales, VariacionAlbedo variacion)
    {
        Material[] resultado = new Material[originales.Length];
        for (int i = 0; i < originales.Length; i++)
        {
            Material original = originales[i];
            if (original == null) continue;
            Material copia = new Material(original) { name = original.name + " (mano)" };
            // Con variación la copia es solo de esta pieza (otra pieza con el mismo material puede llevar otra).
            bool variada = variacion != null && variacion.AplicarAMaterial(copia, i);
            if (!variada && materialesMano.TryGetValue(original, out Material yaCopiado))
            {
                Destroy(copia);
                copia = yaCopiado;
            }
            else
            {
                materialesMano[variada ? copia : original] = copia;
                Color[] colores = new Color[PropiedadesColor.Length];
                for (int c = 0; c < colores.Length; c++)
                    colores[c] = copia.HasProperty(PropiedadesColor[c]) ? copia.GetColor(PropiedadesColor[c]) : Color.white;
                coloresOriginales[copia] = colores;
            }
            resultado[i] = copia;
        }
        return resultado;
    }

    // El material es un toon de FlatKit: la cara que mira al sol sale dorada y la que no, morada.
    // En el suelo la cara mira arriba y le da el sol; en la mano mira a la cámara y quedaría "en sombra".
    // Por eso giramos la luz con la moneda: le llega igual que a una moneda tumbada en el suelo,
    // y se ve con los mismos colores que la que se lanza.
    private void IluminarComoEnElSuelo()
    {
        if (materialesMano.Count == 0 || modeloVisual == null) return;
        // El sol es el que usa URP: el de Lighting > Sun o, si no hay, la luz direccional más intensa.
        if (sol == null || !sol.isActiveAndEnabled)
        {
            sol = RenderSettings.sun;
            if (sol == null || !sol.isActiveAndEnabled)
            {
                sol = null;
                foreach (Light l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (sol == null || l.intensity > sol.intensity))
                        sol = l;
            }
        }
        if (sol == null) return;

        // Cara de la moneda de la mano que se ve (la que mira a la cámara).
        Vector3 cara = modeloVisual.TransformDirection(ejeFino).normalized;
        if (Vector3.Dot(cara, camara.transform.position - modeloVisual.position) < 0f) cara = -cara;

        // Luz del sol (hacia el sol), girada como si esa cara fuera la de arriba de una moneda en el suelo.
        Vector3 haciaElSol = -sol.transform.forward;
        Vector3 luz = Quaternion.FromToRotation(Vector3.up, cara) * haciaElSol;

        foreach (Material m in materialesMano.Values)
        {
            if (m == null) continue;
            if (m.HasProperty("_OverrideLightmapDir")) m.SetFloat("_OverrideLightmapDir", 1f);
            if (m.HasProperty("_LightmapDirection")) m.SetVector("_LightmapDirection", luz);

            // Brillo: oscurece/aclara los colores del material original sin cambiar el tono ni los aros.
            if (coloresOriginales.TryGetValue(m, out Color[] originales))
                for (int i = 0; i < PropiedadesColor.Length; i++)
                    if (m.HasProperty(PropiedadesColor[i]))
                    {
                        Color c = originales[i] * brilloEnMano;
                        c.a = originales[i].a;
                        m.SetColor(PropiedadesColor[i], c);
                    }
        }
    }

    private void OnDestroy()
    {
        foreach (Material m in materialesMano.Values)
            if (m != null) Destroy(m);
        materialesMano.Clear();
    }
}
