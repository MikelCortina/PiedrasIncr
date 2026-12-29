using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PasoCompra
{
    public string id;
    public int nivel;
    public float minutoPrevisto;

    public PasoCompra()
    {
    }

    public PasoCompra(string id, int nivel, float minutoPrevisto)
    {
        this.id = id;
        this.nivel = nivel;
        this.minutoPrevisto = minutoPrevisto;
    }
}

public enum PagoMejora
{
    Monedas,
    EsferasPerfectas
}

[Serializable]
public class PrecioMejora
{
    public string id;
    public int costeBase;
    public float multiplicador = 1f;
    public int nivelesMax = 1;
    public PagoMejora pagaCon = PagoMejora.Monedas;
    public bool primerNivelGratis;
    [Tooltip("Opcional: precio exacto de cada nivel. Si tiene valores, sustituye a base × mult^(N-1).")]
    public int[] costesFijos;
    [Tooltip("Compras que no están en el Excel (se miden en F10/F11).")]
    public bool extra;

    [Header("Sin límite (estructuras)")]
    [Tooltip("Se compra tantas veces como se quiera: no hay niveles ni AGOTADO. El precio de la unidad k sube por escalones:\n" +
             "escalón = (k-1) / subeCadaUnidades\nprecio = costeBase × multiplicador^escalón + sumaPorEscalon × escalón (con tope en precioMaximo).\n" +
             "nivelesMax solo dice cuántas unidades se enseñan en la Matriz de economía.")]
    public bool sinLimite;
    [Tooltip("Cada cuántas unidades compradas sube el precio (1 = sube con cada unidad).")]
    public int subeCadaUnidades = 1;
    [Tooltip("Monedas que se suman en cada escalón (además del multiplicador).")]
    public int sumaPorEscalon;
    [Tooltip("Precio máximo de una unidad. 0 = sin tope.")]
    public int precioMaximo;

    public PrecioMejora()
    {
    }

    public PrecioMejora(string id, int costeBase, float multiplicador, int nivelesMax, PagoMejora pagaCon = PagoMejora.Monedas, bool primerNivelGratis = false)
    {
        this.id = id;
        this.costeBase = costeBase;
        this.multiplicador = multiplicador;
        this.nivelesMax = nivelesMax;
        this.pagaCon = pagaCon;
        this.primerNivelGratis = primerNivelGratis;
    }
}

[CreateAssetMenu(fileName = "EconomiaDemo", menuName = "PiedrasIncr/Economia Demo")]
public class EconomiaDemo : ScriptableObject
{
    public static class Ids
    {
        public const string FusilMonedas = "FusilMonedas";
        public const string Torbellino = "Torbellino";
        public const string Lanzapiedras = "Lanzapiedras";
        public const string ArmaLunar = "ArmaLunar";
        public const string Fisionador = "Fisionador";
        public const string MisilGrande = "MisilGrande";
        public const string Cinta = "Cinta";
        public const string Pared = "Pared";
        public const string Botas = "Botas";
        public const string Jetpack = "Jetpack";
        public const string Iman = "Iman";
        public const string ImanAlcance = "ImanAlcance";
        public const string TorbellinoAlcance = "TorbellinoAlcance";
        public const string TorbellinoMovilidad = "TorbellinoMovilidad";
        public const string Martillo = "Martillo";
        public const string Bot = "Bot";
        public const string PulsoAire = "PulsoAire";

        // Estructuras de la Tienda de Estructuras (precio por unidad comprada, como Cinta y Pared).
        public const string Libre = "Libre";
        public const string Procesadora = "Procesadora";
        public const string Ventilador = "Ventilador";

        // Ruinas que se reparan con monedas (ConstruccionConMonedas).
        public const string GeneradorAranas = "GeneradorAranas";
        public const string TiendaEdificios = "TiendaEdificios";
    }

