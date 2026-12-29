using System.Collections;
using UnityEngine;

public class MeteoritoInicial : MonoBehaviour
{
    [Header("Referencias")]
    public LluviaMeteoritos lluviaMeteoritos;
    [Tooltip("Se usa si la lluvia no tiene prefab. Su RescateVacioPiedra sirve de plantilla para la piedra inicial.")]
    public GameObject prefabMeteorito;
    [Tooltip("Configuración del rescate del vacío que se añade a la piedra al impactar. Vacío = la de 'Prefab Meteorito'.")]
    public RescateVacioPiedra plantillaRescate;
    public Transform puntoSalidaLuna;
    [Tooltip("Solo se usa si 'Impactar Delante De Nave' está desactivado (o no se encuentra la nave).")]
    public Transform puntoImpacto;

    [Header("Impacto delante de la nave")]
    [Tooltip("Activado: cae justo donde mira la cámara de la cabina cuando la nave se para (se ve por el cristal). " +
             "Tiene prioridad sobre 'Impactar Delante De Nave'.")]
    public bool caerDondeMiraLaCabina = true;
    [Tooltip("Hasta qué distancia se busca el suelo en la dirección de la cámara de la cabina. Si mira por encima del " +
             "suelo, cae a 'Distancia Delante Nave' metros en esa dirección.")]
    [Min(5f)] public float distanciaMaximaVistaCabina = 80f;
    [Tooltip("Activado: cae delante de donde se para la nave (se calcula con su spline). Desactivado: cae en 'Punto Impacto'.")]
    public bool impactarDelanteDeNave = true;
    [Tooltip("La intro de la nave. Vacío = se busca sola.")]
    public CambioCamaraIntro intro;
    [Tooltip("Metros por delante del morro de la nave parada.")]
    [Min(0f)] public float distanciaDelanteNave = 12f;
    [Tooltip("Metros hacia la derecha de la nave (negativo = izquierda).")]
    public float desplazamientoLateral = 0f;

    [Header("Viaje desde la Luna")]
    [Min(0.1f)] public float duracionViaje = 2f;
    [Min(0.1f)] public float duracionDescenso = 2.5f;
    [Min(10f)] public float alturaEntrada = 90f;
    [Min(0f)] public float distanciaEntradaHorizontal = 40f;
    [Min(0f)] public float alturaArco = 12f;
    [Min(1f)] public float aceleracionDescenso = 1.7f;
    [Min(0f)] public float fuerzaGiro = 40f;

    [Header("Suelo")]
    public string tagSuelo = "Floor";
    [Min(1f)] public float alcanceBusquedaSuelo = 2000f;
    [Tooltip("Si en el punto elegido no hay suelo, se busca el suelo más cercano hasta esta distancia (m).")]
    [Min(1f)] public float radioBusquedaSueloSeguro = 40f;
    [Tooltip("Metros de suelo que tiene que haber alrededor del impacto, para que la piedra no caiga por un borde.")]
    [Min(0f)] public float margenBordeSuelo = 3f;

    [Header("Depuracion")]
    public bool mostrarTrayectoria = true;
    [Range(8, 80)] public int segmentosTrayectoria = 40;
    [SerializeField] private bool meteoritoLanzado;

    [Header("Pruebas repetibles")]
    public bool repetirConTecla = true;
    public KeyCode teclaRepetir = KeyCode.F8;
    public bool repetirAutomaticamente = false;
    [Min(0.5f)] public float intervaloRepeticion = 6f;

    private Coroutine rutinaRepeticion;

    /// <summary>Última piedra lanzada por el meteorito inicial (la que cae delante de la nave).</summary>
    public static Rigidbody PiedraLanzada { get; private set; }

    /// <summary>Segundos desde que se lanza hasta que llega al suelo (CambioCamaraIntro lo usa para que caiga al aparcar).</summary>
    public float DuracionCaida => duracionViaje + duracionDescenso;
    public bool Lanzado => meteoritoLanzado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEstatico()
    {
        PiedraLanzada = null;
    }

    private void Update()
    {
        if (repetirConTecla && Input.GetKeyDown(teclaRepetir))
            RepetirMeteorito();

        if (repetirAutomaticamente && meteoritoLanzado && rutinaRepeticion == null)
            rutinaRepeticion = StartCoroutine(RutinaRepeticion());
        else if (!repetirAutomaticamente && rutinaRepeticion != null)
        {
            StopCoroutine(rutinaRepeticion);
            rutinaRepeticion = null;
        }
    }

