using UnityEngine;

/// <summary>Refinería: una esfera da el triple de gasolina y ninguna moneda.</summary>
public class Refineria : MaquinaEsferas
{
    [Header("Refinería")]
    [Min(1f)] public float multiplicadorGasolina = 3f;
    public ContadorGasolinera tanque;

    protected override bool Acepta(TipoPiedra tipo) => true;

    protected override void Tragar(TipoPiedra tipo, bool dorada)
    {
        if (tanque == null) tanque = FindAnyObjectByType<ContadorGasolinera>();
        // La dorada da la misma gasolina: aquí se pierde su premio en monedas.
        if (tanque != null) tanque.AgregarFraccion(JuegoFinal.Economia.GasolinaDe(tipo) * multiplicadorGasolina);
    }
}
