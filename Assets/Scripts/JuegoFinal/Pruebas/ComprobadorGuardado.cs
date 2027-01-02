#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Pruebas: justo después de cargar una partida vuelve a capturar el juego y lo compara con el archivo.
/// Devuelve una línea por cada cosa que no ha vuelto igual. No escribe ninguna partida.
/// </summary>
public static class ComprobadorGuardado
{
    public static List<string> Comparar(int ranura)
    {
        List<string> diferencias = new List<string>();
        if (!new SaveStorage().TryLoad(ranura, out GameSaveData archivo, out _)) { diferencias.Add("no puedo leer el archivo"); return diferencias; }

        GameSaveData ahora = new GameSaveData();
        Cartera cartera = Object.FindAnyObjectByType<Cartera>();
        GestorEquipamiento equipo = Object.FindAnyObjectByType<GestorEquipamiento>();
        if (cartera != null) EconomySaveAdapter.Capture(cartera, ahora);
        if (equipo != null) EquipmentUnlocksSaveAdapter.Capture(equipo, ahora);
        DemoSaveAdapter.Capture(DemoSceneReferences.Buscar(null, null), ahora);

        Mirar("monedas", archivo.economy.coins, ahora.economy.coins, diferencias);
        Mirar("armas desbloqueadas", archivo.equipmentUnlocks, ahora.equipmentUnlocks, diferencias);
        if (!archivo.hasDemoData || archivo.demo == null) { diferencias.Add("el archivo no trae piedras ni mejoras"); return diferencias; }

        foreach (FieldInfo campo in typeof(DemoSaveData).GetFields())
        {
            if (campo.Name == nameof(DemoSaveData.piedras)) continue;
            Mirar(campo.Name, campo.GetValue(archivo.demo), campo.GetValue(ahora.demo), diferencias);
        }
        Mirar("piedras", Piedras(archivo.demo), Piedras(ahora.demo), diferencias);
        return diferencias;
    }

    private static void Mirar(string nombre, object antes, object despues, List<string> diferencias)
    {
        string a = Texto(antes), b = Texto(despues);
        if (a != b) diferencias.Add(nombre + ": guardado " + a + " / cargado " + b);
    }

    // Sin posiciones: caen y ruedan. Cuántas hay de cada tipo, doradas, acabadas y su desgaste total.
    private static string Piedras(DemoSaveData d)
    {
        SortedDictionary<int, int> porTipo = new SortedDictionary<int, int>();
        int doradas = 0, acabadas = 0;
        float desgaste = 0f;
        foreach (DemoPiedraSaveData p in d.piedras)
        {
            porTipo.TryGetValue(p.tipo, out int n);
            porTipo[p.tipo] = n + 1;
            if (p.dorada) doradas++;
            if (p.esferaPremiada) acabadas++;
            desgaste += p.desgaste;
        }
        List<string> tipos = new List<string>();
        foreach (KeyValuePair<int, int> par in porTipo) tipos.Add("tipo " + par.Key + " x" + par.Value);
        return string.Join(", ", tipos) + ", doradas " + doradas + ", acabadas " + acabadas + ", desgaste " + desgaste.ToString("0.0", CultureInfo.InvariantCulture);
    }

    private static string Texto(object valor)
    {
        if (valor == null) return "nada";
        if (valor is float f) return f.ToString("0.###", CultureInfo.InvariantCulture);
        if (valor is string || valor.GetType().IsPrimitive) return valor.ToString();
        List<string> partes = new List<string>();
        if (valor is IList lista)
        {
            foreach (object o in lista) partes.Add(Texto(o));
            partes.Sort(string.CompareOrdinal); // el orden en que Unity encuentra los objetos no importa
        }
        else foreach (FieldInfo campo in valor.GetType().GetFields()) if (!campo.IsStatic) partes.Add(campo.Name + "=" + Texto(campo.GetValue(valor)));
        return "[" + string.Join("; ", partes) + "]";
    }
}
#endif
