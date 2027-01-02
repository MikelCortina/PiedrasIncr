using System.Collections.Generic;
using UnityEngine;

/// <summary>Mazo: golpea el suelo y desgasta todas las piedras de alrededor. Las hace saltar un poco sin dispersarlas.</summary>
public class ArmaMazo : ArmaBase
{
    [Header("Golpe")]
    [Tooltip("Dureza que quita a cada piedra en cada nivel.")]
    public float[] durezaPorNivel = { 2f, 3f, 4f, 5f, 6f };
    [Min(0.1f)] public float radio = 3f;
    [Min(0.05f)] public float segundosEntreGolpes = 1.2f;
    [Tooltip("Hasta dónde se puede golpear el suelo, desde la cámara.")]
    [Min(1f)] public float alcance = 4f;
    [Tooltip("Velocidad (m/s) hacia arriba que se da a las piedras.")]
    [Min(0f)] public float salto = 2.5f;

    public override string Id => EconomiaJuego.IdsJuego.Mazo;
    public override EfectoMejora[] Efectos => new[] { EfectoMejora.DeLista("Desgaste por golpe", durezaPorNivel) };
    public override float Indicador => Time.time < listoEn ? 1f - (listoEn - Time.time) / segundosEntreGolpes : -1f;

    private readonly List<DesgastePiedra> piedras = new List<DesgastePiedra>();
    private const float DuracionOnda = 0.35f;
    private const int PuntosOnda = 40;
    private LineRenderer onda;
    private Vector3 centroOnda;
    private float inicioOnda = -99f;
    private float listoEn;

    protected override void Awake()
    {
        base.Awake();
        onda = CrearLinea("Onda del mazo", color, 0.12f);
        onda.loop = true;
        onda.positionCount = PuntosOnda;
    }

    private void OnDestroy() { if (onda != null) Destroy(onda.gameObject); }

    protected override void Update()
    {
        base.Update();
        AnimarOnda();
        // El mazo baja de golpe y vuelve a subir mientras recarga.
        float t = Mathf.Clamp01((Time.time - inicioOnda) / 0.5f);
        transform.localRotation = Quaternion.Euler(Mathf.Lerp(80f, 0f, t), 0f, 0f);
    }

    protected override void AlUsar(bool puede)
    {
        if (puede && Input.GetMouseButton(0) && Time.time >= listoEn) Golpear();
    }

    private void Golpear()
    {
        listoEn = Time.time + segundosEntreGolpes;
        inicioOnda = Time.time;
        centroOnda = PuntoDeGolpe();

        GolpeArma.PiedrasEn(centroOnda, radio, piedras);
        GolpeArma.Golpear(piedras, DeNivel(durezaPorNivel));
        foreach (DesgastePiedra piedra in piedras)
        {
            if (!piedra.TryGetComponent(out Rigidbody rb) || !GolpeArma.Despertar(rb)) continue;
            // Sube recta y pierde el empuje de lado: siguen juntas para el siguiente golpe.
            rb.linearVelocity = new Vector3(0f, salto, 0f);
        }

        if (CameraShake.Instancia != null) CameraShake.Instancia.Temblar(0.15f, 0.06f);
        SonidoProcedural.Reproducir(SonidoProcedural.Pulso(), 0.7f); // provisional: grave propio (tarea de audio)
    }

    private Vector3 PuntoDeGolpe()
    {
        // Lo primero que se mira, sea suelo o piedra. Si no hay nada cerca, el suelo delante de los pies.
        foreach (RaycastHit golpe in Ordenados(Physics.RaycastAll(Camara.position, Camara.forward, alcance, ~0, QueryTriggerInteraction.Ignore)))
            if (Jugador == null || !golpe.collider.transform.IsChildOf(Jugador.transform)) return golpe.point;

        Vector3 delante = Vector3.ProjectOnPlane(Camara.forward, Vector3.up).normalized * 2f;
        Vector3 pies = Jugador != null ? Jugador.transform.position : Camara.position;
        return Physics.Raycast(pies + delante + Vector3.up, Vector3.down, out RaycastHit suelo, 4f, ~0, QueryTriggerInteraction.Ignore)
            ? suelo.point : pies + delante;
    }

    private static RaycastHit[] Ordenados(RaycastHit[] golpes)
    {
        System.Array.Sort(golpes, (a, b) => a.distance.CompareTo(b.distance));
        return golpes;
    }

    private void AnimarOnda()
    {
        float t = (Time.time - inicioOnda) / DuracionOnda;
        onda.enabled = t < 1f;
        if (t >= 1f) return;
        float r = radio * Mathf.Sqrt(t);
        for (int i = 0; i < PuntosOnda; i++)
        {
            float a = i * Mathf.PI * 2f / PuntosOnda;
            onda.SetPosition(i, centroOnda + new Vector3(Mathf.Cos(a) * r, 0.12f, Mathf.Sin(a) * r));
        }
        Color c = color;
        c.a = 1f - t;
        onda.startColor = onda.endColor = c;
    }
}
