using System;
using UnityEngine;

/// <summary>
/// Solo CAPTURA y VALIDA la ultima pose segura actual del jugador.
/// Si en este instante no pisa suelo seguro, usa la ultima posicion
/// segura que conoce RescateVacioJugador.
/// No modifica Transform, CharacterController ni el rescate del vacio.
/// El restablecimiento de posicion llegara al integrar la carga global.
/// </summary>
public static class PlayerSaveAdapter
{
    public static void Capture(GameObject player, GameSaveData save)
    {
        if (player == null)
            throw new ArgumentNullException(nameof(player));
        if (save == null)
            throw new ArgumentNullException(nameof(save));

        CharacterController controller = player.GetComponent<CharacterController>();
        MovimientoPersonaje movement = player.GetComponent<MovimientoPersonaje>();
        RescateVacioJugador rescue = player.GetComponent<RescateVacioJugador>();

        if (controller == null || movement == null)
            throw new InvalidOperationException("El jugador necesita CharacterController y MovimientoPersonaje.");

        Vector3 pos;
        string motivo = MotivoPoseNoSegura(controller, movement, rescue);
        if (motivo == null)
        {
            pos = player.transform.position;
        }
        else if (rescue != null && rescue.TieneSueloSeguro)
        {
            // Saltando, en un rescate o sobre un suelo fuera de capasSuelo:
            // guardar la ultima posicion segura conocida en vez de fallar.
            pos = rescue.UltimaPosicionSegura;
        }
        else
        {
            throw new InvalidOperationException(motivo);
        }

        float yaw = player.transform.eulerAngles.y;
        var snapshot = new PlayerSaveData
        {
            hasSafePosition = true,
            positionX = pos.x,
            positionY = pos.y,
            positionZ = pos.z,
            yawDegrees = yaw
        };
        Validate(snapshot);
        save.player = snapshot;
    }

    public static void Validate(PlayerSaveData snapshot)
    {
        if (snapshot == null || !snapshot.hasSafePosition)
            throw new InvalidOperationException("Esta partida todavia no tiene una posicion segura guardada.");
        if (!Finite(snapshot.positionX) || !Finite(snapshot.positionY) ||
            !Finite(snapshot.positionZ) || !Finite(snapshot.yawDegrees) ||
            snapshot.yawDegrees < 0f || snapshot.yawDegrees > 360f)
            throw new InvalidOperationException("La posicion u orientacion del jugador es invalida.");
    }

    public static Vector3 GetSavedPosition(PlayerSaveData snapshot)
    {
        Validate(snapshot);
        return new Vector3(snapshot.positionX, snapshot.positionY, snapshot.positionZ);
    }

    /// <summary>Null si la pose actual es segura; si no, el motivo.</summary>
    private static string MotivoPoseNoSegura(
        CharacterController controller,
        MovimientoPersonaje movement,
        RescateVacioJugador rescue)
    {
        if (!controller.enabled || !controller.isGrounded || !movement.SueloDetectado)
            return "Ponte sobre suelo firme antes de capturar la posicion.";
        if (rescue != null && rescue.RescateActivo)
            return "No se puede guardar la posicion durante un rescate.";

        Collider floor = movement.ColliderSueloDetectado;
        if (floor == null)
            return "No se ha encontrado el suelo confirmado del jugador.";

        if (rescue != null)
        {
            if ((rescue.capasSuelo.value & (1 << floor.gameObject.layer)) == 0)
                return "El suelo actual no es valido para el sistema de rescate.";
            if (rescue.respetarPendienteMaxima &&
                Vector3.Angle(movement.NormalSueloDetectado, Vector3.up) > controller.slopeLimit)
                return "La pendiente no es segura para guardar la posicion.";
        }

        return null;
    }

    private static bool Finite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
