using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(Rigidbody))]
public class DeformacionPiedra : MonoBehaviour
{
    [Header("Optimización: Sueño Espacial (Anti-Jitter)")]
    public float intervaloComprobacion = 0.5f;
    public float umbralDistancia = 0.05f;
    public float umbralRotacion = 5.0f;

    [Header("Optimización: Rendimiento con muchas piedras")]
    [Tooltip("Detección de colisión. ContinuousDynamic detecta bien los impactos (desgaste); ContinuousSpeculative es más barata pero suaviza los choques.")]
    public CollisionDetectionMode modoDeteccionColision = CollisionDetectionMode.ContinuousDynamic;
    [Tooltip("Segundos mínimos entre reconstrucciones del MeshCollider (rehacer el collider convexo es lo más caro). La malla visible se actualiza siempre al instante.")]
    [Min(0f)] public float intervaloActualizacionCollider = 0.3f;
    [Tooltip("Vértices máximos del collider convexo. PhysX admite como mucho 255 caras: con todos los vértices de la piedra " +
             "se pasaba, avisaba en cada reconstrucción y cocinarlo era más lento. Con 64 puntos el casco tiene como mucho 124 caras.")]
    [Range(8, 120)] public int verticesMaximosCollider = 64;
    [Tooltip("Segundos mínimos entre dos deformaciones por choque de la misma piedra")]
    [Min(0f)] public float tiempoEntreDeformaciones = 0.08f;

    [Header("Desgaste por arrastre (rozando el suelo, p. ej. en el torbellino)")]
    [Tooltip("Velocidad mínima a la que la piedra se desgasta mientras roza algo que no es otra piedra")]
    [Min(0f)] public float velocidadMinimaErosionArrastre = 3f;
    [Tooltip("Segundos entre desgastes mientras roza (más bajo = se desgasta más rápido)")]
    [Min(0f)] public float intervaloErosionArrastre = 0.1f;

    [Header("Ajustes de Erosión")]
    public float radioDeImpacto = 0.5f;
    public float fuerzaDeErosion = 0.1f;
    public float fuerzaMinimaChoque = 1.0f;

    [Header("Forma Final (100% Desgaste)")]
    [Tooltip("El tamaño (radio local) exacto que tendrá la piedra al estar pulida al 100%. Ajústalo para que sea MÁS PEQUEÑO que tu esfera hija de color.")]
    public float radioFinalEsfera = 0.4f;

    [HideInInspector]
    public float multiplicadorErosion = 1f;

    [Header("Efectos Visuales y Sonido (Optimización Inicial)")]
    public float retrasoEfectosInicial = 3.0f;

    [Header("Efectos Visuales")]
    public ParticleSystem particulasPolvo;
    public float fuerzaMinimaParticulas = 4.0f;
    public float fuerzaMaximaParticulas = 20.0f;
    public int minParticulasPorGolpe = 2;
    public int maxParticulasPorGolpe = 50;

    [Header("Colores de Partículas (Desgaste > 95%)")]
    [ColorUsage(true, true)]
    public Color colorParticulasNormal = Color.white;
    [ColorUsage(true, true)]
    public Color colorParticulasErosionado = Color.yellow;

    [Header("Deslizamiento Visual")]
    public float velocidadMinimaDeslizamiento = 3.0f;
    public float tiempoEntrePolvo = 0.05f;

    [Header("Sonidos de Impacto")]
    public AudioClip[] sonidosRebote;
    public float fuerzaParaVolumenMaximo = 15f;
    public float distanciaMinimaSonido = 2f;
    public float distanciaMaximaSonido = 30f;

    [Header("Sonidos de Deslizamiento")]
    public AudioClip sonidoDeslizamiento;
    public float velocidadMinimaAudio = 2f;
    public float velocidadMaximaAudio = 15f;
    public float maximaRotacionParaDeslizar = 12f;
    public float tiempoMinimoParaSonar = 0.1f;
    [Range(0.1f, 1f)] public float pitchMinimo = 0.7f;
    [Range(1f, 3f)] public float pitchMaximo = 1.5f;

    private Mesh malla;
    private Vector3[] vertices;
    private float radioObjetivoMinimo;
    private Rigidbody rb;

    private bool tocandoSuelo = false;
    private float tiempoDeslizando = 0f;
    private float temporizadorPolvo = 0f;
    private float tiempoNacimiento;
    private bool mallaClonada = false;

    private Vector3 posicionAnterior;
    private Quaternion rotacionAnterior;
    private float temporizadorEspacial = 0f;

