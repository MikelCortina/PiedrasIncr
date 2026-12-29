using System;
using UnityEngine;

[DisallowMultipleComponent]
public class DesgastePiedra : MonoBehaviour
{
    [Header("Estado (0 = piedra nueva, 1 = esfera perfecta)")]
    [SerializeField, Range(0f, 1f)] private float desgaste;
    [SerializeField] private bool esferaPerfectaAlcanzada;

    [Header("Cómo se desgasta")]
    [Tooltip("Reglas de desgaste de este objeto (patadas necesarias, curva, otras fuentes). " +
             "Vacío = el de la piedra (Resources/PerfilDesgastePiedra o los valores por defecto: 6 patadas).")]
    [SerializeField] private PerfilDesgaste perfil;

    [Header("Origen del desgaste")]
    [Tooltip("Lo activa DeformacionPiedra: la malla se esculpe para seguir este desgaste (patadas) y las máquinas pulen la malla.")]
    public bool controladoPorMalla;

    [Header("Desgaste por distancia (solo si el perfil lo permite)")]
    [Tooltip("Por debajo de esta velocidad la piedra no cuenta como rodando o arrastrada.")]
    [Min(0f)] public float velocidadMinimaRodando = 0.3f;
    [Tooltip("Segundos que se sigue considerando 'en contacto' tras el último contacto con suelo o cinta.")]
    [Min(0f)] public float margenContacto = 0.1f;
    [Tooltip("Saltos mayores en un solo paso de física se ignoran (teletransportes, rescates).")]
    [Min(0.1f)] public float maximoMetrosPorPaso = 3f;

    public event Action<float, float> OnDesgasteCambiado;
    public event Action OnEsferaPerfecta;
    public event Action<float> OnDesgasteRestaurado;

    public static event Action<DesgastePiedra> OnAlgunaEsferaPerfecta;
    public static event Action<DesgastePiedra, float, float> OnAlgunDesgasteCambiado;
    /// <summary>Una patada ha contado en una piedra: (piedra, desgaste antes, desgaste después).</summary>
    public static event Action<DesgastePiedra, float, float> OnPatadaContada;

    public float Desgaste { get { return desgaste; } }
    /// <summary>Desgaste a partir del cual la piedra es una esfera perfecta: el 100 %, el único que acepta el agujero.</summary>
    public const float UmbralEsferaPerfecta = 1f;

    public bool EsEsferaPerfecta { get { return desgaste >= UmbralEsferaPerfecta - 0.0001f; } }
    public bool EsferaPerfectaAlcanzada { get { return esferaPerfectaAlcanzada; } }
    public float MetrosContados { get; private set; }

    public PerfilDesgaste Perfil
    {
        get { return perfil != null ? perfil : PerfilDesgaste.PiedraPorDefecto; }
        set { perfil = value; }
    }

    /// <summary>Patadas que han contado en esta piedra (desde que nació o se cargó).</summary>
    public int PatadasRecibidas { get; private set; }
    /// <summary>Patadas que necesita esta piedra para llegar al 100 %.</summary>
    public int PatadasNecesarias => Perfil.PatadasNecesarias;
    /// <summary>Patadas equivalentes a su desgaste actual (con fracción si una máquina la ha pulido).</summary>
    public float PatadasEquivalentes => Perfil.PatadasEquivalentes(desgaste);

    /// <summary>Multiplicador de la racha (x2-x4) y del pulso de aire. Lo pone RachaPiedra.
    /// Con el desgaste por patadas ya no cambia cuánto desgasta una patada (solo se usa si el perfil permite rodar).</summary>
    public float MultiplicadorRacha { get; set; } = 1f;

    // Mejoras de patada (botas y objetivos). Con el desgaste por patadas se guardan pero no cambian cuánto
    // desgasta una patada: el sitio para mejorarlo es PerfilDesgaste.PatadasMenosGlobal.
    private float multiplicadorPatadaJugador = 1f;
    private float finPatadaJugador;

