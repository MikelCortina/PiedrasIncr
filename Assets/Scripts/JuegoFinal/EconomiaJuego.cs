using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Todos los números del juego final (GDD, secciones 4 a 9). Es un asset aparte: el de la demo no se toca.
/// Hereda de EconomiaDemo para que la tienda, las construcciones y el contador funcionen sin cambiar nada.
/// Los valores de partida salen de aquí; se ajustan en el asset, sin código.
/// </summary>
[CreateAssetMenu(fileName = "EconomiaJuego", menuName = "PiedrasIncr/Economia Juego final")]
public class EconomiaJuego : EconomiaDemo
{
    public static class IdsJuego
    {
        public const string DianaTipo = "DianaTipo";
        public const string PiedraDorada = "PiedraDorada";
        public const string Desgastadora = "Desgastadora";
        public const string Fusionadora = "Fusionadora";
        public const string Refineria = "Refineria";
        public const string Mazo = "Mazo";
        public const string Cadena = "Cadena";
        public const string CinturonOrbital = "CinturonOrbital";
        public const string Laser = "Laser";
        public const string BolaIman = "BolaIman";
        public const string Portal = "Portal";
    }

    [Header("Juego final · Piedras")]
    [Tooltip("Los tipos por orden de aparición. Vacío = todos los de Resources/TiposPiedra.")]
    public List<TipoPiedra> tiposPiedra = new List<TipoPiedra>();
    [Tooltip("Piedras sueltas a partir de las que la lluvia espera.")]
    [Min(1)] public int maximoPiedrasSueltas = 80;

    [Header("Juego final · Piedra dorada")]
    [Tooltip("Probabilidad (0-1) de cada nivel. El primero es sin comprar la mejora.")]
    public float[] probabilidadDorada = { 0.01f, 0.02f, 0.03f, 0.05f, 0.07f, 0.1f };
    [Min(1)] public int multiplicadorDorada = 10;

    [Header("Juego final · Agujero")]
    [Tooltip("Monedas físicas que salen como mucho por piedra: si paga más, cada una vale más.")]
    [Min(1)] public int maximoMonedasFisicas = 20;
    [Tooltip("Con tantas monedas por el suelo, cada piedra saca solo una que lo vale todo.")]
    [Min(1)] public int maximoMonedasEnElSuelo = 150;

    [Header("Juego final · Fusil de monedas")]
    [Tooltip("Monedas que lanza de una vez en cada nivel. Con menos en la cartera, lanza las que tengas.")]
    public int[] monedasPorDisparo = { 10, 100, 1000 };

    [Header("Juego final · Jetpack")]
    [Tooltip("Segundos de vuelo de cada nivel (el 1 es solo salto).")]
    public float[] segundosJetpack = { 0f, 1f, 2f };

    [Header("Juego final · Torbellino")]
    [Tooltip("Dureza por segundo a cada piedra, por nivel.")]
    public float[] durezaTorbellinoPorSegundo = { 20f, 30f, 45f, 65f, 90f };

    [Header("Juego final · Disparo automático")]
    [Tooltip("Segundos entre piedras de cada nivel.")]
    public float[] segundosDisparoAutomatico = { 25f, 18f, 13f, 9f, 6f };

    public EconomiaJuego()
    {
        precios = PreciosDelGDD();
        ordenCompras = new List<PasoCompra>();
        tanqueLitrosVisual = 1000000f;
        recogidaAMano = 0.75f;
        recogidaPorNivelFusil = new[] { 0.85f, 0.95f, 1f };
        esperaNivel1 = 5f;
        menosPorNivel = 1f;
    }

