using UnityEngine;

/// <summary>Dinero que está en el mundo y no en la cartera: monedas volando, en el suelo o por salir de la máquina.</summary>
public static class MonedasSueltas
{
    public static long Valor()
    {
        long total = 0;
        foreach (Moneda moneda in Object.FindObjectsByType<Moneda>()) total += Mathf.Max(0, moneda.valor);
        foreach (AgujeroSimple agujero in Object.FindObjectsByType<AgujeroSimple>()) total += Mathf.Max(0, agujero.ValorPorSalir);
        return total;
    }
}
