using System;
using UnityEngine;

public class Cartera : MonoBehaviour
{
    [Header("Dinero")]
    [SerializeField] private int monedas = 0;

    public int Monedas => monedas;

    public event Action<int> OnMonedasCambiadas;

    /// <summary>Monedas que entran en la cartera (recogidas). No salta al restaurar una partida. Para la telemetría.</summary>
    public static event Action<int> OnMonedasGanadas;
    /// <summary>Monedas que salen de la cartera (compras, disparos...). Para la telemetría.</summary>
    public static event Action<int> OnMonedasGastadas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEventos()
    {
        OnMonedasGanadas = null;
        OnMonedasGastadas = null;
    }

    public void AnadirMonedas(int cantidad)
    {
        if (cantidad <= 0)
            return;

        monedas += cantidad;

        OnMonedasCambiadas?.Invoke(monedas);
        OnMonedasGanadas?.Invoke(cantidad);

        LogJuego.Info("Monedas: " + monedas);
    }

    /// <summary>Devuelve monedas que ya eran tuyas (el cambio de un pago). No cuenta como dinero ganado.</summary>
    public void Devolver(int cantidad)
    {
        if (cantidad <= 0) return;
        monedas += cantidad;
        OnMonedasCambiadas?.Invoke(monedas);
    }

    public bool PuedeGastar(int cantidad)
    {
        return monedas >= cantidad;
    }

    public bool GastarMonedas(int cantidad)
    {
        if (cantidad < 0)
            return false;

        // Precio 0 (gratis en la matriz de economía): la compra se hace sin gastar nada.
        if (cantidad == 0)
            return true;

        if (monedas < cantidad)
            return false;

        monedas -= cantidad;

        OnMonedasCambiadas?.Invoke(monedas);
        OnMonedasGastadas?.Invoke(cantidad);

        LogJuego.Info("Monedas: " + monedas);

        return true;
    }

    /// <summary>
    /// Restaura un saldo previamente validado, sin ejecutar una compra ni
    /// entregar monedas como recompensa. Notifica un cambio real una sola vez.
    /// SOLO debe llamarse durante la restauracion de la partida.
    /// </summary>
    public void RestaurarMonedas(int cantidad)
    {
        if (cantidad < 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad),
                "No se puede restaurar un saldo negativo.");

        if (monedas == cantidad)
            return;

        monedas = cantidad;
        OnMonedasCambiadas?.Invoke(monedas);
    }
}
