using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > PiedrasIncr > Colocar antenas y cubos en la escena.
/// Los edificios que se construyen con monedas (Generador de Arañas, Fisionador, Tienda de Edificios) creaban al jugar
/// su antena con el número y (la tienda) su cubo de ruinas. Esto los deja puestos en la escena para moverlos a mano:
///  - Añade el ConstruccionConMonedas al edificio si aún no lo tiene (así se edita en el Inspector).
///  - Crea una vista previa de la antena (solo el modelo) al lado del edificio y la pone como Punto Antena:
///    muévela, gírala o escálala; al jugar se oculta y la antena de verdad sale en ese sitio.
///  - Tienda de Edificios sin ruinas: crea el cubo gris como hijo y lo pone en Partes Ruinas.
///  - Agrupa todo: "Construcciones con monedas" > un objeto por edificio > el edificio, su antena y sus cubos
///    (lo que sea pieza interna de un prefab se queda donde está).
/// Lo que ya está colocado no se toca (pero sí se agrupa; se puede volver a ejecutar). Se deshace con Ctrl+Z. No guarda la escena.
/// </summary>
public static class ColocarAntenasYCubos
{
    [MenuItem("Tools/PiedrasIncr/Colocar antenas y cubos en la escena")]
    private static void Colocar()
    {
        Scene escena = SceneManager.GetActiveScene();
        if (!escena.IsValid() || Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Colocar antenas y cubos", "Abre la escena (fuera de Play) y vuelve a intentarlo.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Colocar antenas y cubos");
        int grupo = Undo.GetCurrentGroup();
        StringBuilder informe = new StringBuilder("[ANTENAS Y CUBOS] " + escena.name + "\n");
        List<Object> creados = new List<Object>();

        List<GameObject> edificios = new List<GameObject>();
        foreach (GeneradorAranas g in Object.FindObjectsByType<GeneradorAranas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (g.gameObject.scene == escena && (!g.Desbloqueado || g.GetComponent<ConstruccionConMonedas>() != null)) edificios.Add(g.gameObject);
        foreach (Fisionador f in Object.FindObjectsByType<Fisionador>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (f.gameObject.scene == escena && (!f.desbloqueado || f.GetComponent<ConstruccionConMonedas>() != null)) edificios.Add(f.gameObject);
        foreach (TiendaEdificiosTrigger t in Object.FindObjectsByType<TiendaEdificiosTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.gameObject.scene == escena) edificios.Add(t.gameObject);
        foreach (ConstruccionConMonedas c in Object.FindObjectsByType<ConstruccionConMonedas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.gameObject.scene == escena && !edificios.Contains(c.gameObject)) edificios.Add(c.gameObject);

        foreach (GameObject edificio in edificios)
        {
            ConstruccionConMonedas c = edificio.GetComponent<ConstruccionConMonedas>();
            if (c == null)
            {
                c = Undo.AddComponent<ConstruccionConMonedas>(edificio);
                informe.AppendLine("· " + edificio.name + ": añadido ConstruccionConMonedas.");
            }
            Undo.RecordObject(c, "Colocar antenas y cubos");
            c.EditorConfigurar();

            QuitarCubosManuales(c, informe);

            GameObject cubo = c.EditorCrearCubo();
            if (cubo != null)
            {
                Undo.RegisterCreatedObjectUndo(cubo, "Crear cubo");
                creados.Add(cubo);
                informe.AppendLine("· " + c.nombre + ": cubo de ruinas creado (" + cubo.name + ").");
            }

            if (c.puntoAntena != null)
                informe.AppendLine("· " + c.nombre + ": ya tiene Punto Antena (" + c.puntoAntena.name + "), no se toca.");
            else
            {
                GameObject antena = c.EditorCrearVistaAntena();
                if (antena != null)
                {
                    Undo.RegisterCreatedObjectUndo(antena, "Crear antena");
                    creados.Add(antena);
                    informe.AppendLine("· " + c.nombre + ": antena colocada (" + antena.name + ").");
                }
                else if (c.usarAntena)
                    informe.AppendLine("· " + c.nombre + ": no hay antena que copiar (ametralladora, diana o desgastadora en la escena).");
            }

            EditorUtility.SetDirty(c);
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);

            Agrupar(c, escena, informe);

            // El generador ya no crea su trigger al jugar: usa el collider que tenga en el Inspector.
            GeneradorAranas generador = edificio.GetComponent<GeneradorAranas>();
            if (generador != null)
            {
                BoxCollider zona = generador.EditorCrearZonaInteraccion(2f);
                if (zona != null)
                {
                    creados.Add(generador.gameObject);
                    informe.AppendLine("· " + c.nombre + ": trigger de interacción añadido (BoxCollider, Is Trigger). Ajústalo en el Inspector.");
                }
            }
        }

        if (edificios.Count == 0) informe.AppendLine("· No hay edificios con monedas en la escena.");

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(escena);
        if (creados.Count > 0) Selection.objects = creados.ToArray();
        Debug.Log(informe.ToString());
        EditorUtility.DisplayDialog("Colocar antenas y cubos",
            "Hecho (" + creados.Count + " objetos nuevos, seleccionados). Todo queda bajo '" + NombrePadre + "'.\n" +
            "Muévelos a tu gusto y guarda la escena (Ctrl+S).\nCtrl+Z lo deshace.", "OK");
    }

    // ---------- Generador y Fisionador: fuera los cubos puestos a mano, se generan los suyos ----------

    // Cubo puesto a mano: un objeto con la malla Cube de Unity (no el que genera ConstruccionConMonedas).
    private static bool EsCuboManual(GameObject go)
    {
        if (go == null || go.name.StartsWith("Ruinas ") || go.name.StartsWith("Cubo ")) return false;
        MeshFilter mf = go.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Cube";
    }

    private static void QuitarCubosManuales(ConstruccionConMonedas c, StringBuilder informe)
    {
        if (c.tipo != ConstruccionConMonedas.Tipo.GeneradorAranas && c.tipo != ConstruccionConMonedas.Tipo.Fisionador) return;

        GeneradorAranas generador = c.GetComponent<GeneradorAranas>();
        Fisionador fisionador = c.GetComponent<Fisionador>();

        HashSet<GameObject> cubos = new HashSet<GameObject>();
        void Revisar(GameObject[] lista) { if (lista != null) foreach (GameObject go in lista) if (EsCuboManual(go)) cubos.Add(go); }
        Revisar(c.partesRuinas);
        if (generador != null) Revisar(generador.objetosBloqueado);
        if (fisionador != null) Revisar(fisionador.objetosBloqueado);

        // Las listas se quedan sin esos cubos (ni huecos vacíos, para que se genere el nuevo).
        GameObject[] Limpiar(GameObject[] lista)
        {
            List<GameObject> quedan = new List<GameObject>();
            if (lista != null) foreach (GameObject go in lista) if (go != null && !cubos.Contains(go)) quedan.Add(go);
            return quedan.ToArray();
        }
        Undo.RecordObject(c, "Quitar cubos manuales");
        c.partesRuinas = Limpiar(c.partesRuinas);
        if (generador != null)
        {
            Undo.RecordObject(generador, "Quitar cubos manuales");
            generador.objetosBloqueado = Limpiar(generador.objetosBloqueado);
            PrefabUtility.RecordPrefabInstancePropertyModifications(generador);
        }
        if (fisionador != null)
        {
            Undo.RecordObject(fisionador, "Quitar cubos manuales");
            fisionador.objetosBloqueado = Limpiar(fisionador.objetosBloqueado);
            PrefabUtility.RecordPrefabInstancePropertyModifications(fisionador);
        }

        foreach (GameObject cubo in cubos)
        {
            // Su material pasa al cubo nuevo, para que se vea igual.
            Renderer r = cubo.GetComponent<Renderer>();
            if (c.materialRuinas == null && r != null) c.materialRuinas = r.sharedMaterial;

            string nombreCubo = cubo.name;
            if (PrefabUtility.IsPartOfPrefabInstance(cubo) && !PrefabUtility.IsOutermostPrefabInstanceRoot(cubo))
            {
                Undo.RecordObject(cubo, "Quitar cubos manuales");
                cubo.SetActive(false);
                informe.AppendLine("· " + c.nombre + ": cubo manual '" + nombreCubo + "' es parte de un prefab: desactivado y quitado de las ruinas.");
            }
            else
            {
                Undo.DestroyObjectImmediate(cubo);
                informe.AppendLine("· " + c.nombre + ": cubo manual '" + nombreCubo + "' borrado.");
            }
        }
    }

    // ---------- Agrupar: Construcciones con monedas > <edificio> > edificio, antena y cubos ----------

    private const string NombrePadre = "Construcciones con monedas";

    private static Transform BuscarOCrear(string nombre, Transform padre, Scene escena, Vector3 posicion)
    {
        if (padre != null)
        {
            Transform hijo = padre.Find(nombre);
            if (hijo != null) return hijo;
        }
        else
        {
            foreach (GameObject raiz in escena.GetRootGameObjects())
                if (raiz.name == nombre) return raiz.transform;
        }

        GameObject go = new GameObject(nombre);
        SceneManager.MoveGameObjectToScene(go, escena);
        Undo.RegisterCreatedObjectUndo(go, "Crear grupo");
        go.transform.position = posicion;
        if (padre != null) Undo.SetTransformParent(go.transform, padre, true, "Crear grupo");
        return go.transform;
    }

    private static void Agrupar(ConstruccionConMonedas c, Scene escena, StringBuilder informe)
    {
        Transform padre = BuscarOCrear(NombrePadre, null, escena, Vector3.zero);
        Transform grupo = BuscarOCrear(c.nombre, padre, escena, c.transform.position);

        Mover(c.transform, grupo, informe);
        if (c.puntoAntena != null) Mover(c.puntoAntena, grupo, informe);
        if (c.partesRuinas != null)
            foreach (GameObject p in c.partesRuinas)
                if (p != null) Mover(p.transform, grupo, informe);
    }

    private static void Mover(Transform t, Transform grupo, StringBuilder informe)
    {
        if (t.parent == grupo) return;
        // Una pieza de dentro de un prefab no se puede sacar de él.
        if (PrefabUtility.IsPartOfPrefabInstance(t) && !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
        {
            informe.AppendLine("  (" + t.name + " es parte de un prefab: se queda donde está)");
            return;
        }
        Undo.SetTransformParent(t, grupo, true, "Agrupar construcciones");
    }
}