    public void MarcarPatadaJugador(float multiplicador, float segundos)
    {
        multiplicadorPatadaJugador = Mathf.Max(1f, multiplicador);
        finPatadaJugador = Time.time + segundos;
    }

    /// <summary>Racha × mejoras de patada (estas solo justo después de patearla).</summary>
    public float MultiplicadorGolpes => MultiplicadorRacha * (Time.time < finPatadaJugador ? multiplicadorPatadaJugador : 1f);
    /// <summary>La piedra está dentro de un torbellino ahora mismo.</summary>
    public bool EnTorbellino { get { return Time.fixedTime <= enTorbellinoHasta; } }

    public static int PatadasMedidas { get; private set; }
    public static float MediaMetrosPorPatada { get { return PatadasMedidas > 0 ? metrosTotalesPatadas / PatadasMedidas : 0f; } }
    public static float MediaDesgastePorPatada { get { return PatadasMedidas > 0 ? desgasteTotalPatadas / PatadasMedidas : 0f; } }
    private static float metrosTotalesPatadas;
    private static float desgasteTotalPatadas;

    private Rigidbody rb;
    private Vector3 posicionAnterior;
    private bool tienePosicionAnterior;
    private float ultimoContacto = -999f;
    private float enTorbellinoHasta = -999f;
    private bool midiendoPatada;
    private float metrosPatada;
    private float desgasteInicioPatada;
    private float tiempoQuieta;
    private float ultimaPatadaContada = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEventos()
    {
        OnAlgunaEsferaPerfecta = null;
        OnAlgunDesgasteCambiado = null;
        OnPatadaContada = null;
        PatadasMedidas = 0;
        metrosTotalesPatadas = 0f;
        desgasteTotalPatadas = 0f;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        tienePosicionAnterior = false;
    }

    public void AnadirDesgaste(float cantidad)
    {
        if (cantidad <= 0f || desgaste >= 1f) return;
        float antes = desgaste;
        desgaste = Mathf.Min(1f, desgaste + cantidad);
        if (desgaste > 0.9999f) desgaste = 1f;
        Notificar(antes);
    }

    /// <summary>
    /// ÚNICA entrada para desgastar la piedra desde fuera (patada, armas, máquinas nuevas): le quita 'dureza'.
    /// Una patada sin botas quita 1. Para daño continuo, llamar cada frame con durezaPorSegundo * deltaTime.
    /// Si la piedra tiene malla deformable, DeformacionPiedra la pule sola para que coincida.
    /// Devuelve true si ha cambiado algo.
    /// </summary>
    public bool QuitarDureza(float dureza)
    {
        if (dureza <= 0f || desgaste >= 1f) return false;
        float antes = desgaste;
        AnadirDesgaste(Perfil.DesgasteTrasDureza(desgaste, dureza) - desgaste);
        return desgaste > antes;
    }

    /// <summary>¿Contaría ahora mismo una patada? (no está al 100 % y ha pasado el tiempo mínimo desde la anterior).</summary>
    public bool PuedeContarPatada()
    {
        return desgaste < 1f && Time.time - ultimaPatadaContada >= Perfil.segundosMinimosEntrePatadas;
    }

    /// <summary>
    /// Una patada del jugador: sube el desgaste a lo que marca el perfil para una patada más.
    /// Devuelve true si ha contado (la piedra no estaba al 100 % y no es una patada repetida demasiado seguida).
    /// </summary>
    public bool AplicarGolpePatada()
    {
        if (midiendoPatada) TerminarMedicionPatada();
        midiendoPatada = true;
        metrosPatada = 0f;
        tiempoQuieta = 0f;
        desgasteInicioPatada = desgaste;

        if (!PuedeContarPatada()) return false;

        ultimaPatadaContada = Time.time;
        PatadasRecibidas++;
        float antes = desgaste;
        QuitarDureza(Perfil.DurezaPorPatada);
        if (OnPatadaContada != null) OnPatadaContada(this, antes, desgaste);
        return true;
    }

