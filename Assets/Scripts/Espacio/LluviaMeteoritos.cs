using System.Collections;
using UnityEngine;

public class LluviaMeteoritos : MonoBehaviour
{
    [Header("Referencias")]
    public GameObject prefabPiedra;
    [Tooltip("Rescate del vacío que se pone a las piedras que caen (si su prefab no lo trae). " +
             "Vacío = el de las piedras del generador de meteoritos.")]
    public RescateVacioPiedra plantillaRescate;

    [Tooltip("Si asignas el Cinturón de Asteroides, los meteoritos orbitarán en él hasta estar en la zona de caída.")]
    public CinturonAsteroides cinturonOrigen;

    [Header("Ajustes de Altura y Trayectoria")]
    public float alturaCielo = 100f;
    public float alturaArco = 30f;

    [Header("Ajustes de Aparición")]
    public string tagSuelo = "Floor";

    [Header("Cadencia")]
    public float tiempoEntreSpawns = 2f;
    [Min(1)] public int cantidadPorOleada = 1;
    public float tiempoEntreMeteoritosOleada = 0.15f;

    [Header("Aceleración por Curva")]
    public AnimationCurve curvaAceleracion = AnimationCurve.Linear(0f, 1f, 1f, 3f);
    public float velocidadMaximaImpacto = 50f;

    [Header("Seguridad de Colisión")]
    public LayerMask capaColisionSuelo;

    [Header("Estado")]
    [SerializeField] private bool sistemaActivo = true;

    private Coroutine rutinaLluvia;

    // Piedra configurada en el Inspector: se vuelve a ella cuando una fase no trae la suya.
    private GameObject prefabPiedraBase;

    /// <summary>Piedra normal de juego (la del Inspector), aunque la fase actual use otra. La usa el guardado.</summary>
    public GameObject PrefabPiedraBase => prefabPiedraBase != null ? prefabPiedraBase : prefabPiedra;

    void Awake()
    {
        prefabPiedraBase = prefabPiedra;
    }

    void Start()
    {
        if (sistemaActivo)
        {
            IniciarRutinaLluvia();
        }
    }

    private void IniciarRutinaLluvia()
    {
        if (rutinaLluvia == null) rutinaLluvia = StartCoroutine(RutinaLluviaMeteoritos());
    }

    IEnumerator RutinaLluviaMeteoritos()
    {
        while (sistemaActivo)
        {
            yield return new WaitForSeconds(tiempoEntreSpawns);

            for (int i = 0; i < cantidadPorOleada; i++)
            {
                if (!sistemaActivo) break;
                if (JuegoFinal.LluviaEnEspera) break; // demasiadas piedras sueltas: se vuelve a mirar en la siguiente oleada

                SpawnearMeteorito();

                if (i < cantidadPorOleada - 1)
                {
                    yield return new WaitForSeconds(tiempoEntreMeteoritosOleada);
                }
            }
        }
        rutinaLluvia = null;
    }

    void SpawnearMeteorito()
    {
        if (prefabPiedra == null) return;

        GameObject[] suelos = GameObject.FindGameObjectsWithTag(tagSuelo);
        if (suelos.Length == 0) return;

        GameObject sueloElegido = suelos[Random.Range(0, suelos.Length)];
        Collider colSuelo = sueloElegido.GetComponent<Collider>();
        if (colSuelo == null) return;

        Bounds limites = colSuelo.bounds;
        float objetivoX = Random.Range(limites.min.x, limites.max.x);
        float objetivoZ = Random.Range(limites.min.z, limites.max.z);
        float alturaImpactoReal = colSuelo.bounds.max.y;

        Vector3 puntoImpacto = new Vector3(objetivoX, alturaImpactoReal, objetivoZ);

        if (cinturonOrigen != null)
        {
            CinturonAsteroides.DatosSpawnMeteorito datosOrbita = cinturonOrigen.ObtenerDatosSpawnMeteorito();
            Vector3 posicionInicial = cinturonOrigen.ObtenerPosicionEnCinturon(datosOrbita.anguloInicial, datosOrbita.distanciaAlCentro, datosOrbita.alturaY);

            GameObject meteorito = InstanciarYPrepararMeteorito(posicionInicial, posicionInicial.y, alturaImpactoReal);
            Rigidbody rb = meteorito.GetComponent<Rigidbody>();

            if (rb != null)
            {
                rb.useGravity = false;
                StartCoroutine(RutinaOrbitaPrevia(rb, datosOrbita, puntoImpacto, meteorito));
            }
        }
        else
        {
            Vector3 posicionSpawn = new Vector3(objetivoX, alturaCielo, objetivoZ);
            GameObject meteorito = InstanciarYPrepararMeteorito(posicionSpawn, alturaCielo, alturaImpactoReal);
            Rigidbody rb = meteorito.GetComponent<Rigidbody>();

            if (rb != null)
            {
                rb.useGravity = false;
                StartCoroutine(RutinaArcoMeteorito(rb, posicionSpawn, puntoImpacto, meteorito));
                rb.AddTorque(Random.insideUnitSphere * 40f, ForceMode.Impulse);
            }
        }
    }