    private IEnumerator RutinaRepeticion()
    {
        while (repetirAutomaticamente)
        {
            yield return new WaitForSeconds(Mathf.Max(0.5f, intervaloRepeticion));

            if (repetirAutomaticamente)
                RepetirMeteorito();
        }

        rutinaRepeticion = null;
    }

    private void OnDisable()
    {
        if (rutinaRepeticion != null)
        {
            StopCoroutine(rutinaRepeticion);
            rutinaRepeticion = null;
        }
    }

    [ContextMenu("Lanzar meteorito inicial")]
    public void LanzarMeteorito()
    {
        // (Lo llama CambioCamaraIntro antes de aparcar, para que caiga justo al parar; SecuenciaIntro también si la intro se ha saltado.)
        if (!Application.isPlaying || meteoritoLanzado)
            return;

        CrearMeteorito();
    }

    [ContextMenu("Repetir meteorito de prueba")]
    public void RepetirMeteorito()
    {
        if (!Application.isPlaying)
            return;

        CrearMeteorito();
    }

    private void CrearMeteorito()
    {
        // El de la lluvia trae los VFX de la caída; el rescate del vacío se le añade al impactar.
        GameObject prefab = lluviaMeteoritos != null && lluviaMeteoritos.prefabPiedra != null
            ? lluviaMeteoritos.prefabPiedra
            : prefabMeteorito;

        Vector3 impactoDeseado;
        if (prefab == null || puntoSalidaLuna == null || !ObtenerPuntoImpacto(out impactoDeseado))
        {
            Debug.LogError("[METEORITO INICIAL] Faltan el prefab, la salida de la Luna o el punto de impacto.");
            return;
        }

        Vector3 origen = puntoSalidaLuna.position;
        Vector3 suelo;
        if (!BuscarSueloSeguro(impactoDeseado, out suelo))
        {
            Debug.LogWarning("[METEORITO INICIAL] No encuentro suelo (tag " + tagSuelo + ") cerca de " + impactoDeseado +
                             ": cae en ese punto. Revisa 'Distancia Delante Nave' o el tag del suelo.", this);
            suelo = impactoDeseado;
        }
        GameObject meteorito = Instantiate(prefab, origen, Random.rotation);
        Rigidbody rb = meteorito.GetComponent<Rigidbody>();

        if (rb == null)
        {
            Debug.LogError("[METEORITO INICIAL] El prefab asignado no tiene Rigidbody en la raiz.", meteorito);
            Destroy(meteorito);
            return;
        }

        GeneradorPiedra generador = meteorito.GetComponent<GeneradorPiedra>();
        if (generador != null)
            generador.Generar();

        if (JuegoFinal.Activo) PiedraConTipo.Poner(meteorito, JuegoFinal.Economia.Tipo(1), false);

        Collider colision = meteorito.GetComponent<Collider>();
        float radio = colision != null ? Mathf.Max(0.05f, colision.bounds.extents.y) : 0.5f;
        Vector3 destino = suelo + Vector3.up * radio;
        Vector3 entrada = ObtenerPuntoEntrada(destino);

        MeteoritoVisual visual = meteorito.GetComponent<MeteoritoVisual>();
        if (visual != null)
            visual.enabled = false;

        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.isKinematic = true;

        PrepararEfectosCaida(meteorito, visual);

        meteoritoLanzado = true;
        PiedraLanzada = rb;
        StartCoroutine(SecuenciaCaida(rb, meteorito, visual, origen, entrada, destino, radio));
        LogJuego.Info("[METEORITO INICIAL] Salida Luna: " + origen + " | Entrada atmosfera: " + entrada + " | Impacto: " + destino);
    }