    private MeshFilter filtroMalla;
    private MeshCollider colliderMalla;
    private bool colliderPendiente;
    private Mesh mallaCollider;
    private int[] indicesCollider;
    private Vector3[] puntosCollider;
    private float proximaActualizacionCollider;
    private float ultimaDeformacion = -999f;
    // El desgaste va por PATADAS (DesgastePiedra + su PerfilDesgaste: 6 patadas = 100 %). Cada patada que cuenta
    // esculpe la malla en el lado golpeado hasta que mide justo ese desgaste (RecibirPatada).
    // Las máquinas pulen la malla de forma uniforme y ese desgaste se pasa a DesgastePiedra (SincronizarDesgaste).
    // Las armas solo llaman a DesgastePiedra.QuitarDureza: la malla se entera por el evento y se pule sola (PulirHasta).
    // Los choques y el arrastre solo desgastan si el perfil lo permite (desgastePorChoques).
    private DesgastePiedra desgastePiedra;
    private Vector3[] verticesOriginales;
    private bool sincronizandoDesgaste;

    // El desgaste ha subido sin tocar la malla (armas de daño continuo): se pule en Update, con ritmo limitado.
    private const float IntervaloPulido = 0.1f;
    private bool mallaAtrasada;
    private float proximoPulido;

    // Al 100 % todas las piedras son la misma esfera: comparten malla y collider en vez de tener cada una los suyos.
    private static Mesh esferaCompartida;
    private static Mesh colliderEsfera;
    private bool usaEsferaCompartida;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEsfera()
    {
        esferaCompartida = null;
        colliderEsfera = null;
    }

    // Desgaste medido sobre la malla: 0 = forma con la que nació, 1 = esfera de radio 'radioFinalEsfera'.
    // "Exceso" de un vértice = lo que le falta para estar sobre esa esfera (por fuera o por dentro).
    private float excesoOriginal;
    private float[] excesos;
    private float[] pesos;
    private Vector3 semillaTrozos;

    // Animación de la patada: la malla va de la forma anterior a la nueva con un pequeño aplastamiento.
    private bool animando;
    private float inicioAnimacion;
    private float duracionAnimacion;
    private float aplastamientoAnimacion;
    private Vector3 ejeAnimacion;
    private Vector3[] verticesDesde;
    private Vector3[] verticesVisibles;

    public DesgastePiedra Desgaste
    {
        get
        {
            if (desgastePiedra == null) AsegurarDesgaste();
            return desgastePiedra;
        }
    }

    void Awake()
    {
        AsegurarDesgaste();
    }

    void AsegurarDesgaste()
    {
        if (desgastePiedra != null) return;
        desgastePiedra = GetComponent<DesgastePiedra>();
        if (desgastePiedra == null) desgastePiedra = gameObject.AddComponent<DesgastePiedra>();
        desgastePiedra.controladoPorMalla = true;
        desgastePiedra.OnDesgasteRestaurado += AlRestaurarDesgaste;
        desgastePiedra.OnDesgasteCambiado += AlCambiarDesgaste;
    }

    // Quien ya ha tocado la malla (patada, máquinas) baja la bandera justo después.
    void AlCambiarDesgaste(float antes, float despues)
    {
        mallaAtrasada = true;
    }

    // Al cargar una partida solo se conoce el porcentaje: se aproxima la forma puliendo la piedra de manera uniforme.
    void AlRestaurarDesgaste(float valor)
    {
        if (sincronizandoDesgaste) return;
        AplicarDesgasteVisual(valor);
    }

    void Start()
    {
        tiempoNacimiento = Time.time;
        filtroMalla = GetComponent<MeshFilter>();
        malla = filtroMalla.sharedMesh;
        vertices = malla.vertices;
        verticesOriginales = (Vector3[])vertices.Clone();
        // Semilla propia de cada piedra para que los trozos que saltan no salgan iguales en todas.
        semillaTrozos = new Vector3(Random.Range(0f, 97f), Random.Range(0f, 89f), Random.Range(0f, 83f));

        rb = GetComponent<Rigidbody>();
        rb.collisionDetectionMode = modoDeteccionColision;

        colliderMalla = GetComponent<MeshCollider>();
        if (colliderMalla != null) colliderMalla.convex = true;

        CalcularRadioObjetivo();
        excesoOriginal = 0f;
        foreach (Vector3 v in verticesOriginales) excesoOriginal += Mathf.Abs(v.magnitude - radioObjetivoMinimo);
        AsegurarDesgaste();
        if (desgastePiedra.Desgaste > 0f) AplicarDesgasteVisual(desgastePiedra.Desgaste);
        SincronizarDesgaste(false);

        posicionAnterior = transform.position;
        rotacionAnterior = transform.rotation;
    }

    public void Despertar()
    {
        // CORRECCIÓN: Solo reseteamos las variables y la despertamos si estaba realmente dormida
        if (rb.isKinematic)
        {
            rb.isKinematic = false;
            rb.WakeUp();
            posicionAnterior = transform.position;
            rotacionAnterior = transform.rotation;
            temporizadorEspacial = 0f;
        }
    }

