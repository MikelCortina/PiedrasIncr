using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > PiedrasIncr > Juego final. Convierte la escena abierta en juego final (o la devuelve a demo) y, en Play,
/// permite probarlo todo sin jugar dos horas: monedas, comprar niveles y sacar piedras de cualquier tipo.
/// </summary>
public class VentanaJuegoFinal : EditorWindow
{
    private const string RutaEconomia = "Assets/Scripts/JuegoFinal/Resources/EconomiaJuego.asset";
    private Vector2 scroll;

    [MenuItem("Tools/PiedrasIncr/Juego final")]
    private static void Abrir() => GetWindow<VentanaJuegoFinal>("Juego final");

    private void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (Application.isPlaying) DibujarPruebas();
        else DibujarEscena();
        EditorGUILayout.EndScrollView();
    }

    private static void DibujarEscena()
    {
        ProveedorEconomia proveedor = FindAnyObjectByType<ProveedorEconomia>();
        bool esFinal = proveedor != null && proveedor.Economia is EconomiaJuego;
        EditorGUILayout.HelpBox("La escena abierta es: " + (esFinal ? "JUEGO FINAL" : "DEMO"), MessageType.Info);

        if (!esFinal && GUILayout.Button("Convertirla en juego final")) Poner(proveedor, AssetDatabase.LoadAssetAtPath<EconomiaJuego>(RutaEconomia));
        if (esFinal && GUILayout.Button("Devolverla a demo")) Undo.DestroyObjectImmediate(proveedor); // solo el componente: el objeto podría llevar algo más
        EditorGUILayout.LabelField("La escena no se guarda sola: guárdala tú si quieres conservarlo.", EditorStyles.miniLabel);
    }

    private static void Poner(ProveedorEconomia proveedor, EconomiaJuego economia)
    {
        if (economia == null) { Debug.LogError("No encuentro " + RutaEconomia); return; }
        if (proveedor == null)
        {
            GameObject go = new GameObject("Economia (juego final)");
            Undo.RegisterCreatedObjectUndo(go, "Convertir en juego final");
            proveedor = go.AddComponent<ProveedorEconomia>();
        }
        SerializedObject so = new SerializedObject(proveedor);
        so.FindProperty("economia").objectReferenceValue = economia;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(proveedor.gameObject.scene);
    }

    private static void DibujarPruebas()
    {
        EconomiaJuego e = JuegoFinal.Economia;
        if (e == null) { EditorGUILayout.HelpBox("Esta escena es la demo.", MessageType.Info); return; }

        Cartera cartera = FindAnyObjectByType<Cartera>();
        if (GUILayout.Button("+100.000 monedas") && cartera != null) cartera.AnadirMonedas(100000);

        EditorGUILayout.LabelField("Comprar", EditorStyles.boldLabel);
        foreach (PrecioMejora p in new List<PrecioMejora>(e.precios))
        {
            if (p.pagaCon != PagoMejora.Monedas) continue;
            int precio = MejorasJuego.PrecioSiguiente(p.id);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(EconomiaDemo.NombreVisible(p.id), "nivel " + NivelesMejoras.Nivel(p.id) + " / " + p.nivelesMax);
            using (new EditorGUI.DisabledScope(precio < 0))
                if (GUILayout.Button(precio < 0 ? "MAX" : precio.ToString("N0"), GUILayout.Width(80f))) MejorasJuego.Comprar(p.id, cartera);
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.LabelField("Sacar una piedra delante (en bruto · al 100 % · dorada)", EditorStyles.boldLabel);
        for (int i = 1; i <= e.CantidadTipos; i++)
        {
            TipoPiedra tipo = e.Tipo(i);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(tipo.nombre, "dureza " + tipo.dureza + " · " + tipo.monedas + " monedas");
            if (GUILayout.Button("Bruta")) Sacar(tipo, false, false);
            if (GUILayout.Button("100 %")) Sacar(tipo, true, false);
            if (GUILayout.Button("Dorada")) Sacar(tipo, false, true);
            EditorGUILayout.EndHorizontal();
        }
    }

    private static void Sacar(TipoPiedra tipo, bool perfecta, bool dorada)
    {
        Camera camara = Camera.main;
        if (camara == null) return;
        Vector3 delante = Vector3.ProjectOnPlane(camara.transform.forward, Vector3.up).normalized;
        MenuPruebas.SacarPiedra(tipo, camara.transform.position + delante * 3f + Random.insideUnitSphere * 0.5f, perfecta, dorada);
    }
}
