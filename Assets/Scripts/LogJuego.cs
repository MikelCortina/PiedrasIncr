using System.Diagnostics;

// Logs informativos del juego.
// En el editor y en las builds de desarrollo funcionan igual que Debug.Log.
// En la build final las llamadas desaparecen por completo (ni siquiera se construye el texto),
// así no cuestan rendimiento ni llenan el log del jugador.
// Los avisos y errores siguen usando Debug.LogWarning / Debug.LogError, que sí deben quedar.
public static class LogJuego
{
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Info(object mensaje)
    {
        UnityEngine.Debug.Log(mensaje);
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Info(object mensaje, UnityEngine.Object contexto)
    {
        UnityEngine.Debug.Log(mensaje, contexto);
    }
}
