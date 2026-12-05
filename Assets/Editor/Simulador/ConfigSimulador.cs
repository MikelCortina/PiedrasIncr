using UnityEngine;

/// <summary>
/// Ajustes de la ventana del simulador (perfil del jugador y supuestos), para dibujarlos
/// con sus explicaciones y rangos. Vive solo en memoria mientras la ventana está abierta.
/// </summary>
public class ConfigSimulador : ScriptableObject
{
    public SimuladorPartidas.Perfil perfil = SimuladorPartidas.Perfil.Medio();
    public SimuladorPartidas.Supuestos supuestos = new SimuladorPartidas.Supuestos();
}