    void Dormir()
    {
        rb.isKinematic = true;
        if (GestorAudioPiedras.Instancia != null)
        {
            GestorAudioPiedras.Instancia.DetenerDeslizamiento(this);
        }
    }

    void FixedUpdate()
    {
        if (colliderPendiente && Time.time >= proximaActualizacionCollider)
            AplicarCollider();

        if (!rb.isKinematic)
        {
            temporizadorEspacial += Time.fixedDeltaTime;

            if (temporizadorEspacial >= intervaloComprobacion)
            {
                float distanciaRecorrida = Vector3.Distance(transform.position, posicionAnterior);
                float gradosGirados = Quaternion.Angle(transform.rotation, rotacionAnterior);

                if (distanciaRecorrida < umbralDistancia && gradosGirados < umbralRotacion)
                {
                    Dormir();
                }
                else
                {
                    posicionAnterior = transform.position;
                    rotacionAnterior = transform.rotation;
                }

                temporizadorEspacial = 0f;
            }
        }
    }

    void Update()
    {
        if (animando) AvanzarAnimacion();
        else ActualizarSegunDesgaste();

        bool efectosPermitidos = Time.time > tiempoNacimiento + retrasoEfectosInicial;

        if (efectosPermitidos && !rb.isKinematic && GestorAudioPiedras.Instancia != null && sonidoDeslizamiento != null)
        {
            float vel = rb.linearVelocity.magnitude;
            float rot = rb.angularVelocity.magnitude;

            if (tocandoSuelo && vel > velocidadMinimaAudio && rot < maximaRotacionParaDeslizar)
            {
                tiempoDeslizando += Time.deltaTime;
                if (tiempoDeslizando > tiempoMinimoParaSonar)
                {
                    float vol = Mathf.InverseLerp(velocidadMinimaAudio, velocidadMaximaAudio, vel);
                    float pct = Mathf.InverseLerp(velocidadMinimaAudio, velocidadMaximaAudio, vel);
                    float pitch = Mathf.Lerp(pitchMinimo, pitchMaximo, pct);

                    GestorAudioPiedras.Instancia.ActualizarDeslizamiento(this, sonidoDeslizamiento, transform.position, vol, pitch, distanciaMinimaSonido, distanciaMaximaSonido);
                }
            }
            else
            {
                tiempoDeslizando = 0f;
                GestorAudioPiedras.Instancia.DetenerDeslizamiento(this);
            }
        }
        else if (rb.isKinematic || !efectosPermitidos)
        {
            if (GestorAudioPiedras.Instancia != null)
            {
                GestorAudioPiedras.Instancia.DetenerDeslizamiento(this);
            }
        }
    }

    void CalcularRadioObjetivo()
    {
        radioObjetivoMinimo = radioFinalEsfera;
    }

    void OnCollisionEnter(Collision colision)
    {
        float fuerzaChoque = colision.relativeVelocity.magnitude;

        if (rb.isKinematic)
        {
            if (colision.gameObject.CompareTag("Player") || fuerzaChoque > 0.5f) Despertar();
            else return;
        }

        if (colision.gameObject.CompareTag("Player")) return;

        tocandoSuelo = true;
        bool efectosPermitidos = Time.time > tiempoNacimiento + retrasoEfectosInicial;

        if (efectosPermitidos && fuerzaChoque > 0.1f && sonidosRebote.Length > 0 && GestorAudioPiedras.Instancia != null)
        {
            float porcentajeFuerza = Mathf.InverseLerp(0f, fuerzaParaVolumenMaximo, fuerzaChoque);
            float volumenExponencial = Mathf.Pow(porcentajeFuerza, 2f);
            float pitchAletorio = Random.Range(0.85f, 1.15f);
            int idx = Random.Range(0, sonidosRebote.Length);

            GestorAudioPiedras.Instancia.ReproducirImpacto(sonidosRebote[idx], transform.position, volumenExponencial, pitchAletorio, distanciaMinimaSonido, distanciaMaximaSonido);
        }

        if (efectosPermitidos && fuerzaChoque >= fuerzaMinimaParticulas && particulasPolvo != null)
        {
            ContactPoint contacto = colision.GetContact(0);
            EmitirPolvo(contacto.point, contacto.normal, fuerzaMinimaParticulas, fuerzaMaximaParticulas, fuerzaChoque, minParticulasPorGolpe, maxParticulasPorGolpe);
        }

        // Con el desgaste por patadas los choques ya no desgastan (salvo que el perfil lo active).
        if (!Desgaste.Perfil.desgastePorChoques) return;
        if (fuerzaChoque < fuerzaMinimaChoque) return;
        if (colision.gameObject.CompareTag("Piedra")) return;

        ContactPoint contactoDeformacion = colision.GetContact(0);
        DeformarMalla(transform.InverseTransformPoint(contactoDeformacion.point));
    }

