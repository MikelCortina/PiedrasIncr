using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Niveles y compras de todo lo que se mejora en el juego final. El almacén solo tiene que llamar a Comprar(id):
/// no necesita saber si es un arma, unas botas o una máquina. Lo que ya llevaba su nivel en otro script
/// (botas, jetpack, fusil, torbellino) se adapta aquí, en 'Aplicar'.
/// </summary>
public static class MejorasJuego
{
    private static readonly Dictionary<string, int> niveles = new Dictionary<string, int>();
    // Monedas ya echadas para el siguiente nivel (lo que se paga lanzándolas, no en el almacén).
    private static readonly Dictionary<string, int> aportado = new Dictionary<string, int>();

    /// <summary>(id, nivel nuevo). También salta al cargar partida.</summary>
    public static event Action<string, int> OnNivelCambiado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        niveles.Clear();
        aportado.Clear();
        OnNivelCambiado = null;
        // Partida nueva o cambio de escena: se empieza de cero (si se carga una partida, Restaurar va después).
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (modo != LoadSceneMode.Single) return;
        JuegoFinal.MisilesDePrueba = -1;
        niveles.Clear();
        aportado.Clear();
    }

    /// <summary>Nivel guardado aquí (0 = sin comprar). Para preguntar por cualquier mejora, usar NivelesMejoras.Nivel.</summary>
    public static int Nivel(string id) => niveles.TryGetValue(id, out int nivel) ? nivel : 0;

    public static bool AlMaximo(string id) => NivelesMejoras.Nivel(id) >= ProveedorEconomia.Actual.NivelesMax(id);

    /// <summary>Precio del siguiente nivel, o -1 si ya está al máximo.</summary>
    public static int PrecioSiguiente(string id) =>
        AlMaximo(id) ? -1 : ProveedorEconomia.Actual.Coste(id, NivelesMejoras.Nivel(id) + 1);

    /// <summary>Cobra y sube un nivel. False si está al máximo o no llega el dinero (no cobra nada).</summary>
    public static bool Comprar(string id, Cartera cartera)
    {
        if (cartera == null || !ProveedorEconomia.Actual.Tiene(id) || AlMaximo(id)) return false;
        int precio = PrecioSiguiente(id);
        if (precio < 0 || !cartera.GastarMonedas(precio)) return false;

        int nivel = NivelesMejoras.Nivel(id) + 1;
        Aplicar(id, nivel);
        EventosEconomia.NotificarCompra(id, nivel, precio);
        return true;
    }

    public static int Aportado(string id) => aportado.TryGetValue(id, out int monedas) ? monedas : 0;

    /// <summary>
    /// Paga con monedas ya lanzadas (se cobraron al salir de la mano o del fusil). Lo que sobra cuenta para el nivel
    /// siguiente. True si ha subido algún nivel.
    /// </summary>
    public static bool Aportar(string id, int monedas)
    {
        if (monedas <= 0 || !ProveedorEconomia.Actual.Tiene(id)) return false;
        int total = Aportado(id) + monedas;
        bool subio = false;
        while (!AlMaximo(id) && total >= PrecioSiguiente(id))
        {
            int precio = PrecioSiguiente(id);
            int nivel = NivelesMejoras.Nivel(id) + 1;
            total -= precio;
            Aplicar(id, nivel);
            aportado[id] = total; // antes de avisar: la compra guarda la partida
            EventosEconomia.NotificarCompra(id, nivel, precio);
            subio = true;
        }
        if (AlMaximo(id)) aportado.Remove(id);
        else aportado[id] = total;
        return subio;
    }

    /// <summary>Pone un nivel sin cobrar (cargar partida, pruebas).</summary>
    public static void Aplicar(string id, int nivel)
    {
        aportado.Remove(id);
        switch (id)
        {
            case EconomiaDemo.Ids.Botas:
                Buscar<MovimientoPersonaje>()?.EstablecerNivelBotas(nivel);
                break;
            case EconomiaDemo.Ids.Jetpack:
                Buscar<MovimientoPersonaje>()?.EstablecerNivelJetpack(nivel);
                break;
            case EconomiaDemo.Ids.FusilMonedas:
            {
                GestorEquipamiento g = Buscar<GestorEquipamiento>();
                if (g == null) break;
                if (!g.ArmaLanzadoraDesbloqueada()) g.DesbloquearArmaLanzadora();
                if (g.armaLanzadora != null) g.armaLanzadora.RestaurarNivelFusil(nivel);
                break;
            }
            case EconomiaDemo.Ids.Torbellino:
            {
                GestorEquipamiento g = Buscar<GestorEquipamiento>();
                if (g == null) break;
                if (!g.TorbellinoDesbloqueado()) g.DesbloquearTorbellino();
                if (g.herramientaTorbellino != null) g.herramientaTorbellino.RestaurarNivelCapacidad(nivel);
                break;
            }
            case EconomiaDemo.Ids.Lanzapiedras:
                Construir(Buscar<ConstruccionDianaBloopMonedas>(), nivel);
                break;
            case EconomiaDemo.Ids.ArmaLunar:
                Construir(Buscar<ConstruccionAmetralladoraMonedas>(), nivel);
                break;
            default:
                niveles[id] = Mathf.Max(0, nivel);
                break;
        }
        OnNivelCambiado?.Invoke(id, nivel);
    }

    private static void Construir(ConstruccionMonedasBase construccion, int nivel)
    {
        if (construccion != null) construccion.RestaurarEstado(nivel > 0, Mathf.Max(1, nivel), 0);
    }

    // ?. no vale con objetos de Unity destruidos: se devuelve null de verdad.
    private static T Buscar<T>() where T : UnityEngine.Object
    {
        T encontrado = UnityEngine.Object.FindAnyObjectByType<T>();
        return encontrado != null ? encontrado : null;
    }

    // ---------------------------------------------------------------- Guardado

    public static List<MejoraSaveData> Capturar()
    {
        List<MejoraSaveData> lista = new List<MejoraSaveData>();
        foreach (KeyValuePair<string, int> par in niveles)
            lista.Add(new MejoraSaveData { id = par.Key, nivel = par.Value, aportado = Aportado(par.Key) });
        foreach (KeyValuePair<string, int> par in aportado)
            if (!niveles.ContainsKey(par.Key)) lista.Add(new MejoraSaveData { id = par.Key, aportado = par.Value });
        return lista;
    }

    public static void Restaurar(List<MejoraSaveData> lista)
    {
        niveles.Clear();
        aportado.Clear();
        if (lista == null || !JuegoFinal.Activo) return;
        foreach (MejoraSaveData m in lista)
        {
            if (m == null || !ProveedorEconomia.Actual.Tiene(m.id)) continue;
            if (m.nivel > 0) Aplicar(m.id, Mathf.Clamp(m.nivel, 0, ProveedorEconomia.Actual.NivelesMax(m.id)));
            if (m.aportado > 0 && !AlMaximo(m.id)) aportado[m.id] = Mathf.Min(m.aportado, PrecioSiguiente(m.id) - 1);
        }
    }
}
