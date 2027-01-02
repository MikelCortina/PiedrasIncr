using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cadena: con clic se unen piedras con una goma que no se rompe nunca. Lo que le haces a una lo sufren todas,
/// más un extra, con cualquier arma o a patadas. Al mover una, las demás la siguen.
/// Sigue activa al cambiar de arma. Pasado el máximo, la piedra nueva suelta la más antigua.
/// </summary>
public class ArmaCadena : ArmaBase
{
    [Header("Niveles")]
    public float[] piedrasPorNivel = { 3f, 4f, 5f, 6f };
    [Tooltip("Dureza extra que recibe cada piedra encadenada en cada golpe (con daño continuo, por segundo).")]
    public float[] durezaExtraPorNivel = { 2f, 4f, 7f, 11f };

    [Header("Goma")]
    [Min(1f)] public float alcance = 12f;
    [Tooltip("Hasta esta distancia (m) la goma está floja y no tira.")]
    [Min(0.1f)] public float longitudReposo = 2.5f;
    [Tooltip("Distancia (m) que intenta no pasar nunca.")]
    [Min(1f)] public float distanciaMaxima = 6f;
    [Tooltip("Aceleración (m/s²) por cada metro que se estira.")]
    [Min(0f)] public float rigidez = 14f;
    [Tooltip("Cuánto frena el vaivén de la goma (0 = rebota sin parar).")]
    [Range(0f, 0.45f)] public float freno = 0.12f;
    [Tooltip("Si pasa este tiempo estirada al máximo, la piedra atascada sale de un tirón atravesando lo que haya.")]
    [Min(0.1f)] public float segundosAtascada = 1f;

    public override string Id => EconomiaJuego.IdsJuego.Cadena;
    public override EfectoMejora[] Efectos => new[] { EfectoMejora.DeLista("Piedras a la vez", piedrasPorNivel), EfectoMejora.DeLista("Desgaste extra por golpe", durezaExtraPorNivel) };

    private class Eslabon
    {
        public DesgastePiedra piedra;
        public Rigidbody rb;
        public LineRenderer goma; // hacia el eslabón anterior
        public float atascado;
        public float tiron = -1f; // 0-1 mientras vuela hacia la anterior; -1 = no
        public Vector3 origenTiron;
    }

    private readonly List<Eslabon> cadena = new List<Eslabon>();
    private readonly List<DesgastePiedra> pateadas = new List<DesgastePiedra>();
    private float durezaPatada;
    private float latigazo;
    private bool repartiendo;

    private void OnEnable()
    {
        GolpeArma.OnGolpe += AlGolpear;
        DesgastePiedra.OnPatadaContada += AlPatear;
    }

    private void OnDisable()
    {
        GolpeArma.OnGolpe -= AlGolpear;
        DesgastePiedra.OnPatadaContada -= AlPatear;
        while (cadena.Count > 0) Soltar(0);
    }

    // ---------------------------------------------------------------- Encadenar

    protected override void AlUsar(bool puede)
    {
        if (!puede || !Input.GetMouseButtonDown(0)) return;
        if (!Physics.SphereCast(Camara.position, 0.3f, Camara.forward, out RaycastHit golpe, alcance, ~0, QueryTriggerInteraction.Ignore)) return;
        DesgastePiedra piedra = GolpeArma.PiedraDe(golpe.collider);
        if (piedra != null) Encadenar(piedra);
    }

    public void Encadenar(DesgastePiedra piedra)
    {
        if (cadena.Exists(e => e.piedra == piedra)) return;
        while (cadena.Count >= Mathf.Max(2, Mathf.RoundToInt(DeNivel(piedrasPorNivel)))) Soltar(0);

        LineRenderer goma = CrearLinea("Goma", color, 0.08f);
        goma.positionCount = 2;
        cadena.Add(new Eslabon { piedra = piedra, rb = piedra.GetComponent<Rigidbody>(), goma = goma });
        latigazo = 1f;
        SonidoProcedural.Reproducir(SonidoProcedural.Subir(cadena.Count), 0.5f);
    }

    private void Soltar(int indice)
    {
        Eslabon e = cadena[indice];
        cadena.RemoveAt(indice);
        if (e.goma != null) Destroy(e.goma.gameObject);
        if (e.tiron >= 0f && e.rb != null) e.rb.detectCollisions = true;
    }

    // ---------------------------------------------------------------- Repartir los golpes