    public static string NombreVisible(string id)
    {
        switch (id)
        {
            case Ids.FusilMonedas: return "Fusil Monedas";
            case Ids.Torbellino: return "Torbellino";
            case Ids.Lanzapiedras: return "Lanzapiedras";
            case Ids.ArmaLunar: return "Arma Lunar";
            case Ids.Fisionador: return "Fisionador";
            case Ids.MisilGrande: return "Misil grande";
            case Ids.Cinta: return "Cinta";
            case Ids.Pared: return "Pared";
            case Ids.Botas: return "Botas";
            case Ids.Jetpack: return "Jetpack";
            case Ids.Iman: return "Imán";
            case Ids.ImanAlcance: return "Alcance del imán";
            case Ids.TorbellinoAlcance: return "Alcance del torbellino";
            case Ids.TorbellinoMovilidad: return "Movilidad del torbellino";
            case Ids.Martillo: return "Martillo";
            case Ids.Bot: return "Tienda de arañas: comprar araña";
            case Ids.PulsoAire: return "Arma de pulso de aire";
            case Ids.Libre: return "Pieza libre";
            case Ids.Procesadora: return "Procesadora (estructura)";
            case Ids.Ventilador: return "Ventilador";
            case Ids.GeneradorAranas: return "Tienda de arañas (reparar y mejorar)";
            case Ids.TiendaEdificios: return "Mesa de crafteo de estructuras (reparar y mejorar)";
            case EconomiaJuego.IdsJuego.PiedraDorada: return "Piedra dorada";
            case EconomiaJuego.IdsJuego.DianaTipo: return "Tipo de piedra de la diana";
            case EconomiaJuego.IdsJuego.CinturonOrbital: return "Cinturón orbital";
            case EconomiaJuego.IdsJuego.Laser: return "Láser";
            case EconomiaJuego.IdsJuego.BolaIman: return "Bola imán";
            case EconomiaJuego.IdsJuego.Refineria: return "Refinería";
            default: return id;
        }
    }

    [Header("Piedra y desgaste")]
    public float golpePatada = 0.005f;
    public float desgastePorMetro = 0.001f;
    public float desgasteTorbellinoPorSegundo = 0.015f;

    [Header("Fragmentos")]
    public float fragmentoCada = 0.025f;
    public int monedasPorFragmento = 1;
    public int bonusEsferaPerfecta = 10;
    [Range(0f, 1f)] public float recogidaAMano = 0.6f;
    public float[] recogidaPorNivelFusil = { 0.7f, 0.8f, 0.9f, 1f, 1f };

    [Header("Gasolina")]
    public float gasolinaMaxPorPiedra = 0.0001f;
    public float curvaK = 2f;
    public float tanqueLitrosVisual = 1000000f;

    [Header("Final")]
    [Tooltip("Ya no se usa: las esferas del misil son el precio 'MisilGrande' de la Matriz de economía.")]
    public int esferasParaMisil = 8;

    [Header("Lanzapiedras")]
    public float esperaNivel1 = 5f;
    public float menosPorNivel = 1f;

    [Header("Arma Lunar")]
    public float cadaNivel1 = 30f;
    public float cadenciaExtraPorNivel = 0.25f;

    [Header("Cinta")]
    public float velocidadCinta = 1f;

    [Header("Precios (coste nivel N = base × mult^(N-1))")]
    public List<PrecioMejora> precios = PreciosDelExcel();

    [Header("Orden de compras previsto (hoja PROGRESION)")]
    public List<PasoCompra> ordenCompras = OrdenDelExcel();

    public static List<PasoCompra> OrdenDelExcel()
    {
        // Plan de la demo v2 (doc «Rock It: economía, objetivos y mejoras»): primer cohete hacia el minuto 9,5
        // con 3 esferas y segundo misil (el final) hacia el 30.
        return new List<PasoCompra>
        {
            new PasoCompra(Ids.Botas, 1, 2.4f), new PasoCompra(Ids.Jetpack, 1, 3.6f),
            new PasoCompra(Ids.Botas, 2, 6.6f), new PasoCompra(Ids.Jetpack, 2, 9.5f), new PasoCompra(Ids.MisilGrande, 1, 9.5f),
            new PasoCompra(Ids.TiendaEdificios, 1, 12.7f), new PasoCompra(Ids.Torbellino, 1, 17.0f), new PasoCompra(Ids.Botas, 3, 19.5f),
            new PasoCompra(Ids.FusilMonedas, 1, 22.4f), new PasoCompra(Ids.Ventilador, 1, 24.5f), new PasoCompra(Ids.Torbellino, 2, 27.7f),
            new PasoCompra(Ids.MisilGrande, 2, 30.0f)
        };
    }

