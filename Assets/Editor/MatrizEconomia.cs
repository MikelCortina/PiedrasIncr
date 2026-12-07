using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > PiedrasIncr > Matriz de economía.
/// Todos los precios de la demo, ordenados por DÓNDE se compran (filas = lo que se compra, columnas = niveles):
///  1. Elementos del mapa a los que se lanzan monedas (Tienda de Edificios, Generador de Arañas, Fisionador,
///     Procesadora, Arma Lunar, Lanzapiedras...).
///  2. Objetos de la tienda (mesa holográfica): Fusil, Torbellino, Botas, Jetpack...
///  3. Estructuras de la mesa de crafteo (Tienda de Edificios): Rampa, Pared, Libre, Procesadora, Ventilador.
/// Cada casilla se edita aquí y se guarda donde el juego la lee de verdad (el componente de la escena o
/// EconomiaDemo.asset); no hace falta saber cuál. Lo que hoy no se puede comprar en la demo se oculta; el botón
/// "Fuera de la demo" lo enseña en gris. Pestaña 2: monedas que da cada piedra según su % de desgaste.
/// Se puede deshacer con Ctrl+Z. Los cambios de escena hay que guardarlos (Ctrl+S).
/// </summary>
public class MatrizEconomia : EditorWindow
{
    private const string RutaEconomia = "Assets/Scripts/Economia/Resources/EconomiaDemo.asset";

    // ---------- Modelo ----------

    private const int SeccionMapa = 0, SeccionTienda = 1, SeccionCrafteo = 2;

    private static readonly string[] TitulosSeccion =
    {
        "1 · Elementos del mapa (se les lanzan monedas)",
        "2 · Tienda (mesa holográfica)",
        "3 · Mesa de crafteo (estructuras)"
    };

    private static readonly string[] AyudasSeccion =
    {
        "Se construyen y se mejoran lanzándoles monedas. La primera columna es construirlo.",
        "Se compran con las monedas de la cartera en la tienda holográfica. Cada columna es un nivel.",
        "Se compran por unidades en la Tienda de Edificios, sin límite. Cada columna es la unidad nº N que compras; el precio sube por escalones (se edita en la línea de debajo, − / + cambia cuántas unidades se ven)."
    };

    private class Fila
    {
        public int seccion;
        public string nombre;
        public UnityEngine.Object objeto;   // lo que se selecciona al pulsar el nombre
        public bool esferas;                // paga con Esferas Perfectas, no con monedas
        public string nota;
        public string fueraDemo;            // != null → no se puede comprar en la demo actual (motivo)

        public Func<int> niveles;
        public Func<int, int> leer;         // nivel (1..) → precio
        public Action<int, int> escribir;   // null = solo lectura
        public Action<int> cambiarNiveles;  // null = número de niveles fijo
        public PrecioMejora escalonado;     // != null → compra sin límite: debajo se editan sus escalones
    }

    private readonly List<Fila> filas = new List<Fila>();
    private readonly List<AgujeroSimple> agujeros = new List<AgujeroSimple>();
    private EconomiaDemo economia;
    private string avisoCrafteo;

    private int pestana;
    private string busqueda = "";
    private bool mapaCalor = true;
    private bool verFueraDemo;
    private Vector2 scroll;
    private int maxPrecio = 1;

    private static readonly string[] Pestanas = { "Precios", "Monedas por desgaste", "Progresión (orden previsto)" };

    private const float AnchoNombre = 250f;
    private const float AnchoCelda = 58f;
    private const float AnchoTotal = 70f;
    private const float AnchoNiveles = 70f;
    private const float AltoFila = 22f;

    private GUIStyle estiloCelda, estiloCabecera, estiloEtiqueta, estiloNombre, estiloGrupo, estiloPequeno, estiloCentrado;

    [MenuItem("Tools/PiedrasIncr/Matriz de economía (precios y monedas)")]
    public static void Abrir()
    {
        MatrizEconomia v = GetWindow<MatrizEconomia>("Matriz de economía");
        v.minSize = new Vector2(760f, 420f);
    }

    private void OnEnable()
    {
        Undo.undoRedoPerformed += Repaint;
        EditorApplication.hierarchyChanged += Recargar;
        EditorSceneManager.activeSceneChangedInEditMode += AlCambiarEscena;
        Recargar();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= Repaint;
        EditorApplication.hierarchyChanged -= Recargar;
        EditorSceneManager.activeSceneChangedInEditMode -= AlCambiarEscena;
    }

    private void AlCambiarEscena(UnityEngine.SceneManagement.Scene a, UnityEngine.SceneManagement.Scene b) => Recargar();
    private void OnFocus() => Recargar();

    // =====================================================
    // RECOGER TODO LO QUE TIENE PRECIO
    // =====================================================

    private void Recargar()
    {
        filas.Clear();
        agujeros.Clear();
        avisoCrafteo = null;

        economia = AssetDatabase.LoadAssetAtPath<EconomiaDemo>(RutaEconomia);
        if (economia == null)
        {
            string[] guids = AssetDatabase.FindAssets("t:EconomiaDemo");
            if (guids.Length > 0) economia = AssetDatabase.LoadAssetAtPath<EconomiaDemo>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        RecogerMapa();
        RecogerTienda();
        RecogerCrafteo();

        // Lo que está desactivado en la escena tampoco está en la demo.
        foreach (Fila f in filas)
            if (f.fueraDemo == null && f.objeto is Component c && c != null && !c.gameObject.activeInHierarchy)
                f.fueraDemo = "Desactivado en la escena";

        agujeros.AddRange(Buscar<AgujeroSimple>());
        if (agujeros.Count == 0)
        {
            // Sin agujeros en la escena: el prefab.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab Hole"))
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (pf != null) agujeros.AddRange(pf.GetComponentsInChildren<AgujeroSimple>(true));
            }
        }
        Repaint();
    }

    // ---------- 1. Elementos del mapa ----------