    private IEnumerator SecuenciaCaida(Rigidbody rb, GameObject meteorito, MeteoritoVisual visual, Vector3 origen, Vector3 entrada, Vector3 destino, float radio)
    {
        float tiempo = 0f;
        Quaternion rotacion = rb.rotation;
        Vector3 velocidadAngular = Random.onUnitSphere * fuerzaGiro;

        while (rb != null && tiempo < duracionViaje)
        {
            tiempo += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(tiempo / duracionViaje);
            float avance = t * t * (3f - 2f * t);
            rb.MovePosition(Vector3.LerpUnclamped(origen, entrada, avance));
            rotacion = Quaternion.Euler(velocidadAngular * Time.fixedDeltaTime) * rotacion;
            rb.MoveRotation(rotacion);
            yield return new WaitForFixedUpdate();
        }

        if (rb == null)
            yield break;

        rb.position = entrada;
        if (visual != null)
        {
            visual.ConfigurarAlturas(entrada.y, destino.y);
            visual.enabled = true;
        }

        tiempo = 0f;
        Vector3 control = ObtenerPuntoControl(entrada, destino);

        while (rb != null && tiempo < duracionDescenso)
        {
            tiempo += Time.fixedDeltaTime;
            float progreso = Mathf.Clamp01(tiempo / duracionDescenso);
            float t = Mathf.Pow(progreso, aceleracionDescenso);
            Vector3 siguiente = CalcularBezier(entrada, control, destino, t);
            Vector3 desplazamiento = siguiente - rb.position;

            if (desplazamiento.sqrMagnitude > 0.000001f)
            {
                Vector3 direccion = desplazamiento.normalized;
                float distancia = desplazamiento.magnitude;
                RaycastHit[] impactos = Physics.SphereCastAll(rb.position, radio * 0.85f, direccion, distancia + 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                foreach (RaycastHit impacto in impactos)
                {
                    if (impacto.collider != null && impacto.collider.CompareTag(tagSuelo))
                    {
                        Vector3 centroImpacto = impacto.point + impacto.normal * radio;
                        FinalizarImpacto(rb, visual, centroImpacto, entrada.y);
                        yield break;
                    }
                }

                rb.MovePosition(siguiente);
            }

            rotacion = Quaternion.Euler(velocidadAngular * Time.fixedDeltaTime) * rotacion;
            rb.MoveRotation(rotacion);
            yield return new WaitForFixedUpdate();
        }

        if (rb != null)
            FinalizarImpacto(rb, visual, destino, entrada.y);
    }

    private void FinalizarImpacto(Rigidbody rb, MeteoritoVisual visual, Vector3 destino, float alturaInicial)
    {
        rb.position = destino;
        rb.isKinematic = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.useGravity = true;
        rb.linearVelocity = Vector3.down * 4f;

        // Nació en la Luna: el rescate del vacío tomó esa altura como suelo. Se le da la del suelo real
        // para que, si rueda por un borde, vuelva arriba como las demás piedras.
        RescateVacioPiedra rescate = rb.GetComponent<RescateVacioPiedra>();
        if (rescate == null)
            rescate = AnadirRescate(rb.gameObject);
        if (rescate != null)
        {
            Collider colision = rb.GetComponent<Collider>();
            float radio = colision != null ? colision.bounds.extents.y : 0.5f;
            rescate.EstablecerAlturaSuelo(destino.y - radio);
        }

        if (visual != null)
        {
            visual.ConfigurarAlturas(alturaInicial, destino.y + 0.05f);
            visual.enabled = true;
        }

        LogJuego.Info("[METEORITO INICIAL] Llegada al suelo: " + destino);
    }

    // El prefab de la caída (el de los VFX) no lleva rescate del vacío: se le añade uno con la
    // misma configuración que el de 'Prefab Meteorito' (o 'Plantilla Rescate'), como las demás piedras.
    private RescateVacioPiedra AnadirRescate(GameObject piedra)
    {
        RescateVacioPiedra plantilla = plantillaRescate;
        if (plantilla == null && prefabMeteorito != null)
            plantilla = prefabMeteorito.GetComponent<RescateVacioPiedra>();

        if (plantilla == null)
        {
            Debug.LogWarning("[METEORITO INICIAL] Sin plantilla de RescateVacioPiedra: la piedra inicial no volverá si cae al vacío. " +
                             "Asigna 'Plantilla Rescate' o un 'Prefab Meteorito' que lo lleve.", this);
            return null;
        }

        RescateVacioPiedra rescate = piedra.AddComponent<RescateVacioPiedra>();
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(plantilla), rescate);
        return rescate;
    }