    void OnCollisionStay(Collision colision)
    {
        if (colision.gameObject.CompareTag("Player") || colision.gameObject.CompareTag("Piedra")) return;

        tocandoSuelo = true;

        if (rb.isKinematic) return;
        if (Time.time < tiempoNacimiento + retrasoEfectosInicial) return;

        float velocidadActual = rb.linearVelocity.magnitude;

        // Al no reconstruir el collider en cada golpe, el contacto sigue como Stay y ya no se repite
        // OnCollisionEnter: el desgaste mientras se arrastra se hace aquí, con su propio ritmo.
        if (Desgaste.Perfil.desgastePorChoques &&
            velocidadActual >= velocidadMinimaErosionArrastre && Time.time - ultimaDeformacion >= intervaloErosionArrastre)
            DeformarMalla(transform.InverseTransformPoint(colision.GetContact(0).point));

        if (particulasPolvo == null) return;

        if (velocidadActual > velocidadMinimaDeslizamiento)
        {
            temporizadorPolvo -= Time.fixedDeltaTime;
            if (temporizadorPolvo <= 0f)
            {
                ContactPoint contacto = colision.GetContact(0);
                EmitirPolvo(contacto.point, contacto.normal, velocidadMinimaDeslizamiento, velocidadMinimaDeslizamiento + 10f, velocidadActual, 1, 3);
                temporizadorPolvo = tiempoEntrePolvo;
            }
        }
    }

    void OnCollisionExit(Collision colision)
    {
        if (colision.gameObject.CompareTag("Player")) return;
        tocandoSuelo = false;
        tiempoDeslizando = 0f;
    }

    void EmitirPolvo(Vector3 pos, Vector3 norm, float minF, float maxF, float fActual, int minP, int maxP)
    {
        // Con las partículas desactivadas no se calcula nada.
        if (!particulasPolvo.gameObject.activeInHierarchy) return;

        particulasPolvo.transform.position = pos;
        particulasPolvo.transform.rotation = Quaternion.LookRotation(norm);

        float desgaste = ObtenerPorcentajeDesgasteHaciaEsfera();
        var main = particulasPolvo.main;

        if (desgaste >= 95f)
        {
            main.startColor = colorParticulasErosionado;
        }
        else
        {
            main.startColor = colorParticulasNormal;
        }

        float pct = Mathf.InverseLerp(minF, maxF, fActual);
        particulasPolvo.Emit(Mathf.RoundToInt(Mathf.Lerp(minP, maxP, pct)));
    }

    public void DeformarMalla(Vector3 puntoImpactoLocal)
    {
        // En el torbellino una piedra choca muchas veces por segundo: se limita la frecuencia.
        if (Time.time - ultimaDeformacion < tiempoEntreDeformaciones) return;
        if (vertices == null) return;

        bool mallaModificada = false;
        // Racha de patadas (x2-x4) o pulso de aire (menos desgaste): lo marca RachaPiedra en DesgastePiedra.
        float fuerzaErosionFinal = fuerzaDeErosion * multiplicadorErosion * Desgaste.MultiplicadorGolpes; // + mejoras de patada

        for (int i = 0; i < vertices.Length; i++)
        {
            float dist = Vector3.Distance(vertices[i], puntoImpactoLocal);
            if (dist < radioDeImpacto)
            {
                float distCentro = vertices[i].magnitude;
                if (distCentro > radioObjetivoMinimo)
                {
                    float atenuacion = 1f - (dist / radioDeImpacto);
                    float nuevaDist = Mathf.Max(distCentro - (fuerzaErosionFinal * atenuacion), radioObjetivoMinimo);

                    vertices[i] = vertices[i].normalized * nuevaDist;
                    mallaModificada = true;
                }
            }
        }

        if (mallaModificada)
        {
            ultimaDeformacion = Time.time;
            ActualizarMalla();
            SincronizarDesgaste(true);
        }
    }

    // Máquinas (procesadoras): acercan TODOS los vértices a la esfera final a la vez.
    public void PulirUniformemente(float cantidadDesgaste)
    {
        if (vertices == null || cantidadDesgaste <= 0f) return;
        if (!Desgaste.Perfil.desgastePorMaquinas) return;

        bool mallaModificada = false;

        for (int i = 0; i < vertices.Length; i++)
        {
            float distCentro = vertices[i].magnitude;
            float falta = distCentro - radioObjetivoMinimo;
            if (Mathf.Abs(falta) < 0.00001f || distCentro < 0.00001f) continue;

            float nuevaDist = falta > 0f
                ? Mathf.Max(distCentro - cantidadDesgaste, radioObjetivoMinimo)
                : Mathf.Min(distCentro + cantidadDesgaste, radioObjetivoMinimo);
            vertices[i] = vertices[i] / distCentro * nuevaDist;
            mallaModificada = true;
        }

        if (mallaModificada)
        {
            ActualizarMalla();
            SincronizarDesgaste(true);
        }
    }

