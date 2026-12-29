using UnityEngine;

/// <summary>Dónde soltar piedras acabadas para que entren solas: encima del agujero o del Fisionador.</summary>
public static class SalidaPiedras
{
    private static DetectorAgujero detector;
    private static Fisionador fisionador;

    public static bool Agujero(out Vector3 punto)
    {
        if (detector == null) detector = Object.FindAnyObjectByType<DetectorAgujero>();
        return Encima(detector, 3f, out punto);
    }

    public static bool AlFisionador(out Vector3 punto)
    {
        punto = default;
        if (fisionador == null) fisionador = Object.FindAnyObjectByType<Fisionador>();
        if (fisionador == null || !fisionador.Desbloqueado || fisionador.Completado) return false;
        return Encima(fisionador, 2f, out punto);
    }

    /// <summary>¿El Fisionador aceptaría ahora esta piedra?</summary>
    public static bool LaPideElFisionador(DesgastePiedra piedra)
    {
        if (fisionador == null) return false;
        TipoPiedra pedido = fisionador.TipoPedido;
        return pedido == null || PiedraConTipo.De(piedra) == pedido;
    }

    private static bool Encima(Component dueno, float altura, out Vector3 punto)
    {
        punto = default;
        if (dueno == null) return false;
        punto = dueno.transform.position + Vector3.up * altura;
        foreach (Collider c in dueno.GetComponents<Collider>())
        {
            if (!c.isTrigger) continue;
            punto = new Vector3(c.bounds.center.x, c.bounds.max.y + altura, c.bounds.center.z);
            break;
        }
        return true;
    }
}