    GameObject InstanciarYPrepararMeteorito(Vector3 posSpawn, float alturaCieloVisual, float alturaSueloVisual)
    {
        GameObject meteorito = Instantiate(prefabPiedra, posSpawn, Random.rotation);
        // Marca de meteorito: el agujero la reconoce para los objetivos y el bonus de monedas (ObjetivosDemo).
        if (meteorito.GetComponent<MarcaMeteorito>() == null) meteorito.AddComponent<MarcaMeteorito>();

        PiedraConTipo.AlNacer(meteorito, JuegoFinal.TipoDeLaLluvia); // en la demo no hace nada

        MeteoritoVisual visualMeteorito = meteorito.GetComponent<MeteoritoVisual>();
        if (visualMeteorito != null) visualMeteorito.ConfigurarAlturas(alturaCieloVisual, alturaSueloVisual);

        GeneradorPiedra generador = meteorito.GetComponent<GeneradorPiedra>();
        if (generador != null) generador.Generar();

        // El prefab de la lluvia no trae rescate del vacío: se le pone el de las demás piedras, con la altura
        // del suelo donde va a caer (si no, tomaría la del cielo y se "rescataría" en plena caída).
        RescateVacioPiedra.Asegurar(meteorito, alturaSueloVisual, plantillaRescate);

        return meteorito;
    }

    IEnumerator RutinaOrbitaPrevia(Rigidbody rb, CinturonAsteroides.DatosSpawnMeteorito datos, Vector3 puntoImpacto, GameObject meteorito)
    {
        float anguloActual = datos.anguloInicial;

        while (rb != null && !rb.isKinematic && !cinturonOrigen.EstaEnZonaDeCaida(anguloActual))
        {
            anguloActual += datos.velocidadOrbita * Time.fixedDeltaTime;

            Vector3 nuevaPosicion = cinturonOrigen.ObtenerPosicionEnCinturon(anguloActual, datos.distanciaAlCentro, datos.alturaY);
            Vector3 direccionOrbita = (nuevaPosicion - rb.position).normalized;

            rb.MovePosition(nuevaPosicion);
            rb.linearVelocity = direccionOrbita * Mathf.Abs(datos.velocidadOrbita);

            yield return new WaitForFixedUpdate();
        }

        if (rb != null && !rb.isKinematic)
        {
            Vector3 posicionCaida = rb.position;
            StartCoroutine(RutinaArcoMeteorito(rb, posicionCaida, puntoImpacto, meteorito));
            rb.AddTorque(Random.insideUnitSphere * 40f, ForceMode.Impulse);
        }
    }

    IEnumerator RutinaArcoMeteorito(Rigidbody rb, Vector3 posInicial, Vector3 posFinal, GameObject meteorito)
    {
        float distanciaTotal = Vector3.Distance(posInicial, posFinal);
        Vector3 puntoControl = posInicial + (posFinal - posInicial) / 2f + (Vector3.up * alturaArco);
        float t = 0f;

        Collider col = rb.GetComponent<Collider>();
        float radioPiedra = col != null ? col.bounds.extents.y : 1f;

        while (rb != null && !rb.isKinematic && t < 1f)
        {
            float multiplicadorCurva = curvaAceleracion.Evaluate(t);
            float velocidadFotograma = velocidadMaximaImpacto * multiplicadorCurva;

            t += (velocidadFotograma / distanciaTotal) * Time.fixedDeltaTime;

            bool impactoInminente = false;
            if (t >= 1f)
            {
                t = 1f;
                impactoInminente = true;
            }

            float u = 1f - t;
            Vector3 siguientePosicion = (u * u * posInicial) + (2f * u * t * puntoControl) + (t * t * posFinal);

            Vector3 direccionMovimiento = (siguientePosicion - rb.position).normalized;
            float distanciaAlSiguientePunto = Vector3.Distance(rb.position, siguientePosicion);

            RaycastHit hit;
            if (Physics.SphereCast(rb.position, radioPiedra, direccionMovimiento, out hit, distanciaAlSiguientePunto + 0.2f))
            {
                if (hit.collider.CompareTag(tagSuelo))
                {
                    Vector3 puntoFrenado = rb.position + (direccionMovimiento * hit.distance);
                    EjecutarImpactoSuelo(rb, puntoFrenado, posInicial.y, meteorito);
                    yield break;
                }
            }

            rb.MovePosition(siguientePosicion);
            rb.linearVelocity = direccionMovimiento * velocidadFotograma;

            if (impactoInminente)
            {
                EjecutarImpactoSuelo(rb, posFinal, posInicial.y, meteorito);
                yield break;
            }

            yield return new WaitForFixedUpdate();
        }
    }