    private void RecogerMapa()
    {
        foreach (ConstruccionConMonedas c in Buscar<ConstruccionConMonedas>())
        {
            Fila f = NuevaFila(SeccionMapa, NombreConstruccion(c), c);
            f.niveles = () => c.niveles != null ? c.niveles.Count : 0;
            Enlazar(f, true, () => c.idEconomia,
                n => Mathf.Max(1, c.niveles[n - 1].precio),
                (n, v) => CambiarEscena(c, () => c.niveles[n - 1].precio = Mathf.Max(1, v)));
            { Func<int, int> leerC = f.leer; f.leer = n => Mathf.Max(1, leerC(n)); } // el juego cobra mínimo 1
            f.cambiarNiveles = nuevo => CambiarEscena(c, () =>
            {
                nuevo = Mathf.Max(1, nuevo);
                while (c.niveles.Count > nuevo) c.niveles.RemoveAt(c.niveles.Count - 1);
                while (c.niveles.Count < nuevo)
                {
                    int ultimo = c.niveles.Count > 0 ? c.niveles[c.niveles.Count - 1].precio : 20;
                    c.niveles.Add(new ConstruccionConMonedas.Nivel { precio = ultimo * 2 });
                }
            });
            if (c.tipo == ConstruccionConMonedas.Tipo.GeneradorAranas && c.aranasExtraPorNivel > 0)
                f.nota = "+" + c.aranasExtraPorNivel + " arañas por nivel";
        }

        foreach (DesbloqueoProcesadoraMonedas d in Buscar<DesbloqueoProcesadoraMonedas>())
        {
            Fila f = NuevaFila(SeccionMapa, "Procesadora fija (construir y mejorar)", d);
            f.nota = "objeto '" + d.name + "' de la escena";
            f.niveles = () => 3;
            f.leer = n => n == 1 ? d.monedasNecesarias : n == 2 ? d.precioNivel2 : d.precioNivel3;
            f.escribir = (n, v) => CambiarEscena(d, () =>
            {
                v = Mathf.Max(1, v);
                if (n == 1) d.monedasNecesarias = v; else if (n == 2) d.precioNivel2 = v; else d.precioNivel3 = v;
            });
        }

        foreach (ConstruccionAmetralladoraMonedas a in Buscar<ConstruccionAmetralladoraMonedas>())
            TresNiveles(NuevaFila(SeccionMapa, "Arma Lunar", a), a, a.usarEconomiaDemo, ConstruccionAmetralladoraMonedas.IdEconomia,
                () => a.precioConstruccion, v => a.precioConstruccion = v, () => a.precioNivel2, v => a.precioNivel2 = v, () => a.precioNivel3, v => a.precioNivel3 = v);

        foreach (ConstruccionDianaBloopMonedas d in Buscar<ConstruccionDianaBloopMonedas>())
            TresNiveles(NuevaFila(SeccionMapa, "Lanzapiedras", d), d, d.usarEconomiaDemo, ConstruccionDianaBloopMonedas.IdEconomia,
                () => d.precioConstruccion, v => d.precioConstruccion = v, () => d.precioNivel2, v => d.precioNivel2 = v, () => d.precioNivel3, v => d.precioNivel3 = v);

        foreach (Fisionador fis in Buscar<Fisionador>())
        {
            Fila f = NuevaFila(SeccionMapa, "Misil grande (en el Fisionador)", fis);
            f.esferas = true;
            f.niveles = () => 1;
            Enlazar(f, true, () => EconomiaDemo.Ids.MisilGrande,
                n => fis.esferasParaMisilRespaldo,
                (n, v) => CambiarEscena(fis, () => fis.esferasParaMisilRespaldo = Mathf.Max(1, v)));
            { Func<int, int> leerM = f.leer; f.leer = n => Mathf.Max(1, leerM(n)); }
            f.nota = "se paga con Esferas Perfectas";
        }

        // Fisionador que se compra con la tecla (sin ConstruccionConMonedas encima): su precio de desbloqueo.
        foreach (Fisionador fis in Buscar<Fisionador>())
        {
            if (!fis.compraConTecla || fis.GetComponent<ConstruccionConMonedas>() != null) continue;
            Fila f = NuevaFila(SeccionMapa, "Fisionador (comprar)", fis);
            f.niveles = () => 1;
            Enlazar(f, true, () => EconomiaDemo.Ids.Fisionador,
                n => fis.precioDesbloqueo,
                (n, v) => CambiarEscena(fis, () => fis.precioDesbloqueo = Mathf.Max(0, v)));
        }

        // Las arañas se compran en el panel del Generador de Arañas (precio de cada araña, no se lanzan monedas).
        TiendaTrabajo t = Primero<TiendaTrabajo>();
        if (t != null)
        {
            Fila f = NuevaFila(SeccionMapa, "Tienda de arañas: comprar araña", t);
            f.niveles = () => DelExcel(t.usarEconomiaDemo, EconomiaDemo.Ids.Bot, 1) ? economia.NivelesMax(EconomiaDemo.Ids.Bot)
                                                                                   : Mathf.Max(1, t.preciosBots != null ? t.preciosBots.Count : 0);
            Enlazar(f, t.usarEconomiaDemo, () => EconomiaDemo.Ids.Bot,
                n => t.preciosBots != null && n <= t.preciosBots.Count ? t.preciosBots[n - 1] : t.precioBotFallback,
                (n, v) => CambiarEscena(t, () =>
                {
                    if (t.preciosBots == null) t.preciosBots = new List<int>();
                    while (t.preciosBots.Count < n) t.preciosBots.Add(t.precioBotFallback);
                    t.preciosBots[n - 1] = Mathf.Max(1, v);
                }));
            f.nota = "precio de la araña nº N · se compran en el panel de la tienda de arañas";
            f.fueraDemo = MotivoFueraDeDemo(EconomiaDemo.Ids.Bot);
        }
    }

    // Nombre con el que se reconoce cada edificio de la escena.
    private static string NombreConstruccion(ConstruccionConMonedas c)
    {
        switch (c.tipo)
        {
            case ConstruccionConMonedas.Tipo.GeneradorAranas: return "Tienda de arañas (reparar y mejorar)";
            case ConstruccionConMonedas.Tipo.TiendaEdificios: return "Mesa de crafteo de estructuras (reparar y mejorar)";
            case ConstruccionConMonedas.Tipo.Fisionador: return "Fisionador (reparar y mejorar)";
            default: return Titulo(c.nombre);
        }
    }

    private void TresNiveles(Fila f, Component c, bool usaExcel, string id,
                             Func<int> l1, Action<int> e1, Func<int> l2, Action<int> e2, Func<int> l3, Action<int> e3)
    {
        f.niveles = () => 3;
        Enlazar(f, usaExcel, () => id,
            n => n == 1 ? l1() : n == 2 ? l2() : l3(),
            (n, v) => CambiarEscena(c, () => { v = Mathf.Max(1, v); if (n == 1) e1(v); else if (n == 2) e2(v); else e3(v); }));
    }

    // ---------- 2. Tienda (mesa holográfica) ----------

