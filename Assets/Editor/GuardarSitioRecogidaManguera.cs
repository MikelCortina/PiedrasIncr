using UnityEditor;
using UnityEngine;

/// <summary>
/// Al salir de Play, crea el sitio de recogida de la manguera que se apuntó en Play con
/// clic derecho en AgarrarManguera > "Guardar posición actual como sitio de recogida".
/// </summary>
[InitializeOnLoad]
public static class GuardarSitioRecogidaManguera
{
    const string Clave = "AgarrarManguera.SitioPendiente";

    static GuardarSitioRecogidaManguera()
    {
        EditorApplication.playModeStateChanged += AlCambiarModo;
    }

    static void AlCambiarModo(PlayModeStateChange cambio)
    {
        if (cambio != PlayModeStateChange.EnteredEditMode) return;

        string json = SessionState.GetString(Clave, "");
        if (string.IsNullOrEmpty(json)) return;
        SessionState.EraseString(Clave);

        AgarrarManguera.PoseSitioRecogida pose = JsonUtility.FromJson<AgarrarManguera.PoseSitioRecogida>(json);
        AgarrarManguera destino = null;
        foreach (AgarrarManguera m in Object.FindObjectsByType<AgarrarManguera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (m.name == pose.nombre) { destino = m; break; }
            if (destino == null) destino = m;
        }

        if (destino == null)
        {
            Debug.LogWarning("[Manguera] No se encontró la boquilla para guardar el sitio de recogida.");
            return;
        }

        destino.CrearSitioRecogida(pose.posicion, pose.rotacion);
        Selection.activeObject = destino.sitioRecogida;
    }
}
