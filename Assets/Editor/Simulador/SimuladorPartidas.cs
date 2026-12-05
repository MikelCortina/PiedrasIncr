using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Simulador de partidas (solo editor). Modelo simplificado del bucle jugable, segundo a segundo:
///
///   buscar piedra → patearla (desgaste por patada) o pasarla por el torbellino → meterla en el agujero
///   → monedas según la pureza (tramos del agujero de la escena) → recoger un % → comprar en el orden del Excel.
///
/// Todo lo que NO sale del Excel ni de la escena es un SUPUESTO editable (perfil del jugador y efecto de
/// cada herramienta) y está marcado así en la ventana: se calibra con la telemetría de partidas reales.
/// No toca el juego ni la escena.
/// </summary>
public static class SimuladorPartidas
{
    // =====================================================
    // CONFIGURACIÓN
    // =====================================================

    public enum Estrategia { OrdenDelExcel, MasBarataPrimero }

    [Serializable]
    public class Perfil
    {
        public string nombre = "Medio";

        [Tooltip("Segundos en ir a por una piedra y dejarla lista para patear (sin contar las patadas).")]
        public float segundosBuscarPiedra = 12f;
        [Tooltip("Segundos entre patada y patada (andar hasta la piedra y patear).")]
        public float segundosPorPatada = 2.5f;
        [Tooltip("Desgaste por patada, de 0 a 1 (0,006 = 0,6 %, lo que se mide en el juego; el Excel dice 0,025).")]
        public float desgastePorPatada = 0.006f;
        [Tooltip("El jugador mete la piedra cuando llega a esta pureza (0-1)...")]
        [Range(0f, 1f)] public float purezaObjetivo = 0.4f;
        [Tooltip("...o cuando lleva estas patadas, aunque no haya llegado (las que hacen falta para llevarla hasta el agujero).")]
        public int maximoPatadasPorPiedra = 10;
        [Tooltip("Parte de las monedas que salen del agujero que el jugador recoge (0-1). El Fusil no la cambia: solo aspira más rápido.")]
        [Range(0f, 1f)] public float recogidaMonedas = 0.85f;
        [Tooltip("Segundos que pierde en cada compra (ir a la tienda, decidir, comprar).")]
        public float segundosPorCompra = 15f;
        [Tooltip("Variación al azar de los tiempos (0,2 = ±20 %).")]
        [Range(0f, 1f)] public float variacion = 0.2f;
        public Estrategia estrategia = Estrategia.OrdenDelExcel;

        public Perfil Copia() { return (Perfil)MemberwiseClone(); }

        public static Perfil Lento() => new Perfil
        {
            nombre = "Lento", segundosBuscarPiedra = 18f, segundosPorPatada = 3.5f, purezaObjetivo = 0.3f,
            maximoPatadasPorPiedra = 12, recogidaMonedas = 0.7f, segundosPorCompra = 30f, variacion = 0.3f
        };

        public static Perfil Medio() => new Perfil();

        public static Perfil Experto() => new Perfil
        {
            nombre = "Experto", segundosBuscarPiedra = 8f, segundosPorPatada = 1.8f, purezaObjetivo = 0.7f,
            maximoPatadasPorPiedra = 8, recogidaMonedas = 0.95f, segundosPorCompra = 8f, variacion = 0.15f
        };
    }

    [Serializable]
    public class Supuestos
    {
        [Header("Partida")]
        [Tooltip("Minuto en que acaba la intro y empieza el juego libre.")]
        public float minutoFinIntro = 2f;
        [Tooltip("La simulación se corta aquí si no se ha terminado.")]
        public float minutoMaximo = 60f;
        [Tooltip("Piedras sueltas por el mapa al empezar el juego libre.")]
        public int piedrasIniciales = 20;

        [Header("Agujero (se leen de la escena abierta si está)")]
        public float umbralPerfecto = 0.7f;
        public int premioPerfecto = 6;
        public float umbralBueno = 0.4f;
        public int premioBueno = 3;
        public float umbralAceptable = 0f;
        public int premioAceptable = 1;
        public int premioMalo = 0;

