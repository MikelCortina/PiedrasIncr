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
    // El desgaste se calcula a partir de la forma real de la malla (sistema de desgaste original:
    // cada golpe y cada arrastre erosiona la piedra justo en el punto de contacto).
    // DesgastePiedra solo guarda ese valor para la economía (fragmentos, esfera perfecta, guardado).
    private DesgastePiedra desgastePiedra;
    private Vector3[] verticesOriginales;
    private bool sincronizandoDesgaste;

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

        rb = GetComponent<Rigidbody>();
        rb.collisionDetectionMode = modoDeteccionColision;

        colliderMalla = GetComponent<MeshCollider>();
        if (colliderMalla != null) colliderMalla.convex = true;

        CalcularRadioObjetivo();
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
        if (velocidadActual >= velocidadMinimaErosionArrastre && Time.time - ultimaDeformacion >= intervaloErosionArrastre)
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

    public void PulirUniformemente(float cantidadDesgaste)
    {
        if (vertices == null) return;

        bool mallaModificada = false;

        for (int i = 0; i < vertices.Length; i++)
        {
            float distCentro = vertices[i].magnitude;

            if (distCentro > radioObjetivoMinimo)
            {
                float nuevaDist = Mathf.Max(distCentro - cantidadDesgaste, radioObjetivoMinimo);
                vertices[i] = vertices[i].normalized * nuevaDist;
                mallaModificada = true;
            }
        }

        if (mallaModificada)
        {
            ActualizarMalla();
            SincronizarDesgaste(true);
        }
    }

    // Porcentaje (0-1) de lo que le falta a la piedra para ser una esfera perfecta, medido sobre la malla.
    float CalcularDesgasteMalla()
    {
        if (vertices == null || vertices.Length == 0) return 0f;

        float sumaDistanciasActuales = 0f;
        foreach (Vector3 v in vertices)
        {
            sumaDistanciasActuales += v.magnitude;
        }
        float radioActualPromedio = sumaDistanciasActuales / vertices.Length;
        float radioMaximoInicial = radioObjetivoMinimo + (radioDeImpacto * 2f);
        return Mathf.Clamp01(Mathf.InverseLerp(radioMaximoInicial, radioObjetivoMinimo, radioActualPromedio));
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
        }
        else
        {
            sincronizandoDesgaste = true;
            estado.Restaurar(desgasteMalla, estado.EsferaPerfectaAlcanzada);
            sincronizandoDesgaste = false;
        }
    }

    void AplicarDesgasteVisual(float desgaste)
    {
        if (verticesOriginales == null || vertices == null) return;

        float d = Mathf.Clamp01(desgaste);

        // Cuánto hay que acercar cada vértice al radio final para que la malla MIDA justo 'd'
        // (CalcularDesgasteMalla). Antes se usaba 'd' directamente y, como la piedra ya nace desgastada,
        // la malla quedaba más pulida de lo guardado: cada vez que se cargaba la partida la piedra ganaba desgaste.
        float sumaGrandes = 0f, sumaPequenos = 0f;
        int grandes = 0;
        foreach (Vector3 v in verticesOriginales)
        {
            float r = v.magnitude;
            if (r > radioObjetivoMinimo) { sumaGrandes += r; grandes++; }
            else sumaPequenos += r;
        }
        float radioMaximoInicial = radioObjetivoMinimo + (radioDeImpacto * 2f);
        float radioBuscado = Mathf.Lerp(radioMaximoInicial, radioObjetivoMinimo, d);
        float recorrido = sumaGrandes - grandes * radioObjetivoMinimo;
        float t = recorrido > 0.0001f
            ? Mathf.Clamp01((sumaGrandes + sumaPequenos - verticesOriginales.Length * radioBuscado) / recorrido)
            : d;

        bool mallaModificada = false;
        for (int i = 0; i < verticesOriginales.Length; i++)
        {
            Vector3 original = verticesOriginales[i];
            float radioOriginal = original.magnitude;
            if (radioOriginal <= radioObjetivoMinimo) continue;
            Vector3 nuevo = original * (Mathf.Lerp(radioOriginal, radioObjetivoMinimo, t) / radioOriginal);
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
        if (filtroMalla == null) filtroMalla = GetComponent<MeshFilter>();

        if (!mallaClonada)
        {
            malla = Instantiate(filtroMalla.sharedMesh);
            mallaClonada = true;
        }

        malla.vertices = vertices;
        malla.RecalculateNormals();
        malla.RecalculateBounds();
        filtroMalla.sharedMesh = malla;

        colliderPendiente = true;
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
        }
        if (mallaCollider != null) Destroy(mallaCollider);

        if (GestorAudioPiedras.Instancia != null)
        {
            GestorAudioPiedras.Instancia.DetenerDeslizamiento(this);
        }
    }
}