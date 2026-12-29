using System.Collections.Generic;
using UnityEngine;
using PiedrasIncr.Audio;

/// <summary>
/// Base de las máquinas en las que se meten esferas acabadas (fusionadora y refinería). Va en el trigger de la boca.
/// Rechaza lo que no está al 100 % o lo que la máquina no acepta.
/// </summary>
[RequireComponent(typeof(Collider))]
public abstract class MaquinaEsferas : MonoBehaviour
{
    [Header("Boca")]
    [Tooltip("Velocidad con la que devuelve lo que no acepta.")]
    public float reboteLateral = 5f;
    public float reboteArriba = 4f;
    [SoundName] public string sonidoAceptada = "";
    [SoundName] public string sonidoRechazo = "ErrorFisionador";

    // Una piedra puede tener varios colliders y Destroy no es inmediato: que no cuente dos veces.
    private readonly HashSet<DesgastePiedra> tragadas = new HashSet<DesgastePiedra>();
    private float proximoSonidoRechazo;

    private void OnTriggerEnter(Collider otro)
    {
        DesgastePiedra piedra = otro.GetComponentInParent<DesgastePiedra>();
        if (piedra == null || tragadas.Contains(piedra)) return;

        TipoPiedra tipo = PiedraConTipo.De(piedra);
        if (tipo == null || !piedra.EsEsferaPerfecta || !Acepta(tipo)) { Rechazar(piedra); return; }

        tragadas.RemoveWhere(p => p == null);
        tragadas.Add(piedra);
        bool dorada = PiedraConTipo.EsDorada(piedra);
        Destroy(piedra.gameObject);
        if (!string.IsNullOrEmpty(sonidoAceptada)) AudioManager.Play(sonidoAceptada, transform.position);
        else SonidoProcedural.Reproducir(SonidoProcedural.Subir(1), 0.5f);
        Tragar(tipo, dorada);
    }

    protected abstract bool Acepta(TipoPiedra tipo);
    protected abstract void Tragar(TipoPiedra tipo, bool dorada);

    private void Rechazar(DesgastePiedra piedra)
    {
        if (piedra.TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
        {
            Vector3 fuera = Vector3.ProjectOnPlane(rb.position - transform.position, Vector3.up);
            if (fuera.sqrMagnitude < 0.0001f) fuera = transform.forward;
            rb.linearVelocity = fuera.normalized * reboteLateral + Vector3.up * reboteArriba;
        }
        if (Time.time < proximoSonidoRechazo || string.IsNullOrEmpty(sonidoRechazo)) return;
        proximoSonidoRechazo = Time.time + 0.2f;
        AudioManager.Play(sonidoRechazo, transform.position);
    }
}