    private void AlPatear(DesgastePiedra piedra, float antes, float despues)
    {
        // Una patada alcanza hasta 3 piedras y avisa por cada una: se juntan y se reparten como un solo golpe.
        pateadas.Add(piedra);
        durezaPatada = Mathf.Max(durezaPatada, piedra.Perfil.DurezaPorPatada);
    }

    private void AlGolpear(List<DesgastePiedra> golpeadas, float dureza, float golpes)
    {
        if (repartiendo || cadena.Count < 2 || !cadena.Exists(e => golpeadas.Contains(e.piedra))) return;

        repartiendo = true; // al llegar al 100 % saltan eventos que podrían volver a entrar aquí
        float extra = DeNivel(durezaExtraPorNivel) * golpes;
        foreach (Eslabon e in cadena)
        {
            if (e.piedra == null) continue;
            // La que ha recibido el golpe ya tiene su dureza: solo se le suma el extra.
            e.piedra.QuitarDureza(golpeadas.Contains(e.piedra) ? extra : dureza + extra);
        }
        repartiendo = false;
        latigazo = 1f;
    }

    // ---------------------------------------------------------------- Goma

    private void LateUpdate()
    {
        if (pateadas.Count > 0)
        {
            AlGolpear(pateadas, durezaPatada, 1f);
            pateadas.Clear();
            durezaPatada = 0f;
        }

        // Las que se ha tragado el agujero o una máquina salen solas de la cadena.
        for (int i = cadena.Count - 1; i >= 0; i--)
            if (cadena[i].piedra == null || cadena[i].rb == null) Soltar(i);

        latigazo = Mathf.MoveTowards(latigazo, 0f, Time.deltaTime * 4f);
        for (int i = 0; i < cadena.Count; i++)
        {
            LineRenderer goma = cadena[i].goma;
            goma.enabled = i > 0;
            if (i == 0) continue;
            goma.widthMultiplier = 0.08f + 0.2f * latigazo;
            goma.SetPosition(0, cadena[i - 1].rb.worldCenterOfMass);
            goma.SetPosition(1, cadena[i].rb.worldCenterOfMass);
        }
    }

    private void FixedUpdate()
    {
        for (int i = 1; i < cadena.Count; i++)
        {
            Eslabon a = cadena[i - 1], b = cadena[i];
            if (a.rb == null || b.rb == null) continue;
            if (b.tiron >= 0f) { AvanzarTiron(a, b); continue; }
            Estirar(a, b);
        }
    }

    private void Estirar(Eslabon a, Eslabon b)
    {
        Vector3 hacia = a.rb.worldCenterOfMass - b.rb.worldCenterOfMass;
        float distancia = hacia.magnitude;
        if (distancia <= longitudReposo) { b.atascado = 0f; return; }

        hacia /= distancia;
        float tira = rigidez * (distancia - longitudReposo) * Time.fixedDeltaTime;
        // Freno: cuanto más rápido se juntan o se separan, menos. Sin él se quedan rebotando como un muelle.
        float seSeparan = -Vector3.Dot(a.rb.linearVelocity - b.rb.linearVelocity, -hacia);
        tira += seSeparan * freno;
        Tirar(a.rb, -hacia, tira);
        Tirar(b.rb, hacia, tira);

        // Estirada al máximo un buen rato: algo la sujeta (una esquina, el borde de una isla...).
        b.atascado = distancia > distanciaMaxima ? b.atascado + Time.fixedDeltaTime : 0f;
        if (b.atascado < segundosAtascada || !b.rb.detectCollisions) return;
        b.atascado = 0f;
        b.tiron = 0f;
        b.origenTiron = b.rb.position;
        b.rb.detectCollisions = false;
    }

    private static void Tirar(Rigidbody rb, Vector3 direccion, float velocidad)
    {
        if (!GolpeArma.Despertar(rb)) return; // en la mano o en una máquina: hace de ancla
        rb.linearVelocity += direccion * velocidad;
    }

    // Sale por encima de lo que la atasca y cae al lado de la otra.
    private static void AvanzarTiron(Eslabon a, Eslabon b)
    {
        b.tiron += Time.fixedDeltaTime / 0.45f;
        Vector3 destino = a.rb.position + Vector3.up * 1.5f;
        Vector3 p = Vector3.Lerp(b.origenTiron, destino, b.tiron) + Vector3.up * (Mathf.Sin(Mathf.Clamp01(b.tiron) * Mathf.PI) * 2f);
        b.rb.position = p;
        if (!b.rb.isKinematic) b.rb.linearVelocity = Vector3.zero;
        if (b.tiron < 1f) return;
        b.tiron = -1f;
        b.rb.detectCollisions = true;
    }
}
