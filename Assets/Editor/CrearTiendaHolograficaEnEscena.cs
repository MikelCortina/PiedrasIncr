using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > PiedrasIncr > Crear tienda holográfica en la escena.
/// Crea el panel de la tienda holográfica como objetos normales de la escena (sin darle a Play),
/// para que cualquiera pueda moverlo, cambiarle el tamaño, los colores, las fuentes o las imágenes.
/// El juego usa ese panel en vez de crear uno nuevo. Ctrl+Z lo deshace.
/// </summary>
public static class CrearTiendaHolograficaEnEscena
{
    private const string Titulo = "Crear tienda holográfica";

    [MenuItem("Tools/PiedrasIncr/Crear tienda holográfica en la escena")]
    private static void Crear()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Titulo, "Sal de Play y vuelve a intentarlo.", "OK");
            return;
        }

        MesaTrabajo mesa = Object.FindFirstObjectByType<MesaTrabajo>(FindObjectsInactive.Include);
        if (mesa == null)
        {
            EditorUtility.DisplayDialog(Titulo, "No hay ninguna MesaTrabajo en la escena abierta.", "OK");
            return;
        }

        TiendaHolografica tienda = mesa.GetComponent<TiendaHolografica>();

        if (tienda != null && tienda.interfaz != null)
        {
            bool rehacer = EditorUtility.DisplayDialog(
                Titulo,
                "Ya hay un panel de la tienda en la escena (" + tienda.interfaz.name + ").\n\n" +
                "¿Borrarlo y crear uno nuevo? Se perderán los cambios hechos a mano en él " +
                "(Ctrl+Z lo deshace).",
                "Borrar y crear nuevo",
                "Cancelar");

            if (!rehacer)
            {
                Selection.activeGameObject = tienda.interfaz.gameObject;
                return;
            }
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(Titulo);
        int grupo = Undo.GetCurrentGroup();

        if (tienda == null)
            tienda = Undo.AddComponent<TiendaHolografica>(mesa.gameObject);

        if (tienda.interfaz != null)
            Undo.DestroyObjectImmediate(tienda.interfaz.gameObject);

        Canvas panel = tienda.CrearInterfazEnEditor();
        MoverAEscenaDeLaMesa(panel.gameObject, mesa.gameObject);
        Undo.RegisterCreatedObjectUndo(panel.gameObject, Titulo);

        Undo.RecordObject(tienda, Titulo);
        tienda.interfaz = panel;
        PrefabUtility.RecordPrefabInstancePropertyModifications(tienda);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(mesa.gameObject.scene);

        Selection.activeGameObject = panel.gameObject;
        EditorGUIUtility.PingObject(panel.gameObject);

        EditorUtility.DisplayDialog(
            Titulo,
            "Hecho: el panel está en la jerarquía como \"" + panel.name + "\".\n\n" +
            "- Puedes moverlo y cambiar colores, tamaños, fuentes e imágenes a mano.\n" +
            "- No cambies los NOMBRES de los objetos (Panel, Titulo, Tarjeta_Fusil, Comprar...): " +
            "el juego los busca por nombre.\n" +
            "- Los textos fijos se cambian en el componente Tienda Holografica de la MesaTrabajo.\n" +
            "- Puedes dejarlo encendido: al darle a Play se esconde solo hasta que abres la tienda.\n\n" +
            "Guarda la escena (Ctrl+S).",
            "OK");
    }

    // El panel nuevo se crea en la escena activa: que vaya a la misma escena que la mesa.
    private static void MoverAEscenaDeLaMesa(GameObject objeto, GameObject referencia)
    {
        if (objeto.scene != referencia.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(objeto, referencia.scene);
    }
}
