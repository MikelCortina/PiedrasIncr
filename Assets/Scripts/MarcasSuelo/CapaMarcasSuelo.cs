using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dibuja las marcas sobre las mallas del suelo: crea en cada una una copia hija con el shader
/// PiedrasIncr/CapaMarcasSuelo, que tiñe el color del suelo sin cambiar su material.
/// Las mallas se registran en el Editor (botón 'Registrar suelos') para usar la malla original
/// aunque Unity las junte por Static Batching al dar a Play.
/// </summary>
public class CapaMarcasSuelo : MonoBehaviour
{
    [Serializable]
    public class SueloRegistrado
    {
        public MeshRenderer render;
        public Mesh malla;
    }

    [Header("Suelos")]
    [Tooltip("Tag de los objetos que forman el suelo.")]
    public string tagSuelo = "Floor";
    [Tooltip("Rellena con 'Registrar suelos' (menú del componente). Si está vacía, se buscan al dar a Play.")]
    public List<SueloRegistrado> suelos = new List<SueloRegistrado>();

    [Header("Aspecto")]
    [Tooltip("PiedrasIncr/CapaMarcasSuelo")]
    public Shader shaderCapa;
    [Tooltip("Color del camino. Multiplica el color del suelo; alpha = fuerza.")]
    public Color colorCamino = new Color(0.72f, 0.6f, 0.47f, 1f);
    [Tooltip("Desgaste a partir del cual empieza el camino (x) y queda completo (y).")]
    public Vector2 umbralCamino = new Vector2(0.12f, 0.55f);
    [Tooltip("Color de los surcos de las piedras. Multiplica el color del suelo; alpha = fuerza.")]
    public Color colorSurco = new Color(0.6f, 0.52f, 0.45f, 1f);
    public Vector2 umbralSurco = new Vector2(0.08f, 0.4f);
    [Tooltip("Repeticiones por metro del ruido que rompe los bordes.")]
    [Min(0f)] public float escalaRuido = 0.9f;
    [Range(0f, 1f)] public float cantidadRuido = 0.35f;

    private const string NombreCapa = "CapaMarcasSuelo";
    private Material material;
    private readonly List<GameObject> capas = new List<GameObject>();

    void Start()
    {
        if (shaderCapa == null)
            shaderCapa = Shader.Find("PiedrasIncr/CapaMarcasSuelo");

        if (shaderCapa == null)
        {
            Debug.LogError("[MARCAS SUELO] Falta el shader PiedrasIncr/CapaMarcasSuelo.", this);
            enabled = false;
            return;
        }

        material = new Material(shaderCapa) { name = "CapaMarcasSuelo (instancia)" };
        AplicarAspecto();

        if (suelos.Count == 0)
            RegistrarSuelosEnEscena();

        foreach (SueloRegistrado suelo in suelos)
            CrearCapa(suelo);
    }

    void OnValidate()
    {
        if (material != null)
            AplicarAspecto();
    }

    void OnDestroy()
    {
        foreach (GameObject capa in capas)
            if (capa != null)
                Destroy(capa);

        if (material != null)
            Destroy(material);
    }

    /// <summary>Busca los objetos con el tag de suelo de la escena y guarda su malla original.</summary>
    [ContextMenu("Registrar suelos")]
    public void RegistrarSuelosEnEscena()
    {
        suelos.Clear();
        foreach (GameObject objeto in GameObject.FindGameObjectsWithTag(tagSuelo))
        {
            foreach (MeshRenderer render in objeto.GetComponentsInChildren<MeshRenderer>())
            {
                if (render.gameObject.name == NombreCapa)
                    continue;

                MeshFilter filtro = render.GetComponent<MeshFilter>();
                if (filtro == null || filtro.sharedMesh == null)
                    continue;

                // En Play, una malla juntada por Static Batching ya no es la original: no sirve.
                if (Application.isPlaying && render.isPartOfStaticBatch)
                {
                    Debug.LogWarning("[MARCAS SUELO] " + render.name + " usa Static Batching y no estaba registrado. " +
                                     "Pulsa 'Registrar suelos' fuera de Play.", render);
                    continue;
                }

                suelos.Add(new SueloRegistrado { render = render, malla = filtro.sharedMesh });
            }
        }
    }

    /// <summary>Límites de todo el suelo registrado (para ajustar la zona del mapa).</summary>
    public bool CalcularLimites(out Bounds limites)
    {
        limites = default;
        bool alguno = false;
        foreach (SueloRegistrado suelo in suelos)
        {
            if (suelo == null || suelo.render == null)
                continue;

            if (!alguno)
                limites = suelo.render.bounds;
            else
                limites.Encapsulate(suelo.render.bounds);
            alguno = true;
        }

        return alguno;
    }

    private void CrearCapa(SueloRegistrado suelo)
    {
        if (suelo == null || suelo.render == null || suelo.malla == null)
            return;

        var capa = new GameObject(NombreCapa);
        capa.layer = suelo.render.gameObject.layer;
        capa.transform.SetParent(suelo.render.transform, false);

        capa.AddComponent<MeshFilter>().sharedMesh = suelo.malla;
        MeshRenderer render = capa.AddComponent<MeshRenderer>();
        var materiales = new Material[Mathf.Max(1, suelo.malla.subMeshCount)];
        for (int i = 0; i < materiales.Length; i++)
            materiales[i] = material;
        render.sharedMaterials = materiales;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
        render.lightProbeUsage = LightProbeUsage.Off;
        render.reflectionProbeUsage = ReflectionProbeUsage.Off;
        render.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        capas.Add(capa);
    }

    private void AplicarAspecto()
    {
        material.SetColor("_ColorCamino", colorCamino);
        material.SetVector("_UmbralCamino", umbralCamino);
        material.SetColor("_ColorSurco", colorSurco);
        material.SetVector("_UmbralSurco", umbralSurco);
        material.SetFloat("_EscalaRuido", escalaRuido);
        material.SetFloat("_CantidadRuido", cantidadRuido);
    }
}
