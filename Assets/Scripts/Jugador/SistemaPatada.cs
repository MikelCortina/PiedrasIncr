
using UnityEngine;
using System.Collections.Generic;
using PiedrasIncr.Audio;

[RequireComponent(typeof(AudioSource))]
public class SistemaPatada : MonoBehaviour
{
    [Header("Ajustes de la Patada")]
    public float fuerzaPatada = 10f;
    public int maxPiedrasPorPatada = 3;

    [Header("Limites de Elevación")]
    public float anguloFielMaximo = 30f;
    public float anguloElevacionMaximo = 45f;

    [Header("Detección de Golpe")]
    public float radioGolpe = 1.5f;
    public Transform puntoGolpe;
    public LayerMask capaPiedra;
    public float anguloVisionMaximo = 60f;

    [Header("Sonidos")]
    public AudioClip sonidoPatada;
    [Range(0f, 1f)] public float volumenPatada = 1f;

    [Header("Efectos Visuales")]
    public ParticleSystem particulasPatada;

    [Header("Racha de patadas")]
    [Tooltip("Patear una piedra que aún no se ha parado sube su racha (x2, x3, x4) y multiplica su desgaste. " +
             "Las reglas están en RachaPiedra (se añade sola a cada piedra).")]
    public bool usarRacha = true;

    private AudioSource audioSource;
    private AgarreLanzamiento scriptAgarre;
    private GestorEquipamiento gestorEquipamiento;
    private RecolectorMagnetico recolectorMagnetico;

    private struct CandidataArana
    {
        public AranaPateable arana;
        public float distanciaCuadrada;
        public Vector3 puntoImpacto;
    }

    /// <summary>Se lanza cada vez que una patada golpea una piedra (tutorial, logros...).</summary>
    public static event System.Action<Rigidbody> OnPiedraPateada;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEventos() { OnPiedraPateada = null; }

    private MovimientoPersonaje movimiento; // botas: más fuerza de patada por nivel

    private void Start()
    {
        audioSource = GetComponent<AudioSource>();
        scriptAgarre = FindAnyObjectByType<AgarreLanzamiento>();
        gestorEquipamiento = FindAnyObjectByType<GestorEquipamiento>();
        movimiento = GetComponentInParent<MovimientoPersonaje>();
        if (movimiento == null)
            movimiento = FindAnyObjectByType<MovimientoPersonaje>();
        recolectorMagnetico = GetComponentInParent<RecolectorMagnetico>();
        if (recolectorMagnetico == null)
            recolectorMagnetico = FindAnyObjectByType<RecolectorMagnetico>();
    }

    private void Update()
    {
        if (gestorEquipamiento != null && !gestorEquipamiento.PuedeUsarManos())
            return;

        if (scriptAgarre != null && scriptAgarre.EstaSosteniendoPiedra())
            return;

        if (Input.GetMouseButtonDown(0))
        {
            if (recolectorMagnetico != null &&
                recolectorMagnetico.IntentarRecogerMonedaConClick())
                return;

            DarPatada();
        }
        else if (!JuegoFinal.Activo && Input.GetKeyDown(KeyCode.Space)) // en el juego final, Espacio es solo saltar
        {
            DarPatada();
        }
    }

    [Tooltip("Tiempo mínimo entre patadas (segundos): que spamear la patada contra una pared no sea lo mejor.")]
    [Min(0f)] public float cooldownPatada = 0.09f;
    [Tooltip("Segundos después de una patada en los que los golpes de esa piedra desgastan más (botas y objetivos).")]
    [Min(0f)] public float segundosDesgasteExtra = 3f;
    private float siguientePatada;

    private void DarPatada()
    {
        if (Time.time < siguientePatada) return;
        siguientePatada = Time.time + cooldownPatada;

        Camera camara = Camera.main;
        if (puntoGolpe == null || camara == null)
            return;

        Transform camaraTrans = camara.transform;
        Vector3 forwardCamaraPlano = new Vector3(
            camaraTrans.forward.x,
            0f,
            camaraTrans.forward.z
        ).normalized;

        List<Collider> listaPiedras = PiedrasAlAlcance(camaraTrans, forwardCamaraPlano);
        DarPatadaA(listaPiedras, camaraTrans, forwardCamaraPlano);
    }

    /// <summary>
    /// Piedras que golpearía una patada ahora mismo (como mucho 'maxPiedrasPorPatada', solo las que tienen Rigidbody).
    /// No cambia nada: la usa el aura de las piedras alcanzables.
    /// </summary>
    public List<Rigidbody> PiedrasPateablesAhora()
    {
        List<Rigidbody> resultado = new List<Rigidbody>();
        Camera camara = Camera.main;
        if (puntoGolpe == null || camara == null) return resultado;

        Transform camaraTrans = camara.transform;
        Vector3 forwardCamaraPlano = new Vector3(camaraTrans.forward.x, 0f, camaraTrans.forward.z).normalized;
        List<Collider> lista = PiedrasAlAlcance(camaraTrans, forwardCamaraPlano);
        int cantidad = Mathf.Min(lista.Count, maxPiedrasPorPatada);
        for (int i = 0; i < cantidad; i++)
        {
            Rigidbody rb = lista[i].attachedRigidbody != null ? lista[i].attachedRigidbody : lista[i].GetComponent<Rigidbody>();
            if (rb != null && !resultado.Contains(rb)) resultado.Add(rb);
        }
        return resultado;
    }