    public static List<PrecioMejora> PreciosDelGDD()
    {
        return new List<PrecioMejora>
        {
            // Jugador y monedas
            Fijo(Ids.Botas, 10, 40, 150),
            Fijo(Ids.Jetpack, 20, 200, 3000),
            Fijo(Ids.FusilMonedas, 150, 500, 2500),
            Fijo(IdsJuego.PiedraDorada, 200, 800, 3000, 12000, 45000),
            // Armas
            Fijo(IdsJuego.Mazo, 60, 120, 400, 1200, 4000),
            Fijo(IdsJuego.Cadena, 450, 1200, 3500, 10000),
            Fijo(IdsJuego.CinturonOrbital, 1000, 1600, 2600, 4200, 6800),
            Fijo(IdsJuego.Laser, 2500, 4000, 7000, 12000, 20000),
            Fijo(IdsJuego.BolaIman, 6000, 7500, 10000, 14000, 19000),
            Fijo(Ids.Torbellino, 15000, 18000, 28000, 45000, 70000),
            Fijo(IdsJuego.Portal, 30000, 35000, 45000, 60000, 80000),
            // Estructuras
            Fijo(Ids.Lanzapiedras, 1, 25, 100),
            Fijo(IdsJuego.DianaTipo, 80, 250, 800, 2500, 7000, 18000),
            Fijo(Ids.ArmaLunar, 0, 150, 500, 1800, 6000),
            Fijo(IdsJuego.Desgastadora, 600, 400, 1200, 3000, 7000, 18000),
            Fijo(IdsJuego.Fusionadora, 2500),
            Fijo(IdsJuego.Refineria, 5000),
            new PrecioMejora(Ids.MisilGrande, 8, 2f, 6, PagoMejora.EsferasPerfectas) { costesFijos = new[] { 8, 16, 32, 64, 128, 256 } }
        };
    }

    private static PrecioMejora Fijo(string id, params int[] costes)
    {
        return new PrecioMejora(id, costes[0], 1f, costes.Length) { costesFijos = costes };
    }

    // ---------------------------------------------------------------- Piedras

    [NonSerialized] private List<TipoPiedra> ordenados;

    public int CantidadTipos => Ordenados().Count;

    /// <summary>Tipo número n (1 = lunar). Fuera de rango devuelve el más cercano; null solo si no hay ninguno.</summary>
    public TipoPiedra Tipo(int numero)
    {
        List<TipoPiedra> lista = Ordenados();
        return lista.Count > 0 ? lista[Mathf.Clamp(numero, 1, lista.Count) - 1] : null;
    }

    private List<TipoPiedra> Ordenados()
    {
        if (ordenados != null && ordenados.Count > 0) return ordenados;
        ordenados = new List<TipoPiedra>();
        if (tiposPiedra != null) ordenados.AddRange(tiposPiedra.FindAll(t => t != null));
        if (ordenados.Count == 0) ordenados.AddRange(Resources.LoadAll<TipoPiedra>("TiposPiedra"));
        ordenados.Sort((a, b) => a.numero.CompareTo(b.numero));
        if (ordenados.Count == 0) Debug.LogError("EconomiaJuego: no hay tipos de piedra en Resources/TiposPiedra.", this);
        return ordenados;
    }

    public float ProbabilidadDorada => DeNivel(probabilidadDorada, NivelesMejoras.Nivel(IdsJuego.PiedraDorada) + 1);

    /// <summary>Lo que paga el agujero por una piedra.</summary>
    public int MonedasDe(TipoPiedra tipo, bool dorada)
    {
        return tipo == null ? 0 : tipo.monedas * (dorada ? multiplicadorDorada : 1);
    }

    /// <summary>Gasolina de una piedra como fracción del tanque (0-1).</summary>
    public float GasolinaDe(TipoPiedra tipo)
    {
        return tipo == null || tanqueLitrosVisual <= 0f ? 0f : tipo.litros / tanqueLitrosVisual;
    }

    // ---------------------------------------------------------------- Valores por nivel

    public int MonedasPorDisparo(int nivelFusil) =>
        monedasPorDisparo == null || monedasPorDisparo.Length == 0 ? 1 : Mathf.Max(1, monedasPorDisparo[Mathf.Clamp(nivelFusil, 1, monedasPorDisparo.Length) - 1]);

    public float SegundosJetpack(int nivel) => nivel < 1 ? 0f : DeNivel(segundosJetpack, nivel);

    public override float IntervaloArmaLunar(int nivel) => DeNivel(segundosDisparoAutomatico, nivel);

    /// <summary>Valor del nivel n (desde 1) de una lista; por encima del último se queda en el último.</summary>
    public static float DeNivel(float[] valores, int nivel)
    {
        if (valores == null || valores.Length == 0) return 0f;
        return valores[Mathf.Clamp(nivel, 1, valores.Length) - 1];
    }
}