        [Header("Torbellino")]
        [Tooltip("Se usa en cuanto se compra: lleva tantas piedras a la vez como su nivel y las desgasta a la velocidad del Excel.")]
        public bool usarTorbellino = true;
        [Tooltip("Con el torbellino, buscar cada piedra cuesta esta parte del tiempo normal (las atrae él).")]
        [Range(0f, 1f)] public float factorBuscarConTorbellino = 0.5f;

        [Header("Lanzapiedras (generador de meteoritos)")]
        [Tooltip("Nivel con el que empieza (se reconstruye en la intro).")]
        public int nivelInicialLanzapiedras = 1;
        [Tooltip("Segundos que tarda el jugador en ir a la diana y activarla cuando no quedan piedras.")]
        public float segundosIrADiana = 10f;
        [Tooltip("Con menos piedras que esto en el mapa, el jugador va a por más a la diana.")]
        public int piedrasMinimas = 3;

        [Header("Arma Lunar (del código)")]
        [Tooltip("La torreta rompe un asteroide cada 30 / 24 / 19,2 s (EconomiaDemo) y cae una piedra nueva, sin que el jugador haga nada.")]
        public bool armaLunarDaPiedras = true;

        [Header("Fusil Monedas (del código)")]
        [Tooltip("Segundos que pierde el jugador por cada moneda que sale del agujero (aspirarla y, con las estructuras, dispararla para pagar).")]
        public float segundosPorMoneda = 0.4f;
        [Tooltip("Cada nivel del Fusil por encima del 1 aspira y dispara este tanto más rápido (ArmaMonedas: 15 %).")]
        [Range(0f, 1f)] public float fusilVelocidadPorNivel = 0.15f;

        [Header("Efectos sin dato en el juego (SUPUESTOS)")]
        [Tooltip("Cada pared colocada ahorra este tanto del tiempo por piedra (las piedras rebotan y no se escapan).")]
        [Range(0f, 0.2f)] public float paredAhorroTiempo = 0.02f;
        [Tooltip("Cada tramo de cinta ahorra este tanto del tiempo por piedra (las lleva sola a 1 m/s; no las desgasta).")]
        [Range(0f, 0.2f)] public float cintaAhorroTiempo = 0.04f;
        [Tooltip("Ahorro máximo sumando paredes y cintas.")]
        [Range(0f, 0.9f)] public float ahorroMaximo = 0.5f;
        [Tooltip("Tras comprar el Fisionador, el jugador lleva todas las piedras a esfera perfecta (100 %) para el misil.")]
        public bool esferasTrasFisionador = true;
    }

    // =====================================================
    // RESULTADO
    // =====================================================

    public class Compra
    {
        public int paso;          // posición en el orden del Excel (0 = fuera del orden)
        public string id;
        public int nivel;
        public int coste;
        public float minuto;
        public float minutoPrevisto;
    }

    public class Resultado
    {
        public readonly List<Compra> compras = new List<Compra>();
        public readonly List<float> monedasPorMinuto = new List<float>();   // saldo al final de cada minuto
        public readonly List<float> gananciaPorMinuto = new List<float>();  // monedas ganadas en cada minuto
        public float minutoFinal = -1f;     // misil comprado (-1 = no se termina)
        public float mayorEspera;           // minutos entre compras (desde el juego libre)
        public string pasoDeMayorEspera = "";
        public int piedrasMetidas;
        public int esferas;
        public int monedasGanadas;
        public float minutosSinPiedras;
        public float gasolina;              // fracción del tanque
        public float MinutoDe(string id, int nivel)
        {
            foreach (Compra c in compras) if (c.id == id && c.nivel == nivel) return c.minuto;
            return -1f;
        }
        public float MinutoPrimera(string id)
        {
            foreach (Compra c in compras) if (c.id == id) return c.minuto;
            return -1f;
        }
    }

    // =====================================================
    // SIMULACIÓN
    // =====================================================

    private class Estado
    {
        public float t;               // segundos desde el inicio (incluida la intro)
        public int monedas;
        public int esferas;
        public int piedras;
        public float gasolina;
        public float relojArmaLunar;  // segundos acumulados hacia la siguiente piedra de la torreta
        public readonly Dictionary<string, int> niveles = new Dictionary<string, int>();
        public int Nivel(string id) { int n; return niveles.TryGetValue(id, out n) ? n : 0; }
    }

