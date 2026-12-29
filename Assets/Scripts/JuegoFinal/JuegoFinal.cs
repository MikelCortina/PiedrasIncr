using UnityEngine;

/// <summary>
/// ¿Esta escena es el juego final o la demo? Lo decide la economía de la escena: si el ProveedorEconomia
/// lleva un asset EconomiaJuego, es el juego final; con EconomiaDemo (o sin proveedor), es la demo.
/// Todo lo que cambia entre los dos pregunta aquí: así la demo se queda como está sin duplicar código.
/// </summary>
public static class JuegoFinal
{
    private static GestorFasesLunares luna;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { luna = null; MisilesDePrueba = -1; }

    /// <summary>Economía del juego final, o null si estamos en la demo.</summary>
    public static EconomiaJuego Economia => ProveedorEconomia.Actual as EconomiaJuego;

    public static bool Activo => Economia != null;

    /// <summary>Solo para el menú de pruebas: hace como si se hubieran lanzado estos misiles. -1 = lo que diga la luna.</summary>
    public static int MisilesDePrueba { get; set; } = -1;

    /// <summary>Misiles que ya han roto la luna (0-6).</summary>
    public static int MisilesLanzados
    {
        get
        {
            if (MisilesDePrueba >= 0) return MisilesDePrueba;
            if (luna == null) luna = Object.FindAnyObjectByType<GestorFasesLunares>();
            return luna != null ? luna.FaseActual : 0;
        }
    }

    /// <summary>Lo que cae del cielo: siempre el tipo más nuevo que ha soltado la luna.</summary>
    public static TipoPiedra TipoDeLaLluvia => Activo ? Economia.Tipo(MisilesLanzados + 1) : null;

    /// <summary>Lo que da la diana: el tipo que tenga comprado, aunque la luna ya suelte otro.</summary>
    public static TipoPiedra TipoDeLaDiana =>
        Activo ? Economia.Tipo(NivelesMejoras.Nivel(EconomiaJuego.IdsJuego.DianaTipo) + 1) : null;

    /// <summary>Tope de piedras sueltas alcanzado: la lluvia espera (nunca se borra ninguna).</summary>
    public static bool LluviaEnEspera
    {
        get
        {
            EconomiaJuego e = Economia;
            return e != null && GestorPiedras.Instancia != null &&
                   GestorPiedras.Instancia.CantidadPiedras >= e.maximoPiedrasSueltas;
        }
    }
}