    // Piedras dentro de la esfera de golpe y delante de la cámara, de la más cercana a la más lejana.
    private List<Collider> PiedrasAlAlcance(Transform camaraTrans, Vector3 forwardCamaraPlano)
    {
        Collider[] objetosGolpeados = Physics.OverlapSphere(
            puntoGolpe.position,
            radioGolpe,
            capaPiedra
        );

        List<Collider> listaPiedras = new List<Collider>();

        foreach (Collider col in objetosGolpeados)
        {
            if (col.GetComponentInParent<AranaPateable>() != null)
                continue;

            RescateVacioPiedra rescate =
                col.GetComponentInParent<RescateVacioPiedra>();

            if (rescate == null && col.attachedRigidbody != null)
                rescate = col.attachedRigidbody.GetComponent<RescateVacioPiedra>();

            if (rescate != null && rescate.ProtegidaContraGolpes)
                continue;

            if (col.GetComponentInParent<Moneda>() != null)
                continue;

            if (EstaEnAnguloDeGolpe(col.bounds.center, camaraTrans, forwardCamaraPlano))
                listaPiedras.Add(col);
        }

        listaPiedras.Sort((a, b) =>
            Vector3.Distance(puntoGolpe.position, a.transform.position)
            .CompareTo(Vector3.Distance(puntoGolpe.position, b.transform.position)));

        return listaPiedras;
    }