    private void RecogerTienda()
    {
        TiendaTrabajo t = Primero<TiendaTrabajo>();
        if (t == null) return;
        TiendaHolografica holo = Primero<TiendaHolografica>();
        bool eco = t.usarEconomiaDemo;

        // Fusil de monedas: niveles 1..N del Excel; sin él, solo la compra (precioArmaLuna).
        ArticuloTienda(t, holo != null ? holo.nombreFusil : "Fusil de monedas", EconomiaDemo.Ids.FusilMonedas,
            () => DelExcel(eco, EconomiaDemo.Ids.FusilMonedas, 1) ? economia.NivelesMax(EconomiaDemo.Ids.FusilMonedas) : 1,
            n => t.precioArmaLuna, (n, v) => t.precioArmaLuna = v);

        // Torbellino: comprarlo (nivel 1) y subirle el nivel unificado (2..5).
        ArticuloTienda(t, holo != null ? holo.nombreTorbellino : "Torbellino", EconomiaDemo.Ids.Torbellino,
            () => eco ? 5 : 1,
            n => n == 1 ? t.precioTorbellino : 0, (n, v) => { if (n == 1) t.precioTorbellino = v; });

        // Botas y Jetpack: tantos niveles como su fila de EconomiaDemo (botones − / + de la columna Niveles).
        MovimientoPersonaje mov = Primero<MovimientoPersonaje>();
        Fila botas = ArticuloTienda(t, holo != null ? holo.nombreBotas : "Botas", EconomiaDemo.Ids.Botas,
            () => DelExcel(eco, EconomiaDemo.Ids.Botas, 1) ? economia.NivelesMax(EconomiaDemo.Ids.Botas) : 3,
            n => n == 1 ? t.precioBotasNivel1 : n == 2 ? t.precioBotasNivel2 : t.precioBotasNivel3,
            (n, v) => { if (n == 1) t.precioBotasNivel1 = v; else if (n == 2) t.precioBotasNivel2 = v; else if (n == 3) t.precioBotasNivel3 = v; });
        if (DelExcel(eco, EconomiaDemo.Ids.Botas, 1)) botas.cambiarNiveles = nuevo => CambiarNivelesExcel(EconomiaDemo.Ids.Botas, nuevo);
        if (mov != null) botas.nota = "pasado el último multiplicador, +" + mov.multiplicadorExtraPorNivelBotas.ToString("0.##") +
                                      " de velocidad por nivel (MovimientoPersonaje)";

        Fila jetpack = ArticuloTienda(t, holo != null ? holo.nombreJetpack : "Jetpack", EconomiaDemo.Ids.Jetpack,
            () => DelExcel(eco, EconomiaDemo.Ids.Jetpack, 1) ? economia.NivelesMax(EconomiaDemo.Ids.Jetpack) : 4,
            n => n == 1 ? t.precioJetpackNivel1 : n == 2 ? t.precioJetpackNivel2 : n == 3 ? t.precioJetpackNivel3 : t.precioJetpackNivel4,
            (n, v) => { if (n == 1) t.precioJetpackNivel1 = v; else if (n == 2) t.precioJetpackNivel2 = v; else if (n == 3) t.precioJetpackNivel3 = v; else if (n == 4) t.precioJetpackNivel4 = v; });
        if (DelExcel(eco, EconomiaDemo.Ids.Jetpack, 1)) jetpack.cambiarNiveles = nuevo => CambiarNivelesExcel(EconomiaDemo.Ids.Jetpack, nuevo);
        if (mov != null) jetpack.nota = "nivel 5 en adelante: +" + mov.combustibleExtraPorNivel.ToString("0.##") +
                                        " s de combustible por nivel (MovimientoPersonaje)";

        ArticuloTienda(t, holo != null ? holo.nombreIman : "Imán", EconomiaDemo.Ids.Iman, () => 1,
            n => t.precioIman, (n, v) => t.precioIman = v);

        // Mejoras que empiezan en nivel 1 ya puesto: se compran el 2 y el 3.
        ArticuloTienda(t, "Alcance del imán", EconomiaDemo.Ids.ImanAlcance, () => 3,
            n => n == 1 ? 0 : n == 2 ? t.precioImanNivel2 : t.precioImanNivel3,
            (n, v) => { if (n == 2) t.precioImanNivel2 = v; else if (n == 3) t.precioImanNivel3 = v; }).nota = "el nivel 1 ya viene con el Imán";
        ArticuloTienda(t, "Alcance del torbellino", EconomiaDemo.Ids.TorbellinoAlcance, () => 3,
            n => n == 1 ? 0 : n == 2 ? t.precioAlcanceNivel2 : t.precioAlcanceNivel3,
            (n, v) => { if (n == 2) t.precioAlcanceNivel2 = v; else if (n == 3) t.precioAlcanceNivel3 = v; });
        ArticuloTienda(t, "Movilidad del torbellino", EconomiaDemo.Ids.TorbellinoMovilidad, () => 3,
            n => n == 1 ? 0 : n == 2 ? t.precioMovilidadNivel2 : t.precioMovilidadNivel3,
            (n, v) => { if (n == 2) t.precioMovilidadNivel2 = v; else if (n == 3) t.precioMovilidadNivel3 = v; });

        ArticuloTienda(t, holo != null ? holo.nombreMartillo : "Martillo", EconomiaDemo.Ids.Martillo, () => 1,
            n => t.precioMartillo, (n, v) => t.precioMartillo = v);
    }

    private Fila ArticuloTienda(TiendaTrabajo t, string nombre, string id, Func<int> niveles, Func<int, int> leerCampo, Action<int, int> escribirCampo)
    {
        Fila f = NuevaFila(SeccionTienda, nombre, t);
        f.niveles = niveles;
        Enlazar(f, t.usarEconomiaDemo, () => id, leerCampo, (n, v) => CambiarEscena(t, () => escribirCampo(n, Mathf.Max(1, v))));
        f.fueraDemo = MotivoFueraDeDemo(id);
        return f;
    }

    // ---------- 3. Mesa de crafteo ----------

    private void RecogerCrafteo()
    {
        foreach (InventarioEdificios inv in Buscar<InventarioEdificios>())
        {
            if (inv.construccionInfinita)
                avisoCrafteo = "Ojo: 'Construcción infinita' está activada en " + inv.name +
                               " (InventarioEdificios): las estructuras se colocan sin comprarlas, así que estos precios no se notan en el juego.";
            if (inv.articulos == null) continue;

            foreach (InventarioEdificios.Articulo art in inv.articulos)
            {
                if (art == null) continue;
                InventarioEdificios.Articulo a = art;
                string id = InventarioEdificios.IdEconomia(a.tipo);
                bool porUnidad = DelExcel(inv.usarEconomiaDemo, id, 1);

                Fila f = NuevaFila(SeccionCrafteo, NombreEstructura(a.tipo), inv);

                // Sin límite: se compran todas las que se quiera; el precio se calcula por escalones
                // y se personaliza en la línea de debajo. Las casillas solo enseñan las primeras unidades.
                if (porUnidad && economia.SinLimite(id))
                {
                    PrecioMejora p = economia.BuscarPrecio(id);
                    f.escalonado = p;
                    f.niveles = () => p.nivelesMax;
                    f.leer = n => EconomiaDemo.CosteEscalonado(p, n);
                    f.escribir = null;
                    f.cambiarNiveles = nuevo => CambiarEconomia(() => p.nivelesMax = Mathf.Max(1, nuevo));
                    f.nota = "sin límite: se compran todas las que quieras · máx. " + a.maximoEnMochila + " en la mochila";
                    f.fueraDemo = MotivoEstructuraOculta(a.tipo);
                    continue;
                }

                f.niveles = () => DelExcel(inv.usarEconomiaDemo, id, 1) ? economia.NivelesMax(id) : 1;
                Enlazar(f, inv.usarEconomiaDemo, () => id, n => a.precioMonedas,
                        (n, v) => CambiarEscena(inv, () => a.precioMonedas = Mathf.Max(1, v)));
                if (porUnidad) f.cambiarNiveles = nuevo => CambiarNivelesExcel(id, nuevo);
                f.nota = (!porUnidad ? "mismo precio cada unidad"
                          : inv.comprasInfinitas ? "sube con cada unidad; después de la última, infinitas a ese precio"
                          : "sube con cada unidad; después de la última, AGOTADO") +
                         " · máx. " + a.maximoEnMochila + " en la mochila";
                f.fueraDemo = MotivoEstructuraOculta(a.tipo);
            }
        }
    }

    // La tienda holográfica de estructuras puede ocultar tipos (Edificio.mostrar desmarcado).
    private static string MotivoEstructuraOculta(SistemaConstruccion.TipoEdificio tipo)
    {
        foreach (TiendaHolograficaEdificios t in Buscar<TiendaHolograficaEdificios>())
        {
            if (!t.enabled || t.edificios == null) continue;
            foreach (TiendaHolograficaEdificios.Edificio e in t.edificios)
                if (e != null && e.tipo == tipo && !e.mostrar)
                    return "la tienda de estructuras no la enseña (TiendaHolograficaEdificios › mostrar)";
        }
        return null;
    }