    public static List<PrecioMejora> PreciosDelExcel()
    {
        return new List<PrecioMejora>
        {
            new PrecioMejora(Ids.FusilMonedas, 8, 1.8f, 5),
            new PrecioMejora(Ids.Torbellino, 20, 1.9f, 5),
            new PrecioMejora(Ids.Lanzapiedras, 30, 2.5f, 3, PagoMejora.Monedas, true),
            new PrecioMejora(Ids.ArmaLunar, 90, 1.7f, 3),
            new PrecioMejora(Ids.Fisionador, 300, 1f, 1),
            new PrecioMejora(Ids.MisilGrande, 3, 1f, 2, PagoMejora.EsferasPerfectas) { costesFijos = new[] { 3, 8 } },
            MarcarSinLimite(new PrecioMejora(Ids.Cinta, 40, 1.3f, 10)),
            MarcarSinLimite(new PrecioMejora(Ids.Pared, 5, 1.3f, 10)),
            Extra(new PrecioMejora(Ids.Botas, 5, 2f, 3)),
            Extra(new PrecioMejora(Ids.Jetpack, 12, 2f, 4)),
            Extra(new PrecioMejora(Ids.Iman, 3, 1f, 1)),
            Extra(new PrecioMejora(Ids.ImanAlcance, 5, 2f, 3, PagoMejora.Monedas, true)),
            Extra(new PrecioMejora(Ids.TorbellinoAlcance, 5, 2f, 3, PagoMejora.Monedas, true)),
            Extra(new PrecioMejora(Ids.TorbellinoMovilidad, 5, 2f, 3, PagoMejora.Monedas, true)),
            Extra(new PrecioMejora(Ids.Martillo, 10, 1f, 1)),
            Extra(new PrecioMejora(Ids.Bot, 100, 1f, 4) { costesFijos = new[] { 100, 150, 200, 250 } }),
            MarcarSinLimite(Extra(new PrecioMejora(Ids.Libre, 20, 1.3f, 10))),
            MarcarSinLimite(Extra(new PrecioMejora(Ids.Procesadora, 150, 1.3f, 10))),
            MarcarSinLimite(Extra(new PrecioMejora(Ids.Ventilador, 60, 1.3f, 10))),
            Extra(new PrecioMejora(Ids.GeneradorAranas, 30, 2f, 3)),
            Extra(new PrecioMejora(Ids.TiendaEdificios, 15, 2f, 3)),
            Extra(new PrecioMejora(Ids.PulsoAire, 15, 1f, 1))
        };
    }

    /// <summary>
    /// Añade al asset las filas de PreciosDelExcel que aún no tiene (sin tocar las que ya hay).
    /// Devuelve cuántas ha añadido.
    /// </summary>
    public int AnadirPreciosQueFaltan()
    {
        if (precios == null) precios = new List<PrecioMejora>();
        int anadidos = 0;
        foreach (PrecioMejora p in PreciosDelExcel())
        {
            if (Tiene(p.id)) continue;
            precios.Add(p);
            anadidos++;
        }
        return anadidos;
    }