    private void DarPatadaA(List<Collider> listaPiedras, Transform camaraTrans, Vector3 forwardCamaraPlano)
    {
        float distanciaPiedraCuadrada = float.PositiveInfinity;

        foreach (Collider col in listaPiedras)
        {
            if (col.attachedRigidbody == null && col.GetComponent<Rigidbody>() == null)
                continue;

            distanciaPiedraCuadrada =
                (col.transform.position - puntoGolpe.position).sqrMagnitude;
            break;
        }

        Collider[] colisionadoresAranas = Physics.OverlapSphere(
            puntoGolpe.position,
            radioGolpe,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        Dictionary<AranaPateable, CandidataArana> candidatasUnicas =
            new Dictionary<AranaPateable, CandidataArana>();

        foreach (Collider col in colisionadoresAranas)
        {
            AranaPateable arana = col.GetComponentInParent<AranaPateable>();

            if (arana == null || !arana.isActiveAndEnabled)
                continue;

            if (!EstaEnAnguloDeGolpe(col.bounds.center, camaraTrans, forwardCamaraPlano))
                continue;

            float distanciaCuadrada =
                (col.transform.position - puntoGolpe.position).sqrMagnitude;

            if (!candidatasUnicas.TryGetValue(arana, out CandidataArana anterior) ||
                distanciaCuadrada < anterior.distanciaCuadrada)
            {
                candidatasUnicas[arana] = new CandidataArana
                {
                    arana = arana,
                    distanciaCuadrada = distanciaCuadrada,
                    puntoImpacto = col.bounds.center
                };
            }
        }

        List<CandidataArana> candidatasOrdenadas =
            new List<CandidataArana>(candidatasUnicas.Values);

        candidatasOrdenadas.Sort((a, b) =>
            a.distanciaCuadrada.CompareTo(b.distanciaCuadrada));

        foreach (CandidataArana candidata in candidatasOrdenadas)
        {
            if (candidata.distanciaCuadrada > distanciaPiedraCuadrada)
                break;

            if (candidata.arana.IntentarPatear(forwardCamaraPlano))
            {
                ReproducirEfectosPatada(candidata.puntoImpacto);
                return;
            }
        }

        if (listaPiedras.Count == 0)
            return;

        PatearPiedras(listaPiedras, camaraTrans);
    }

    private bool EstaEnAnguloDeGolpe(
        Vector3 punto,
        Transform camaraTrans,
        Vector3 forwardCamaraPlano)
    {
        Vector3 direccion = punto - camaraTrans.position;
        direccion.y = 0f;

        if (direccion.sqrMagnitude <= 0.001f)
            return true;

        direccion.Normalize();
        float angulo = Vector3.Angle(forwardCamaraPlano, direccion);
        return angulo <= anguloVisionMaximo;
    }

    private void PatearPiedras(List<Collider> listaPiedras, Transform camaraTrans)
    {
        int cantidadAGolpear = Mathf.Min(listaPiedras.Count, maxPiedrasPorPatada);
        bool golpeReal = false;

        for (int i = 0; i < cantidadAGolpear; i++)
        {
            Collider colision = listaPiedras[i];
            Rigidbody rbPiedra = colision.attachedRigidbody;
            if (rbPiedra == null)
                rbPiedra = colision.GetComponent<Rigidbody>();
            if (rbPiedra == null)
                continue;

            DeformacionPiedra scriptPiedra = rbPiedra.GetComponent<DeformacionPiedra>();
            if (scriptPiedra != null)
                scriptPiedra.Despertar();

            // Racha: patadas seguidas sin que la piedra se pare multiplican su desgaste (x2, x3, x4).
            if (usarRacha && RachaPiedra.Activada)
                RachaPiedra.De(rbPiedra).RegistrarPatada();

            if (scriptPiedra != null)
            {
                // Multiplicadores antiguos (solo cuentan si el perfil permite desgastar rodando). Lo que hace que
                // hagan falta menos patadas es PerfilDesgaste.PatadasMenosGlobal: lo ponen las botas (MovimientoPersonaje).
                scriptPiedra.Desgaste.MarcarPatadaJugador(
                    ObjetivosDemo.MultiplicadorDesgastePatada * (movimiento != null ? movimiento.MultiplicadorDesgastePatadaBotas : 1f),
                    segundosDesgasteExtra);
            }

            Vector3 dirCamara = camaraTrans.forward;
            float anguloCamara = Mathf.Asin(Mathf.Clamp(dirCamara.y, -1f, 1f)) * Mathf.Rad2Deg;
            float anguloPatada = anguloCamara;

            if (anguloCamara > anguloFielMaximo)
            {
                float rangoCamaraRestante = 90f - anguloFielMaximo;
                if (rangoCamaraRestante <= 0.001f)
                    rangoCamaraRestante = 0.001f;
                float rangoPatadaRestante = anguloElevacionMaximo - anguloFielMaximo;
                float t = Mathf.Clamp01((anguloCamara - anguloFielMaximo) / rangoCamaraRestante);
                float suavizado = Mathf.Sin(t * Mathf.PI / 2f);
                anguloPatada = anguloFielMaximo + (rangoPatadaRestante * suavizado);
            }

            Vector3 dirPlano = new Vector3(dirCamara.x, 0, dirCamara.z).normalized;
            if (dirPlano.sqrMagnitude < 0.001f)
                dirPlano = camaraTrans.up;

            Vector3 direccionFinal =
                dirPlano * Mathf.Cos(anguloPatada * Mathf.Deg2Rad) +
                Vector3.up * Mathf.Sin(anguloPatada * Mathf.Deg2Rad);

            // Desgaste: cada patada cuenta (6 = 100 % por defecto) y salta un trozo del lado golpeado.
            if (scriptPiedra != null)
                scriptPiedra.RecibirPatada(direccionFinal, puntoGolpe.position);
            else
            {
                DesgastePiedra desgasteSuelto = rbPiedra.GetComponent<DesgastePiedra>();
                if (desgasteSuelto != null) desgasteSuelto.AplicarGolpePatada();
            }

            rbPiedra.AddForce(direccionFinal * fuerzaPatada, ForceMode.Impulse);
            OnPiedraPateada?.Invoke(rbPiedra);
            rbPiedra.AddTorque(new Vector3(
                Random.Range(-5f, 5f),
                Random.Range(-5f, 5f),
                Random.Range(-5f, 5f)
            ), ForceMode.Impulse);

            if (!golpeReal && particulasPatada != null)
            {
                particulasPatada.transform.position = rbPiedra.transform.position;
                particulasPatada.Play();
            }

            golpeReal = true;
        }

        if (golpeReal)
            AudioManager.Play(Sonidos.Patada, transform.position);
    }

    private void ReproducirEfectosPatada(Vector3 puntoImpacto)
    {
        if (particulasPatada != null)
        {
            particulasPatada.transform.position = puntoImpacto;
            particulasPatada.Play();
        }

        AudioManager.Play(Sonidos.Patada, puntoImpacto);
    }

    private void OnDrawGizmosSelected()
    {
        if (puntoGolpe == null)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(puntoGolpe.position, radioGolpe);

        if (Camera.main == null)
            return;

        Vector3 origen = puntoGolpe.position;
        Vector3 forward = Camera.main.transform.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 limiteDerecho = Quaternion.Euler(0, anguloVisionMaximo, 0) * forward;
        Vector3 limiteIzquierdo = Quaternion.Euler(0, -anguloVisionMaximo, 0) * forward;

        Gizmos.color = new Color(0f, 0.5f, 1f, 0.5f);
        Gizmos.DrawRay(origen, limiteDerecho * radioGolpe);
        Gizmos.DrawRay(origen, limiteIzquierdo * radioGolpe);
        Gizmos.DrawRay(origen, forward * radioGolpe);
    }
}
