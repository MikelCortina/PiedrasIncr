using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base de las máquinas en las que se meten esferas acabadas (fusionadora y refinería). Va en el trigger de la boca.
/// Rechaza lo que no está al 100 % o lo que la máquina no acepta.
/// </summary>
public abstract class MaquinaEsferas : BocaMaquina
{
    // Destroy no es inmediato: que no cuente dos veces.
    private readonly HashSet<DesgastePiedra> tragadas = new HashSet<DesgastePiedra>();

    protected override bool YaDentro(DesgastePiedra piedra) => tragadas.Contains(piedra);
    protected override bool Acepta(DesgastePiedra piedra, TipoPiedra tipo) => piedra.EsEsferaPerfecta && Acepta(tipo);

    protected override void Meter(DesgastePiedra piedra, TipoPiedra tipo)
    {
        tragadas.RemoveWhere(p => p == null);
        tragadas.Add(piedra);
        bool dorada = PiedraConTipo.EsDorada(piedra);
        Destroy(piedra.gameObject);
        Tragar(tipo, dorada);
    }

    protected abstract bool Acepta(TipoPiedra tipo);
    protected abstract void Tragar(TipoPiedra tipo, bool dorada);
}
