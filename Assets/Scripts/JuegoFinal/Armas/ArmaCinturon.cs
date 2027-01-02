using UnityEngine;

/// <summary>
/// Cinturón orbital: con él en la mano, las piedras cercanas giran a tu alrededor y se pulen mientras caminas.
/// Clic: las lanza todas hacia donde miras. Al guardarlo, caen al suelo a tu lado.
/// </summary>
public class ArmaCinturon : ArmaBase
{
    [Header("Niveles")]
    public float[] piedrasPorNivel = { 16f, 17f, 18f, 19f, 20f };
    public float[] durezaPorSegundo = { 1.5f, 2f, 2.5f, 3f, 3.5f };

    [Header("Órbita")]
    [Min(1f)] public float radioAtraccion = 6f;
    [Min(1f)] public float radioOrbita = 3f;
    [Tooltip("Piedras en cada anillo. Las que no caben giran en otro anillo más ancho.")]
    [Min(3)] public int piedrasPorAnillo = 10;
    public float separacionAnillos = 1.5f;
    public float gradosPorSegundo = 70f;
    public float altura = 0.4f;

    [Header("Lanzar")]
    [Min(1f)] public float velocidadLanzamiento = 22f;
    [Tooltip("Tiempo sin atraer piedras tras lanzar, para que se alejen.")]
    [Min(0f)] public float segundosSinAtraer = 2f;

    public override string Id => EconomiaJuego.IdsJuego.CinturonOrbital;
    public override EfectoMejora[] Efectos => new[] { EfectoMejora.DeLista("Piedras a la vez", piedrasPorNivel), EfectoMejora.DeLista("Desgaste por segundo", durezaPorSegundo) };

    private readonly PiedrasCautivas piedras = new PiedrasCautivas();
    private float angulo;
    private float atraeDesde;
    private float proximaBusqueda;

    private Vector3 Centro => (Jugador != null ? Jugador.transform.position : transform.position) + Vector3.up * altura;

    protected override void AlUsar(bool puede)
    {
        piedras.Limpiar();
        if (puede && Input.GetMouseButtonDown(0) && piedras.Cantidad > 0) { Lanzar(); return; }
        if (Time.time < atraeDesde || Time.time < proximaBusqueda) return;
        proximaBusqueda = Time.time + 0.25f;
        piedras.Atraer(Centro, radioAtraccion, Mathf.RoundToInt(DeNivel(piedrasPorNivel)));
    }

    private void LateUpdate()
    {
        piedras.Limpiar();
        if (piedras.Cantidad == 0 || Time.timeScale <= 0f) return;
        angulo += gradosPorSegundo * Time.deltaTime;
        for (int i = 0; i < piedras.Cantidad; i++) piedras.Mover(i, Sitio(i), 8f, Time.deltaTime);
        piedras.Desgastar(DeNivel(durezaPorSegundo), Time.deltaTime);
    }

    private Vector3 Sitio(int i)
    {
        int anillo = i / piedrasPorAnillo;
        int enAnillo = Mathf.Min(piedrasPorAnillo, piedras.Cantidad - anillo * piedrasPorAnillo);
        float a = (angulo * (anillo % 2 == 0 ? 1f : -1f) + 360f * (i % piedrasPorAnillo) / enAnillo) * Mathf.Deg2Rad;
        float r = radioOrbita + anillo * separacionAnillos;
        return Centro + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a * 2f) * 0.25f, Mathf.Sin(a) * r);
    }

    private void Lanzar()
    {
        atraeDesde = Time.time + segundosSinAtraer;
        while (piedras.Cantidad > 0)
        {
            Vector3 p = PiedrasCautivas.SinAtravesar(Centro, piedras[0].transform.position);
            // Todas convergen un poco delante, para que lleguen juntas al agujero.
            Vector3 objetivo = Camara.position + Camara.forward * 25f;
            piedras.Soltar(0, p, (objetivo - p).normalized * velocidadLanzamiento + Vector3.up * 2f);
        }
        if (CameraShake.Instancia != null) CameraShake.Instancia.Temblar(0.12f, 0.05f);
        SonidoProcedural.Reproducir(SonidoProcedural.Pulso(), 0.7f);
    }

    protected override void AlCambiarEquipada(bool equipada) { if (!equipada) Dejar(); }
    private void OnDisable() { Dejar(); }

    private void Dejar()
    {
        piedras.Limpiar();
        while (piedras.Cantidad > 0)
            piedras.Soltar(0, PiedrasCautivas.SinAtravesar(Centro, piedras[0].transform.position), Vector3.zero);
    }
}
