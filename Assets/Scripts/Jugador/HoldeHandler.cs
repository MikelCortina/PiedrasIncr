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

    private AgujeroSimple agujero;

    private void OnTriggerEnter(Collider other)
    {
        // Monedas (también las lanzadas con la mano o el fusil, que no llevan el tag Coin ni la capa de las piedras):
        // no pasan por la rejilla y se quedaban encima. Salen por la ranura del PayZone, como las que caen dentro.
        Moneda moneda = other.GetComponentInParent<Moneda>();
        if (moneda == null && other.attachedRigidbody != null) moneda = other.attachedRigidbody.GetComponent<Moneda>();
        if (moneda != null)
        {
            if (agujero == null) agujero = GetComponentInParent<AgujeroSimple>();
            if (agujero == null)
            {
                // Sin AgujeroSimple en los padres: el de la gasolinera, solo si este agujero es el suyo (está cerca).
                AgujeroSimple cercano = FindAnyObjectByType<AgujeroSimple>();
                if (cercano != null && Vector3.Distance(cercano.transform.position, transform.position) < 15f) agujero = cercano;
            }
            if (agujero != null)
                agujero.RebotarMoneda(other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : moneda.gameObject);
            return;
        }

        // Magia bitwise: Comprueba si la capa del objeto chocado está marcada dentro de nuestro LayerMask 'normalSphereLayers'
        if ((normalSphereLayers.value & (1 << other.gameObject.layer)) != 0)
        {
            // Guardamos su layer original en la memoria
            if (!memoriaLayers.ContainsKey(other.gameObject))
            {
                memoriaLayers.Add(other.gameObject, other.gameObject.layer);
            }

            // Lo cambiamos a la layer de caída
            other.gameObject.layer = fallingLayerIndex;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        // Si este objeto está registrado en nuestra memoria...
        if (memoriaLayers.ContainsKey(other.gameObject))
        {
            // Solo se la restauramos si actualmente tiene la layer de caída
            if (other.gameObject.layer == fallingLayerIndex)
            {
                other.gameObject.layer = memoriaLayers[other.gameObject];
            }

            // Lo borramos de la memoria
            memoriaLayers.Remove(other.gameObject);
        }
    }
}