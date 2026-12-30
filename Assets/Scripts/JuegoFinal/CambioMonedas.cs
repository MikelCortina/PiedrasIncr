using UnityEngine;

/// <summary>
/// Juego final: una moneda lanzada puede valer 10, 100 o 1.000, pero solo paga lo que falta para el nivel actual.
/// Lo que sobra vuelve a la cartera: ni se pierde ni compra niveles que no querías.
/// </summary>
public static class CambioMonedas
{
    /// <summary>Lo que cobra la construcción por una moneda lanzada. En la demo, siempre su valor entero.</summary>
    public static int Cobrar(Moneda moneda, int faltan)
    {
        int valor = Mathf.Max(1, moneda.valor);
        if (!JuegoFinal.Activo) return valor;

        int cobrado = Mathf.Min(valor, Mathf.Max(1, faltan));
        if (cobrado == valor) return valor;
        Cartera cartera = Object.FindAnyObjectByType<Cartera>();
        if (cartera == null) return valor;
        cartera.Devolver(valor - cobrado);
        return cobrado;
    }
}
