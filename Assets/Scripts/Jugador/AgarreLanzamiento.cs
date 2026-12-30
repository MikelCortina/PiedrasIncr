using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class AgarreLanzamiento : MonoBehaviour
{
    [Header("Ajustes de Agarre (Piedras)")]
    public float distanciaAgarre = 4f;
    public float radioDeAgarre = 0.5f;
    public float fuerzaLanzamiento = 15f;
    [Tooltip("Punto donde flotará la piedra normal")]
    public Transform puntoAgarre;

    public LayerMask capaInteraccion;

    [Header("Ajustes Especiales: Misil")]
    [Tooltip("Punto de agarre exclusivo para el misil (para que no te tape la cara). Si lo dejas vacío, usará el normal.")]
    public Transform puntoAgarreMisil;
    [Tooltip("Velocidad a la que el misil girará sobre su propio eje Y de forma constante mientras lo tengas agarrado")]
    public float velocidadRotacionMisilY = 180f;

    [Header("Sonidos")]
    public AudioClip sonidoLanzamiento;
    [Range(0f, 1f)] public float volumenLanzamiento = 1f;

    private AudioSource audioSource;
    private Rigidbody objetoSostenido;
    private GestorEquipamiento gestorEquipamiento;

    // Variables de estado del misil
    private bool estaEnZonaCargaMisil = false;
    private CargadorMisil cargadorActual = null;
    private float anguloGiroMisil = 0f;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        gestorEquipamiento = FindAnyObjectByType<GestorEquipamiento>();
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return; // con un menú abierto lo que llevas no se suelta

        if (gestorEquipamiento != null && !gestorEquipamiento.PuedeUsarManos())
            return;

        // La cámara está enseñando algo: lo que llevas se queda a tu lado y soltarlo espera a que vuelva.
        if (SecuenciaIntro.CamaraOcupada) return;

        // El clic se soltó durante ese plano (no llegó el aviso): la piedra se deja caer aquí, sin lanzarla.
        if (objetoSostenido != null && !objetoSostenido.CompareTag("Misil") &&
            !Input.GetMouseButton(1) && !Input.GetMouseButtonUp(1))
        {
            LiberarObjeto();
            return;
        }

        if (Input.GetMouseButtonDown(1) && objetoSostenido == null)
            IntentarAgarrar();

        // Juego final: con las puertas abiertas el lanzamisiles se lo lleva solo, sin soltar el clic.
        if (JuegoFinal.Activo && objetoSostenido != null && objetoSostenido.CompareTag("Misil") &&
            estaEnZonaCargaMisil && cargadorActual != null && cargadorActual.PuedeRecibirMisil())
        {
            CargarMisilEnMaquina();
            return;
        }

        if (Input.GetMouseButtonUp(1) && objetoSostenido != null)
        {
            if (objetoSostenido.CompareTag("Misil"))
            {
                // Comprobamos si está en la zona Y si la máquina tiene las puertas abiertas
                if (estaEnZonaCargaMisil && cargadorActual != null && cargadorActual.PuedeRecibirMisil())
                {
                    CargarMisilEnMaquina();
                }
                // Si la puerta está cerrada, ignoramos el soltar click (sigue agarrado)
            }
            else
            {
                LanzarObjeto();
            }
        }
    }

    void LateUpdate()
    {
        if (gestorEquipamiento != null && !gestorEquipamiento.PuedeUsarManos())
            return;

        // El punto de agarre va con la cámara: sin esto la piedra se iba volando con ella.
        if (objetoSostenido != null && !SecuenciaIntro.CamaraOcupada)
        {
            bool forzarAgarreMisil = objetoSostenido.CompareTag("Misil") && !Input.GetMouseButton(1);
            if (Input.GetMouseButton(1) || forzarAgarreMisil)
            {
                SostenerObjeto();
            }
        }
    }

    void IntentarAgarrar()
    {
        Rigidbody objetivo = ObjetivoAgarre();
        if (objetivo == null) return;
        objetoSostenido = objetivo;
        PrepararObjetoAgarrado();
    }

    /// <summary>
    /// La piedra (o misil) que se cogería ahora mismo al pulsar agarrar; null si no hay ninguna a tu alcance.
    /// No cambia nada: la usa también el aura de las piedras alcanzables.
    /// </summary>
    public Rigidbody ObjetivoAgarre()
    {
        // El mismo clic agarra la manguera: si la tienes en la mano o la estás mirando, no se coge piedra.
        if (Camera.main != null &&
            AgarrarManguera.OcupaElClic(Camera.main.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0))))
            return null;

        if (AimAssistVisual.Instancia != null && AimAssistVisual.Instancia.objetivoActual != null)
        {
            Transform rocaInspeccionada = AimAssistVisual.Instancia.objetivoActual;
            // Distancia hasta la superficie de la piedra (no su centro): las grandes también se cogen de cerca.
            Collider colisionRoca = rocaInspeccionada.GetComponentInChildren<Collider>();
            Vector3 puntoRoca = colisionRoca != null ? colisionRoca.ClosestPoint(transform.position) : rocaInspeccionada.position;
            float distanciaAlJugador = Vector3.Distance(transform.position, puntoRoca);

            if (distanciaAlJugador <= distanciaAgarre)
            {
                Rigidbody rbInspeccionado = rocaInspeccionada.GetComponentInChildren<Rigidbody>();
                if (rbInspeccionado != null)
                    return rbInspeccionado;
            }
        }

        if (Camera.main == null) return null;
        Ray rayo = Camera.main.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));

        // Todo lo que toca el rayo (sin triggers): la piedra más cercana, aunque delante haya otra cosa
        // (el borde del agujero, una rampa...). Antes solo se miraba lo primero que tocaba.
        // Las piedras apoyadas en el borde del agujero están en la capa de caída (FallingSphere):
        // también se tienen que poder coger. Sin capas configuradas, se mira todo (filtra el tag).
        int mascara = capaInteraccion.value == 0 ? Physics.DefaultRaycastLayers : capaInteraccion.value;
        int capaCaida = LayerMask.NameToLayer("FallingSphere");
        if (capaCaida >= 0) mascara |= 1 << capaCaida;

        RaycastHit[] golpes = Physics.SphereCastAll(rayo, radioDeAgarre, distanciaAgarre, mascara, QueryTriggerInteraction.Ignore);
        Rigidbody mejor = null;
        float mejorDistancia = float.MaxValue;

        foreach (RaycastHit golpe in golpes)
        {
            Collider c = golpe.collider;
            if (c == null) continue;

            Rigidbody rbGolpeado = c.GetComponent<Rigidbody>();
            if (rbGolpeado == null) rbGolpeado = c.attachedRigidbody;
            if (rbGolpeado == null) continue;

            bool esAgarrable = c.CompareTag("Piedra") || c.CompareTag("Misil") ||
                               rbGolpeado.CompareTag("Piedra") || rbGolpeado.CompareTag("Misil");
            if (!esAgarrable) continue;

            // Un SphereCast que empieza ya dentro de un collider da distancia 0: también vale.
            if (golpe.distance < mejorDistancia)
            {
                mejorDistancia = golpe.distance;
                mejor = rbGolpeado;
            }
        }

        return mejor;
    }

    void PrepararObjetoAgarrado()
    {
        if (objetoSostenido == null) return;

        RescateVacioPiedra rescate = objetoSostenido.GetComponent<RescateVacioPiedra>();
        if (rescate != null) rescate.NotificarRecogida();

        // Si estaba en el borde del agujero sigue en la capa de caída: vuelve a la suya al cogerla.
        HoleHandler.RestaurarCapa(objetoSostenido.gameObject);

        // Al cogerla vuelve a su tamaño real y ninguna máquina ni animación la sigue escalando.
        EscalaPiedra escala = objetoSostenido.GetComponent<EscalaPiedra>();
        if (escala != null) escala.RestaurarBase();

        objetoSostenido.isKinematic = true;
        objetoSostenido.interpolation = RigidbodyInterpolation.None;
        objetoSostenido.detectCollisions = false;

        // Reiniciamos el ángulo de giro al recogerlo para que no dé un salto brusco
        anguloGiroMisil = 0f;
    }

    void SostenerObjeto()
    {
        if (objetoSostenido == null) return;

        // Detectamos si es un misil y elegimos el punto de agarre correspondiente
        bool esMisil = objetoSostenido.CompareTag("Misil");
        Transform destinoAgarre = (esMisil && puntoAgarreMisil != null) ? puntoAgarreMisil : puntoAgarre;

        if (destinoAgarre == null) return;

        // 1. Interpolación de la Posición (sin atravesar paredes: se para justo antes de lo que haya delante)
        Vector3 posicionDeseada = Vector3.Lerp(
            objetoSostenido.transform.position, destinoAgarre.position, 15f * Time.deltaTime);
        objetoSostenido.transform.position = LimitarContraParedes(posicionDeseada);

        // 2. Interpolación de la Rotación
        if (esMisil)
        {
            // Sumamos el giro en función de la velocidad configurable (mantenido entre 0 y 360 grados)
            anguloGiroMisil = (anguloGiroMisil + velocidadRotacionMisilY * Time.deltaTime) % 360f;

            // Calculamos la rotación base del punto de agarre + nuestro giro local en Y
            Quaternion rotacionDeseada = destinoAgarre.rotation * Quaternion.Euler(0f, anguloGiroMisil, 0f);

            objetoSostenido.transform.rotation = Quaternion.Lerp(
                objetoSostenido.transform.rotation, rotacionDeseada, 15f * Time.deltaTime);
        }
        else
        {
            // Rotación normal para la piedra (se queda quieta respecto a la cámara)
            objetoSostenido.transform.rotation = Quaternion.Lerp(
                objetoSostenido.transform.rotation, destinoAgarre.rotation, 15f * Time.deltaTime);
        }
    }

    // La piedra sostenida no tiene colisiones (va kinemática y sin detectCollisions), así que si el punto de agarre
    // se mete en una pared se colaba al otro lado y al soltarla caía. Barremos una esfera del tamaño de la piedra
    // desde la cámara hasta donde iría y, si choca con algo fijo (pared, suelo, edificio), la dejamos antes.
    private Vector3 LimitarContraParedes(Vector3 posicionDeseada)
    {
        Camera camara = Camera.main;
        if (camara == null || objetoSostenido == null) return posicionDeseada;

        Vector3 origen = camara.transform.position;
        Vector3 recorrido = posicionDeseada - origen;
        float distancia = recorrido.magnitude;
        if (distancia < 0.001f) return posicionDeseada;
        Vector3 direccion = recorrido / distancia;

        float radio = RadioObjetoSostenido();
        RaycastHit[] golpes = Physics.SphereCastAll(origen, radio, direccion, distancia,
                                                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float distanciaLibre = distancia;
        foreach (RaycastHit golpe in golpes)
        {
            if (!EsObstaculo(golpe)) continue;
            distanciaLibre = Mathf.Min(distanciaLibre, golpe.distance);
        }

        if (distanciaLibre >= distancia) return posicionDeseada;
        return origen + direccion * Mathf.Max(0f, distanciaLibre - margenPared);
    }

    [Tooltip("Separación que deja la piedra sostenida con una pared al chocar con ella.")]
    [Min(0f)] public float margenPared = 0.05f;

    private bool EsObstaculo(RaycastHit golpe)
    {
        Collider c = golpe.collider;
        if (c == null) return false;
        // La esfera ya empezaba tocando algo (p. ej. la cámara pegada a la pared): no hay distancia útil.
        if (golpe.distance <= 0f) return false;

        Rigidbody rb = c.attachedRigidbody;
        // La propia piedra y el jugador no cuentan.
        if (rb == objetoSostenido || c.transform.IsChildOf(objetoSostenido.transform)) return false;
        if (c.transform.IsChildOf(transform.root)) return false;
        // Solo frenan las cosas fijas: otras piedras, monedas, bots... se apartan o no importan.
        if (rb != null && !rb.isKinematic) return false;
        if (c.CompareTag("Piedra") || c.CompareTag("Coin") || c.CompareTag("Misil")) return false;
        return true;
    }

    private float RadioObjetoSostenido()
    {
        float radio = 0f;
        foreach (Collider c in objetoSostenido.GetComponentsInChildren<Collider>())
        {
            if (c == null || !c.enabled || c.isTrigger) continue;
            Vector3 e = c.bounds.extents;
            radio = Mathf.Max(radio, Mathf.Min(e.x, Mathf.Min(e.y, e.z)));
        }
        return radio > 0f ? radio : 0.3f;
    }

    void LanzarObjeto()
    {
        if (objetoSostenido == null) return;
        Rigidbody lanzado = objetoSostenido;
        LiberarObjeto();

        if (Camera.main != null)
        {
            Vector3 direccionLanzamiento = Camera.main.transform.forward;
            lanzado.AddForce(direccionLanzamiento * fuerzaLanzamiento, ForceMode.Impulse);
            lanzado.AddTorque(Camera.main.transform.right * 5f, ForceMode.Impulse);
        }

        if (sonidoLanzamiento != null)
            audioSource.PlayOneShot(sonidoLanzamiento, volumenLanzamiento);
    }

    // La suelta donde está, con sus físicas y sin impulso.
    private void LiberarObjeto()
    {
        objetoSostenido.detectCollisions = true;
        objetoSostenido.isKinematic = false;
        objetoSostenido.interpolation = RigidbodyInterpolation.Interpolate;

        RescateVacioPiedra rescate = objetoSostenido.GetComponent<RescateVacioPiedra>();
        if (rescate != null) rescate.NotificarLiberacion();

        objetoSostenido = null;
    }

    public void EntrarZonaCarga(CargadorMisil cargador)
    {
        estaEnZonaCargaMisil = true;
        cargadorActual = cargador;
    }

    public void SalirZonaCarga()
    {
        estaEnZonaCargaMisil = false;
        cargadorActual = null;
    }

    private void CargarMisilEnMaquina()
    {
        cargadorActual.RecibirMisil(objetoSostenido.transform);

        // Sigues dentro de la zona hasta que salgas (SalirZonaCarga): así vale otro misil sin tener que salir y entrar.
        objetoSostenido = null;
    }

    public bool EstaSosteniendoPiedra()
    {
        return objetoSostenido != null;
    }

    public bool EstaSosteniendoPiedra(Rigidbody piedra)
    {
        return objetoSostenido != null && objetoSostenido == piedra;
    }
}