using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>Un número que cambia al subir de nivel: cómo se llama y cuánto vale en cada nivel (1 = recién comprado).</summary>
public readonly struct EfectoMejora
{
    public readonly string nombre;
    public readonly Func<int, string> valor;
    /// <summary>Ya vale algo sin comprarlo (nivel 0): la primera compra también enseña el antes.</summary>
    public readonly bool desdeCero;

    public EfectoMejora(string nombre, Func<int, string> valor, bool desdeCero = false)
    {
        this.nombre = nombre;
        this.valor = valor;
        this.desdeCero = desdeCero;
    }

    public static EfectoMejora DeLista(string nombre, float[] valores) =>
        new EfectoMejora(nombre, n => Numero(EconomiaJuego.DeNivel(valores, n)));

    public static string Numero(float valor) => valor.ToString("#,0.##", CultureInfo.GetCultureInfo("es-ES"));
}

/// <summary>
/// Qué cambia con el siguiente nivel de cada mejora, escrito con los números de verdad: si se ajustan en los assets,
/// la etiqueta se entera sola. Las armas traen los suyos (ArmaBase.Efectos); el resto está aquí.
/// </summary>
public static class CambiosMejora
{
    /// <summary>Una línea por cambio. Vacío si ya está al máximo o no hay nada que contar.</summary>
    public static string Siguiente(string id)
    {
        if (!JuegoFinal.Activo || MejorasJuego.AlMaximo(id)) return "";
        int nivel = NivelesMejoras.Nivel(id);
        List<string> lineas = new List<string>();
        foreach (EfectoMejora efecto in De(id))
        {
            string ahora = efecto.valor(nivel + 1);
            string linea = Idioma.T(efecto.nombre) + "  ";
            if (nivel > 0 || efecto.desdeCero)
            {
                string antes = efecto.valor(nivel);
                if (antes == ahora) continue;
                linea += antes + " > ";
            }
            lineas.Add(linea + ahora);
        }
        return string.Join("\n", lineas);
    }

    private static IEnumerable<EfectoMejora> De(string id)
    {
        EconomiaJuego e = JuegoFinal.Economia;
        switch (id)
        {
            case EconomiaDemo.Ids.Botas:
            {
                MovimientoPersonaje m = UnityEngine.Object.FindAnyObjectByType<MovimientoPersonaje>();
                if (m == null) break;
                if (m.botasRestanPatadas)
                    yield return new EfectoMejora("Patadas menos por piedra", n => Mathf.Clamp(n, 0, m.maximoPatadasMenos).ToString(), true);
                float porNivel = m.botasRestanPatadas ? m.velocidadPorNivelRestando : m.velocidadPorNivelBotas;
                yield return new EfectoMejora("Velocidad extra", n => EfectoMejora.Numero(porNivel * n * 100f) + " %", true);
                break;
            }
            case EconomiaDemo.Ids.Jetpack:
                yield return new EfectoMejora("Segundos de vuelo", n => n == 1 && e.SegundosJetpack(1) <= 0f ? Idioma.T("solo salto") : EfectoMejora.Numero(e.SegundosJetpack(n)));
                break;
            case EconomiaDemo.Ids.FusilMonedas:
                yield return new EfectoMejora("Monedas por disparo", n => EfectoMejora.Numero(e.MonedasPorDisparo(n)));
                break;
            case EconomiaDemo.Ids.Torbellino:
                yield return EfectoMejora.DeLista("Desgaste por segundo", e.durezaTorbellinoPorSegundo);
                break;
            case EconomiaDemo.Ids.Lanzapiedras:
                yield return new EfectoMejora("Segundos entre piedras", n => EfectoMejora.Numero(e.EsperaLanzapiedras(n)));
                break;
            case EconomiaDemo.Ids.ArmaLunar:
                yield return new EfectoMejora("Segundos entre piedras", n => EfectoMejora.Numero(e.IntervaloArmaLunar(n)));
                break;
            case EconomiaJuego.IdsJuego.PiedraDorada:
                yield return new EfectoMejora("Probabilidad", n => EfectoMejora.Numero(EconomiaJuego.DeNivel(e.probabilidadDorada, n + 1) * 100f) + " %", true);
                break;
            case EconomiaJuego.IdsJuego.DianaTipo:
                yield return new EfectoMejora("Piedra", n => e.Tipo(n + 1).nombre, true);
                break;
            case EconomiaJuego.IdsJuego.Desgastadora:
            {
                Desgastadora d = UnityEngine.Object.FindAnyObjectByType<Desgastadora>();
                int alComprar = d != null ? d.tiposAlComprarla : 2;
                yield return new EfectoMejora("Acepta hasta", n => e.Tipo(alComprar + n - 1).nombre);
                break;
            }
            default:
                foreach (ArmaBase arma in UnityEngine.Object.FindObjectsByType<ArmaBase>(FindObjectsInactive.Include))
                {
                    if (arma.Id != id) continue;
                    foreach (EfectoMejora efecto in arma.Efectos) yield return efecto;
                    break;
                }
                break;
        }
    }
}
