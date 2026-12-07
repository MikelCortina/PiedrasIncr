using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Monta el sistema de marcas del suelo en la escena abierta con un clic:
/// crea "MarcasSuelo" con sus componentes, registra las mallas con tag Floor
/// y ajusta la zona del mapa a ellas. Se puede repetir sin duplicar nada.
/// </summary>
public static class MarcasSueloEditor
{
    private const float MargenZona = 5f;
    private const float PixelesPorMetro = 5f;

    [MenuItem("Herramientas/Marcas del suelo/Configurar en la escena abierta")]
    public static void Configurar()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[MARCAS SUELO] Sal de Play para configurar la escena.");
            return;
        }

        MapaMarcasSuelo mapa = Object.FindFirstObjectByType<MapaMarcasSuelo>();
        GameObject raiz;
        if (mapa != null)
        {
            raiz = mapa.gameObject;
        }
        else
        {
            raiz = new GameObject("MarcasSuelo");
            Undo.RegisterCreatedObjectUndo(raiz, "Configurar marcas del suelo");
        }

        mapa = Obtener<MapaMarcasSuelo>(raiz);
        CapaMarcasSuelo capa = Obtener<CapaMarcasSuelo>(raiz);
        Obtener<AsignadorEmisoresSuelo>(raiz);
        Obtener<GuardadoMarcasSuelo>(raiz);

        Undo.RecordObject(mapa, "Configurar marcas del suelo");
        Undo.RecordObject(capa, "Configurar marcas del suelo");

        mapa.shaderPincel = Shader.Find("Hidden/PiedrasIncr/PincelMarcasSuelo");
        capa.shaderCapa = Shader.Find("PiedrasIncr/CapaMarcasSuelo");
        if (mapa.shaderPincel == null || capa.shaderCapa == null)
            Debug.LogError("[MARCAS SUELO] No se encuentran los shaders. ¿Hay errores de compilación de shaders?");

        capa.RegistrarSuelosEnEscena();
        if (capa.CalcularLimites(out Bounds limites))
        {
            mapa.AjustarArea(limites, MargenZona);
            float ladoMayor = Mathf.Max(mapa.tamano.x, mapa.tamano.y);
            mapa.resolucion = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(ladoMayor * PixelesPorMetro)), 256, 2048);
        }
        else
        {
            Debug.LogWarning("[MARCAS SUELO] No hay objetos con tag '" + capa.tagSuelo + "' con malla en la escena.");
        }

        EditorUtility.SetDirty(mapa);
        EditorUtility.SetDirty(capa);
        EditorSceneManager.MarkSceneDirty(raiz.scene);
        Selection.activeGameObject = raiz;

        Debug.Log("[MARCAS SUELO] Configurado: " + capa.suelos.Count + " mallas de suelo, zona " +
                  mapa.tamano.x.ToString("0") + " x " + mapa.tamano.y.ToString("0") + " m, mapa de " +
                  mapa.resolucion + " px. Guarda la escena.", raiz);
    }

    private static T Obtener<T>(GameObject objeto) where T : Component
    {
        T componente = objeto.GetComponent<T>();
        return componente != null ? componente : Undo.AddComponent<T>(objeto);
    }
}
