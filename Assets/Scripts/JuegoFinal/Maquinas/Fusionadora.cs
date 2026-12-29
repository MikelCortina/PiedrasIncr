using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Fusionadora: 3 esferas iguales dan 1 esfera perfecta del tipo siguiente. Nunca pasa del tipo más nuevo que ya ha
/// soltado la luna. Lleva la cuenta de cada tipo por separado: mezclar no pierde nada.
/// </summary>
public class Fusionadora : MaquinaEsferas
{
    [Header("Fusionadora")]
    [Min(2)] public int esferasPorFusion = 3;
    [Tooltip("Por dónde sale la esfera nueva. Vacío = encima de la boca.")]
    public Transform salida;
    public float impulsoSalida = 4f;
    [Tooltip("Opcional: cuenta de la última esfera metida.")]
    public TMP_Text pantalla;

    private readonly Dictionary<int, int> metidas = new Dictionary<int, int>();
    private LluviaMeteoritos lluvia;

    public int Metidas(int tipo) => metidas.TryGetValue(tipo, out int n) ? n : 0;

    // El siguiente tiene que haberlo soltado ya la luna.
    protected override bool Acepta(TipoPiedra tipo) => tipo.numero < JuegoFinal.TipoDeLaLluvia.numero;

    protected override void Tragar(TipoPiedra tipo, bool dorada)
    {
        int n = Metidas(tipo.numero) + 1;
        if (n >= esferasPorFusion)
        {
            n = 0;
            Sacar(JuegoFinal.Economia.Tipo(tipo.numero + 1));
        }
        metidas[tipo.numero] = n;
        if (pantalla != null) pantalla.text = tipo.nombre.ToUpperInvariant() + "\n" + n + " / " + esferasPorFusion;
    }

    private void Sacar(TipoPiedra tipo)
    {
        if (lluvia == null) lluvia = FindAnyObjectByType<LluviaMeteoritos>();
        if (lluvia == null || lluvia.PrefabPiedraBase == null) { Debug.LogError("Fusionadora: no encuentro el prefab de la piedra (LluviaMeteoritos).", this); return; }

        Vector3 punto = salida != null ? salida.position : transform.position + Vector3.up * 3f + transform.forward * 3f;
        Vector3 hacia = salida != null ? salida.forward : transform.forward;
        GameObject piedra = Instantiate(lluvia.PrefabPiedraBase, punto, Quaternion.identity);
        if (piedra.TryGetComponent(out MeteoritoVisual visual)) visual.MarcarComoAterrizado();
        PiedraConTipo.Poner(piedra, tipo, false);
        if (piedra.TryGetComponent(out DesgastePiedra desgaste)) desgaste.Restaurar(1f, true);
        if (piedra.TryGetComponent(out Rigidbody rb))
        {
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.linearVelocity = hacia * impulsoSalida + Vector3.up * 2f;
            if (GestorPiedras.Instancia != null) GestorPiedras.Instancia.RegistrarPiedra(rb);
        }
        SonidoProcedural.Reproducir(SonidoProcedural.Lista(), 0.7f);
    }

    // ---------------------------------------------------------------- Guardado

    /// <summary>Esferas a medias, por tipo (posición 0 = lunar).</summary>
    public List<int> Capturar()
    {
        List<int> lista = new List<int>();
        for (int i = 1; i <= JuegoFinal.Economia.CantidadTipos; i++) lista.Add(Metidas(i));
        return lista;
    }

    public void Restaurar(List<int> lista)
    {
        metidas.Clear();
        if (lista == null) return;
        for (int i = 0; i < lista.Count; i++) metidas[i + 1] = Mathf.Clamp(lista[i], 0, esferasPorFusion - 1);
    }
}
