using System;
using UnityEngine;

/// <summary>
/// Zona de pago SIEMPRE ACTIVA para construir y mejorar la torreta de asteroides (Arma Lunar).
/// Las monedas disparadas (ProyectilArma + Moneda) y la tienda comparten el
/// mismo progreso. No modifica el disparo ni el apuntado de la torreta.
/// Todo lo común (pago, antena, animaciones, guardado) está en ConstruccionMonedasBase.
/// </summary>
public class ConstruccionAmetralladoraMonedas : ConstruccionMonedasBase
{
    [Serializable]
    public class EstadisticasNivel : NivelConstruccionMonedas
    {
        [Min(0.01f)] public float cadenciaDisparo = 1f;
        [Min(1f)] public float alcance = 300f;
        [Min(0.01f)] public float velocidadGiro = 10f;
        [Min(1f)] public float velocidadMaximaProyectil = 150f;
    }

    [Header("Ametralladora")]
    public AmetralladoraAsteroides ametralladora;

    [Header("Estadísticas por nivel")]
    public EstadisticasNivel nivel1 = new EstadisticasNivel
    {
        cadenciaDisparo = 1f,
        alcance = 300f,
        velocidadGiro = 10f,
        velocidadMaximaProyectil = 150f
    };
    public EstadisticasNivel nivel2 = new EstadisticasNivel
    {
        cadenciaDisparo = 0.75f,
        alcance = 350f,
        velocidadGiro = 12f,
        velocidadMaximaProyectil = 185f
    };
    public EstadisticasNivel nivel3 = new EstadisticasNivel
    {
        cadenciaDisparo = 0.5f,
        alcance = 400f,
        velocidadGiro = 15f,
        velocidadMaximaProyectil = 220f
    };

    public const string IdEconomia = EconomiaDemo.Ids.ArmaLunar;

    protected override string IdEconomiaConstruccion => IdEconomia;
    protected override string NombreMostrado => JuegoFinal.Activo ? Idioma.T("DISPARO AUTOMATICO") : "AMETRALLADORA";

    // Juego final: se ve qué se gana ("UNA PIEDRA CADA 18 S") en vez de solo el número de nivel.
    protected override string TextoEtiqueta()
    {
        if (!JuegoFinal.Activo || !EstadoConstruida) return base.TextoEtiqueta();
        int nivel = NivelMaximo ? EstadoNivel : EstadoNivel + 1;
        string accion = Idioma.F("UNA PIEDRA CADA {0} S", ProveedorEconomia.Actual.IntervaloArmaLunar(nivel).ToString("0.#"));
        return EtiquetaAntena.Componer(NombreMostrado, NivelMaximo ? accion + " - MAX" : accion, NivelMaximo, MonedasRestantes);
    }

    protected override NivelConstruccionMonedas Nivel(int nivel) =>
        nivel == 1 ? nivel1 : nivel == 2 ? nivel2 : nivel3;

    protected override void BuscarObjetivo()
    {
        if (ametralladora != null || partesArmaDesbloqueada == null) return;
        foreach (var parte in partesArmaDesbloqueada)
        {
            if (parte == null) continue;
            ametralladora = parte.GetComponentInChildren<AmetralladoraAsteroides>(true);
            if (ametralladora != null) break;
        }
    }

    protected override void AplicarEstadisticasNivel(int nivel)
    {
        if (ametralladora == null) return;
        EstadisticasNivel stats = (EstadisticasNivel)Nivel(nivel);
        if (stats == null) return;

        // La cadencia sale de la economía; el resto de valores, del Inspector.
        ametralladora.cadenciaDisparo = usarEconomiaDemo
            ? Mathf.Max(0.01f, ProveedorEconomia.Actual.IntervaloArmaLunar(nivel))
            : Mathf.Max(0.01f, stats.cadenciaDisparo);
        ametralladora.alcance = Mathf.Max(1f, stats.alcance);
        ametralladora.velocidadGiro = Mathf.Max(0.01f, stats.velocidadGiro);
        ametralladora.velocidadMaximaProyectil = Mathf.Max(1f, stats.velocidadMaximaProyectil);
    }
}
