using UnityEngine;

/// <summary>
/// DEBUG: deja la gasolinera lista de golpe para no repetirlo en cada prueba.
///  F10 → abre la válvula de la nave, enchufa la manguera y abre la tapa del agujero.
/// Usa lo mismo que la carga de partida (sin animaciones ni partículas). El guion se entera de que la manguera
/// está enchufada como si lo hubieras hecho tú.
/// Se crea solo en el editor y en builds de desarrollo; en la build final no existe.
/// </summary>
public class DebugGasolinera : MonoBehaviour
{
    public KeyCode teclaPreparar = KeyCode.F10;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CrearSolo()
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        if (FindAnyObjectByType<DebugGasolinera>() != null) return;
        GameObject go = new GameObject("DebugGasolinera");
        go.AddComponent<DebugGasolinera>();
        DontDestroyOnLoad(go);
    }

    private void Update()
    {
        if (Input.GetKeyDown(teclaPreparar)) Preparar();
    }

    private void Preparar()
    {
        AgarrarManguera[] mangueras = FindObjectsByType<AgarrarManguera>();
        RuletaInteractivaGasoil[] ruletas = FindObjectsByType<RuletaInteractivaGasoil>();

        // 1. Válvulas que hay que abrir antes de enchufar.
        foreach (AgarrarManguera manguera in mangueras)
            if (manguera.valvulaRequerida != null && !manguera.valvulaRequerida.Abierta)
                manguera.valvulaRequerida.RestaurarAbierta();

        // 2. Manguera enchufada a la nave (lanza el mismo evento que al enchufarla a mano).
        int enchufadas = 0;
        foreach (AgarrarManguera manguera in mangueras)
        {
            if (manguera.Conectada || manguera.puntoConexionNave == null) continue;
            manguera.RestaurarConectada();
            enchufadas++;
        }

        // 3. El resto de ruletas: la tapa del agujero (y cualquier otra válvula de la gasolinera).
        int abiertas = 0;
        foreach (RuletaInteractivaGasoil ruleta in ruletas)
        {
            if (ruleta.Abierta) continue;
            ruleta.RestaurarAbierta();
            abiertas++;
        }

        LogJuego.Info("[DEBUG] Gasolinera lista: " + enchufadas + " manguera(s) enchufada(s), " + abiertas + " ruleta(s) abiertas.");
    }
}
