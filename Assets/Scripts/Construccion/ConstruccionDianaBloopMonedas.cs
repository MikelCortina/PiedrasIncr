using System;
using UnityEngine;

/// <summary>
/// Construye y mejora una DianaBloop (Lanzapiedras / generador de meteoritos) disparando monedas
/// a una zona de pago. Compatible con el pago por Cartera desde un botón de tienda.
/// La moneda disparada ya se cobró al salir del arma: no se cobra otra vez.
/// Todo lo común (pago, antena, animaciones, guardado) está en ConstruccionMonedasBase.
/// </summary>
public class ConstruccionDianaBloopMonedas : ConstruccionMonedasBase
{
    [Serializable]
    public class EstadisticasNivel : NivelConstruccionMonedas
    {
        [Min(0.05f)] public float tiempoCooldown = 2.5f;
        [Range(1, 3)] public int piedrasPorActivacion = 1;
    }

    [Header("Diana")]
    public DianaBloop dianaBloop;

    [Header("Presentación al reconstruirla")]
    [Tooltip("Al terminar de reconstruirla, la cámara se aleja para enseñar la diana (para que se sepa que hay que golpearla).")]
    public bool planoAlConstruir = true;
    [Tooltip("Segundos que se queda la cámara mirando la diana.")]
    [Min(0.5f)] public float segundosPlano = 2.8f;
    public string tituloAviso = "DIANA BLOOP LISTA";
    public string detalleAviso = "GOLPEA LA DIANA PARA QUE SALGAN PIEDRAS";
    [Tooltip("El rombo de objetivo señala la diana hasta que la golpeas por primera vez.")]
    public bool senalarHastaGolpear = true;

    [Header("Estadísticas por nivel")]
    public EstadisticasNivel nivel1 = new EstadisticasNivel
    {
        tiempoCooldown = 2.5f,
        piedrasPorActivacion = 1
    };
    public EstadisticasNivel nivel2 = new EstadisticasNivel
    {
        tiempoCooldown = 2.0f,
        piedrasPorActivacion = 2
    };
    public EstadisticasNivel nivel3 = new EstadisticasNivel
    {
        tiempoCooldown = 1.5f,
        piedrasPorActivacion = 3
    };

    public const string IdEconomia = EconomiaDemo.Ids.Lanzapiedras;

    protected override string IdEconomiaConstruccion => IdEconomia;
    protected override string NombreMostrado => "DIANA BLOOP";
    protected override string NombreLog => "DianaBloop";

    protected override bool ActivarHijosAlAparecer => true;
    protected override bool CobrarAlGolpearRuinas => true;
    protected override bool ConstruirSolaSiGratis => true;
    protected override bool AvisarSiFaltaTrigger => true;

    // ---------------------------------------------------------------- Presentación

    private Transform senalada;

    protected override void AlEmpezarConstruccion()
    {
        if (planoAlConstruir) StartCoroutine(PresentarDiana());
    }

    private System.Collections.IEnumerator PresentarDiana()
    {
        // Primero que termine la animación (las ruinas se van y la diana brota), con un tope por si acaso.
        float limite = Time.time + 8f;
        yield return null;
        while (EnTransicion && Time.time < limite) yield return null;
        yield return new WaitForSeconds(0.3f);

        BuscarObjetivo();
        Transform diana = dianaBloop != null ? (dianaBloop.modeloVisual != null ? dianaBloop.modeloVisual : dianaBloop.transform) : transform;

        void AlLlegar()
        {
            if (HUDCasco.Instancia != null) HUDCasco.Aviso(tituloAviso, detalleAviso, true);
        }

        if (!SecuenciaIntro.PlanoAbierto(LimitesConjunto(diana), "Diana Bloop", segundosPlano, AlLlegar))
            AlLlegar(); // sin cámara de tutorial: al menos el aviso

        if (senalarHastaGolpear && SecuenciaIntro.ObjetivoExtra == null)
        {
            senalada = diana;
            SecuenciaIntro.SenalarObjetivo(diana);
            DianaBloop.OnActivada += AlActivarDiana;
        }
    }

    private void AlActivarDiana(DianaBloop d)
    {
        if (dianaBloop != null && d != dianaBloop) return;
        DianaBloop.OnActivada -= AlActivarDiana;
        if (senalada != null) SecuenciaIntro.QuitarObjetivo(senalada);
        senalada = null;
    }

    private void OnDestroy()
    {
        DianaBloop.OnActivada -= AlActivarDiana;
        if (senalada != null) SecuenciaIntro.QuitarObjetivo(senalada);
    }

    // La diana y lo construido a su alrededor, para que en el plano se vea el conjunto y no solo el blanco.
    private Bounds LimitesConjunto(Transform diana)
    {
        Bounds b = new Bounds(diana.position, Vector3.one);
        bool hay = false;
        void Sumar(Transform t)
        {
            if (t == null) return;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!hay) { b = r.bounds; hay = true; }
                else b.Encapsulate(r.bounds);
            }
        }
        Sumar(diana);
        if (dianaBloop != null) Sumar(dianaBloop.transform);
        if (partesArmaDesbloqueada != null)
            foreach (GameObject p in partesArmaDesbloqueada)
                if (p != null) Sumar(p.transform);
        return b;
    }

    protected override NivelConstruccionMonedas Nivel(int nivel) =>
        nivel == 1 ? nivel1 : nivel == 2 ? nivel2 : nivel3;

    protected override void ValidarNiveles()
    {
        NormalizarNivel(nivel1);
        NormalizarNivel(nivel2);
        NormalizarNivel(nivel3);
    }

    private static void NormalizarNivel(EstadisticasNivel nivel)
    {
        if (nivel == null) return;
        nivel.tiempoCooldown = Mathf.Max(0.05f, nivel.tiempoCooldown);
        nivel.piedrasPorActivacion = Mathf.Clamp(nivel.piedrasPorActivacion, 1, 3);
    }

    protected override void BuscarObjetivo()
    {
        if (dianaBloop != null || partesArmaDesbloqueada == null) return;
        foreach (var parte in partesArmaDesbloqueada)
        {
            if (parte == null) continue;
            dianaBloop = parte.GetComponentInChildren<DianaBloop>(true);
            if (dianaBloop != null) break;
        }
    }

    // Cuando ya no se mueve nada: la zona busca un hueco libre a su lado.
    private System.Collections.IEnumerator PonerZonaDelTipo()
    {
        yield return null;
        while (EnTransicion) yield return null;
        ZonaTipoDiana.Asegurar(this);
    }

    protected override void AplicarEstadisticasNivel(int nivel)
    {
        if (dianaBloop == null) return;
        EstadisticasNivel stats = (EstadisticasNivel)Nivel(nivel);
        if (stats == null) return;

        if (JuegoFinal.Activo && Application.isPlaying && isActiveAndEnabled) StartCoroutine(PonerZonaDelTipo());

        if (usarEconomiaDemo)
        {
            dianaBloop.tiempoCooldown = Mathf.Max(0.05f, ProveedorEconomia.Actual.EsperaLanzapiedras(nivel));
            dianaBloop.piedrasPorActivacion = Mathf.Clamp(ProveedorEconomia.Actual.PiedrasPorGolpeLanzapiedras(nivel), 1, 3);
            return;
        }

        dianaBloop.tiempoCooldown = Mathf.Max(0.05f, stats.tiempoCooldown);
        dianaBloop.piedrasPorActivacion = Mathf.Clamp(stats.piedrasPorActivacion, 1, 3);
    }
}