    // Delante de donde se para la nave; si no se puede calcular, el 'Punto Impacto' de la escena.
    private bool ObtenerPuntoImpacto(out Vector3 punto)
    {
        if (intro == null && Application.isPlaying)
            intro = FindAnyObjectByType<CambioCamaraIntro>();

        // Lo que se verá por el cristal de la cabina al parar: donde la mirada toca el suelo.
        Vector3 ojos, mirada;
        if (caerDondeMiraLaCabina && intro != null && intro.ObtenerVistaCabinaEnParada(out ojos, out mirada))
        {
            if (RayoAlSuelo(ojos, mirada, distanciaMaximaVistaCabina, out punto))
                return true;

            // Mira por encima del horizonte: en esa dirección, a 'Distancia Delante Nave' (luego se busca suelo).
            Vector3 plano = new Vector3(mirada.x, 0f, mirada.z);
            if (plano.sqrMagnitude > 0.0001f)
            {
                punto = ojos + plano.normalized * distanciaDelanteNave;
                return true;
            }
        }

        if (impactarDelanteDeNave)
        {

            Vector3 posicionNave, frente;
            if (intro != null && intro.ObtenerPoseParadaNave(out posicionNave, out frente))
            {
                Vector3 derecha = Vector3.Cross(Vector3.up, frente);
                punto = posicionNave + frente * distanciaDelanteNave + derecha * desplazamientoLateral;
                return true;
            }
        }

        punto = puntoImpacto != null ? puntoImpacto.position : Vector3.zero;
        return puntoImpacto != null;
    }

