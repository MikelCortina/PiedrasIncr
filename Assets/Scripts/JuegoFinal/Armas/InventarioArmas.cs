using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Las armas del juego final que lleva el jugador: las crea desde Resources/Armas, las cambia con su tecla
/// o con la rueda del ratón y pinta la barra de la mirilla. Lo añade solo GestorEquipamiento.
/// </summary>
[RequireComponent(typeof(GestorEquipamiento))]
public class InventarioArmas : MonoBehaviour
{
    public const string Carpeta = "Armas";

    private readonly List<ArmaBase> armas = new List<ArmaBase>();
    private GestorEquipamiento equipo;

    public IReadOnlyList<ArmaBase> Armas => armas;

    private void Start()
    {
        equipo = GetComponent<GestorEquipamiento>();
        Camera camara = Camera.main;
        if (camara == null) { Debug.LogError("InventarioArmas: no hay cámara principal para llevar las armas.", this); return; }

        foreach (ArmaBase prefab in Resources.LoadAll<ArmaBase>(Carpeta))
            armas.Add(Instantiate(prefab, camara.transform, false));
        armas.Sort((a, b) => a.tecla.CompareTo(b.tecla));
        gameObject.AddComponent<RuedaArmas>();
        gameObject.AddComponent<IndicadorJetpack>();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || ArmaBase.HayMenuAbierto || RuedaArmas.Abierta) return;

        if (Input.GetKeyDown(KeyCode.Alpha1)) equipo.GuardarTodo();
        foreach (ArmaBase arma in armas)
            if (arma.Desbloqueada && Input.GetKeyDown(arma.tecla)) equipo.EquiparArma(arma);

        float rueda = Input.mouseScrollDelta.y;
        if (rueda != 0f) Girar(rueda > 0f ? -1 : 1);
    }

    // La rueda pasa por: manos y todas las armas compradas, por orden de tecla. El fusil va con su tecla (3).
    private void Girar(int paso)
    {
        List<ArmaBase> compradas = armas.FindAll(a => a.Desbloqueada);
        int total = compradas.Count + 1 + (equipo.TorbellinoDesbloqueado() ? 1 : 0);
        if (total == 1) return;

        bool torbellino = equipo.ObtenerEquipamientoActual() == GestorEquipamiento.TipoEquipamiento.Torbellino;
        int actual = torbellino ? total - 1 : compradas.IndexOf(equipo.ArmaActual) + 1; // sin arma: 0 = manos
        int nuevo = (actual + paso + total) % total;

        if (nuevo == 0) equipo.GuardarTodo();
        else if (nuevo <= compradas.Count) equipo.EquiparArma(compradas[nuevo - 1]);
        else equipo.EquiparTorbellino();
    }

    private void OnGUI()
    {
        ArmaBase arma = equipo != null ? equipo.ArmaActual : null;
        if (arma == null || arma.Indicador < 0f || Event.current.type != EventType.Repaint) return;

        float e = Screen.height / 1080f;
        Rect fondo = new Rect(Screen.width * 0.5f - 40f * e, Screen.height * 0.5f + 34f * e, 80f * e, 6f * e);
        AimAssistVisual.Rectangulo(fondo, new Color(0f, 0f, 0f, 0.45f), 2f * e);
        fondo.width *= Mathf.Clamp01(arma.Indicador);
        AimAssistVisual.Rectangulo(fondo, Color.Lerp(arma.color, new Color(1f, 0.2f, 0.1f), arma.Indicador), 2f * e);
    }
}
