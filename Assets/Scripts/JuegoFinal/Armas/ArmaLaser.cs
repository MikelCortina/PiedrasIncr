using System.Collections.Generic;
using UnityEngine;

/// <summary>Láser: desgasta sin parar todas las piedras en línea (no las mueve). Se calienta: 5 s de uso y 2 s de enfriado.</summary>
public class ArmaLaser : ArmaBase
{
    [Header("Rayo")]
    [Tooltip("Dureza por segundo a cada piedra, por nivel.")]
    public float[] durezaPorSegundo = { 8f, 12f, 18f, 26f, 38f };
    [Min(1f)] public float alcance = 25f;
    [Tooltip("Grosor del rayo al buscar piedras: más alto, más fácil acertar.")]
    [Min(0.01f)] public float radioRayo = 0.25f;

    [Header("Calor")]
    [Min(0.1f)] public float segundosHastaCalentarse = 5f;
    [Min(0.1f)] public float segundosEnfriando = 2f;

    public override string Id => EconomiaJuego.IdsJuego.Laser;
    public override EfectoMejora[] Efectos => new[] { EfectoMejora.DeLista("Desgaste por segundo", durezaPorSegundo) };
    public override float Indicador => calor > 0f ? calor : -1f;

    private readonly List<DesgastePiedra> piedras = new List<DesgastePiedra>();
    private readonly RaycastHit[] golpes = new RaycastHit[128];
    private LineRenderer rayo;
    private float calor;         // 0 = frío, 1 = se ha pasado
    private bool sobrecalentado; // hasta enfriarse del todo no vuelve a disparar

    protected override void Awake()
    {
        base.Awake();
        rayo = CrearLinea("Rayo láser", color, 0.08f);
        rayo.positionCount = 2;
    }

    private void OnDestroy() { if (rayo != null) Destroy(rayo.gameObject); }

    protected override void AlCambiarEquipada(bool equipada) { rayo.enabled = false; }

    protected override void Update()
    {
        // Se enfría también guardado; AlUsar lo vuelve a subir si está disparando.
        bool disparaba = rayo.enabled;
        base.Update();
        if (!rayo.enabled && !disparaba) calor = Mathf.MoveTowards(calor, 0f, Time.deltaTime / segundosEnfriando);
        if (calor <= 0f) sobrecalentado = false;
    }

    protected override void AlUsar(bool puede)
    {
        bool dispara = puede && !sobrecalentado && Input.GetMouseButton(0);
        rayo.enabled = dispara;
        if (!dispara) return;

        calor += Time.deltaTime / segundosHastaCalentarse;
        if (calor >= 1f)
        {
            calor = 1f;
            sobrecalentado = true;
            rayo.enabled = false;
            SonidoProcedural.Reproducir(SonidoProcedural.ClicVacio(), 0.6f);
            return;
        }

        float fin = BuscarPiedras();
        GolpeArma.Desgastar(piedras, DeNivel(durezaPorSegundo), Time.deltaTime);
        rayo.SetPosition(0, transform.position + Camara.forward * 0.3f);
        rayo.SetPosition(1, Camara.position + Camara.forward * fin);
        rayo.widthMultiplier = 0.08f + 0.03f * Mathf.Sin(Time.time * 60f);
    }

    // Piedras en línea hasta la primera pared. Devuelve dónde acaba el rayo.
    private float BuscarPiedras()
    {
        piedras.Clear();
        float pared = alcance;
        int n = Physics.RaycastNonAlloc(Camara.position, Camara.forward, golpes, alcance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = golpes[i].collider;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue; // monedas, piedras sueltas: no tapan
            if (GolpeArma.PiedraDe(c) != null || c.CompareTag("Piedra")) continue;
            if (Jugador != null && c.transform.IsChildOf(Jugador.transform)) continue;
            pared = Mathf.Min(pared, golpes[i].distance);
        }

        n = Physics.SphereCastNonAlloc(Camara.position, radioRayo, Camara.forward, golpes, pared, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            DesgastePiedra piedra = GolpeArma.PiedraDe(golpes[i].collider);
            if (piedra != null && !piedras.Contains(piedra)) piedras.Add(piedra);
        }
        return pared;
    }
}
