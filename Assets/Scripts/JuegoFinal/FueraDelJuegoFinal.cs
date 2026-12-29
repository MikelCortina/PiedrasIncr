using UnityEngine;

/// <summary>
/// Lo que está en el proyecto pero no entra en el juego final (arañas y mesas de trabajo) se apaga solo al empezar.
/// El pulso de aire y la construcción los apaga GestorEquipamiento; la racha y los objetivos ya están desactivados.
/// En la demo no hace nada.
/// </summary>
public static class FueraDelJuegoFinal
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Suscribir()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= AlCargar;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += AlCargar;
        Apagar();
    }

    private static void AlCargar(UnityEngine.SceneManagement.Scene escena, UnityEngine.SceneManagement.LoadSceneMode modo) => Apagar();

    private static void Apagar()
    {
        if (!JuegoFinal.Activo) return;
        // Esto corre antes de su Start, que es quien esconde sus paneles: hay que esconderlos aquí o se quedan en pantalla.
        foreach (TiendaHolografica tienda in Object.FindObjectsByType<TiendaHolografica>())
            if (tienda.interfaz != null) tienda.interfaz.gameObject.SetActive(false);
        foreach (GeneradorAranas generador in Object.FindObjectsByType<GeneradorAranas>())
            if (generador.panelCompraBots != null) generador.panelCompraBots.SetActive(false);

        ApagarTodos<GeneradorAranas>();
        ApagarTodos<MesaTrabajo>();
        ApagarTodos<TiendaHolografica>();
    }

    private static void ApagarTodos<T>() where T : MonoBehaviour
    {
        foreach (T componente in Object.FindObjectsByType<T>()) componente.enabled = false;
    }
}
