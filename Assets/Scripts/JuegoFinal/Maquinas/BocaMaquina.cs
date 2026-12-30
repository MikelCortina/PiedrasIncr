using UnityEngine;
using PiedrasIncr.Audio;

/// <summary>
/// La boca de una máquina: un trigger en el que caen piedras. Cada máquina dice cuáles acepta y qué hace con ellas;
/// lo que no acepta lo devuelve con un rebote y un sonido.
/// </summary>
[RequireComponent(typeof(Collider))]
public abstract class BocaMaquina : MonoBehaviour
{
    [Header("Boca")]
    [Tooltip("Velocidad con la que devuelve lo que no acepta.")]
    public float reboteLateral = 5f;
    public float reboteArriba = 4f;
    [SoundName] public string sonidoAceptada = "";
    [SoundName] public string sonidoRechazo = "ErrorFisionador";

    private float proximoSonidoRechazo;

    private void OnTriggerEnter(Collider otro)
    {
        DesgastePiedra piedra = otro.GetComponentInParent<DesgastePiedra>();
        if (piedra == null || YaDentro(piedra)) return;

        TipoPiedra tipo = PiedraConTipo.De(piedra);
        if (tipo == null || !Acepta(piedra, tipo)) { Rechazar(piedra); return; }

        if (!string.IsNullOrEmpty(sonidoAceptada)) AudioManager.Play(sonidoAceptada, transform.position);
        else SonidoProcedural.Reproducir(SonidoProcedural.Subir(1), 0.5f);
        Meter(piedra, tipo);
    }

    /// <summary>Una piedra puede tener varios colliders: que no cuente dos veces.</summary>
    protected abstract bool YaDentro(DesgastePiedra piedra);
    protected abstract bool Acepta(DesgastePiedra piedra, TipoPiedra tipo);
    protected abstract void Meter(DesgastePiedra piedra, TipoPiedra tipo);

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
