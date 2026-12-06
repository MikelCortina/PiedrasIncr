using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copia el ControladorNeon y el material del texto del PayZone a las letras seleccionadas
// (p. ej. STELLAR OIL del cartel encima del LED de gasolina y del edificio de la gasolinera).
// Se hace desde el editor, con Undo, para no tocar el archivo de la escena mientras está abierta.
public static class CopiarNeonPayzone
{
    private const string nombrePayzone = "Payzone";
    private const string ruta = "Herramientas/Gasolinera/Copiar neón del PayZone a la selección";

    [MenuItem(ruta)]
    private static void Copiar()
    {
        ControladorNeon origen = BuscarNeonPayzone();
        if (origen == null)
        {
            EditorUtility.DisplayDialog("Copiar neón", "No encuentro un ControladorNeon dentro del objeto '" + nombrePayzone + "'.", "Vale");
            return;
        }

        Renderer rendererOrigen = origen.GetComponent<Renderer>();
        Material material = MaterialNeon(origen, rendererOrigen);

        List<Renderer> destinos = new List<Renderer>();
        foreach (GameObject seleccionado in Selection.gameObjects)
            foreach (Renderer r in seleccionado.GetComponentsInChildren<Renderer>(true))
                if (r != rendererOrigen && !destinos.Contains(r) && (r is MeshRenderer || r is SkinnedMeshRenderer))
                    destinos.Add(r);

        if (destinos.Count == 0)
        {
            EditorUtility.DisplayDialog("Copiar neón", "Selecciona las letras (o sus padres) a las que poner el neón del PayZone.", "Vale");
            return;
        }

        Undo.SetCurrentGroupName("Copiar neón del PayZone");
        int grupo = Undo.GetCurrentGroup();

        ComponentUtility.CopyComponent(origen);
        foreach (Renderer destino in destinos)
        {
            // Mismo material en todas sus ranuras.
            if (material != null)
            {
                Undo.RecordObject(destino, "Copiar material de neón");
                Material[] materiales = new Material[Mathf.Max(1, destino.sharedMaterials.Length)];
                for (int i = 0; i < materiales.Length; i++) materiales[i] = material;
                destino.sharedMaterials = materiales;
                PrefabUtility.RecordPrefabInstancePropertyModifications(destino);
            }

            ControladorNeon neon = destino.GetComponent<ControladorNeon>();
            if (neon != null) ComponentUtility.PasteComponentValues(neon);
            else ComponentUtility.PasteComponentAsNew(destino.gameObject);

            neon = destino.GetComponent<ControladorNeon>();
            if (neon != null)
            {
                // Una ranura de ajustes por cada material, con los valores del PayZone.
                Undo.RecordObject(neon, "Ajustar slots de neón");
                AjustarSlots(neon, origen, destino.sharedMaterials.Length);
                PrefabUtility.RecordPrefabInstancePropertyModifications(neon);
                EditorUtility.SetDirty(neon);
            }

            EditorSceneManager.MarkSceneDirty(destino.gameObject.scene);
        }

        Undo.CollapseUndoOperations(grupo);
        Debug.Log("CopiarNeonPayzone: neón de '" + origen.name + "' (" + (material != null ? material.name : "sin material") +
                  ") copiado a " + destinos.Count + " objetos. Guarda la escena para conservarlo.");
    }

    [MenuItem(ruta, true)]
    private static bool Validar() => Selection.gameObjects.Length > 0;

    // El ControladorNeon que hay dentro del PayZone; si hay varios, el de un objeto con "text" en el nombre.
    private static ControladorNeon BuscarNeonPayzone()
    {
        GameObject payzone = GameObject.Find(nombrePayzone);
        if (payzone == null) return null;

        ControladorNeon[] neones = payzone.GetComponentsInChildren<ControladorNeon>(true);
        foreach (ControladorNeon neon in neones)
            if (neon.name.ToLowerInvariant().Contains("text")) return neon;
        return neones.Length > 0 ? neones[0] : null;
    }

    // El material de la ranura que controla el neón (la del primer ajuste).
    private static Material MaterialNeon(ControladorNeon origen, Renderer renderer)
    {
        if (renderer == null || renderer.sharedMaterials.Length == 0) return null;
        int indice = origen.ajustesPorSlot != null && origen.ajustesPorSlot.Length > 0 ? origen.ajustesPorSlot[0].indiceMaterial : 0;
        indice = Mathf.Clamp(indice, 0, renderer.sharedMaterials.Length - 1);
        return renderer.sharedMaterials[indice];
    }

    private static void AjustarSlots(ControladorNeon neon, ControladorNeon origen, int numMateriales)
    {
        if (origen.ajustesPorSlot == null || origen.ajustesPorSlot.Length == 0) return;

        AjustesNeonSlot plantilla = origen.ajustesPorSlot[0];
        AjustesNeonSlot[] slots = new AjustesNeonSlot[Mathf.Max(1, numMateriales)];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = JsonUtility.FromJson<AjustesNeonSlot>(JsonUtility.ToJson(plantilla));
            slots[i].indiceMaterial = i;
        }
        neon.ajustesPorSlot = slots;
    }
}
