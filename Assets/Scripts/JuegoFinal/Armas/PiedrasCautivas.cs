using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Piedras que un arma lleva consigo (cinturón, bola imán, portal). Mientras son cautivas no chocan ni caen:
/// el arma dice dónde va cada una. Al soltarlas vuelven a ser piedras normales.
/// </summary>
public class PiedrasCautivas
{
    private static readonly HashSet<DesgastePiedra> todas = new HashSet<DesgastePiedra>();
    // Recién soltadas: un rato sin poder cogerlas, o un arma cerca del agujero las recogería mientras caen.
    private static readonly Dictionary<DesgastePiedra, float> libresHasta = new Dictionary<DesgastePiedra, float>();
    private const float SegundosLibres = 3f;

    private readonly List<DesgastePiedra> piedras = new List<DesgastePiedra>();
    private readonly List<DesgastePiedra> cercanas = new List<DesgastePiedra>();

    public int Cantidad => piedras.Count;
    public DesgastePiedra this[int i] => piedras[i];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { todas.Clear(); libresHasta.Clear(); }

    /// <summary>Captura las piedras sueltas de alrededor hasta llegar a 'maximo'. Devuelve cuántas ha cogido.</summary>
    public int Atraer(Vector3 centro, float radio, int maximo, bool tambienPerfectas = true)
    {
        if (piedras.Count >= maximo) return 0;
        GolpeArma.PiedrasEn(centro, radio, cercanas);
        int antes = piedras.Count;
        foreach (DesgastePiedra piedra in cercanas)
        {
            if (piedras.Count >= maximo) break;
            if (!tambienPerfectas && piedra.EsEsferaPerfecta) continue;
            Capturar(piedra);
        }
        return piedras.Count - antes;
    }

    private void Capturar(DesgastePiedra piedra)
    {
        // Las que lleva un bot, el jugador u otra arma no se tocan.
        if (piedra.transform.parent != null || !piedra.TryGetComponent(out Rigidbody rb) || !rb.detectCollisions) return;
        if (libresHasta.TryGetValue(piedra, out float hasta) && Time.time < hasta) return;
        if (!todas.Add(piedra)) return;
        libresHasta.Remove(piedra);
        if (piedra.TryGetComponent(out RescateVacioPiedra rescate)) rescate.NotificarRecogida();
        HoleHandler.RestaurarCapa(piedra.gameObject);
        rb.isKinematic = true;
        rb.detectCollisions = false;
        piedras.Add(piedra);
    }

    /// <summary>Quita de la lista las que ya no existen. Llamar antes de recorrerlas.</summary>
    public void Limpiar()
    {
        if (piedras.RemoveAll(p => p == null) > 0) todas.RemoveWhere(p => p == null);
    }

    public void Desgastar(float durezaPorSegundo, float deltaTime) => GolpeArma.Desgastar(piedras, durezaPorSegundo, deltaTime);

    /// <summary>Lleva la piedra i hacia un sitio, con suavidad y girando sobre sí misma.</summary>
    public void Mover(int i, Vector3 destino, float suavidad, float deltaTime)
    {
        Transform t = piedras[i].transform;
        t.position = Vector3.Lerp(t.position, destino, 1f - Mathf.Exp(-suavidad * deltaTime));
        t.Rotate(new Vector3(70f, 110f, 0f) * deltaTime, Space.World);
    }

    /// <summary>Suelta la piedra i en un sitio y con una velocidad.</summary>
    public DesgastePiedra Soltar(int i, Vector3 posicion, Vector3 velocidad)
    {
        DesgastePiedra piedra = piedras[i];
        piedras.RemoveAt(i);
        todas.Remove(piedra);
        if (piedra == null || !piedra.TryGetComponent(out Rigidbody rb)) return null;

        libresHasta[piedra] = Time.time + SegundosLibres;
        piedra.transform.position = posicion;
        rb.position = posicion;
        rb.detectCollisions = true;
        rb.isKinematic = false;
        rb.useGravity = true;
        if (piedra.TryGetComponent(out RescateVacioPiedra rescate)) rescate.NotificarLiberacion();
        GolpeArma.Despertar(rb);
        rb.linearVelocity = velocidad;
        return piedra;
    }

    /// <summary>Punto entre 'desde' y 'hasta' que no queda al otro lado de una pared.</summary>
    public static Vector3 SinAtravesar(Vector3 desde, Vector3 hasta, float margen = 0.6f)
    {
        Vector3 recorrido = hasta - desde;
        float largo = recorrido.magnitude;
        if (largo < 0.01f) return hasta;
        Vector3 direccion = recorrido / largo;
        foreach (RaycastHit golpe in Physics.RaycastAll(desde, direccion, largo + margen, ~0, QueryTriggerInteraction.Ignore))
        {
            // Solo lo fijo: ni el jugador ni cosas sueltas.
            if (golpe.collider.attachedRigidbody != null || golpe.collider is CharacterController || golpe.collider.CompareTag("Player")) continue;
            largo = Mathf.Min(largo, Mathf.Max(0f, golpe.distance - margen));
        }
        return desde + direccion * largo;
    }
}
