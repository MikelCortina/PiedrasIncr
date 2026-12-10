using System;
using UnityEngine;

[DisallowMultipleComponent]
public class DesgastePiedra : MonoBehaviour
{
    [Header("Estado (0 = piedra nueva, 1 = esfera perfecta)")]
    [SerializeField, Range(0f, 1f)] private float desgaste;
    [SerializeField] private bool esferaPerfectaAlcanzada;

    [Header("Origen del desgaste")]
    [Tooltip("Si está activo, el desgaste lo marca la forma real de la malla (DeformacionPiedra: golpes y arrastre en el punto de contacto) " +
             "y aquí no se suma desgaste por metros, patadas ni torbellino.")]
    public bool controladoPorMalla;

    [Header("Desgaste por distancia")]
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

    public float Desgaste { get { return desgaste; } }
    /// <summary>Desgaste a partir del cual la piedra ya cuenta como esfera perfecta (0,9 = 90 %). Sigue desgastándose hasta el 100 %.</summary>
    public const float UmbralEsferaPerfecta = 0.9f;

    public bool EsEsferaPerfecta { get { return desgaste >= UmbralEsferaPerfecta - 0.0001f; } }
    public bool EsferaPerfectaAlcanzada { get { return esferaPerfectaAlcanzada; } }
    public float MetrosContados { get; private set; }

    /// <summary>Multiplicador del desgaste por golpes y rodando (racha de patadas x2-x4, pulso de aire 0,5). Lo pone RachaPiedra.</summary>
    public float MultiplicadorRacha { get; set; } = 1f;

    // Mejoras de patada (botas y objetivos): durante unos segundos tras una patada, los golpes desgastan algo más.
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEventos()
    {
        OnAlgunaEsferaPerfecta = null;
        OnAlgunDesgasteCambiado = null;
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
        if (desgaste > 0.99999f) desgaste = 1f;
        Notificar(antes);
    }

    public void AplicarGolpePatada()
    {
        if (midiendoPatada) TerminarMedicionPatada();
        midiendoPatada = true;
        metrosPatada = 0f;
        tiempoQuieta = 0f;
        desgasteInicioPatada = desgaste;
        if (!controladoPorMalla) AnadirDesgaste(ProveedorEconomia.Actual.golpePatada * MultiplicadorGolpes);
    }

    private void TerminarMedicionPatada()
    {
        midiendoPatada = false;
        PatadasMedidas++;
        metrosTotalesPatadas += metrosPatada;
        desgasteTotalPatadas += desgaste - desgasteInicioPatada;
        if (Debug.isDebugBuild && PatadasMedidas % 10 == 0)
        {
            LogJuego.Info("DesgastePiedra: " + PatadasMedidas + " patadas medidas · media " + MediaMetrosPorPatada.ToString("0.0") + " m rodando · " + (MediaDesgastePorPatada * 100f).ToString("0.00") + " % de desgaste por patada (Excel: 20 m · 2,5 %).");
        }
    }

    public void AplicarTorbellino(float deltaTime)
    {
        enTorbellinoHasta = Time.fixedTime + Mathf.Max(margenContacto, Time.fixedDeltaTime * 2f);
        if (!controladoPorMalla) AnadirDesgaste(ProveedorEconomia.Actual.desgasteTorbellinoPorSegundo * deltaTime);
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

        if (desgaste >= 1f) return;
        if (Time.fixedTime <= enTorbellinoHasta) return;
        if (Time.fixedTime - ultimoContacto > margenContacto) return;
        if (metros > maximoMetrosPorPaso) return;
        if (rb.linearVelocity.magnitude < velocidadMinimaRodando) return;

        MetrosContados += metros;
        if (midiendoPatada) metrosPatada += metros;
        if (!controladoPorMalla) AnadirDesgaste(ProveedorEconomia.Actual.desgastePorMetro * metros * MultiplicadorGolpes);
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