    public static Resultado Simular(EconomiaDemo eco, Perfil p, Supuestos s, int semilla)
    {
        System.Random azar = new System.Random(semilla);
        Resultado r = new Resultado();
        Estado e = new Estado
        {
            t = s.minutoFinIntro * 60f,
            piedras = s.piedrasIniciales
        };
        e.niveles[EconomiaDemo.Ids.Lanzapiedras] = Mathf.Max(0, s.nivelInicialLanzapiedras);

        float limite = s.minutoMaximo * 60f;
        float ultimaCompra = e.t;
        int minutoAnotado = Mathf.FloorToInt(e.t / 60f);
        int gananciaMinuto = 0;
        for (int m = 0; m < minutoAnotado; m++) { r.monedasPorMinuto.Add(0); r.gananciaPorMinuto.Add(0); }

        int guarda = 0;
        while (e.t < limite && r.minutoFinal < 0f && guarda++ < 100000)
        {
            // 1. Comprar todo lo que se pueda (cada compra cuesta su tiempo).
            Compra c;
            while ((c = SiguienteCompra(eco, p, e)) != null && Pagar(eco, e, c))
            {
                Avanzar(eco, s, e, Variar(p.segundosPorCompra, p.variacion, azar));
                c.minuto = e.t / 60f;
                r.compras.Add(c);

                float espera = (e.t - ultimaCompra) / 60f;
                if (espera > r.mayorEspera)
                {
                    r.mayorEspera = espera;
                    r.pasoDeMayorEspera = EconomiaDemo.NombreVisible(c.id) + " " + c.nivel;
                }
                ultimaCompra = e.t;

                if (c.id == EconomiaDemo.Ids.MisilGrande) { r.minutoFinal = c.minuto; break; }
            }
            if (r.minutoFinal >= 0f) break;

            // 2. Sin piedras: ir a la diana.
            if (e.piedras < Mathf.Max(1, s.piedrasMinimas))
            {
                int nivelDiana = e.Nivel(EconomiaDemo.Ids.Lanzapiedras);
                if (nivelDiana <= 0)
                {
                    // Sin generador no hay más piedras: se espera (atasco).
                    Avanzar(eco, s, e, 30f);
                    r.minutosSinPiedras += 0.5f;
                    Anotar(r, e, ref minutoAnotado, ref gananciaMinuto);
                    continue;
                }
                float ir = Variar(s.segundosIrADiana, p.variacion, azar) + eco.EsperaLanzapiedras(nivelDiana);
                Avanzar(eco, s, e, ir);
                e.piedras += eco.PiedrasPorGolpeLanzapiedras(nivelDiana);
                if (e.piedras < s.piedrasMinimas) r.minutosSinPiedras += ir / 60f;
            }

            // 3. Trabajar un lote de piedras (1, o las que lleve el torbellino).
            int nivelTorbellino = s.usarTorbellino ? e.Nivel(EconomiaDemo.Ids.Torbellino) : 0;
            int lote = Mathf.Clamp(nivelTorbellino > 0 ? nivelTorbellino : 1, 1, Mathf.Max(1, e.piedras));
            bool buscarEsfera = s.esferasTrasFisionador && e.Nivel(EconomiaDemo.Ids.Fisionador) > 0;
            float objetivo = buscarEsfera ? 1f : p.purezaObjetivo;

            float ahorro = Mathf.Min(s.ahorroMaximo,
                e.Nivel(EconomiaDemo.Ids.Pared) * s.paredAhorroTiempo + e.Nivel(EconomiaDemo.Ids.Cinta) * s.cintaAhorroTiempo);

            float segundos;
            float pureza;
            if (nivelTorbellino > 0)
            {
                // El torbellino desgasta todas las del lote a la vez.
                float velocidad = Mathf.Max(0.0001f, eco.desgasteTorbellinoPorSegundo);
                segundos = lote * Variar(p.segundosBuscarPiedra, p.variacion, azar) * s.factorBuscarConTorbellino
                         + objetivo / velocidad;
                pureza = objetivo;
            }
            else
            {
                float porPatada = Mathf.Max(0.0001f, p.desgastePorPatada);
                int patadas = Mathf.Min(Mathf.CeilToInt(objetivo / porPatada),
                                        buscarEsfera ? int.MaxValue : Mathf.Max(1, p.maximoPatadasPorPiedra));
                pureza = Mathf.Min(1f, patadas * porPatada);
                segundos = Variar(p.segundosBuscarPiedra, p.variacion, azar) + patadas * Variar(p.segundosPorPatada, p.variacion, azar);
            }
            segundos = Mathf.Max(1f, segundos * (1f - ahorro));
            e.piedras -= lote;
            Avanzar(eco, s, e, segundos);

            // 4. Meterlas en el agujero: en el juego las monedas solo salen de aquí.
            r.piedrasMetidas += lote;
            int nivelFusil = e.Nivel(EconomiaDemo.Ids.FusilMonedas);
            int monedasLote = 0;
            for (int i = 0; i < lote; i++)
            {
                bool esfera = pureza >= 0.9999f;
                monedasLote += Recoger(Premio(s, pureza), p.recogidaMonedas, azar);
                e.gasolina += eco.GasolinaPorPiedra(pureza);
                if (esfera) { e.esferas++; r.esferas++; }
            }

            // Aspirar las monedas cuesta tiempo; el Fusil lo acelera.
            float factorFusil = 1f + s.fusilVelocidadPorNivel * Mathf.Max(0, nivelFusil - 1);
            Avanzar(eco, s, e, monedasLote * s.segundosPorMoneda / factorFusil);
            e.monedas += monedasLote;
            r.monedasGanadas += monedasLote;
            gananciaMinuto += monedasLote;

            Anotar(r, e, ref minutoAnotado, ref gananciaMinuto);
        }

        r.gasolina = e.gasolina;
        Anotar(r, e, ref minutoAnotado, ref gananciaMinuto);
        return r;
    }