    // Primer collider con el tag del suelo en esa dirección.
    private bool RayoAlSuelo(Vector3 origen, Vector3 direccion, float distancia, out Vector3 punto)
    {
        punto = origen;
        RaycastHit[] impactos = Physics.RaycastAll(origen, direccion, distancia, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float mejor = float.MaxValue;
        bool hay = false;
        foreach (RaycastHit impacto in impactos)
        {
            if (impacto.collider == null || !impacto.collider.CompareTag(tagSuelo) || impacto.distance >= mejor) continue;
            mejor = impacto.distance;
            punto = impacto.point;
            hay = true;
        }
        return hay;
    }

    // Suelo bajo el punto deseado, con margen hasta el borde para que la piedra no ruede al vacío.
    // Si ahí no hay, el punto con suelo más cercano (y, entre los de la misma distancia, el más cercano a la nave).
    private bool BuscarSueloSeguro(Vector3 deseado, out Vector3 suelo)
    {
        if (SueloConMargen(deseado, out suelo))
            return true;

        Vector3 referencia = deseado;
        Vector3 posicionNave, frente;
        if (intro != null && intro.ObtenerPoseParadaNave(out posicionNave, out frente))
            referencia = posicionNave;
        else if (puntoImpacto != null)
            referencia = puntoImpacto.position;

        const int muestras = 24;
        for (float radio = 1.5f; radio <= radioBusquedaSueloSeguro; radio += 1.5f)
        {
            bool hay = false;
            float mejor = float.MaxValue;
            Vector3 elegido = deseado;

            for (int i = 0; i < muestras; i++)
            {
                float angulo = i * Mathf.PI * 2f / muestras;
                Vector3 candidato = deseado + new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * radio;
                Vector3 sueloCandidato;
                if (!SueloConMargen(candidato, out sueloCandidato)) continue;

                float d = (sueloCandidato - referencia).sqrMagnitude;
                if (d < mejor) { mejor = d; elegido = sueloCandidato; hay = true; }
            }

            if (hay)
            {
                suelo = elegido;
                LogJuego.Info("[METEORITO INICIAL] Sin suelo en el punto pedido; cae en el suelo más cercano: " + suelo, this);
                return true;
            }
        }

        // Último recurso: el punto de impacto de la escena.
        return puntoImpacto != null && SueloDebajo(puntoImpacto.position, out suelo);
    }

    private bool SueloConMargen(Vector3 posicion, out Vector3 suelo)
    {
        if (!SueloDebajo(posicion, out suelo))
            return false;

        if (margenBordeSuelo <= 0f)
            return true;

        Vector3 ignorado;
        return SueloDebajo(posicion + Vector3.forward * margenBordeSuelo, out ignorado) &&
               SueloDebajo(posicion + Vector3.back * margenBordeSuelo, out ignorado) &&
               SueloDebajo(posicion + Vector3.right * margenBordeSuelo, out ignorado) &&
               SueloDebajo(posicion + Vector3.left * margenBordeSuelo, out ignorado);
    }

    // Collider con el tag del suelo bajo el punto (el más cercano en altura al punto).
    private bool SueloDebajo(Vector3 posicion, out Vector3 suelo)
    {
        Vector3 origenRaycast = posicion + Vector3.up * (alcanceBusquedaSuelo * 0.5f);
        RaycastHit[] impactos = Physics.RaycastAll(origenRaycast, Vector3.down, alcanceBusquedaSuelo, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        bool encontrado = false;
        float menorDistancia = float.MaxValue;
        suelo = posicion;

        foreach (RaycastHit impacto in impactos)
        {
            if (impacto.collider == null || !impacto.collider.CompareTag(tagSuelo))
                continue;

            float diferencia = Mathf.Abs(impacto.point.y - posicion.y);
            if (diferencia < menorDistancia)
            {
                menorDistancia = diferencia;
                suelo = impacto.point;
                encontrado = true;
            }
        }

        return encontrado;
    }

    private Vector3 ObtenerPuntoEntrada(Vector3 destino)
    {
        Vector3 direccion = destino - puntoSalidaLuna.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.001f)
            direccion = Vector3.forward;

        return destino - direccion.normalized * distanciaEntradaHorizontal + Vector3.up * alturaEntrada;
    }

    private Vector3 ObtenerPuntoControl(Vector3 entrada, Vector3 destino)
    {
        float arcoSeguro = Mathf.Min(alturaArco, Mathf.Max(0f, entrada.y - destino.y) * 0.4f);
        return Vector3.Lerp(entrada, destino, 0.5f) + Vector3.up * arcoSeguro;
    }

    private static Vector3 CalcularBezier(Vector3 origen, Vector3 control, Vector3 destino, float t)
    {
        float u = 1f - t;
        return u * u * origen + 2f * u * t * control + t * t * destino;
    }

    private static void PrepararEfectosCaida(GameObject meteorito, MeteoritoVisual visual)
    {
        if (visual != null && visual.estelasMeteorito != null)
        {
            foreach (TrailRenderer estela in visual.estelasMeteorito)
            {
                if (estela == null)
                    continue;

                ActivarPadres(estela.transform, meteorito.transform);
                estela.enabled = true;
                estela.Clear();
                estela.emitting = true;
            }
        }

        ParticleSystem[] particulas = meteorito.GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem particula in particulas)
        {
            if (particula == null || !particula.main.loop)
                continue;

            bool esParticulaDeImpacto = false;
            if (visual != null && visual.particulasImpacto != null)
            {
                foreach (ParticleSystem efectoImpacto in visual.particulasImpacto)
                {
                    if (efectoImpacto != null && particula.transform.IsChildOf(efectoImpacto.transform))
                    {
                        esParticulaDeImpacto = true;
                        break;
                    }
                }
            }

            if (esParticulaDeImpacto)
                continue;

            ActivarPadres(particula.transform, meteorito.transform);
            if (!particula.isPlaying)
                particula.Play(false);
        }
    }

    private static void ActivarPadres(Transform efecto, Transform raiz)
    {
        Transform actual = efecto;
        while (actual != null && actual != raiz)
        {
            if (!actual.gameObject.activeSelf)
                actual.gameObject.SetActive(true);
            actual = actual.parent;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 destino;
        if (!mostrarTrayectoria || puntoSalidaLuna == null || !ObtenerPuntoImpacto(out destino))
            return;

        Vector3 origen = puntoSalidaLuna.position;
        Vector3 entrada = ObtenerPuntoEntrada(destino);
        Vector3 control = ObtenerPuntoControl(entrada, destino);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(origen, entrada);
        Gizmos.DrawSphere(origen, 1f);

        Gizmos.color = Color.yellow;
        Vector3 anterior = entrada;
        for (int i = 1; i <= segmentosTrayectoria; i++)
        {
            float t = i / (float)segmentosTrayectoria;
            Vector3 siguiente = CalcularBezier(entrada, control, destino, t);
            Gizmos.DrawLine(anterior, siguiente);
            anterior = siguiente;
        }

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(destino, 1.5f);
    }
}
