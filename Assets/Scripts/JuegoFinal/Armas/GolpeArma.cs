using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Por aquí pasa todo el desgaste de las armas del juego final. Un "golpe" es un uso del arma sobre una o varias
/// piedras a la vez; quien quiera reaccionar (la cadena, sonidos...) escucha OnGolpe sin conocer el arma.
/// </summary>
public static class GolpeArma
{
    /// <summary>(piedras golpeadas, dureza que se le ha quitado a cada una, golpes: 1 = un golpe entero; daño continuo = segundos).</summary>
    public static event Action<List<DesgastePiedra>, float, float> OnGolpe;

    private static readonly Collider[] buffer = new Collider[512];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { OnGolpe = null; }

    public static void Golpear(List<DesgastePiedra> piedras, float dureza)
    {
        if (piedras.Count == 0) return;
        foreach (DesgastePiedra piedra in piedras) piedra.QuitarDureza(dureza);
        OnGolpe?.Invoke(piedras, dureza, 1f);
    }

    /// <summary>Daño continuo: se llama cada frame (o cada paso de física) con su deltaTime.</summary>
    public static void Desgastar(List<DesgastePiedra> piedras, float durezaPorSegundo, float deltaTime)
    {
        if (piedras.Count == 0) return;
        foreach (DesgastePiedra piedra in piedras) piedra.QuitarDureza(durezaPorSegundo * deltaTime);
        OnGolpe?.Invoke(piedras, durezaPorSegundo * deltaTime, deltaTime);
    }

    /// <summary>Piedras sueltas dentro de una esfera (sin las que lleva el jugador en la mano). Rellena 'salida'.</summary>
    public static void PiedrasEn(Vector3 centro, float radio, List<DesgastePiedra> salida)
    {
        salida.Clear();
        int n = Physics.OverlapSphereNonAlloc(centro, radio, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            DesgastePiedra piedra = PiedraDe(buffer[i]);
            if (piedra != null && !salida.Contains(piedra)) salida.Add(piedra);
        }
    }

    /// <summary>La piedra a la que pertenece un collider, o null si no es una piedra que se pueda golpear.</summary>
    public static DesgastePiedra PiedraDe(Collider c)
    {
        Rigidbody rb = c != null ? c.attachedRigidbody : null;
        if (rb == null || !rb.TryGetComponent(out DesgastePiedra piedra)) return null;
        if (rb.TryGetComponent(out RescateVacioPiedra rescate) && rescate.ProtegidaContraGolpes) return null;
        return piedra;
    }

    /// <summary>Despierta la piedra (las quietas se duermen en kinemático) y dice si ya se le puede aplicar fuerza.</summary>
    public static bool Despertar(Rigidbody rb)
    {
        if (rb == null || !rb.detectCollisions) return false; // sin colisiones: la lleva el jugador
        if (rb.TryGetComponent(out DeformacionPiedra malla)) malla.Despertar();
        return !rb.isKinematic;
    }
}
