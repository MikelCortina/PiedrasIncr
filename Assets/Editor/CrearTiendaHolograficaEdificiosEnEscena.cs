using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > PiedrasIncr > Crear tienda holográfica de estructuras en la escena.
/// Añade TiendaHolograficaEdificios a la TiendaEdificiosTrigger (para poder ajustar sus valores en el
/// Inspector) y crea su panel como objetos normales de la escena (sin darle a Play), para moverlo,
/// cambiarle el tamaño, los colores, las fuentes o las imágenes. Ctrl+Z lo deshace.
/// </summary>
public static class CrearTiendaHolograficaEdificiosEnEscena
{
    private const string Titulo = "Crear tienda holográfica de estructuras";

    [MenuItem("Tools/PiedrasIncr/Crear tienda holográfica de estructuras en la escena")]
    private static void Crear()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Titulo, "Sal de Play y vuelve a intentarlo.", "OK");
            return;
        }

        TiendaEdificiosTrigger trigger = Object.FindFirstObjectByType<TiendaEdificiosTrigger>(FindObjectsInactive.Include);
        if (trigger == null)
        {
            EditorUtility.DisplayDialog(Titulo, "No hay ninguna TiendaEdificiosTrigger en la escena abierta.", "OK");
            return;
        }

        TiendaHolograficaEdificios tienda = trigger.GetComponent<TiendaHolograficaEdificios>();

        if (tienda != null && tienda.interfaz != null)
        {
            bool rehacer = EditorUtility.DisplayDialog(
                Titulo,
                "Ya hay un panel de la tienda de estructuras en la escena (" + tienda.interfaz.name + ").\n\n" +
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
            tienda = Undo.AddComponent<TiendaHolograficaEdificios>(trigger.gameObject);

        if (tienda.interfaz != null)
            Undo.DestroyObjectImmediate(tienda.interfaz.gameObject);

        Canvas panel = tienda.CrearInterfazEnEditor();
        if (panel.gameObject.scene != trigger.gameObject.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(panel.gameObject, trigger.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(panel.gameObject, Titulo);

        Undo.RecordObject(tienda, Titulo);
        tienda.interfaz = panel;
        PrefabUtility.RecordPrefabInstancePropertyModifications(tienda);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(trigger.gameObject.scene);

        Selection.activeGameObject = panel.gameObject;
        EditorGUIUtility.PingObject(panel.gameObject);

        EditorUtility.DisplayDialog(
            Titulo,
            "Hecho: el panel está en la jerarquía como \"" + panel.name + "\".\n\n" +
            "- Puedes moverlo y cambiar colores, tamaños, fuentes e imágenes a mano.\n" +
            "- No cambies los NOMBRES de los objetos (Panel, Titulo, Tarjeta_Rampa, Comprar...): " +
            "el juego los busca por nombre.\n" +
            "- Los textos, las estructuras que salen y sus modelos se cambian en el componente " +
            "Tienda Holografica Edificios de la tienda (" + trigger.name + ").\n" +
            "- Puedes dejarlo encendido: al darle a Play se esconde solo hasta que abres la tienda.\n\n" +
            "Guarda la escena (Ctrl+S).",
            "OK");
    }
}
