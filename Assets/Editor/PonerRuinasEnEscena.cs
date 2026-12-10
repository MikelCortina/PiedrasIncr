using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > PiedrasIncr > Poner ruinas en la escena (en vez de los cubos).
/// El Generador de Arañas, el Fisionador y la Tienda de Edificios (mesa de crafteo) tenían un cubo gris como ruinas.
/// Esto pone en la escena, en el sitio de cada cubo, una copia de las ruinas de la ametralladora (sus rocas),
/// con la huella del cubo y el mismo giro, y las deja en Partes Ruinas (y en Objetos Bloqueado del generador / fisionador).
/// El cubo se borra (o se desactiva si es pieza de un prefab). Sin ruinas: se crean del tamaño del edificio.
/// Se deshace con Ctrl+Z. No guarda la escena.
/// </summary>
public static class PonerRuinasEnEscena
{
    [MenuItem("Tools/PiedrasIncr/Poner ruinas en la escena (en vez de los cubos)")]
    private static void Poner()
    {
        Scene escena = SceneManager.GetActiveScene();
        if (!escena.IsValid() || Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Poner ruinas", "Abre la escena (fuera de Play) y vuelve a intentarlo.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Poner ruinas en la escena");
        int grupo = Undo.GetCurrentGroup();
        StringBuilder informe = new StringBuilder("[RUINAS] " + escena.name + "\n");
        List<Object> creados = new List<Object>();

        foreach (ConstruccionConMonedas c in Object.FindObjectsByType<ConstruccionConMonedas>(FindObjectsInactive.Include))
        {
            if (c.gameObject.scene != escena) continue;
            Undo.RecordObject(c, "Poner ruinas");
            c.EditorConfigurar();
            if (c.tipo == ConstruccionConMonedas.Tipo.Personalizado) continue;

            GeneradorAranas generador = c.GetComponent<GeneradorAranas>();
            Fisionador fisionador = c.GetComponent<Fisionador>();

            // Sin ruinas: se crean del tamaño del edificio.
            GameObject nuevas = c.EditorCrearCubo();
            if (nuevas != null)
            {
                Undo.RegisterCreatedObjectUndo(nuevas, "Crear ruinas");
                creados.Add(nuevas);
                informe.AppendLine("· " + c.nombre + ": ruinas creadas (" + nuevas.name + ").");
                continue;
            }

            // Los cubos de Partes Ruinas y de los Objetos Bloqueado del generador / fisionador.
            List<GameObject> cubos = new List<GameObject>();
            void Revisar(GameObject[] lista) { if (lista != null) foreach (GameObject go in lista) if (ConstruccionConMonedas.EditorEsCubo(go) && !cubos.Contains(go)) cubos.Add(go); }
            Revisar(c.partesRuinas);
            if (generador != null) Revisar(generador.objetosBloqueado);
            if (fisionador != null) Revisar(fisionador.objetosBloqueado);

            if (cubos.Count == 0)
            {
                informe.AppendLine("· " + c.nombre + ": ya tiene ruinas (sin cubos), no se toca.");
                continue;
            }

            foreach (GameObject cubo in cubos)
            {
                GameObject ruinas = c.EditorRuinasParaCubo(cubo);
                if (ruinas == null)
                {
                    informe.AppendLine("· " + c.nombre + ": no hay ruinas que copiar en la escena (las de la ametralladora): se queda el cubo.");
                    break;
                }
                Undo.RegisterCreatedObjectUndo(ruinas, "Crear ruinas");
                creados.Add(ruinas);

                c.partesRuinas = Reemplazar(c.partesRuinas, cubo, ruinas);
                if (generador != null)
                {
                    Undo.RecordObject(generador, "Poner ruinas");
                    generador.objetosBloqueado = Reemplazar(generador.objetosBloqueado, cubo, ruinas);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(generador);
                }
                if (fisionador != null)
                {
                    Undo.RecordObject(fisionador, "Poner ruinas");
                    fisionador.objetosBloqueado = Reemplazar(fisionador.objetosBloqueado, cubo, ruinas);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(fisionador);
                }

                string nombreCubo = cubo.name;
                if (PrefabUtility.IsPartOfPrefabInstance(cubo) && !PrefabUtility.IsOutermostPrefabInstanceRoot(cubo))
                {
                    Undo.RecordObject(cubo, "Poner ruinas");
                    cubo.SetActive(false);
                    informe.AppendLine("· " + c.nombre + ": '" + nombreCubo + "' (pieza de prefab) desactivado y cambiado por '" + ruinas.name + "'.");
                }
                else
                {
                    Undo.DestroyObjectImmediate(cubo);
                    informe.AppendLine("· " + c.nombre + ": '" + nombreCubo + "' cambiado por '" + ruinas.name + "'.");
                }
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(escena);
        if (creados.Count > 0) Selection.objects = creados.ToArray();
        informe.AppendLine(creados.Count > 0
            ? "Hecho: " + creados.Count + " ruinas en la escena (seleccionadas). Muévelas o escálalas si hace falta y guarda la escena (Ctrl+S)."
            : "No había nada que cambiar.");
        Debug.Log(informe.ToString());
    }

    private static GameObject[] Reemplazar(GameObject[] lista, GameObject viejo, GameObject nuevo)
    {
        if (lista == null) return lista;
        GameObject[] copia = (GameObject[])lista.Clone();
        for (int i = 0; i < copia.Length; i++) if (copia[i] == viejo) copia[i] = nuevo;
        return copia;
    }
}
