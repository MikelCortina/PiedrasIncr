using UnityEngine;

/// <summary>
/// Bola imán: clic lanza una bola; las piedras que toca se le pegan y se pulen juntas. Con otro clic la empujas
/// hacia donde miras, y si te alejas te sigue. Cerca del agujero revienta y suelta las piedras acabadas encima.
/// </summary>
public class ArmaBolaIman : ArmaBase
{
    [Header("Niveles")]
    public float[] piedrasPorNivel = { 21f, 22f, 23f, 24f, 25f };
    public float[] durezaPorSegundo = { 5f, 6f, 7f, 8f, 9f };

    [Header("Bola")]
    [Min(0.1f)] public float radioBola = 0.7f;
    [Min(0.1f)] public float radioIman = 3.5f;
    [Min(1f)] public float velocidadEmpujon = 12f;
    [Tooltip("Si está más lejos que esto, rueda sola hacia ti.")]
    [Min(1f)] public float distanciaSeguir = 9f;
    [Min(1f)] public float velocidadSeguir = 9f;

    [Header("Agujero")]
    [Tooltip("A esta distancia del agujero revienta, si lleva alguna piedra acabada.")]
    [Min(0.5f)] public float distanciaReventar = 5f;
    [Tooltip("Tiempo entre una piedra que entra y la siguiente (todas a la vez chocan y se salen).")]
    [Min(0.02f)] public float segundosEntreSalidas = 0.15f;

    public override string Id => EconomiaJuego.IdsJuego.BolaIman;
    public override EfectoMejora[] Efectos => new[] { EfectoMejora.DeLista("Piedras a la vez", piedrasPorNivel), EfectoMejora.DeLista("Desgaste por segundo", durezaPorSegundo) };

    private readonly PiedrasCautivas piedras = new PiedrasCautivas();
    private Rigidbody bola;
    private SphereCollider esfera;
    private float proximaBusqueda;
    private bool reventando;
    private float proximaSalida;

    protected override void AlUsar(bool puede)
    {
        if (!puede || !Input.GetMouseButtonDown(0)) return;
        if (bola == null) Crear();
        else if (!reventando) Empujar(Camara.forward);
    }

    private void Crear()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Bola imán";
        go.transform.localScale = Vector3.one * radioBola * 2f;
        go.transform.position = PiedrasCautivas.SinAtravesar(Camara.position, Camara.position + Camara.forward * 2f, radioBola);
        MaterialPropertyBlock bloque = new MaterialPropertyBlock();
        bloque.SetColor("_BaseColor", color);
        go.GetComponent<Renderer>().SetPropertyBlock(bloque);
        esfera = go.GetComponent<SphereCollider>();
        bola = go.AddComponent<Rigidbody>();
        bola.mass = 3f;
        bola.interpolation = RigidbodyInterpolation.Interpolate;
        bola.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        // El jugador no tropieza con ella.
        if (Jugador != null)
            foreach (Collider c in Jugador.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, esfera);
        Empujar(Camara.forward);
    }

    private void Empujar(Vector3 direccion)
    {
        bola.linearVelocity = direccion.normalized * velocidadEmpujon;
        SonidoProcedural.Reproducir(SonidoProcedural.Pulso(), 0.6f);
    }

    private void FixedUpdate()
    {
        if (bola == null) return;
        piedras.Limpiar();
        if (bola.position.y < (Jugador != null ? Jugador.transform.position.y : 0f) - 25f) { Traer(); return; }

        if (Jugador != null)
        {
            Vector3 hacia = Jugador.transform.position - bola.position;
            hacia.y = 0f;
            if (hacia.magnitude > distanciaSeguir)
            {
                Vector3 v = hacia.normalized * velocidadSeguir;
                v.y = bola.linearVelocity.y;
                bola.linearVelocity = Vector3.MoveTowards(bola.linearVelocity, v, 30f * Time.fixedDeltaTime);
            }
        }

        if (reventando) { SoltarUna(); return; }
        if (Time.time < proximaBusqueda) return;
        proximaBusqueda = Time.time + 0.2f;
        if (piedras.Atraer(bola.position, radioIman, Mathf.RoundToInt(DeNivel(piedrasPorNivel))) > 0)
            SonidoProcedural.Reproducir(SonidoProcedural.Subir(piedras.Cantidad % 8), 0.4f);
        ComprobarAgujero();
    }

    private void LateUpdate()
    {
        if (bola == null || Time.timeScale <= 0f) return;
        piedras.Limpiar();
        for (int i = 0; i < piedras.Cantidad; i++) piedras.Mover(i, SitioEnBola(i), 12f, Time.deltaTime);
        piedras.Desgastar(DeNivel(durezaPorSegundo), Time.deltaTime);
    }

    // Reparte las piedras por la superficie (espiral de Fibonacci) y giran con la bola.
    private Vector3 SitioEnBola(int i)
    {
        float y = 1f - 2f * (i + 0.5f) / 25f;
        float a = i * 2.39996f;
        float r = Mathf.Sqrt(1f - y * y);
        return bola.position + bola.rotation * new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * (radioBola + 0.35f);
    }

    private void ComprobarAgujero()
    {
        if (!SalidaPiedras.Agujero(out Vector3 sobreAgujero)) return;
        Vector3 d = sobreAgujero - bola.position;
        d.y = 0f;
        if (d.magnitude > distanciaReventar) return;
        for (int i = 0; i < piedras.Cantidad; i++)
            if (piedras[i].EsEsferaPerfecta) { EmpezarAReventar(); return; }
    }

    private void EmpezarAReventar()
    {
        reventando = true;
        bola.isKinematic = true; // se queda quieta mientras va soltando
        if (CameraShake.Instancia != null) CameraShake.Instancia.Temblar(0.2f, 0.08f);
    }

    // Las acabadas van cayendo de una en una por el agujero; las que no, se quedan donde estaba la bola.
    private void SoltarUna()
    {
        if (Time.time < proximaSalida) return;
        proximaSalida = Time.time + segundosEntreSalidas;
        if (SalidaPiedras.Agujero(out Vector3 sobreAgujero))
            for (int i = 0; i < piedras.Cantidad; i++)
                if (piedras[i].EsEsferaPerfecta) { piedras.Soltar(i, sobreAgujero, Vector3.down * 3f); return; }

        while (piedras.Cantidad > 0)
            piedras.Soltar(0, bola.position + Random.insideUnitSphere * 0.5f, Random.onUnitSphere * 2f + Vector3.up * 2f);
        Destroy(bola.gameObject);
        bola = null;
        reventando = false;
    }

    // Se ha caído de la isla: vuelve al lado del jugador, con sus piedras.
    private void Traer()
    {
        bola.position = Camara.position + Camara.forward * 1.5f;
        bola.linearVelocity = Vector3.zero;
    }

    private void OnDisable()
    {
        piedras.Limpiar();
        while (piedras.Cantidad > 0) piedras.Soltar(0, piedras[0].transform.position, Vector3.zero);
        if (bola != null) Destroy(bola.gameObject);
        bola = null;
        reventando = false;
    }
}