    private void TerminarMedicionPatada()
    {
        midiendoPatada = false;
        PatadasMedidas++;
        metrosTotalesPatadas += metrosPatada;
        desgasteTotalPatadas += desgaste - desgasteInicioPatada;
        if (Debug.isDebugBuild && PatadasMedidas % 10 == 0)
        {
            LogJuego.Info("DesgastePiedra: " + PatadasMedidas + " patadas medidas · media " + MediaMetrosPorPatada.ToString("0.0") + " m rodando · " + (MediaDesgastePorPatada * 100f).ToString("0.00") + " % de desgaste por patada.");
        }
    }

    public void AplicarTorbellino(float deltaTime)
    {
        enTorbellinoHasta = Time.fixedTime + Mathf.Max(margenContacto, Time.fixedDeltaTime * 2f);
        if (Perfil.desgastePorTorbellino) // la malla sigue al desgaste sola (DeformacionPiedra)
            AnadirDesgaste(ProveedorEconomia.Actual.desgasteTorbellinoPorSegundo * deltaTime);
    }

    public void Restaurar(float valor, bool esferaYaPremiada)
    {
        desgaste = Mathf.Clamp01(valor);
        esferaPerfectaAlcanzada = esferaYaPremiada || EsEsferaPerfecta;
        midiendoPatada = false;
        if (OnDesgasteRestaurado != null) OnDesgasteRestaurado(desgaste);
    }

    private void Notificar(float antes)
    {
        if (Mathf.Approximately(antes, desgaste)) return;

        if (OnDesgasteCambiado != null) OnDesgasteCambiado(antes, desgaste);
        if (OnAlgunDesgasteCambiado != null) OnAlgunDesgasteCambiado(this, antes, desgaste);

        if (EsEsferaPerfecta && !esferaPerfectaAlcanzada)
        {
            esferaPerfectaAlcanzada = true;
            if (OnEsferaPerfecta != null) OnEsferaPerfecta();
            if (OnAlgunaEsferaPerfecta != null) OnAlgunaEsferaPerfecta(this);
        }
    }

    private void FixedUpdate()
    {
        if (rb == null || rb.isKinematic)
        {
            tienePosicionAnterior = false;
            if (midiendoPatada) TerminarMedicionPatada();
            return;
        }

        if (midiendoPatada)
        {
            tiempoQuieta = rb.linearVelocity.magnitude < velocidadMinimaRodando ? tiempoQuieta + Time.fixedDeltaTime : 0f;
            if (tiempoQuieta > 0.5f || Time.fixedTime <= enTorbellinoHasta) TerminarMedicionPatada();
        }

        Vector3 posicion = rb.position;
        if (!tienePosicionAnterior)
        {
            posicionAnterior = posicion;
            tienePosicionAnterior = true;
            return;
        }

        float metros = Vector3.Distance(posicion, posicionAnterior);
        posicionAnterior = posicion;

        if (Time.fixedTime <= enTorbellinoHasta) return;
        if (Time.fixedTime - ultimoContacto > margenContacto) return;
        if (metros > maximoMetrosPorPaso) return;
        if (rb.linearVelocity.magnitude < velocidadMinimaRodando) return;

        MetrosContados += metros;
        if (midiendoPatada) metrosPatada += metros;
        if (desgaste < 1f && !controladoPorMalla && Perfil.desgastePorRodar)
            AnadirDesgaste(ProveedorEconomia.Actual.desgastePorMetro * metros * MultiplicadorGolpes);
    }

    private void OnCollisionStay(Collision colision)
    {
        RegistrarContacto(colision);
    }

    private void OnCollisionEnter(Collision colision)
    {
        RegistrarContacto(colision);
    }

    private void RegistrarContacto(Collision colision)
    {
        if (colision.gameObject.CompareTag("Player")) return;
        ultimoContacto = Time.fixedTime;
    }
}