    private static string NombreEstructura(SistemaConstruccion.TipoEdificio tipo)
    {
        switch (tipo)
        {
            case SistemaConstruccion.TipoEdificio.Rampa: return "Rampa (cinta)";
            case SistemaConstruccion.TipoEdificio.Pared: return "Pared";
            case SistemaConstruccion.TipoEdificio.Libre: return "Libre";
            case SistemaConstruccion.TipoEdificio.Procesadora: return "Procesadora (estructura)";
            case SistemaConstruccion.TipoEdificio.Ventilador: return "Ventilador";
            default: return tipo.ToString();
        }
    }

    // ---------- Dónde se guarda cada precio ----------

    private Fila NuevaFila(int seccion, string nombre, UnityEngine.Object objeto)
    {
        Fila f = new Fila { seccion = seccion, nombre = nombre, objeto = objeto };
        filas.Add(f);
        return f;
    }

    /// <summary>¿El juego lee este nivel de EconomiaDemo? (si no, del componente).</summary>
    private bool DelExcel(bool usaEconomia, string id, int nivel)
    {
        return usaEconomia && !string.IsNullOrEmpty(id) && economia != null && economia.Tiene(id) &&
               nivel >= 1 && nivel <= economia.NivelesMax(id);
    }

    /// <summary>Cada casilla lee y escribe donde el juego la lee de verdad: EconomiaDemo o el campo del componente.</summary>
    private void Enlazar(Fila f, bool usaEconomia, Func<string> id, Func<int, int> leerCampo, Action<int, int> escribirCampo)
    {
        f.leer = n => DelExcel(usaEconomia, id(), n) ? Mathf.Max(0, economia.Coste(id(), n)) : leerCampo(n);
        f.escribir = (n, v) =>
        {
            if (DelExcel(usaEconomia, id(), n)) EscribirEconomia(id(), n, v);
            else escribirCampo(n, v);
        };
    }

    private void EscribirEconomia(string id, int nivel, int valor)
    {
        PrecioMejora p = economia.BuscarPrecio(id);
        if (p == null) return;
        CambiarEconomia(() =>
        {
            if (p.costesFijos == null || p.costesFijos.Length < p.nivelesMax)
            {
                // De fórmula a precios fijos: se congelan los valores actuales y se cambia el tocado.
                int[] fijos = new int[p.nivelesMax];
                for (int i = 0; i < fijos.Length; i++) fijos[i] = economia.Coste(p.id, i + 1);
                p.costesFijos = fijos;
            }
            p.costesFijos[nivel - 1] = Mathf.Max(0, valor);
        });
    }

    private void CambiarNivelesExcel(string id, int nuevo)
    {
        PrecioMejora p = economia != null ? economia.BuscarPrecio(id) : null;
        if (p == null) return;
        CambiarEconomia(() =>
        {
            nuevo = Mathf.Max(1, nuevo);
            int[] fijos = new int[nuevo];
            for (int i = 0; i < nuevo; i++)
            {
                if (i < p.nivelesMax) { fijos[i] = economia.Coste(p.id, i + 1); continue; }
                // Niveles nuevos: siguen la tendencia de los dos últimos (5,10,15 → 20 · 100,200 → 400).
                int ultimo = Mathf.Max(1, fijos[i - 1]);
                int penultimo = i >= 2 ? fijos[i - 2] : 0;
                float ratio = penultimo > 0 ? Mathf.Clamp((float)ultimo / penultimo, 1.1f, 3f) : Mathf.Max(1.3f, p.multiplicador);
                int porSuma = penultimo > 0 ? ultimo + (ultimo - penultimo) : 0;
                bool lineal = penultimo > 0 && i >= 3 && fijos[i - 2] - fijos[i - 3] == ultimo - penultimo;
                fijos[i] = Mathf.Max(ultimo + 1, lineal ? porSuma : Mathf.RoundToInt(ultimo * ratio));
            }
            p.costesFijos = fijos;
            p.nivelesMax = nuevo;
        });
    }

    private void CambiarEconomia(Action cambio)
    {
        Undo.RecordObject(economia, "Matriz de economía");
        cambio();
        EditorUtility.SetDirty(economia);
    }

    private static void CambiarEscena(Component c, Action cambio)
    {
        Undo.RecordObject(c, "Matriz de economía");
        cambio();
        EditorUtility.SetDirty(c);
        if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        if (c.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
    }

    // ---------- Qué se puede comprar en la demo actual ----------

    private static string MotivoFueraDeDemo(string id)
    {
        switch (id)
        {
            case EconomiaDemo.Ids.Martillo:
                return "ya no se compra: el martillo está disponible desde el principio";

            case EconomiaDemo.Ids.Iman:
            case EconomiaDemo.Ids.ImanAlcance:
                foreach (TiendaHolografica t in Buscar<TiendaHolografica>())
                    if (t.mostrarIman && t.gameObject.activeInHierarchy) return null;
                return "la tienda no enseña el Imán (TiendaHolografica.mostrarIman)";

            case EconomiaDemo.Ids.TorbellinoAlcance:
            case EconomiaDemo.Ids.TorbellinoMovilidad:
                foreach (HerramientaTorbellino h in Buscar<HerramientaTorbellino>())
                    if (!h.nivelesUnificados) return null;
                return "el Torbellino usa nivel unificado: se mejora en su propia fila";

            case EconomiaDemo.Ids.Bot:
                foreach (GeneradorAranas g in Buscar<GeneradorAranas>())
                    if (g.gameObject.activeInHierarchy) return null;
                return "no hay Generador de Arañas activo en la escena";

            default:
                return null;
        }
    }

    private static string Titulo(string texto)
    {
        if (string.IsNullOrEmpty(texto)) return "(sin nombre)";
        if (texto != texto.ToUpperInvariant()) return texto;
        string bajo = texto.ToLowerInvariant();
        return char.ToUpperInvariant(bajo[0]) + bajo.Substring(1);
    }

    private static T Primero<T>() where T : Component
    {
        List<T> lista = Buscar<T>();
        foreach (T c in lista) if (c.gameObject.activeInHierarchy) return c;
        return lista.Count > 0 ? lista[0] : null;
    }

    private static List<T> Buscar<T>() where T : Component
    {
        List<T> lista = new List<T>();
        foreach (T c in Resources.FindObjectsOfTypeAll<T>())
        {
            if (c == null || EditorUtility.IsPersistent(c)) continue;               // assets y prefabs fuera
            if (!c.gameObject.scene.IsValid() || c.hideFlags != HideFlags.None) continue;
            lista.Add(c);
        }
        lista.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return lista;
    }

    // =====================================================
    // DIBUJO
    // =====================================================

    private void PrepararEstilos()
    {
        if (estiloCelda != null) return;
        estiloCelda = new GUIStyle(EditorStyles.textField) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        estiloCelda.normal.background = null; estiloCelda.focused.background = null; estiloCelda.hover.background = null;
        estiloCabecera = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
        estiloEtiqueta = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
        estiloEtiqueta.normal.textColor = Color.white;
        estiloNombre = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
        estiloGrupo = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
        estiloPequeno = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        estiloCentrado = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
    }

    private void OnGUI()
    {
        PrepararEstilos();

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            pestana = GUILayout.Toolbar(pestana, Pestanas, EditorStyles.toolbarButton, GUILayout.Width(460f));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refrescar", EditorStyles.toolbarButton, GUILayout.Width(70f))) Recargar();
        }

        if (economia == null)
            EditorGUILayout.HelpBox("No encuentro EconomiaDemo (" + RutaEconomia + "). Solo se ven los precios de la escena.", MessageType.Warning);

        switch (pestana)
        {
            case 0: DibujarPrecios(); break;
            case 1: DibujarDesgaste(); break;
            case 2: DibujarProgresion(); break;
        }
    }

