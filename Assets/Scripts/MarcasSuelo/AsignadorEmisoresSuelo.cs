using System.Collections;
using UnityEngine;

/// <summary>
/// Pone un EmisorMarcaSuelo en el jugador, en los bots y en las piedras, con el perfil de cada tipo.
/// Así no hay que tocar sus prefabs ni sus scripts: las piedras llegan por el evento de GestorPiedras
/// y los bots (que se compran en partida) se buscan cada pocos segundos.
/// </summary>
public class AsignadorEmisoresSuelo : MonoBehaviour
{
    [Header("Jugador")]
    public bool marcarJugador = true;
    public PerfilMarcaSuelo perfilJugador = PerfilMarcaSuelo.Pisadas(0.45f, 0.05f);

    [Header("Bots recolectores")]
    public bool marcarBots = true;
    public PerfilMarcaSuelo perfilBots = PerfilBotsPorDefecto();
    [Tooltip("Cada cuántos segundos se buscan bots nuevos.")]
    [Min(0.5f)] public float intervaloBusquedaBots = 2f;

    [Header("Piedras")]
    public bool marcarPiedras = true;
    public PerfilMarcaSuelo perfilPiedras = PerfilMarcaSuelo.SurcosPiedra();

    private GestorPiedras gestorPiedras;

    IEnumerator Start()
    {
        if (marcarJugador)
        {
            MovimientoPersonaje jugador = FindFirstObjectByType<MovimientoPersonaje>();
            if (jugador != null)
                Asignar(jugador.gameObject, perfilJugador);
        }

        if (marcarPiedras)
            SuscribirPiedras();

        if (!marcarBots)
            yield break;

        var espera = new WaitForSeconds(intervaloBusquedaBots);
        while (true)
        {
            foreach (BotRecolector bot in FindObjectsByType<BotRecolector>(FindObjectsSortMode.None))
                if (bot.GetComponent<EmisorMarcaSuelo>() == null)
                    Asignar(bot.gameObject, perfilBots);

            yield return espera;
        }
    }

    void OnDestroy()
    {
        if (gestorPiedras != null)
            gestorPiedras.OnPiedraRegistrada -= AlRegistrarPiedra;
    }

    private void SuscribirPiedras()
    {
        gestorPiedras = GestorPiedras.Instancia;
        if (gestorPiedras == null)
        {
            Debug.LogWarning("[MARCAS SUELO] No hay GestorPiedras: las piedras no dejarán surcos.", this);
            return;
        }

        gestorPiedras.OnPiedraRegistrada += AlRegistrarPiedra;
        foreach (Rigidbody piedra in gestorPiedras.Piedras)
            AlRegistrarPiedra(piedra);
    }

    private void AlRegistrarPiedra(Rigidbody piedra)
    {
        if (piedra != null)
            Asignar(piedra.gameObject, perfilPiedras);
    }

    private static void Asignar(GameObject objetivo, PerfilMarcaSuelo perfil)
    {
        EmisorMarcaSuelo emisor = objetivo.GetComponent<EmisorMarcaSuelo>();
        if (emisor == null)
            emisor = objetivo.AddComponent<EmisorMarcaSuelo>();

        emisor.Configurar(perfil);
    }

    private static PerfilMarcaSuelo PerfilBotsPorDefecto()
    {
        PerfilMarcaSuelo perfil = PerfilMarcaSuelo.Pisadas(0.35f, 0.04f);
        perfil.exigirCharacterControllerEnSuelo = false;
        perfil.sondearDesdeCollider = false;
        perfil.alturaSondeo = 1f;
        perfil.distanciaSuelo = 1.5f;
        return perfil;
    }
}