    // Siguiente compra que el jugador quiere hacer (sin comprobar el dinero).
    private static Compra SiguienteCompra(EconomiaDemo eco, Perfil p, Estado e)
    {
        List<PasoCompra> orden = eco.ordenCompras;
        if (orden == null) return null;

        Compra mejor = null;
        for (int i = 0; i < orden.Count; i++)
        {
            PasoCompra paso = orden[i];
            if (paso == null || string.IsNullOrEmpty(paso.id) || e.Nivel(paso.id) >= paso.nivel) continue;
            if (!eco.Tiene(paso.id)) continue;

            // Los niveles van de uno en uno: el siguiente de esa mejora.
            int nivel = e.Nivel(paso.id) + 1;
            int coste = eco.Coste(paso.id, nivel);
            if (coste < 0) continue;

            Compra c = new Compra { paso = i + 1, id = paso.id, nivel = nivel, coste = coste, minutoPrevisto = paso.minutoPrevisto };
            if (p.estrategia == Estrategia.OrdenDelExcel) return c;
            if (mejor == null || CosteEnMonedas(eco, c) < CosteEnMonedas(eco, mejor)) mejor = c;
        }
        return mejor;
    }

    private static int CosteEnMonedas(EconomiaDemo eco, Compra c)
    {
        return eco.PagaCon(c.id) == PagoMejora.EsferasPerfectas ? int.MaxValue / 2 : c.coste;
    }

    private static bool Pagar(EconomiaDemo eco, Estado e, Compra c)
    {
        if (eco.PagaCon(c.id) == PagoMejora.EsferasPerfectas)
        {
            if (e.esferas < c.coste) return false;
            e.esferas -= c.coste;
        }
        else
        {
            if (e.monedas < c.coste) return false;
            e.monedas -= c.coste;
        }
        e.niveles[c.id] = c.nivel;
        return true;
    }

    private static int Premio(Supuestos s, float pureza)
    {
        if (pureza >= s.umbralPerfecto) return s.premioPerfecto;
        if (pureza >= s.umbralBueno) return s.premioBueno;
        if (pureza >= s.umbralAceptable) return s.premioAceptable;
        return s.premioMalo;
    }

