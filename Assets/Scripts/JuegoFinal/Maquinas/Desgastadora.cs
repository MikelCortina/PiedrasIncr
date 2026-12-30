using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Desgastadora del juego final: entra una piedra con cualquier desgaste y sale al 100 % por la salida (la cesta).
/// Trabaja de una en una; las demás esperan flotando en fila encima de la boca. El nivel dice qué tipos acepta.
/// Al guardar no hace falta nada especial: las que esperan se guardan como piedras sueltas y, al cargar, caen a la boca.
/// La de la demo es MaquinaErosion y no se toca.
/// </summary>
public class Desgastadora : BocaMaquina
{
    [Header("Desgastadora")]
    [Tooltip("Piedras que acaba por minuto.")]
    [Min(0.1f)] public float piedrasPorMinuto = 7f;
    [Tooltip("Piedras que caben a la vez, contando la que está trabajando. Con la cola llena, rebotan.")]
    [Min(1)] public int maximoEnCola = 8;
    [Tooltip("Tipos que acepta recién comprada (2 = lunar y arenisca). Cada mejora suma uno.")]
    [Min(1)] public int tiposAlComprarla = 2;

    [Header("Sitios")]
    [Tooltip("Por dónde sale la esfera: encima de la cesta. Vacío = a un lado de la boca.")]
    public Transform salida;
    [Tooltip("Altura sobre la boca de la piedra que se está desgastando.")]
    public float alturaTrabajo = 1.6f;
    [Tooltip("Separación entre las que esperan encima.")]
    public float separacionCola = 0.9f;
    [Tooltip("Opcional: qué está haciendo y cuántas esperan.")]
    public TMP_Text pantalla;

    private class Dentro
    {
        public DesgastePiedra piedra;
        public Rigidbody rb;
        public readonly List<Collider> apagados = new List<Collider>();
    }

    private readonly List<Dentro> cola = new List<Dentro>(); // la 0 es la que se está desgastando
    private Dentro trabajando;
    private float progreso;
    private float desgasteInicial;

    public int EnCola => cola.Count;

    /// <summary>Último tipo que acepta. 0 = sin comprar.</summary>
    public int TipoMaximo
    {
        get
        {
            int nivel = MejorasJuego.Nivel(EconomiaJuego.IdsJuego.Desgastadora);
            return nivel <= 0 ? 0 : tiposAlComprarla + nivel - 1;
        }
    }

    protected override bool YaDentro(DesgastePiedra piedra) => cola.Exists(d => d.piedra == piedra);

    // Las que ya son esferas no: solo ocuparían sitio en la cola.
    protected override bool Acepta(DesgastePiedra piedra, TipoPiedra tipo) =>
        tipo.numero <= TipoMaximo && !piedra.EsEsferaPerfecta && cola.Count < maximoEnCola;

    protected override void Meter(DesgastePiedra piedra, TipoPiedra tipo)
    {
        if (!piedra.TryGetComponent(out Rigidbody rb)) return;
        Dentro d = new Dentro { piedra = piedra, rb = rb };
        if (piedra.TryGetComponent(out RescateVacioPiedra rescate)) rescate.NotificarRecogida();
        HoleHandler.RestaurarCapa(piedra.gameObject);
        rb.isKinematic = true;
        rb.detectCollisions = false;
        // Sin colliders no la pueden coger la mano, las armas ni otra piedra que caiga encima.
        foreach (Collider c in piedra.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled) continue;
            c.enabled = false;
            d.apagados.Add(c);
        }
        cola.Add(d);
    }

    private void Update()
    {
        cola.RemoveAll(d => d.piedra == null);

        Vector3 abajo = transform.position + Vector3.up * alturaTrabajo;
        for (int i = 0; i < cola.Count; i++)
        {
            Transform t = cola[i].piedra.transform;
            t.position = Vector3.Lerp(t.position, abajo + Vector3.up * (separacionCola * i), 1f - Mathf.Exp(-8f * Time.deltaTime));
            t.Rotate((i == 0 ? 360f : 40f) * Time.deltaTime * new Vector3(0.4f, 1f, 0f), Space.World);
        }

        if (cola.Count > 0) Desgastar(cola[0]);
        else trabajando = null;
        EscribirPantalla();
    }

    private void Desgastar(Dentro d)
    {
        if (trabajando != d)
        {
            trabajando = d;
            progreso = 0f;
            desgasteInicial = d.piedra.Desgaste;
        }

        progreso = Mathf.Min(1f, progreso + Time.deltaTime * piedrasPorMinuto / 60f);
        d.piedra.AnadirDesgaste(Mathf.Lerp(desgasteInicial, 1f, progreso) - d.piedra.Desgaste);
        if (progreso < 1f) return;

        cola.RemoveAt(0);
        trabajando = null;
        Vector3 punto = salida != null ? salida.position : transform.position + transform.right * 3f + Vector3.up * 2f;
        Soltar(d, punto);
        SonidoProcedural.Reproducir(SonidoProcedural.Lista(), 0.5f);
    }

    private static void Soltar(Dentro d, Vector3 punto)
    {
        if (d.piedra == null) return;
        d.piedra.transform.position = punto;
        d.rb.position = punto;
        foreach (Collider c in d.apagados) if (c != null) c.enabled = true;
        d.rb.detectCollisions = true;
        d.rb.isKinematic = false;
        d.rb.useGravity = true;
        if (d.piedra.TryGetComponent(out RescateVacioPiedra rescate)) rescate.NotificarLiberacion();
        GolpeArma.Despertar(d.rb);
        d.rb.linearVelocity = Vector3.zero;
        d.rb.angularVelocity = Vector3.zero;
    }

    // Si la máquina se apaga o se quita, no se queda con las piedras.
    private void OnDisable()
    {
        foreach (Dentro d in cola) if (d.piedra != null) Soltar(d, d.piedra.transform.position);
        cola.Clear();
        trabajando = null;
    }

    private void EscribirPantalla()
    {
        if (pantalla == null) return;
        string texto;
        if (TipoMaximo <= 0) texto = "SIN COMPRAR";
        else if (cola.Count == 0) texto = "LISTA\nACEPTA HASTA " + JuegoFinal.Economia.Tipo(TipoMaximo).nombre.ToUpperInvariant();
        else texto = Mathf.FloorToInt(progreso * 100f) + " %\nEN COLA: " + (cola.Count - 1);
        if (pantalla.text != texto) pantalla.text = texto;
    }
}
