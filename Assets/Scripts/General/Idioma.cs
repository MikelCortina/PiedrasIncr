using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Textos del juego en varios idiomas. En el código se escribe el texto en español dentro de Idioma.T("...") y el
/// inglés sale de la tabla Resources/Idiomas/Ingles.txt (una línea por texto: español => inglés).
/// Si un texto no está en la tabla se ve en español y el editor avisa una vez en la consola.
/// </summary>
public static class Idioma
{
    public const int Automatico = -1, Espanol = 0, Ingles = 1;

    private const string Tabla = "Idiomas/Ingles";
    private const string Separador = " => ";

    private static Dictionary<string, string> ingles;
    private static readonly HashSet<string> avisados = new HashSet<string>();

    public static int Actual { get; private set; } = Espanol;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        Actual = Espanol;
        ingles = null; // para que los cambios de la tabla se vean al volver a dar a Play
        avisados.Clear();
    }

    /// <summary>Automático es español mientras quede algo sin traducir; después podrá ser el idioma del ordenador.</summary>
    public static void Cambiar(int idioma) => Actual = idioma == Ingles ? Ingles : Espanol;

    /// <summary>El texto en el idioma elegido.</summary>
    public static string T(string espanol)
    {
        if (Actual == Espanol || string.IsNullOrEmpty(espanol)) return espanol;
        if (ingles == null) ingles = Leer();
        if (ingles.TryGetValue(espanol, out string traducido)) return traducido;
        if (Application.isEditor && avisados.Add(espanol))
            Debug.LogWarning("[IDIOMA] Falta en Resources/" + Tabla + ".txt: " + espanol.Replace("\n", "\\n"));
        return espanol;
    }

    /// <summary>Texto con huecos: Idioma.F("Faltan {0} monedas", n).</summary>
    public static string F(string espanol, params object[] datos) => string.Format(T(espanol), datos);

    private static Dictionary<string, string> Leer()
    {
        Dictionary<string, string> textos = new Dictionary<string, string>();
        TextAsset archivo = Resources.Load<TextAsset>(Tabla);
        if (archivo == null)
        {
            Debug.LogError("[IDIOMA] No está la tabla Resources/" + Tabla + ".txt");
            return textos;
        }

        foreach (string cruda in archivo.text.Split('\n'))
        {
            string linea = cruda.TrimEnd('\r');
            int corte = linea.IndexOf(Separador, StringComparison.Ordinal);
            if (corte <= 0 || linea[0] == '#') continue;
            textos[Limpiar(linea.Substring(0, corte))] = Limpiar(linea.Substring(corte + Separador.Length));
        }
        return textos;
    }

    private static string Limpiar(string texto) => texto.Trim().Replace("\\n", "\n");
}