    void EjecutarImpactoSuelo(Rigidbody rb, Vector3 puntoImpacto, float yCielo, GameObject meteorito)
    {
        rb.MovePosition(puntoImpacto);
        rb.linearVelocity = Vector3.zero;
        rb.useGravity = true;

        MeteoritoVisual visual = meteorito.GetComponent<MeteoritoVisual>();
        if (visual != null) visual.ConfigurarAlturas(yCielo, puntoImpacto.y);
    }

    public void ConfigurarLluvia(float nuevoTiempoEntreSpawns, int nuevaCantidadPorOleada)
    {
        tiempoEntreSpawns = Mathf.Max(0.1f, nuevoTiempoEntreSpawns);
        cantidadPorOleada = Mathf.Max(1, nuevaCantidadPorOleada);
    }

    /// <summary>Igual que la anterior, pero cambia también la piedra que cae (null = la original).</summary>
    public void ConfigurarLluvia(float nuevoTiempoEntreSpawns, int nuevaCantidadPorOleada, GameObject prefabFase)
    {
        if (prefabPiedraBase == null) prefabPiedraBase = prefabPiedra;
        // En el juego final el tipo lo pone PiedraConTipo: el prefab por fase es la piedra decorativa de la demo.
        prefabPiedra = prefabFase != null && !JuegoFinal.Activo ? prefabFase : prefabPiedraBase;
        ConfigurarLluvia(nuevoTiempoEntreSpawns, nuevaCantidadPorOleada);
    }

    public void ActivarLluvia(bool activar)
    {
        if (sistemaActivo == activar) return;
        sistemaActivo = activar;

        if (sistemaActivo) IniciarRutinaLluvia();
        else
        {
            if (rutinaLluvia != null)
            {
                StopCoroutine(rutinaLluvia);
                rutinaLluvia = null;
            }
        }
    }

    // =======================================================
    // NUEVO: Nace un meteorito a partir de los restos de un asteroide
    // =======================================================
    public void SpawnearMeteoritoDesdeAsteroideRoto(Vector3 posicionRotura)
    {
        LogJuego.Info("[LLUVIA] Generando nuevo meteorito desde los restos del asteroide en: " + posicionRotura);

        if (prefabPiedra == null) return;

        // Buscamos a donde debe caer (suelo)
        GameObject[] suelos = GameObject.FindGameObjectsWithTag(tagSuelo);
        if (suelos.Length == 0) return;

        GameObject sueloElegido = suelos[Random.Range(0, suelos.Length)];
        Collider colSuelo = sueloElegido.GetComponent<Collider>();
        if (colSuelo == null) return;

        Bounds limites = colSuelo.bounds;
        float objetivoX = Random.Range(limites.min.x, limites.max.x);
        float objetivoZ = Random.Range(limites.min.z, limites.max.z);
        float alturaImpactoReal = colSuelo.bounds.max.y;

        Vector3 puntoImpacto = new Vector3(objetivoX, alturaImpactoReal, objetivoZ);

        // Nace en el punto exacto de la rotura
        GameObject meteorito = InstanciarYPrepararMeteorito(posicionRotura, posicionRotura.y, alturaImpactoReal);
        Rigidbody rb = meteorito.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.useGravity = false;
            // Usamos la misma rutina de arco (picado) que tenías
            StartCoroutine(RutinaArcoMeteorito(rb, posicionRotura, puntoImpacto, meteorito));
            rb.AddTorque(Random.insideUnitSphere * 40f, ForceMode.Impulse);
        }
    }
}