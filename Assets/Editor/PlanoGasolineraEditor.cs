using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Coloca el plano general que se ve al meter la primera piedra en el agujero (SecuenciaIntro > Primeras monedas).
/// El plano es un objeto vacío de la escena: su posición y rotación son las de la cámara.
/// </summary>
public class PlanoGasolineraEditor : EditorWindow
{
    const string NombrePunto = "PlanoGasolinera (cámara)";

    SecuenciaIntro secuencia;
    RenderTexture vistaPrevia;
    Camera camaraPrevia;

    [MenuItem("Tools/PiedrasIncr/Plano general de la gasolinera")]
    static void Abrir()
    {
        var w = GetWindow<PlanoGasolineraEditor>("Plano gasolinera");
        w.minSize = new Vector2(340, 420);
    }

    void OnEnable() { SceneView.duringSceneGui += DibujarEnEscena; }

    void OnDisable()
    {
        SceneView.duringSceneGui -= DibujarEnEscena;
        if (camaraPrevia != null) DestroyImmediate(camaraPrevia.gameObject);
        if (vistaPrevia != null) { vistaPrevia.Release(); DestroyImmediate(vistaPrevia); }
    }

    void OnHierarchyChange() { Repaint(); }

    void OnGUI()
    {
        if (secuencia == null) secuencia = FindFirstObjectByType<SecuenciaIntro>(FindObjectsInactive.Include);
        secuencia = (SecuenciaIntro)EditorGUILayout.ObjectField("Secuencia Intro", secuencia, typeof(SecuenciaIntro), true);
        if (secuencia == null)
        {
            EditorGUILayout.HelpBox("No hay ningún SecuenciaIntro en la escena abierta.", MessageType.Warning);
            return;
        }

        EditorGUILayout.HelpBox("Al meter la primera piedra en el agujero, la cámara sale de la cabeza del jugador hasta este punto, " +
                                "se queda unos segundos enseñando la gasolinera y vuelve.\n" +
                                "Muévelo como cualquier objeto (W/E en la escena) o encuadra la vista de escena y pulsa 'Colocar aquí'.",
                                MessageType.Info);

        var so = new SerializedObject(secuencia);
        so.Update();
        EditorGUILayout.PropertyField(so.FindProperty("mirarPrimerasMonedas"), new GUIContent("Activado"));
        EditorGUILayout.PropertyField(so.FindProperty("planoGasolinera"), new GUIContent("Punto de cámara"));
        EditorGUILayout.PropertyField(so.FindProperty("fovPlanoGasolinera"), new GUIContent("FOV"));
        EditorGUILayout.PropertyField(so.FindProperty("duracionViajePlano"), new GUIContent("Segundos de viaje"));
        EditorGUILayout.PropertyField(so.FindProperty("segundosMirandoMonedas"), new GUIContent("Segundos quieta"));
        EditorGUILayout.PropertyField(so.FindProperty("soloGirarHaciaPayzone"), new GUIContent("Antiguo: solo girar al PayZone"));
        bool cambiado = so.ApplyModifiedProperties();

        Transform punto = secuencia.planoGasolinera;
        EditorGUILayout.Space();

        if (punto == null)
        {
            EditorGUILayout.HelpBox("Sin punto: en el juego se calcula solo (nave aparcada + PayZone). Crea uno para elegirlo tú.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Crear punto (encuadre automático)", GUILayout.Height(28))) CrearPunto(false);
                if (GUILayout.Button("Crear punto desde la vista de escena", GUILayout.Height(28))) CrearPunto(true);
            }
        }
        else
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Colocar aquí\n(vista de escena actual)", GUILayout.Height(36))) ColocarDesdeVista(punto);
                if (GUILayout.Button("Mirar desde el punto\n(en la vista de escena)", GUILayout.Height(36))) MirarDesdePunto(punto);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Seleccionar punto")) { Selection.activeTransform = punto; SceneView.FrameLastActiveSceneView(); }
                if (GUILayout.Button("Recolocar automático")) RecolocarAutomatico(punto);
            }
        }

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button(Application.isPlaying ? "Probar ahora" : "Probar ahora (solo en Play)", GUILayout.Height(24)))
                secuencia.ProbarPlanoGasolinera();
        }

        // Vista previa con la misma cámara del juego.
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Vista previa", EditorStyles.boldLabel);
        Vector3 pos;
        Quaternion rot;
        bool hayPlano;
        if (punto != null) { pos = punto.position; rot = punto.rotation; hayPlano = true; }
        else hayPlano = secuencia.CalcularPlanoAutomatico(out pos, out rot);
        if (!hayPlano)
        {
            EditorGUILayout.HelpBox("No encuentro la nave ni el PayZone para calcular el encuadre.", MessageType.Warning);
            return;
        }
        if (punto == null) EditorGUILayout.LabelField("(encuadre automático)", EditorStyles.miniLabel);

        float ancho = position.width - 12f;
        float alto = ancho * 9f / 16f;
        Rect r = GUILayoutUtility.GetRect(ancho, alto, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            RenderizarPrevia(pos, rot, secuencia.fovPlanoGasolinera, (int)r.width, (int)r.height);
            if (vistaPrevia != null) GUI.DrawTexture(r, vistaPrevia, ScaleMode.ScaleToFit, false);
        }
        if (cambiado) SceneView.RepaintAll();
    }

    void Update()
    {
        // Refresca la vista previa mientras se mueve el punto en la escena.
        if (secuencia != null && secuencia.planoGasolinera != null && secuencia.planoGasolinera.hasChanged)
        {
            secuencia.planoGasolinera.hasChanged = false;
            Repaint();
        }
    }

    // ------------------------------------------------------------------ acciones

    void CrearPunto(bool desdeVista)
    {
        var go = new GameObject(NombrePunto);
        Undo.RegisterCreatedObjectUndo(go, "Crear plano gasolinera");
        if (secuencia.transform.parent != null) go.transform.SetParent(secuencia.transform.parent, true);

        Vector3 pos;
        Quaternion rot;
        SceneView vista = SceneView.lastActiveSceneView;
        if (desdeVista && vista != null)
        {
            go.transform.SetPositionAndRotation(vista.camera.transform.position, vista.camera.transform.rotation);
        }
        else if (secuencia.CalcularPlanoAutomatico(out pos, out rot))
        {
            go.transform.SetPositionAndRotation(pos, rot);
        }

        var so = new SerializedObject(secuencia);
        so.FindProperty("planoGasolinera").objectReferenceValue = go.transform;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(secuencia.gameObject.scene);
        Selection.activeGameObject = go;
        if (!desdeVista) MirarDesdePunto(go.transform);
    }

    void ColocarDesdeVista(Transform punto)
    {
        SceneView vista = SceneView.lastActiveSceneView;
        if (vista == null) { ShowNotification(new GUIContent("Abre una vista de escena")); return; }
        Undo.RecordObject(punto, "Colocar plano gasolinera");
        punto.SetPositionAndRotation(vista.camera.transform.position, vista.camera.transform.rotation);

        // La vista de escena tiene su propio FOV: se copia para que el juego vea lo mismo.
        Undo.RecordObject(secuencia, "Colocar plano gasolinera");
        secuencia.fovPlanoGasolinera = Mathf.Clamp(vista.cameraSettings.fieldOfView, 20f, 100f);
        EditorUtility.SetDirty(secuencia);
        EditorSceneManager.MarkSceneDirty(secuencia.gameObject.scene);
        Repaint();
    }

    void RecolocarAutomatico(Transform punto)
    {
        Vector3 pos;
        Quaternion rot;
        if (!secuencia.CalcularPlanoAutomatico(out pos, out rot)) { ShowNotification(new GUIContent("No encuentro nave ni PayZone")); return; }
        Undo.RecordObject(punto, "Recolocar plano gasolinera");
        punto.SetPositionAndRotation(pos, rot);
        EditorSceneManager.MarkSceneDirty(secuencia.gameObject.scene);
        MirarDesdePunto(punto);
    }

    void MirarDesdePunto(Transform punto)
    {
        SceneView vista = SceneView.lastActiveSceneView;
        if (vista == null) return;
        vista.cameraSettings.fieldOfView = secuencia.fovPlanoGasolinera;
        vista.AlignViewToObject(punto);
        vista.Repaint();
    }

    // ------------------------------------------------------------------ vista previa y gizmo

    void RenderizarPrevia(Vector3 pos, Quaternion rot, float fov, int ancho, int alto)
    {
        Camera fuente = Camera.main;
        if (fuente == null || ancho < 8 || alto < 8) return;

        if (vistaPrevia == null || vistaPrevia.width != ancho || vistaPrevia.height != alto)
        {
            if (vistaPrevia != null) { vistaPrevia.Release(); DestroyImmediate(vistaPrevia); }
            vistaPrevia = new RenderTexture(ancho, alto, 24) { hideFlags = HideFlags.HideAndDontSave };
        }
        if (camaraPrevia == null)
        {
            var go = new GameObject("PreviaPlanoGasolinera") { hideFlags = HideFlags.HideAndDontSave };
            camaraPrevia = go.AddComponent<Camera>();
            camaraPrevia.enabled = false;
        }

        camaraPrevia.CopyFrom(fuente);
        camaraPrevia.transform.SetPositionAndRotation(pos, rot);
        camaraPrevia.fieldOfView = fov;
        camaraPrevia.targetTexture = vistaPrevia;
        camaraPrevia.aspect = (float)ancho / alto;
        try { camaraPrevia.Render(); }
        catch (System.Exception e) { Debug.LogWarning("[Plano gasolinera] No se pudo pintar la vista previa: " + e.Message); }
        camaraPrevia.targetTexture = null;
    }

    void DibujarEnEscena(SceneView vista)
    {
        if (secuencia == null || secuencia.planoGasolinera == null) return;
        Transform p = secuencia.planoGasolinera;
        Handles.color = new Color(1f, 0.6f, 0.1f, 1f);
        Handles.Label(p.position + Vector3.up * 0.6f, "Plano gasolinera", EditorStyles.whiteBoldLabel);

        // Frustum (aunque SecuenciaIntro no esté seleccionado).
        float aspecto = Camera.main != null ? Camera.main.aspect : 16f / 9f;
        float d = 8f;
        float h = Mathf.Tan(secuencia.fovPlanoGasolinera * 0.5f * Mathf.Deg2Rad) * d;
        float w = h * aspecto;
        Vector3 o = p.position;
        Vector3 a = p.TransformPoint(new Vector3(-w, -h, d));
        Vector3 b = p.TransformPoint(new Vector3(w, -h, d));
        Vector3 c = p.TransformPoint(new Vector3(w, h, d));
        Vector3 e = p.TransformPoint(new Vector3(-w, h, d));
        Handles.DrawLine(o, a); Handles.DrawLine(o, b); Handles.DrawLine(o, c); Handles.DrawLine(o, e);
        Handles.DrawPolyLine(a, b, c, e, a);
    }
}