    // Pasa el tiempo; mientras, la torreta lunar (si está) va soltando piedras.
    private static void Avanzar(EconomiaDemo eco, Supuestos s, Estado e, float segundos)
    {
        if (segundos <= 0f) return;
        e.t += segundos;

        int nivelLunar = s.armaLunarDaPiedras ? e.Nivel(EconomiaDemo.Ids.ArmaLunar) : 0;
        if (nivelLunar <= 0) return;
        float intervalo = Mathf.Max(1f, eco.IntervaloArmaLunar(nivelLunar));
        e.relojArmaLunar += segundos;
        while (e.relojArmaLunar >= intervalo)
        {
            e.relojArmaLunar -= intervalo;
            e.piedras++;
        }
    }

    private static int Recoger(int monedas, float tasa, System.Random azar)
    {
        int recogidas = 0;
        for (int i = 0; i < monedas; i++) if (azar.NextDouble() < tasa) recogidas++;
        return recogidas;
    }

    private static float Variar(float valor, float variacion, System.Random azar)
    {
        if (variacion <= 0f) return valor;
        return Mathf.Max(0f, valor * (1f + (float)(azar.NextDouble() * 2.0 - 1.0) * variacion));
    }

    private static void Anotar(Resultado r, Estado e, ref int minutoAnotado, ref int gananciaMinuto)
    {
        int minuto = Mathf.FloorToInt(e.t / 60f);
        while (minutoAnotado < minuto)
        {
            r.monedasPorMinuto.Add(e.monedas);
            r.gananciaPorMinuto.Add(gananciaMinuto);
            gananciaMinuto = 0;
            minutoAnotado++;
        }
    }

    // =====================================================
    // VARIAS PARTIDAS
    // =====================================================

    public class Estadistica
    {
        public readonly List<Resultado> partidas = new List<Resultado>();
        public Resultado Mediana;

        /// <summary>Percentil (0-1) del minuto de una compra entre las partidas que la hacen. -1 = ninguna.</summary>
        public float Percentil(string id, int nivel, float q, out int hechas)
        {
            List<float> minutos = new List<float>();
            foreach (Resultado r in partidas)
            {
                float m = r.MinutoDe(id, nivel);
                if (m >= 0f) minutos.Add(m);
            }
            hechas = minutos.Count;
            return PercentilDe(minutos, q);
        }

        public float Percentil(Func<Resultado, float> valor, float q)
        {
            List<float> lista = new List<float>();
            foreach (Resultado r in partidas)
            {
                float v = valor(r);
                if (v >= 0f) lista.Add(v);
            }
            return PercentilDe(lista, q);
        }

        public int Terminadas
        {
            get { int n = 0; foreach (Resultado r in partidas) if (r.minutoFinal >= 0f) n++; return n; }
        }
    }

    public static float PercentilDe(List<float> lista, float q)
    {
        if (lista == null || lista.Count == 0) return -1f;
        lista.Sort();
        float pos = Mathf.Clamp01(q) * (lista.Count - 1);
        int i = Mathf.FloorToInt(pos);
        int j = Mathf.Min(lista.Count - 1, i + 1);
        return Mathf.Lerp(lista[i], lista[j], pos - i);
    }

    public static Estadistica SimularVarias(EconomiaDemo eco, Perfil p, Supuestos s, int partidas, int semilla)
    {
        Estadistica est = new Estadistica();
        for (int i = 0; i < Mathf.Max(1, partidas); i++)
            est.partidas.Add(Simular(eco, p, s, semilla + i * 7919));

        // "Mediana": la partida cuyo final (o compras hechas) queda en medio.
        List<Resultado> ordenadas = new List<Resultado>(est.partidas);
        ordenadas.Sort((a, b) =>
        {
            float fa = a.minutoFinal >= 0f ? a.minutoFinal : 1000f - a.compras.Count;
            float fb = b.minutoFinal >= 0f ? b.minutoFinal : 1000f - b.compras.Count;
            return fa.CompareTo(fb);
        });
        est.Mediana = ordenadas[ordenadas.Count / 2];
        return est;
    }
}