    // ---------- Pestaña 1: precios por sección ----------

    private bool Visible(Fila f)
    {
        if (f.fueraDemo != null && !verFueraDemo) return false;
        return string.IsNullOrEmpty(busqueda) || f.nombre.IndexOf(busqueda, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void DibujarPrecios()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            busqueda = GUILayout.TextField(busqueda, EditorStyles.toolbarSearchField, GUILayout.Width(220f));
            mapaCalor = GUILayout.Toggle(mapaCalor, "Mapa de calor", EditorStyles.toolbarButton, GUILayout.Width(95f));
            int ocultas = 0;
            foreach (Fila f in filas) if (f.fueraDemo != null) ocultas++;
            verFueraDemo = GUILayout.Toggle(verFueraDemo,
                new GUIContent("Fuera de la demo (" + ocultas + ")", "Enseña también lo que hoy no se puede comprar en la demo (en gris)."),
                EditorStyles.toolbarButton, GUILayout.Width(130f));
            GUILayout.FlexibleSpace();
        }

        // Escala del mapa de calor: solo lo que se compra con monedas en la demo.
        maxPrecio = 1;
        foreach (Fila f in filas)
            if (f.fueraDemo == null && !f.esferas)
                for (int i = 1; i <= f.niveles(); i++) maxPrecio = Mathf.Max(maxPrecio, f.leer(i));

        DibujarLeyenda();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int s = SeccionMapa; s <= SeccionCrafteo; s++) DibujarSeccion(s);
        GUILayout.Space(10f);
        DibujarResumen();
        EditorGUILayout.EndScrollView();
    }

    private void DibujarSeccion(int seccion)
    {
        int columnas = 1;
        bool alguna = false;
        foreach (Fila f in filas)
            if (f.seccion == seccion && Visible(f)) { alguna = true; columnas = Mathf.Max(columnas, f.niveles()); }

        GUILayout.Space(10f);
        EditorGUILayout.LabelField(TitulosSeccion[seccion], estiloGrupo);
        EditorGUILayout.LabelField(AyudasSeccion[seccion], EditorStyles.miniLabel);
        if (seccion == SeccionCrafteo && avisoCrafteo != null)
            EditorGUILayout.HelpBox(avisoCrafteo, MessageType.Warning);

        if (!alguna)
        {
            EditorGUILayout.LabelField(string.IsNullOrEmpty(busqueda) ? "No hay nada de esto en la escena abierta." : "Nada coincide con la búsqueda.",
                                       EditorStyles.centeredGreyMiniLabel);
            return;
        }

        DibujarCabecera(seccion, columnas);
        foreach (Fila f in filas)
        {
            if (f.seccion != seccion || !Visible(f)) continue;
            DibujarFila(f, columnas);
            if (f.escalonado != null) DibujarEscalones(f);
        }
    }

    // Línea de debajo de una compra sin límite: de qué sale el precio de cada unidad.
    private void DibujarEscalones(Fila f)
    {
        PrecioMejora p = f.escalonado;
        Rect r = GUILayoutUtility.GetRect(10f, AltoFila, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, r.height), new Color(0f, 0f, 0f, 0.12f));
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0f, 0f, 0f, 0.2f));

        float x = r.x + 18f, y = r.y + 2f, h = AltoFila - 4f;
        int baseNueva, cadaNueva, sumaNueva, topeNueva;
        float multNuevo;

        EditorGUI.BeginChangeCheck();
        GUI.Label(new Rect(x, r.y, 70f, AltoFila), "↳ Precio base", estiloPequeno); x += 72f;
        baseNueva = EditorGUI.DelayedIntField(new Rect(x, y, 52f, h), p.costeBase); x += 58f;
        GUI.Label(new Rect(x, r.y, 70f, AltoFila), new GUIContent("sube cada", "Cada cuántas unidades compradas sube el precio (1 = con cada unidad)."), estiloPequeno); x += 56f;
        cadaNueva = EditorGUI.DelayedIntField(new Rect(x, y, 36f, h), Mathf.Max(1, p.subeCadaUnidades)); x += 40f;
        GUI.Label(new Rect(x, r.y, 70f, AltoFila), "uds.  ×", estiloPequeno); x += 40f;
        multNuevo = EditorGUI.DelayedFloatField(new Rect(x, y, 44f, h), p.multiplicador); x += 48f;
        GUI.Label(new Rect(x, r.y, 20f, AltoFila), "+", estiloPequeno); x += 12f;
        sumaNueva = EditorGUI.DelayedIntField(new Rect(x, y, 44f, h), p.sumaPorEscalon); x += 48f;
        GUI.Label(new Rect(x, r.y, 120f, AltoFila), "monedas por escalón ·  tope", estiloPequeno); x += 146f;
        topeNueva = EditorGUI.DelayedIntField(new Rect(x, y, 56f, h), p.precioMaximo); x += 60f;
        GUI.Label(new Rect(x, r.y, 360f, AltoFila),
                  "(0 = sin tope)   precio = base × mult^escalón + suma × escalón,  escalón = (unidad−1) / cada", estiloPequeno);
        if (EditorGUI.EndChangeCheck())
            CambiarEconomia(() =>
            {
                p.costeBase = Mathf.Max(0, baseNueva);
                p.subeCadaUnidades = Mathf.Max(1, cadaNueva);
                p.multiplicador = Mathf.Max(0f, multNuevo);
                p.sumaPorEscalon = sumaNueva;
                p.precioMaximo = Mathf.Max(0, topeNueva);
            });

        if (f.fueraDemo != null && Event.current.type == EventType.Repaint)
            EditorGUI.DrawRect(r, new Color(0.13f, 0.13f, 0.15f, 0.6f));
    }

    private static string EtiquetaColumna(int seccion, int i)
    {
        if (seccion == SeccionMapa) return i == 1 ? "Construir" : "Nv " + i;
        if (seccion == SeccionCrafteo) return i + "ª ud.";
        return "Nv " + i;
    }

    private float AnchoFila(int columnas) => AnchoNombre + columnas * AnchoCelda + AnchoTotal + AnchoNiveles;

    private void DibujarLeyenda()
    {
        Rect r = GUILayoutUtility.GetRect(10f, 20f, GUILayout.ExpandWidth(true));
        r.x += 6f;
        GUI.Label(new Rect(r.x, r.y, 70f, r.height), "Barato", EditorStyles.miniLabel);
        Rect barra = new Rect(r.x + 44f, r.y + 5f, 180f, 10f);
        for (int i = 0; i < 60; i++)
            EditorGUI.DrawRect(new Rect(barra.x + i * 3f, barra.y, 3f, barra.height), ColorCalor(i / 59f));
        GUI.Label(new Rect(barra.xMax + 4f, r.y, 260f, r.height), "Caro (máx. " + maxPrecio + " monedas)", EditorStyles.miniLabel);
        float x = barra.xMax + 150f;
        Chip(new Rect(x, r.y + 2f, 70f, 16f), "◆ ESFERAS", new Color(0.62f, 0.35f, 0.9f)); x += 74f;
        Chip(new Rect(x, r.y + 2f, 58f, 16f), "GRATIS", new Color(0.3f, 0.6f, 0.35f)); x += 62f;
        Chip(new Rect(x, r.y + 2f, 120f, 16f), "FUERA DE LA DEMO", new Color(0.3f, 0.3f, 0.33f));
    }

    private void DibujarCabecera(int seccion, int columnas)
    {
        Rect r = GUILayoutUtility.GetRect(AnchoFila(columnas), AltoFila);
        EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.25f));
        float x = r.x + 4f;
        GUI.Label(new Rect(x, r.y, AnchoNombre, r.height), "Qué se compra", EditorStyles.boldLabel); x += AnchoNombre;
        for (int i = 1; i <= columnas; i++, x += AnchoCelda)
            GUI.Label(new Rect(x, r.y, AnchoCelda, r.height), EtiquetaColumna(seccion, i), estiloCabecera);
        GUI.Label(new Rect(x, r.y, AnchoTotal, r.height), "Total", estiloCabecera); x += AnchoTotal;
        GUI.Label(new Rect(x, r.y, AnchoNiveles, r.height), "Niveles", estiloCabecera);
    }

    private void DibujarFila(Fila f, int columnas)
    {
        int n = f.niveles();
        Rect r = GUILayoutUtility.GetRect(AnchoFila(columnas), AltoFila);
        if (Event.current.type == EventType.Repaint)
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0f, 0f, 0f, 0.2f));

        float x = r.x + 4f;

        // Nombre (selecciona el objeto de la escena).
        GUIContent contenido = new GUIContent((f.esferas ? "◆ " : "") + f.nombre, "Clic: seleccionar " + (f.objeto != null ? f.objeto.name : ""));
        if (GUI.Button(new Rect(x, r.y + 1f, AnchoNombre - 8f, AltoFila - 2f), contenido, estiloNombre) && f.objeto != null)
        {
            Selection.activeObject = f.objeto;
            EditorGUIUtility.PingObject(f.objeto);
        }
        x += AnchoNombre;

        int total = 0;
        for (int nivel = 1; nivel <= columnas; nivel++, x += AnchoCelda)
        {
            Rect celda = new Rect(x + 2f, r.y + 2f, AnchoCelda - 4f, AltoFila - 4f);
            if (nivel > n)
            {
                EditorGUI.DrawRect(celda, new Color(0f, 0f, 0f, 0.08f));
                continue;
            }
            int valor = f.leer(nivel);
            total += valor;
            DibujarCelda(f, nivel, valor, celda);
        }

        GUI.Label(new Rect(x, r.y, AnchoTotal, AltoFila), total + (f.esferas ? " ◆" : ""), estiloCentrado);
        x += AnchoTotal;

        if (f.cambiarNiveles != null)
        {
            if (GUI.Button(new Rect(x + 4f, r.y + 2f, 22f, AltoFila - 4f), new GUIContent("−", "Quitar el último nivel")) && n > 1) f.cambiarNiveles(n - 1);
            GUI.Label(new Rect(x + 26f, r.y, 18f, AltoFila), n.ToString(), estiloCentrado);
            if (GUI.Button(new Rect(x + 44f, r.y + 2f, 22f, AltoFila - 4f), new GUIContent("+", "Añadir un nivel"))) f.cambiarNiveles(n + 1);
        }
        x += AnchoNiveles;

        string nota = f.fueraDemo != null ? "FUERA DE LA DEMO: " + f.fueraDemo : f.nota;
        if (!string.IsNullOrEmpty(nota))
            GUI.Label(new Rect(x + 4f, r.y, 460f, AltoFila), nota, f.fueraDemo != null ? EditorStyles.miniLabel : estiloPequeno);

        // Lo que no está en la demo se ve apagado (se puede seguir editando).
        if (f.fueraDemo != null && Event.current.type == EventType.Repaint)
            EditorGUI.DrawRect(new Rect(r.x, r.y, x - r.x, r.height), new Color(0.13f, 0.13f, 0.15f, 0.6f));
    }

    private void DibujarCelda(Fila f, int nivel, int valor, Rect celda)
    {
        bool soloLectura = f.escribir == null;

        Color fondo = f.esferas ? new Color(0.5f, 0.3f, 0.75f)
                    : valor <= 0 ? new Color(0.3f, 0.6f, 0.35f)
                    : mapaCalor ? ColorCalor(Mathf.Log(valor + 1f) / Mathf.Log(maxPrecio + 1f))
                    : new Color(0.3f, 0.3f, 0.3f);
        if (soloLectura && f.escalonado == null) fondo = Color.Lerp(fondo, new Color(0.3f, 0.3f, 0.35f), 0.55f);
        EditorGUI.DrawRect(celda, fondo);

        Color texto = Luminancia(fondo) > 0.55f ? Color.black : Color.white;
        estiloCelda.normal.textColor = estiloCelda.focused.textColor = estiloCelda.hover.textColor = texto;

        if (soloLectura || (valor <= 0 && !f.esferas))
        {
            // Gratis: se enseña la palabra; para ponerle precio, clic y escribir encima.
            string ayuda = f.escalonado != null ? "Calculado con los escalones de la línea de debajo"
                         : soloLectura ? "Solo lectura" : "Gratis: escribe un número para ponerle precio";
            GUI.Label(celda, new GUIContent(valor <= 0 ? "GRATIS" : valor.ToString(), ayuda), estiloCelda);
            if (soloLectura) return;
            EditorGUI.BeginChangeCheck();
            string escrito = EditorGUI.DelayedTextField(celda, "", estiloCelda);
            if (EditorGUI.EndChangeCheck() && int.TryParse(escrito, out int nuevoGratis) && nuevoGratis != valor) f.escribir(nivel, nuevoGratis);
            return;
        }

        EditorGUI.BeginChangeCheck();
        int nuevo = EditorGUI.DelayedIntField(celda, valor, estiloCelda);
        if (EditorGUI.EndChangeCheck() && nuevo != valor) f.escribir(nivel, nuevo);
    }

    private void DibujarResumen()
    {
        int[] totales = new int[3];
        int esferas = 0;
        foreach (Fila f in filas)
        {
            if (f.fueraDemo != null) continue; // el resumen es solo de la demo
            int t = 0;
            for (int i = 1; i <= f.niveles(); i++) t += f.leer(i);
            if (f.esferas) esferas += t; else totales[f.seccion] += t;
        }
        EditorGUILayout.LabelField("Comprarlo todo en la demo cuesta:", EditorStyles.miniBoldLabel);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
        {
            Bloque("Elementos del mapa", totales[SeccionMapa] + " monedas");
            Bloque("Tienda", totales[SeccionTienda] + " monedas");
            Bloque("Mesa de crafteo (uds. que se ven)", totales[SeccionCrafteo] + " monedas");
            Bloque("Total", (totales[0] + totales[1] + totales[2]) + " monedas");
            Bloque("Esferas Perfectas", esferas + " ◆");
        }
    }

    private void Bloque(string titulo, string valor)
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(130f)))
        {
            EditorGUILayout.LabelField(titulo, EditorStyles.miniLabel);
            EditorGUILayout.LabelField(valor, estiloGrupo);
        }
    }

    // ---------- Pestaña 2: monedas por desgaste ----------

    private void DibujarDesgaste()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (agujeros.Count == 0)
            EditorGUILayout.HelpBox("No hay ningún AgujeroSimple en la escena abierta ni el prefab Hole.", MessageType.Info);

        foreach (AgujeroSimple a in agujeros)
        {
            if (a == null) continue;
            bool esPrefab = EditorUtility.IsPersistent(a);
            GUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(a.name + (esPrefab ? "  (prefab)" : ""), estiloNombre)) { Selection.activeObject = a; EditorGUIUtility.PingObject(a); }
                    GUILayout.FlexibleSpace();
                    bool dar = GUILayout.Toggle(a.darMonedasPorTramos, "Da monedas al tragar piedras");
                    if (dar != a.darMonedasPorTramos) CambiarAgujero(a, () => a.darMonedasPorTramos = dar);
                }

                DibujarBarraDesgaste(a);

                // Tramos: el de más arriba se mira primero.
                EditorGUILayout.LabelField("Tramos (se mira de arriba abajo: el primero que se cumple da las monedas)", EditorStyles.miniBoldLabel);
                Tramo(a, "Perfecta", a.umbralPerfecto, a.premioPerfecto, (u, p) => { a.umbralPerfecto = u; a.premioPerfecto = p; });
                Tramo(a, "Buena", a.umbralBueno, a.premioBueno, (u, p) => { a.umbralBueno = u; a.premioBueno = p; });
                Tramo(a, "Aceptable", a.umbralAceptable, a.premioAceptable, (u, p) => { a.umbralAceptable = u; a.premioAceptable = p; });
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Resto (por debajo)", GUILayout.Width(150f));
                    GUILayout.Space(position.width * 0.35f + 8f);
                    int m = EditorGUILayout.DelayedIntField(a.premioMalo, GUILayout.Width(60f));
                    GUILayout.Label("monedas");
                    if (m != a.premioMalo) CambiarAgujero(a, () => a.premioMalo = Mathf.Max(0, m));
                }

                if (!(a.umbralPerfecto >= a.umbralBueno && a.umbralBueno >= a.umbralAceptable))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.HelpBox("Los umbrales no van de mayor a menor: algún tramo nunca se alcanza (mira la barra).", MessageType.Warning);
                        if (GUILayout.Button("Ordenar", GUILayout.Width(80f), GUILayout.Height(38f))) OrdenarTramos(a);
                    }
                }

                DibujarTablaDesgaste(a);
            }
        }

        if (economia != null)
        {
            GUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Otros premios por piedra (EconomiaDemo)", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                int bonus = EditorGUILayout.IntField(new GUIContent("Bonus esfera perfecta", "Monedas extra al hacer una esfera perfecta."), economia.bonusEsferaPerfecta);
                float gas = EditorGUILayout.FloatField(new GUIContent("Gasolina máx. por piedra", "Fracción del tanque con desgaste 100 %."), economia.gasolinaMaxPorPiedra);
                float k = EditorGUILayout.Slider(new GUIContent("Curva de gasolina (k)", "Gasolina = máx × desgaste^k"), economia.curvaK, 0.2f, 6f);
                if (EditorGUI.EndChangeCheck()) CambiarEconomia(() => { economia.bonusEsferaPerfecta = Mathf.Max(0, bonus); economia.gasolinaMaxPorPiedra = Mathf.Max(0f, gas); economia.curvaK = k; });

                Rect r = GUILayoutUtility.GetRect(10f, 40f, GUILayout.ExpandWidth(true));
                r.xMin += 4f; r.xMax -= 4f;
                EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.25f));
                for (int i = 0; i <= 100; i++)
                {
                    float v = Mathf.Pow(i / 100f, economia.curvaK);
                    float w = r.width / 101f;
                    EditorGUI.DrawRect(new Rect(r.x + i * w, r.yMax - v * r.height, Mathf.Ceil(w), v * r.height), new Color(0.95f, 0.75f, 0.2f, 0.9f));
                }
                GUI.Label(new Rect(r.x + 4f, r.y, 300f, 16f), "Gasolina según desgaste (0 % → 100 %)", EditorStyles.whiteMiniLabel);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void Tramo(AgujeroSimple a, string nombre, float umbral, int premio, Action<float, int> asignar)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(nombre + " desde", GUILayout.Width(150f));
            float u = EditorGUILayout.Slider(umbral, 0f, 100f, GUILayout.Width(position.width * 0.35f));
            GUILayout.Label("%", GUILayout.Width(14f));
            int p = EditorGUILayout.DelayedIntField(premio, GUILayout.Width(60f));
            GUILayout.Label("monedas");
            if (!Mathf.Approximately(u, umbral) || p != premio) CambiarAgujero(a, () => asignar(Mathf.Round(u), Mathf.Max(0, p)));
        }
    }

    private static int MonedasCon(AgujeroSimple a, float pureza)
    {
        // Igual que AgujeroSimple.CalcularRecompensa.
        if (pureza >= a.umbralPerfecto) return a.premioPerfecto;
        if (pureza >= a.umbralBueno) return a.premioBueno;
        if (pureza >= a.umbralAceptable) return a.premioAceptable;
        return a.premioMalo;
    }

    private void DibujarBarraDesgaste(AgujeroSimple a)
    {
        int max = Mathf.Max(1, Mathf.Max(a.premioPerfecto, a.premioBueno, a.premioAceptable, a.premioMalo));
        Rect r = GUILayoutUtility.GetRect(10f, 46f, GUILayout.ExpandWidth(true));
        r.xMin += 4f; r.xMax -= 4f;
        Rect barra = new Rect(r.x, r.y + 4f, r.width, 26f);
        float w = barra.width / 101f;

        int inicio = 0;
        for (int i = 0; i <= 101; i++)
        {
            bool corte = i == 101 || MonedasCon(a, i) != MonedasCon(a, inicio);
            if (!corte) continue;
            int m = MonedasCon(a, inicio);
            Color c = !a.darMonedasPorTramos ? new Color(0.3f, 0.3f, 0.3f) : m <= 0 ? new Color(0.25f, 0.25f, 0.28f) : ColorCalor(m / (float)max);
            Rect seg = new Rect(barra.x + inicio * w, barra.y, (i - inicio) * w, barra.height);
            EditorGUI.DrawRect(seg, c);
            EditorGUI.DrawRect(new Rect(seg.x, seg.y, 1f, seg.height), new Color(0f, 0f, 0f, 0.5f));
            GUIStyle s = new GUIStyle(estiloCentrado); s.normal.textColor = Luminancia(c) > 0.55f ? Color.black : Color.white;
            if (seg.width > 26f) GUI.Label(seg, m + " mon.", s);
            inicio = i;
        }
        for (int p = 0; p <= 100; p += 10)
            GUI.Label(new Rect(barra.x + p * w - 14f, barra.yMax, 28f, 14f), p + "%", EditorStyles.centeredGreyMiniLabel);
    }

    private void DibujarTablaDesgaste(AgujeroSimple a)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("Desgaste →", EditorStyles.miniBoldLabel, GUILayout.Width(70f));
            for (int p = 0; p <= 100; p += 10)
                GUILayout.Label(p + "%: " + MonedasCon(a, p), EditorStyles.miniLabel, GUILayout.Width(50f));
        }
    }

    private void OrdenarTramos(AgujeroSimple a)
    {
        CambiarAgujero(a, () =>
        {
            var t = new List<KeyValuePair<float, int>>
            {
                new KeyValuePair<float, int>(a.umbralPerfecto, a.premioPerfecto),
                new KeyValuePair<float, int>(a.umbralBueno, a.premioBueno),
                new KeyValuePair<float, int>(a.umbralAceptable, a.premioAceptable)
            };
            t.Sort((x, y) => y.Key.CompareTo(x.Key));
            a.umbralPerfecto = t[0].Key; a.premioPerfecto = t[0].Value;
            a.umbralBueno = t[1].Key; a.premioBueno = t[1].Value;
            a.umbralAceptable = t[2].Key; a.premioAceptable = t[2].Value;
        });
    }

    private static void CambiarAgujero(AgujeroSimple a, Action cambio)
    {
        Undo.RecordObject(a, "Matriz de economía");
        cambio();
        EditorUtility.SetDirty(a);
        if (!EditorUtility.IsPersistent(a))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(a)) PrefabUtility.RecordPrefabInstancePropertyModifications(a);
            EditorSceneManager.MarkSceneDirty(a.gameObject.scene);
        }
    }

    // ---------- Pestaña 3: progresión prevista ----------

    private void DibujarProgresion()
    {
        if (economia == null || economia.ordenCompras == null || economia.ordenCompras.Count == 0)
        {
            EditorGUILayout.HelpBox("EconomiaDemo no tiene orden de compras previsto.", MessageType.Info);
            return;
        }

        EditorGUILayout.HelpBox("Orden de compras previsto (hoja PROGRESION del Excel) con los precios actuales: " +
                                "cuánto cuesta cada paso, lo acumulado y las monedas por minuto que hacen falta para llegar a tiempo.", MessageType.None);

        int acumulado = 0;
        int maxPaso = 1;
        foreach (PasoCompra p in economia.ordenCompras)
            if (p != null && economia.Tiene(p.id) && economia.PagaCon(p.id) == PagoMejora.Monedas && p.nivel <= economia.NivelesMax(p.id))
                maxPaso = Mathf.Max(maxPaso, economia.Coste(p.id, p.nivel));

        scroll = EditorGUILayout.BeginScrollView(scroll);
        Rect cab = GUILayoutUtility.GetRect(10f, AltoFila, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(cab, new Color(0f, 0f, 0f, 0.25f));
        GUI.Label(new Rect(cab.x + 4f, cab.y, 60f, cab.height), "Minuto", EditorStyles.boldLabel);
        GUI.Label(new Rect(cab.x + 64f, cab.y, 200f, cab.height), "Compra", EditorStyles.boldLabel);
        GUI.Label(new Rect(cab.x + 264f, cab.y, 70f, cab.height), "Precio", estiloCabecera);
        GUI.Label(new Rect(cab.x + 334f, cab.y, 80f, cab.height), "Acumulado", estiloCabecera);
        GUI.Label(new Rect(cab.x + 414f, cab.y, 90f, cab.height), "Monedas/min", estiloCabecera);

        float minutoAnterior = 0f;
        foreach (PasoCompra p in economia.ordenCompras)
        {
            if (p == null) continue;
            bool valido = economia.Tiene(p.id) && p.nivel >= 1 && p.nivel <= economia.NivelesMax(p.id);
            bool esferas = valido && economia.PagaCon(p.id) == PagoMejora.EsferasPerfectas;
            int coste = valido ? economia.Coste(p.id, p.nivel) : 0;
            if (valido && !esferas) acumulado += coste;

            Rect r = GUILayoutUtility.GetRect(10f, AltoFila, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(r.x + 4f, r.y, 60f, r.height), p.minutoPrevisto.ToString("0.0"));
            GUI.Label(new Rect(r.x + 64f, r.y, 200f, r.height), EconomiaDemo.NombreVisible(p.id) + "  Nv " + p.nivel, estiloNombre);

            Rect celda = new Rect(r.x + 266f, r.y + 2f, 66f, r.height - 4f);
            Color fondo = !valido ? new Color(0.6f, 0.15f, 0.15f) : esferas ? new Color(0.5f, 0.3f, 0.75f)
                        : coste <= 0 ? new Color(0.3f, 0.6f, 0.35f) : ColorCalor(Mathf.Log(coste + 1f) / Mathf.Log(maxPaso + 1f));
            EditorGUI.DrawRect(celda, fondo);
            GUIStyle s = new GUIStyle(estiloCentrado); s.normal.textColor = Luminancia(fondo) > 0.55f ? Color.black : Color.white;
            GUI.Label(celda, !valido ? "¿?" : coste <= 0 ? "GRATIS" : coste + (esferas ? " ◆" : ""), s);

            GUI.Label(new Rect(r.x + 334f, r.y, 80f, r.height), acumulado.ToString(), estiloCentrado);
            float minutos = Mathf.Max(0.1f, p.minutoPrevisto - minutoAnterior);
            GUI.Label(new Rect(r.x + 414f, r.y, 90f, r.height), esferas ? "-" : (coste / minutos).ToString("0.0"), estiloCentrado);

            // Barra del acumulado.
            Rect barra = new Rect(r.x + 510f, r.y + 6f, Mathf.Max(0f, r.width - 520f), r.height - 12f);
            EditorGUI.DrawRect(barra, new Color(0f, 0f, 0f, 0.2f));
            float total = Mathf.Max(1f, TotalProgresion());
            EditorGUI.DrawRect(new Rect(barra.x, barra.y, barra.width * acumulado / total, barra.height), new Color(0.95f, 0.75f, 0.2f, 0.85f));
            minutoAnterior = p.minutoPrevisto;
        }
        EditorGUILayout.EndScrollView();
    }

    private int TotalProgresion()
    {
        int t = 0;
        foreach (PasoCompra p in economia.ordenCompras)
            if (p != null && economia.Tiene(p.id) && p.nivel >= 1 && p.nivel <= economia.NivelesMax(p.id) && economia.PagaCon(p.id) == PagoMejora.Monedas)
                t += economia.Coste(p.id, p.nivel);
        return t;
    }

    // ---------- Utilidades visuales ----------

    private static Color ColorCalor(float t)
    {
        t = Mathf.Clamp01(t);
        Color verde = new Color(0.27f, 0.7f, 0.4f), amarillo = new Color(0.97f, 0.82f, 0.25f), rojo = new Color(0.9f, 0.3f, 0.25f);
        return t < 0.5f ? Color.Lerp(verde, amarillo, t * 2f) : Color.Lerp(amarillo, rojo, (t - 0.5f) * 2f);
    }

    private static float Luminancia(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

    private void Chip(Rect r, string texto, Color color)
    {
        EditorGUI.DrawRect(r, color);
        GUI.Label(r, texto, estiloEtiqueta);
    }
}
