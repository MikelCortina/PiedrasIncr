using UnityEngine;
using System.Collections.Generic;

public class HoleHandler : MonoBehaviour
{
    [Header("Configuración de Layers")]
    [Tooltip("Despliega el menú y marca TODAS las capas que pueden caer")]
    public LayerMask normalSphereLayers;

    [Tooltip("Despliega el menú y marca SOLO LA CAPA a la que cambiarán al caer")]
    public LayerMask fallingSphereLayer;

    // Usaremos esto para guardar el número real (int) de la capa de caída
    private int fallingLayerIndex;

    // Memoria para recordar la layer original exacta de cada objeto
    private Dictionary<GameObject, int> memoriaLayers = new Dictionary<GameObject, int>();

    private static readonly List<HoleHandler> instancias = new List<HoleHandler>();

    void OnEnable() { instancias.Add(this); }
    void OnDisable() { instancias.Remove(this); }

    /// <summary>
    /// Devuelve su capa original a una piedra que estaba en la zona del agujero (p. ej. al agarrarla
    /// apoyada en el borde: nunca sale del trigger y se quedaría en la capa de caída para siempre).
    /// </summary>
    public static void RestaurarCapa(GameObject raiz)
    {
        if (raiz == null) return;
        foreach (HoleHandler h in instancias)
        {
            if (h == null) continue;
            foreach (Collider c in raiz.GetComponentsInChildren<Collider>(true))
            {
                GameObject go = c.gameObject;
                if (!h.memoriaLayers.TryGetValue(go, out int capaOriginal)) continue;
                if (go.layer == h.fallingLayerIndex) go.layer = capaOriginal;
                h.memoriaLayers.Remove(go);
                h.collidersVigilados.Remove(go);
            }
        }
    }

    void Start()
    {
        // Seguridad: Convertimos el LayerMask desplegable al número 'int' que Unity requiere.
        // OJO: Asegúrate de marcar solo UNA capa en el inspector para 'fallingSphereLayer'
        if (fallingSphereLayer.value != 0)
        {
            fallingLayerIndex = (int)Mathf.Log(fallingSphereLayer.value, 2);
        }
        else
        {
            Debug.LogError("¡Aviso! No has seleccionado ninguna capa en Falling Sphere Layer.");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        GameObject go = other.gameObject;

        // Ya registrado (p. ej. una moneda que vuelve a subir por el agujero): sigue en la capa de caída
        if (memoriaLayers.ContainsKey(go))
        {
            collidersVigilados[go] = other;
            go.layer = fallingLayerIndex;
            return;
        }

        // Magia bitwise: Comprueba si la capa del objeto chocado está marcada dentro de nuestro LayerMask 'normalSphereLayers'
        if ((normalSphereLayers.value & (1 << go.layer)) != 0)
        {
            // Guardamos su layer original en la memoria
            memoriaLayers.Add(go, go.layer);
            collidersVigilados[go] = other;

            // Lo cambiamos a la layer de caída
            go.layer = fallingLayerIndex;
        }
    }

    // OJO: ya no se usa OnTriggerExit. Al cambiarle la capa a algo que está dentro del trigger,
    // Unity 6000.5 lanza un OnTriggerExit falso: la piedra recuperaba su capa a mitad del agujero,
    // chocaba con el suelo por dentro y salía disparada hacia arriba.
    // Ahora cada paso de física se mira por geometría si ha salido de verdad de la esfera.
    private readonly Dictionary<GameObject, Collider> collidersVigilados = new Dictionary<GameObject, Collider>();
    private readonly List<GameObject> paraQuitar = new List<GameObject>();

    void FixedUpdate()
    {
        if (memoriaLayers.Count == 0) return;

        ObtenerZona(out Vector3 centro, out float radio);
        paraQuitar.Clear();

        foreach (KeyValuePair<GameObject, int> par in memoriaLayers)
        {
            GameObject go = par.Key;
            if (go == null) { paraQuitar.Add(go); continue; }

            collidersVigilados.TryGetValue(go, out Collider c);

            // Desactivado o sin collider (cobrada, guardada en un pool...): le devolvemos su capa y la olvidamos
            if (c == null || !c.enabled || !go.activeInHierarchy)
            {
                if (go.layer == fallingLayerIndex) go.layer = par.Value;
                paraQuitar.Add(go);
                continue;
            }

            Bounds b = c.bounds;
            bool dentro = (b.ClosestPoint(centro) - centro).sqrMagnitude <= radio * radio;
            if (dentro) continue;

            if (b.center.y >= centro.y)
            {
                // Ha salido por arriba (rebote, moneda escupida...): vuelve a su capa normal
                if (go.layer == fallingLayerIndex) go.layer = par.Value;
                paraQuitar.Add(go);
            }
            // Si ha salido por abajo se queda en la capa de caída hasta que llegue al DetectorAgujero.
            // Si vuelve a subir y sale por arriba, aquí mismo se le devuelve su capa.
        }

        // (Los objetos destruidos siguen siendo la misma referencia como clave: Remove los encuentra igual)
        foreach (GameObject go in paraQuitar)
        {
            memoriaLayers.Remove(go);
            collidersVigilados.Remove(go);
        }
    }

    void ObtenerZona(out Vector3 centro, out float radio)
    {
        SphereCollider esfera = GetComponent<SphereCollider>();
        if (esfera != null)
        {
            Vector3 s = transform.lossyScale;
            centro = transform.TransformPoint(esfera.center);
            radio = esfera.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            return;
        }

        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            centro = col.bounds.center;
            radio = col.bounds.extents.magnitude;
            return;
        }

        centro = transform.position;
        radio = 0f;
    }
}