    // ---------------------------------------------------------------- Patadas

    /// <summary>
    /// Patada del jugador. Si cuenta (DesgastePiedra decide cuánto sube el desgaste según su perfil),
    /// salta un trozo de la piedra en el lado golpeado: la malla se esculpe hasta medir justo ese desgaste.
    /// 'direccionPatada' = hacia dónde sale la piedra; 'puntoPie' = dónde está el pie (mundo).
    /// </summary>
    public bool RecibirPatada(Vector3 direccionPatada, Vector3 puntoPie)
    {
        float antes = Desgaste.Desgaste;
        if (!Desgaste.AplicarGolpePatada()) return false;
        MostrarGolpe(antes, direccionPatada, puntoPie);
        return true;
    }

    /// <summary>
    /// Golpe de un arma (mazo, cadena...): quita 'dureza' de una vez y salta un trozo por el lado golpeado, como la patada.
    /// Sin el tiempo mínimo entre patadas: el ritmo lo pone el arma. Para daño continuo basta DesgastePiedra.QuitarDureza.
    /// </summary>
    public bool RecibirGolpe(float dureza, Vector3 direccion, Vector3 puntoGolpe)
    {
        float antes = Desgaste.Desgaste;
        if (!Desgaste.QuitarDureza(dureza)) return false;
        MostrarGolpe(antes, direccion, puntoGolpe);
        return true;
    }

    // Esculpe la malla por el lado golpeado hasta el desgaste actual, con su animación, polvo y esquirlas.
    void MostrarGolpe(float antes, Vector3 direccionPatada, Vector3 puntoPie)
    {
        float despues = Desgaste.Desgaste;

        // Lado golpeado: de dónde viene el pie (o, si no se sabe, el lado contrario a la patada).
        Vector3 centro = transform.position;
        Vector3 haciaPie = puntoPie - centro;
        if (haciaPie.sqrMagnitude < 0.0001f) haciaPie = -direccionPatada;
        if (haciaPie.sqrMagnitude < 0.0001f) haciaPie = Vector3.up;

        Vector3 puntoContacto = centro + haciaPie.normalized * 0.5f;
        Collider col = GetComponent<Collider>();
        if (col != null && col.enabled)
        {
            Vector3 cercano = col.ClosestPoint(puntoPie);
            if ((cercano - puntoPie).sqrMagnitude > 0.000001f) puntoContacto = cercano;
        }

        if (vertices != null && despues > antes)
        {
            Vector3 ladoLocal = transform.InverseTransformDirection(haciaPie).normalized;
            Vector3 ejeLocal = transform.InverseTransformDirection(direccionPatada.sqrMagnitude > 0.0001f ? direccionPatada : -haciaPie).normalized;

            Vector3[] desde = (Vector3[])vertices.Clone();
            EsculpirHasta(despues, ladoLocal);
            IniciarAnimacion(desde, ejeLocal);
            SincronizarDesgaste(true);
            mallaAtrasada = false;
        }

        if (particulasPolvo != null)
        {
            float intensidad = Mathf.Clamp01((despues - antes) / 0.25f);
            EmitirPolvo(puntoContacto, haciaPie.normalized, 0f, 1f, intensidad, minParticulasPorGolpe * 2, maxParticulasPorGolpe);
        }

        EfectosDesgastePiedra.Patada(this, puntoContacto, direccionPatada, antes, despues);
    }

    // ---------------------------------------------------------------- Seguir al desgaste

    void ActualizarSegunDesgaste()
    {
        if (vertices == null) return;

        if (Desgaste.EsEsferaPerfecta)
        {
            mallaAtrasada = false;
            if (!usaEsferaCompartida) PasarAEsferaCompartida();
        }
        else if (mallaAtrasada && Time.time >= proximoPulido)
        {
            proximoPulido = Time.time + IntervaloPulido;
            mallaAtrasada = false;
            PulirHasta(Desgaste.Desgaste);
        }
    }

    // Encoge todo el "exceso" en la misma proporción hasta que la malla mide 'objetivo'. Una sola pasada:
    // sirve para armas que desgastan muchas piedras a la vez.
    void PulirHasta(float objetivo)
    {
        float exceso = 0f;
        foreach (Vector3 v in vertices) exceso += Mathf.Abs(v.magnitude - radioObjetivoMinimo);
        float excesoFinal = (1f - Mathf.Clamp01(objetivo)) * excesoOriginal;
        if (exceso <= 0.00001f || excesoFinal >= exceso) return;

        float queda = excesoFinal / exceso;
        for (int i = 0; i < vertices.Length; i++)
        {
            float m = vertices[i].magnitude;
            if (m < 0.00001f) continue;
            vertices[i] = vertices[i] / m * (radioObjetivoMinimo + (m - radioObjetivoMinimo) * queda);
        }
        ActualizarMalla();
    }

