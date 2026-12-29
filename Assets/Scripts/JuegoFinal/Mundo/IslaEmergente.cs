using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PiedrasIncr.Audio;

/// <summary>
/// Isla que espera bajo el vacío y sube cuando se cumple su condición (una compra, un número de piedras en el agujero
/// o un misil). Colócala en la escena en su sitio FINAL: al empezar baja sola. Al cargar partida aparece ya arriba.
/// </summary>
public class IslaEmergente : MonoBehaviour
{
    public enum Condicion { MejoraComprada, PiedrasEnAgujero, MisilesLanzados }

    [Tooltip("Nombre único para el guardado. No cambiarlo una vez publicado.")]
    public string id = "isla";

    [Header("Cuándo sube")]
    public Condicion condicion = Condicion.MejoraComprada;
    [Tooltip("Id de EconomiaJuego (Desgastadora, Fusionadora, Refineria...). Solo con 'Mejora Comprada'.")]
    public string idMejora = "";
    [Tooltip("Piedras o misiles que hacen falta (o nivel de la mejora).")]
    [Min(1)] public int cantidad = 1;

    [Header("Cómo sube")]
    [Min(1f)] public float profundidad = 80f;
    [Min(0.1f)] public float segundos = 4f;
    public AnimationCurve curva = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Min(0f)] public float temblor = 0.03f;
    [SoundName] public string sonido = "";

    public bool Arriba { get; private set; }

    private static readonly List<IslaEmergente> islas = new List<IslaEmergente>();
    private static int piedrasEnAgujero;

    private Vector3 sitioFinal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { islas.Clear(); piedrasEnAgujero = 0; }

    private void Awake()
    {
        if (islas.Count == 0) piedrasEnAgujero = 0; // primera isla de la escena: partida nueva
        islas.Add(this);
        sitioFinal = transform.position;
        transform.position = sitioFinal + Vector3.down * profundidad;
        if (islas.Exists(i => i != this && i.id == id)) Debug.LogError("Hay dos islas con el id '" + id + "': el guardado las confundirá.", this);
    }

    private void OnEnable() { AgujeroSimple.OnPiedraRecibida += AlEntrarPiedra; }
    private void OnDisable() { AgujeroSimple.OnPiedraRecibida -= AlEntrarPiedra; }
    private void OnDestroy() { islas.Remove(this); }

    private void AlEntrarPiedra(GameObject piedra, float pureza, int monedas)
    {
        // Todas las islas oyen el evento: solo cuenta la primera de la lista.
        if (islas.Count > 0 && islas[0] == this) piedrasEnAgujero++;
    }

    private void Update()
    {
        // Barato (un par de comparaciones por isla) y así no depende del orden de los eventos ni de la carga.
        if (!Arriba && Cumplida()) StartCoroutine(Subir());
    }

    /// <summary>La sube sin esperar a su condición (pruebas, eventos).</summary>
    public void SubirYa()
    {
        if (!Arriba) StartCoroutine(Subir());
    }

    private bool Cumplida()
    {
        switch (condicion)
        {
            case Condicion.MejoraComprada: return NivelesMejoras.Nivel(idMejora) >= cantidad;
            case Condicion.PiedrasEnAgujero: return piedrasEnAgujero >= cantidad;
            default: return JuegoFinal.MisilesLanzados >= cantidad;
        }
    }

    private IEnumerator Subir()
    {
        Arriba = true; // desde ya: si se guarda a media subida, al cargar estará arriba
        if (!string.IsNullOrEmpty(sonido)) AudioManager.Play(sonido, sitioFinal);
        if (CameraShake.Instancia != null && temblor > 0f) CameraShake.Instancia.Temblar(segundos, temblor);

        Vector3 abajo = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / segundos)
        {
            transform.position = Vector3.LerpUnclamped(abajo, sitioFinal, curva.Evaluate(t));
            yield return null;
        }
        transform.position = sitioFinal;
        Physics.SyncTransforms();
    }

    // ---------------------------------------------------------------- Guardado

    public static int PiedrasEnAgujero => piedrasEnAgujero;

    public static List<string> CapturarArriba()
    {
        List<string> ids = new List<string>();
        foreach (IslaEmergente isla in islas) if (isla.Arriba) ids.Add(isla.id);
        return ids;
    }

    /// <summary>Pone arriba, sin animación, las islas guardadas.</summary>
    public static void Restaurar(List<string> ids, int piedras)
    {
        piedrasEnAgujero = Mathf.Max(0, piedras);
        if (ids == null) return;
        foreach (IslaEmergente isla in islas)
        {
            if (!ids.Contains(isla.id)) continue;
            isla.StopAllCoroutines();
            isla.Arriba = true;
            isla.transform.position = isla.sitioFinal;
        }
        Physics.SyncTransforms();
    }
}