    [ContextMenu("Añadir precios que faltan (sin tocar los demás)")]
    private void AnadirPreciosQueFaltanMenu()
    {
        int n = AnadirPreciosQueFaltan();
        LogJuego.Info("EconomiaDemo: " + n + " precios añadidos.", this);
#if UNITY_EDITOR
        if (n > 0) UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    private static PrecioMejora Extra(PrecioMejora precio)
    {
        precio.extra = true;
        return precio;
    }

    private static PrecioMejora MarcarSinLimite(PrecioMejora precio)
    {
        precio.sinLimite = true;
        precio.subeCadaUnidades = 1;
        return precio;
    }

    // Estructuras de la mesa de crafteo: se compran sin límite (antes iban por niveles).
    private static readonly string[] IdsEstructuras = { Ids.Cinta, Ids.Pared, Ids.Libre, Ids.Procesadora, Ids.Ventilador };
    private const int VersionDatosActual = 3;
    [SerializeField, HideInInspector] private int versionDatos;

    private void OnEnable()
    {
        if (versionDatos >= VersionDatosActual || precios == null) return;

        if (versionDatos < 2)
        {
            foreach (string id in IdsEstructuras)
            {
                PrecioMejora p = BuscarPrecio(id);
                if (p == null || p.sinLimite) continue;
                p.sinLimite = true;
                p.subeCadaUnidades = 1;
                p.costesFijos = null; // el escalonado sale de base, multiplicador, escalones y tope
            }
        }

        if (versionDatos < 3)
        {
            // Antes había precios fuera de la matriz que tapaban el nivel 1 a 0: el Fusil "gratis" al abrir la tienda
            // (30 monedas) y la reconstrucción del Lanzapiedras (1 moneda). Ahora solo manda la matriz.
            FijarNivel1SiEsGratis(Ids.FusilMonedas, 30);
            FijarNivel1SiEsGratis(Ids.Lanzapiedras, 1);
        }

        versionDatos = VersionDatosActual;
#if UNITY_EDITOR
        if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    private void FijarNivel1SiEsGratis(string id, int precio)
    {
        PrecioMejora p = BuscarPrecio(id);
        if (p == null || p.sinLimite || Coste(id, 1) > 0) return;
        if (p.costesFijos == null || p.costesFijos.Length < p.nivelesMax)
        {
            int[] fijos = new int[p.nivelesMax];
            for (int i = 0; i < fijos.Length; i++) fijos[i] = Coste(id, i + 1);
            p.costesFijos = fijos;
        }
        p.costesFijos[0] = precio;
    }

    public bool Tiene(string id)
    {
        return BuscarPrecio(id) != null;
    }

    /// <summary>Se compra sin límite (estructuras): cualquier unidad 1, 2, 3... tiene precio.</summary>
    public bool SinLimite(string id)
    {
        PrecioMejora precio = BuscarPrecio(id);
        return precio != null && precio.sinLimite;
    }

    public int CosteOPorDefecto(string id, int nivel, int porDefecto)
    {
        PrecioMejora precio = BuscarPrecio(id);
        if (precio == null || nivel < 1 || (nivel > precio.nivelesMax && !precio.sinLimite)) return porDefecto;
        return Coste(id, nivel);
    }

    /// <summary>Precio de la unidad k de una compra sin límite (ver tooltip de PrecioMejora.sinLimite).</summary>
    public static int CosteEscalonado(PrecioMejora p, int unidad)
    {
        int escalon = (Mathf.Max(1, unidad) - 1) / Mathf.Max(1, p.subeCadaUnidades);
        double valor = p.costeBase * Math.Pow(Math.Max(0.0, p.multiplicador), escalon) + (double)p.sumaPorEscalon * escalon;
        valor = Math.Round(Math.Round(valor, 4), 0, MidpointRounding.AwayFromZero);
        if (p.precioMaximo > 0) valor = Math.Min(valor, p.precioMaximo);
        if (double.IsNaN(valor) || valor > int.MaxValue) return int.MaxValue;
        return (int)Math.Max(0.0, valor);
    }

    public static int CalcularCoste(int costeBase, float multiplicador, int exponente)
    {
        double valor = costeBase * Math.Pow(multiplicador, exponente);
        valor = Math.Round(valor, 4);
        return (int)Math.Round(valor, 0, MidpointRounding.AwayFromZero);
    }

    public PrecioMejora BuscarPrecio(string id)
    {
        if (string.IsNullOrEmpty(id) || precios == null) return null;
        for (int i = 0; i < precios.Count; i++)
        {
            if (precios[i] != null && string.Equals(precios[i].id, id, StringComparison.Ordinal)) return precios[i];
        }
        return null;
    }

    public int NivelesMax(string id)
    {
        PrecioMejora precio = BuscarPrecio(id);
        return precio != null ? precio.nivelesMax : 0;
    }

    public PagoMejora PagaCon(string id)
    {
        PrecioMejora precio = BuscarPrecio(id);
        return precio != null ? precio.pagaCon : PagoMejora.Monedas;
    }

    public int Coste(string id, int nivel)
    {
        PrecioMejora precio = BuscarPrecio(id);
        if (precio == null)
        {
            Debug.LogWarning("EconomiaDemo: no hay precio para '" + id + "'.", this);
            return -1;
        }

        if (precio.sinLimite && nivel >= 1) return CosteEscalonado(precio, nivel);

        if (nivel < 1 || nivel > precio.nivelesMax)
        {
            Debug.LogWarning("EconomiaDemo: nivel " + nivel + " fuera de rango para '" + id + "' (1.." + precio.nivelesMax + ").", this);
            return -1;
        }

        if (precio.costesFijos != null && precio.costesFijos.Length > 0)
        {
            return precio.costesFijos[Mathf.Min(nivel, precio.costesFijos.Length) - 1];
        }

        if (precio.primerNivelGratis)
        {
            if (nivel == 1) return 0;
            return CalcularCoste(precio.costeBase, precio.multiplicador, nivel - 2);
        }

        return CalcularCoste(precio.costeBase, precio.multiplicador, nivel - 1);
    }

    public int FragmentosPorPiedra
    {
        get { return fragmentoCada > 0f ? Mathf.RoundToInt(1f / fragmentoCada) : 0; }
    }

    public float TasaRecogida(int nivelFusil)
    {
        if (nivelFusil <= 0 || recogidaPorNivelFusil == null || recogidaPorNivelFusil.Length == 0) return recogidaAMano;
        int indice = Mathf.Min(nivelFusil, recogidaPorNivelFusil.Length) - 1;
        return recogidaPorNivelFusil[indice];
    }

    public float GasolinaPorPiedra(float desgaste)
    {
        return gasolinaMaxPorPiedra * Mathf.Pow(Mathf.Clamp01(desgaste), curvaK);
    }

    public float FraccionALitros(float fraccionTanque)
    {
        return fraccionTanque * tanqueLitrosVisual;
    }

    public int PiedrasPorGolpeLanzapiedras(int nivel)
    {
        return Mathf.Max(1, nivel);
    }

    public float EsperaLanzapiedras(int nivel)
    {
        return Mathf.Max(0f, esperaNivel1 - menosPorNivel * (Mathf.Max(1, nivel) - 1));
    }

    public virtual float IntervaloArmaLunar(int nivel)
    {
        return cadaNivel1 / Mathf.Pow(1f + cadenciaExtraPorNivel, Mathf.Max(1, nivel) - 1);
    }

    [ContextMenu("Restaurar precios y orden del Excel")]
    private void RestaurarPreciosDelExcel()
    {
        precios = PreciosDelExcel();
        ordenCompras = OrdenDelExcel();
    }

    private void OnValidate()
    {
        if (precios == null) return;
        HashSet<string> vistos = new HashSet<string>();
        for (int i = 0; i < precios.Count; i++)
        {
            PrecioMejora precio = precios[i];
            if (precio == null || string.IsNullOrEmpty(precio.id)) continue;
            if (!vistos.Add(precio.id)) Debug.LogWarning("EconomiaDemo: el id de precio '" + precio.id + "' está repetido.", this);
            if (precio.nivelesMax < 1) precio.nivelesMax = 1;
            if (precio.subeCadaUnidades < 1) precio.subeCadaUnidades = 1;
            if (precio.precioMaximo < 0) precio.precioMaximo = 0;
        }
    }
}