    void PasarAEsferaCompartida()
    {
        for (int i = 0; i < vertices.Length; i++)
        {
            float m = vertices[i].magnitude;
            if (m > 0.00001f) vertices[i] = vertices[i] / m * radioObjetivoMinimo;
        }

        if (esferaCompartida == null)
        {
            // La primera piedra perfecta deja su malla para las demás.
            ActualizarMalla();
            esferaCompartida = malla;
            esferaCompartida.name = "EsferaPerfectaCompartida";
            Mesh reducida = MallaColliderReducida();
            colliderEsfera = reducida == malla ? malla : Instantiate(reducida);
        }
        else if (!MismaEsfera())
        {
            // Piedra con otra malla base u otro radio: se queda con la suya.
            ActualizarMalla();
            usaEsferaCompartida = true;
            return;
        }
        else if (mallaClonada)
        {
            Destroy(malla);
        }

        malla = esferaCompartida;
        mallaClonada = false; // si vuelve a deformarse, AsegurarMallaPropia hace una copia
        filtroMalla.sharedMesh = esferaCompartida;
        usaEsferaCompartida = true;

        colliderPendiente = false;
        if (colliderMalla != null)
        {
            colliderMalla.sharedMesh = colliderEsfera;
            colliderMalla.convex = true;
        }
        if (mallaCollider != null)
        {
            Destroy(mallaCollider);
            mallaCollider = null;
            indicesCollider = null;
        }
    }

    bool MismaEsfera()
    {
        return esferaCompartida.vertexCount == vertices.Length
            && Mathf.Abs(esferaCompartida.bounds.extents.x - radioObjetivoMinimo) < radioObjetivoMinimo * 0.05f;
    }

