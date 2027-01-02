using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Portal: clic lo abre donde miras. Se traga las piedras cercanas, las pule en su remolino y cada una sale al llegar
/// al 100 % por otro portal, sobre el agujero o sobre el Fisionador. Con R se elige la salida.
/// </summary>
public class ArmaPortal : ArmaBase
{
    [Header("Niveles")]
    public float[] piedrasPorNivel = { 26f, 27f, 28f, 29f, 30f };
    public float[] durezaPorSegundo = { 100f, 110f, 120f, 130f, 140f };

    [Header("Portal")]
    public KeyCode teclaSalida = KeyCode.R;
    [Min(1f)] public float alcance = 25f;
    [Min(0.5f)] public float radioTragar = 6f;
    [Min(0.1f)] public float radioPortal = 2f;
    [Tooltip("Tiempo entre una piedra que sale y la siguiente.")]
    [Min(0.02f)] public float segundosEntreSalidas = 0.15f;
    public Color colorSalida = new Color(1f, 0.55f, 0.1f);

    public override string Id => EconomiaJuego.IdsJuego.Portal;
    public override EfectoMejora[] Efectos => new[] { EfectoMejora.DeLista("Piedras a la vez", piedrasPorNivel), EfectoMejora.DeLista("Desgaste por segundo", durezaPorSegundo) };

    /// <summary>True = las piedras salen sobre el Fisionador; las que no pida van al agujero.</summary>
    public bool HaciaFisionador { get; private set; }

    private readonly PiedrasCautivas piedras = new PiedrasCautivas();
    private LineRenderer aroEntrada, aroSalida;
    private Vector3 centro;
    private bool abierto;
    private float proximaBusqueda, proximaSalida;

    protected override void Awake()
    {
        base.Awake();
        aroEntrada = CrearAro("Portal de entrada", color);
        aroSalida = CrearAro("Portal de salida", colorSalida);
    }

    private static LineRenderer CrearAro(string nombreObjeto, Color c)
    {
        LineRenderer aro = CrearLinea(nombreObjeto, c, 0.15f);
        aro.loop = true;
        aro.positionCount = 40;
        return aro;
    }

    protected override void AlUsar(bool puede)
    {
        if (Input.GetKeyDown(teclaSalida)) CambiarSalida();
        if (!puede || !Input.GetMouseButtonDown(0)) return;
        if (Physics.Raycast(Camara.position, Camara.forward, out RaycastHit golpe, alcance, ~0, QueryTriggerInteraction.Ignore)) Abrir(golpe.point);
    }

    private void CambiarSalida()
    {
        HaciaFisionador = !HaciaFisionador;
        HUDCasco.Aviso("PORTAL", HaciaFisionador ? "SALIDA: FISIONADOR" : "SALIDA: AGUJERO");
    }

    private void Abrir(Vector3 punto)
    {
        centro = punto;
        abierto = true;
        SonidoProcedural.Reproducir(SonidoProcedural.Lista(), 0.6f);
    }

    protected override void Update()
    {
        base.Update();
        if (!abierto || Time.timeScale <= 0f) return;

        piedras.Limpiar();
        if (Time.time >= proximaBusqueda)
        {
            proximaBusqueda = Time.time + 0.2f;
            // Las ya acabadas también entran: el portal sirve para llevarlas.
            piedras.Atraer(centro, radioTragar, Mathf.RoundToInt(DeNivel(piedrasPorNivel)));
        }

        for (int i = 0; i < piedras.Cantidad; i++) piedras.Mover(i, SitioEnRemolino(i), 6f, Time.deltaTime);
        piedras.Desgastar(DeNivel(durezaPorSegundo), Time.deltaTime);
        SacarUna();
        DibujarAro(aroEntrada, centro + Vector3.up * 0.15f, true);
    }

    private Vector3 SitioEnRemolino(int i)
    {
        float a = Time.time * 4f + i * 2.4f;
        float t = (i % 10) / 10f;
        float r = Mathf.Lerp(radioPortal * 0.9f, 0.4f, t);
        return centro + new Vector3(Mathf.Cos(a) * r, 0.5f + t * 2.5f, Mathf.Sin(a) * r);
    }

    private void SacarUna()
    {
        bool haySalida = SalidaPiedras.Agujero(out Vector3 agujero);
        bool hayFisionador = SalidaPiedras.AlFisionador(out Vector3 fision);
        DibujarAro(aroSalida, HaciaFisionador && hayFisionador ? fision : agujero, haySalida || (HaciaFisionador && hayFisionador));
        if (Time.time < proximaSalida) return;

        for (int i = 0; i < piedras.Cantidad; i++)
        {
            if (!piedras[i].EsEsferaPerfecta) continue;
            bool alFisionador = HaciaFisionador && hayFisionador && SalidaPiedras.LaPideElFisionador(piedras[i]);
            if (!alFisionador && !haySalida) return; // no hay dónde soltarla: se queda dentro
            piedras.Soltar(i, alFisionador ? fision : agujero, Vector3.down * 3f);
            proximaSalida = Time.time + segundosEntreSalidas;
            return;
        }
    }

    private void DibujarAro(LineRenderer aro, Vector3 c, bool visible)
    {
        aro.enabled = visible;
        if (!visible) return;
        for (int i = 0; i < aro.positionCount; i++)
        {
            float a = i * Mathf.PI * 2f / aro.positionCount;
            float r = radioPortal + Mathf.Sin(a * 5f + Time.time * 8f) * 0.1f;
            aro.SetPosition(i, c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
    }

    private void OnDisable()
    {
        piedras.Limpiar();
        while (piedras.Cantidad > 0) piedras.Soltar(0, centro + Vector3.up, Vector3.up * 2f);
        abierto = false;
        if (aroEntrada != null) aroEntrada.enabled = false;
        if (aroSalida != null) aroSalida.enabled = false;
    }

    private void OnDestroy()
    {
        if (aroEntrada != null) Destroy(aroEntrada.gameObject);
        if (aroSalida != null) Destroy(aroSalida.gameObject);
    }
}
