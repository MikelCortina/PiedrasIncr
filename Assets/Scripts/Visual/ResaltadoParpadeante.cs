using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Parpadeo blanco sobre un objeto: "toca aquí". Lo usan el tutorial (SecuenciaIntro) y la palanca (IndicadorPalanca).
///
/// No crea objetos ni cambia los materiales del original: vuelve a dibujar sus mallas encima con un shader blanco
/// (Resources/ResaltadoBlanco). Así no interfiere con neones, animaciones ni con quien busque sus Renderer.
///
/// Uso: Encender(objetos) mientras haga falta y Dibujar() una vez por frame, en LateUpdate. Encender con los mismos
/// objetos no cuesta nada. Apagar() al terminar.
/// </summary>
public class ResaltadoParpadeante
{
    public Color color = Color.white;
    /// <summary>Parpadeos por segundo.</summary>
    public float velocidad = 1.4f;
    /// <summary>Opacidad en el pico del parpadeo.</summary>
    public float intensidad = 0.65f;
    /// <summary>Opacidad que queda en el valle (0 = se apaga del todo).</summary>
    public float minimo = 0.05f;

    private struct Pieza
    {
        public Renderer render;
        public MeshFilter filtro;               // MeshRenderer
        public SkinnedMeshRenderer deformable;  // o malla con huesos / blend shapes
        public Mesh horneada;
    }

    private const float SegundosEntreBusquedas = 0.5f;
    private static readonly int IdColor = Shader.PropertyToID("_Color");

    private readonly List<GameObject> objetivos = new List<GameObject>();
    private readonly List<Pieza> piezas = new List<Pieza>();
    private Material material;
    private bool sinShader;
    private float inicio;
    private float proximaBusqueda;

    public bool Encendido => objetivos.Count > 0;

    public void Encender(IList<GameObject> objetos)
    {
        if (objetos == null || objetos.Count == 0) { Apagar(); return; }
        if (MismosObjetivos(objetos)) return;

        Apagar();
        for (int i = 0; i < objetos.Count; i++)
            if (objetos[i] != null) objetivos.Add(objetos[i]);
        inicio = Time.unscaledTime;
        proximaBusqueda = 0f;
    }

    public void Apagar()
    {
        if (objetivos.Count == 0 && piezas.Count == 0 && material == null) return;
        objetivos.Clear();
        SoltarPiezas();
        if (material != null) Object.Destroy(material);
        material = null;
    }

    public void Dibujar()
    {
        if (objetivos.Count == 0 || !PrepararMaterial()) return;

        // Un objeto puede activar o cambiar piezas mientras se resalta (el generador al montarse).
        if (Time.unscaledTime >= proximaBusqueda)
        {
            proximaBusqueda = Time.unscaledTime + SegundosEntreBusquedas;
            BuscarPiezas();
        }

        float onda = 0.5f - 0.5f * Mathf.Cos((Time.unscaledTime - inicio) * velocidad * 2f * Mathf.PI);
        Color c = color;
        c.a = Mathf.Lerp(minimo, intensidad, onda);
        material.SetColor(IdColor, c);

        foreach (Pieza pieza in piezas) DibujarPieza(pieza);
    }

    private void DibujarPieza(Pieza pieza)
    {
        if (pieza.render == null || !pieza.render.enabled || !pieza.render.gameObject.activeInHierarchy) return;

        Mesh malla;
        Matrix4x4 matriz = pieza.render.localToWorldMatrix;
        int primera = 0;
        if (pieza.deformable != null)
        {
            if (pieza.deformable.sharedMesh == null) return;
            malla = pieza.horneada;
            pieza.deformable.BakeMesh(malla, true);
            matriz = pieza.deformable.transform.localToWorldMatrix;
        }
        else
        {
            malla = pieza.filtro != null ? pieza.filtro.sharedMesh : null;
            // Con static batching la malla es la combinada de varios objetos: solo se dibujan las partes de este.
            if (pieza.render.isPartOfStaticBatch) primera = ((MeshRenderer)pieza.render).subMeshStartIndex;
        }
        if (malla == null) return;

        RenderParams parametros = new RenderParams(material)
        {
            layer = pieza.render.gameObject.layer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };

        int cantidad = pieza.render.isPartOfStaticBatch ? pieza.render.sharedMaterials.Length : malla.subMeshCount;
        int fin = Mathf.Min(malla.subMeshCount, primera + cantidad);
        for (int i = primera; i < fin; i++) Graphics.RenderMesh(parametros, malla, i, matriz);
    }

    private void BuscarPiezas()
    {
        SoltarPiezas();
        foreach (GameObject objeto in objetivos)
        {
            if (objeto == null) continue;
            foreach (MeshFilter filtro in objeto.GetComponentsInChildren<MeshFilter>())
            {
                MeshRenderer render = filtro.GetComponent<MeshRenderer>();
                if (render != null && filtro.GetComponent<TMPro.TMP_Text>() == null)
                    piezas.Add(new Pieza { render = render, filtro = filtro });
            }
            foreach (SkinnedMeshRenderer deformable in objeto.GetComponentsInChildren<SkinnedMeshRenderer>())
                piezas.Add(new Pieza { render = deformable, deformable = deformable, horneada = new Mesh { name = "Resaltado" } });
        }
    }

    private void SoltarPiezas()
    {
        foreach (Pieza pieza in piezas)
            if (pieza.horneada != null) Object.Destroy(pieza.horneada);
        piezas.Clear();
    }

    private bool MismosObjetivos(IList<GameObject> objetos)
    {
        int validos = 0;
        for (int i = 0; i < objetos.Count; i++)
        {
            if (objetos[i] == null) continue;
            if (validos >= objetivos.Count || objetivos[validos] != objetos[i]) return false;
            validos++;
        }
        return validos == objetivos.Count;
    }

    private bool PrepararMaterial()
    {
        if (material != null) return true;
        if (sinShader) return false;

        Shader shader = Resources.Load<Shader>("ResaltadoBlanco");
        if (shader == null)
        {
            sinShader = true;
            Debug.LogWarning("ResaltadoParpadeante: falta el shader Resources/ResaltadoBlanco. No habrá parpadeo.");
            return false;
        }
        material = new Material(shader) { hideFlags = HideFlags.DontSave };
        return true;
    }
}
