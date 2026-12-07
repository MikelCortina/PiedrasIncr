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

    protected override void AplicarEstadisticasNivel(int nivel)
    {
        if (dianaBloop == null) return;
        EstadisticasNivel stats = (EstadisticasNivel)Nivel(nivel);
        if (stats == null) return;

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