    // Quita de la malla el "exceso" justo para que mida 'objetivo'. Lo que salta sale sobre todo del lado golpeado
    // y de las esquinas que más sobresalen, con bordes irregulares (como si se rompiera un trozo de roca).
    // Todo depende de la posición del vértice: los vértices repetidos de la malla low-poly se mueven igual.
    void EsculpirHasta(float objetivo, Vector3 ladoLocal)
    {
        if (vertices == null || excesoOriginal <= 0.00001f) return;
        int n = vertices.Length;
        if (excesos == null || excesos.Length != n) { excesos = new float[n]; pesos = new float[n]; }

        float excesoTotal = 0f, excesoMaximo = 0f;
        for (int i = 0; i < n; i++)
        {
            float e = Mathf.Abs(vertices[i].magnitude - radioObjetivoMinimo);
            excesos[i] = e;
            excesoTotal += e;
            if (e > excesoMaximo) excesoMaximo = e;
        }

        float quitar = excesoTotal - (1f - Mathf.Clamp01(objetivo)) * excesoOriginal;
        if (quitar <= 0.000001f) return;

        // Última patada: esfera perfecta.
        if (objetivo >= 0.9999f || quitar >= excesoTotal - 0.000001f)
        {
            for (int i = 0; i < n; i++)
            {
                float m = vertices[i].magnitude;
                if (m > 0.00001f) vertices[i] = vertices[i] / m * radioObjetivoMinimo;
            }
            return;
        }

        PerfilDesgaste p = Desgaste.Perfil;
        for (int i = 0; i < n; i++)
        {
            if (excesos[i] <= 0f) { pesos[i] = 0f; continue; }
            Vector3 v = vertices[i];
            float m = v.magnitude;
            Vector3 dir = m > 0.00001f ? v / m : Vector3.up;

            float frente = Mathf.Max(0f, Vector3.Dot(dir, ladoLocal));
            float local = Mathf.Pow(frente, p.concentracionGolpe);
            float saliente = excesoMaximo > 0f ? excesos[i] / excesoMaximo : 0f;
            float irregular = Mathf.Lerp(1f, 0.25f + 1.5f * RuidoTrozos(v * p.escalaTrozos), p.irregularidadTrozos);

            pesos[i] = Mathf.Max(0.0001f, (p.repartoGlobal + local) * Mathf.Pow(0.2f + saliente, p.prioridadSalientes) * irregular);
        }

        // Cada vértice pierde min(exceso, k · peso): se busca el k que quita justo lo que toca.
        float bajo = 0f, alto = 1f;
        for (int i = 0; i < 60 && SumaQuitada(alto, n) < quitar; i++) alto *= 2f;
        for (int i = 0; i < 40; i++)
        {
            float medio = (bajo + alto) * 0.5f;
            if (SumaQuitada(medio, n) < quitar) bajo = medio; else alto = medio;
        }

        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Min(excesos[i], alto * pesos[i]);
            if (a <= 0f) continue;
            float m = vertices[i].magnitude;
            if (m < 0.00001f) continue;
            float nueva = m > radioObjetivoMinimo ? m - a : m + a;
            vertices[i] = vertices[i] / m * nueva;
        }
    }

    float SumaQuitada(float k, int n)
    {
        float suma = 0f;
        for (int i = 0; i < n; i++) suma += Mathf.Min(excesos[i], k * pesos[i]);
        return suma;
    }

    // Ruido 0..1 fijo para cada posición (y distinto en cada piedra).
    float RuidoTrozos(Vector3 p)
    {
        p += semillaTrozos;
        float r = (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y, p.z) + Mathf.PerlinNoise(p.z, p.x)) / 3f;
        return Mathf.Clamp01((r - 0.3f) / 0.4f);
    }

    void IniciarAnimacion(Vector3[] desde, Vector3 eje)
    {
        PerfilDesgaste p = Desgaste.Perfil;
        if (p.duracionAnimacion <= 0f || !isActiveAndEnabled)
        {
            ActualizarMalla();
            return;
        }

        verticesDesde = desde;
        if (verticesVisibles == null || verticesVisibles.Length != vertices.Length) verticesVisibles = new Vector3[vertices.Length];
        ejeAnimacion = eje.sqrMagnitude > 0.0001f ? eje.normalized : Vector3.forward;
        duracionAnimacion = p.duracionAnimacion;
        aplastamientoAnimacion = p.aplastamiento;
        inicioAnimacion = Time.time;
        animando = true;
        AsegurarMallaPropia();
        AvanzarAnimacion();
    }

    void AvanzarAnimacion()
    {
        float t = (Time.time - inicioAnimacion) / Mathf.Max(0.001f, duracionAnimacion);
        if (t >= 1f || verticesDesde == null || verticesDesde.Length != vertices.Length)
        {
            ActualizarMalla(); // deja la forma final y apaga la animación
            return;
        }

        // Llega rápido a la forma nueva (ease-out) y se aplasta un instante en la dirección de la patada.
        float e = 1f - (1f - t) * (1f - t) * (1f - t);
        float aplastar = aplastamientoAnimacion * Mathf.Sin(t * Mathf.PI) * (1f - t);
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = Vector3.LerpUnclamped(verticesDesde[i], vertices[i], e);
            float a = Vector3.Dot(v, ejeAnimacion);
            Vector3 lateral = v - ejeAnimacion * a;
            verticesVisibles[i] = ejeAnimacion * (a * (1f - aplastar)) + lateral * (1f + aplastar * 0.5f);
        }

        malla.vertices = verticesVisibles;
        malla.RecalculateNormals();
        malla.RecalculateBounds();
    }

    void OnDisable()
    {
        // Si la desactivan a media animación (p. ej. la coge un bot), se queda con la forma final.
        if (animando) ActualizarMalla();
    }

    // Desgaste (0-1) medido sobre la malla: cuánto del "exceso" con el que nació ya se ha quitado.
    float CalcularDesgasteMalla()
    {
        if (vertices == null || vertices.Length == 0 || excesoOriginal <= 0.00001f) return Desgaste.Desgaste;

        float exceso = 0f;
        foreach (Vector3 v in vertices) exceso += Mathf.Abs(v.magnitude - radioObjetivoMinimo);
        return Mathf.Clamp01(1f - exceso / excesoOriginal);
    }

    // Pasa el desgaste de la malla a DesgastePiedra (fragmentos, esfera perfecta, guardado).
    // Sin notificar (al nacer o al cargar) se fija como punto de partida sin soltar fragmentos.
    void SincronizarDesgaste(bool notificar)
    {
        DesgastePiedra estado = Desgaste;
        float desgasteMalla = CalcularDesgasteMalla();
        if (desgasteMalla > 0.99999f) desgasteMalla = 1f;
        if (desgasteMalla <= estado.Desgaste + 0.0005f) return; // margen: redondeos al rehacer la forma al cargar

        if (notificar)
        {
            estado.AnadirDesgaste(desgasteMalla - estado.Desgaste);
            mallaAtrasada = false; // la malla ya iba por delante
        }
        else
        {
            sincronizandoDesgaste = true;
            estado.Restaurar(desgasteMalla, estado.EsferaPerfectaAlcanzada);
            sincronizandoDesgaste = false;
        }
    }

    // Al cargar partida (o si nace con desgaste) solo se conoce el porcentaje: se pule la piedra de manera uniforme
    // para que la malla mida justo ese desgaste.
    void AplicarDesgasteVisual(float desgaste)
    {
        if (verticesOriginales == null || vertices == null) return;

        float d = Mathf.Clamp01(desgaste);
        bool mallaModificada = false;
        for (int i = 0; i < verticesOriginales.Length; i++)
        {
            Vector3 original = verticesOriginales[i];
            float radioOriginal = original.magnitude;
            if (radioOriginal < 0.00001f) continue;
            Vector3 nuevo = original * (Mathf.Lerp(radioOriginal, radioObjetivoMinimo, d) / radioOriginal);
            if (vertices[i] != nuevo)
            {
                vertices[i] = nuevo;
                mallaModificada = true;
            }
        }

        if (mallaModificada) ActualizarMalla();
    }

    // La malla visible se actualiza al instante; el MeshCollider convexo (caro de reconstruir) como mucho
    // cada intervaloActualizacionCollider segundos.
    void ActualizarMalla()
    {
        animando = false;
        usaEsferaCompartida = false;
        AsegurarMallaPropia();

        malla.vertices = vertices;
        malla.RecalculateNormals();
        malla.RecalculateBounds();
        filtroMalla.sharedMesh = malla;

        colliderPendiente = true;
    }

    // Las piedras comparten la malla del generador: antes de tocarla se hace una copia propia.
    void AsegurarMallaPropia()
    {
        if (filtroMalla == null) filtroMalla = GetComponent<MeshFilter>();
        if (mallaClonada) return;
        malla = Instantiate(filtroMalla.sharedMesh);
        filtroMalla.sharedMesh = malla;
        mallaClonada = true;
    }

    void AplicarCollider()
    {
        colliderPendiente = false;
        proximaActualizacionCollider = Time.time + intervaloActualizacionCollider;

        if (colliderMalla == null) return;
        colliderMalla.sharedMesh = MallaColliderReducida();
        colliderMalla.convex = true;
    }

    // Malla solo para el collider: los mismos vértices deformados, pero un subconjunto repartido por la superficie.
    // El casco convexo solo usa los vértices; los triángulos son de relleno para que la malla sea válida.
    Mesh MallaColliderReducida()
    {
        if (vertices == null || vertices.Length <= verticesMaximosCollider) return malla;

        if (indicesCollider == null)
        {
            indicesCollider = ElegirVerticesCollider();
            if (indicesCollider.Length < 4) return malla;

            puntosCollider = new Vector3[indicesCollider.Length];
            mallaCollider = new Mesh { name = malla.name + "_Collider" };
            mallaCollider.vertices = puntosCollider;
            int[] triangulos = new int[(puntosCollider.Length - 2) * 3];
            for (int i = 0; i < puntosCollider.Length - 2; i++)
            {
                triangulos[i * 3] = i;
                triangulos[i * 3 + 1] = i + 1;
                triangulos[i * 3 + 2] = i + 2;
            }
            mallaCollider.triangles = triangulos;
        }

        for (int i = 0; i < indicesCollider.Length; i++) puntosCollider[i] = vertices[indicesCollider[i]];
        mallaCollider.vertices = puntosCollider;
        mallaCollider.RecalculateBounds();
        return mallaCollider;
    }

    // Vértices únicos (las costuras de la malla repiten posiciones) tomados cada cierto paso hasta el máximo.
    int[] ElegirVerticesCollider()
    {
        var unicos = new System.Collections.Generic.List<int>();
        var vistos = new System.Collections.Generic.HashSet<Vector3>();
        for (int i = 0; i < vertices.Length; i++)
            if (vistos.Add(vertices[i])) unicos.Add(i);

        int maximo = Mathf.Max(4, verticesMaximosCollider);
        if (unicos.Count <= maximo) return unicos.ToArray();

        int[] elegidos = new int[maximo];
        float paso = (float)unicos.Count / maximo;
        for (int i = 0; i < maximo; i++) elegidos[i] = unicos[Mathf.Min(unicos.Count - 1, Mathf.FloorToInt(i * paso))];
        return elegidos;
    }

    public float ObtenerPorcentajeDesgasteHaciaEsfera()
    {
        return Desgaste.Desgaste * 100f;
    }

    void OnDestroy()
    {
        if (desgastePiedra != null)
        {
            desgastePiedra.OnDesgasteRestaurado -= AlRestaurarDesgaste;
            desgastePiedra.OnDesgasteCambiado -= AlCambiarDesgaste;
        }
        if (mallaClonada && malla != null) Destroy(malla); // la copia propia no se borra sola
        if (mallaCollider != null) Destroy(mallaCollider);

        if (GestorAudioPiedras.Instancia != null)
        {
            GestorAudioPiedras.Instancia.DetenerDeslizamiento(this);
        }
    }
}