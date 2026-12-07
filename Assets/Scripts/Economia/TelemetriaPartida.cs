using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Telemetría de la partida: apunta CÓMO se juega para calibrar el simulador de partidas.
/// No cambia nada del juego, solo escribe tres archivos en persistentDataPath/PiedrasIncr/Telemetria/:
///
///  · telemetria_FECHA_muestras.csv  → cada 10 s de juego: monedas, gasolina, piedras, herramienta en la mano,
///                                     metros andados, monedas ganadas y gastadas, arañas trabajando...
///  · telemetria_FECHA_piedras.csv   → cada piedra metida en el agujero: pureza, monedas, patadas que ha
///                                     recibido, segundos desde la primera patada y quién la ha traído.
///  · telemetria_FECHA_resumen.txt   → medias de toda la sesión (se reescribe en cada muestra).
///
/// Se crea solo en la escena de juego (como RegistroRitmoDemo). El minuto es el tiempo jugado de la partida.
/// </summary>
public class TelemetriaPartida : MonoBehaviour
{
    [Tooltip("Desmarcado = no escribe nada.")]
    public bool activa = true;
    [Tooltip("Segundos de juego entre muestras.")]
    [Min(1f)] public float intervaloMuestra = 10f;
    [Tooltip("Por debajo de esta velocidad (m/s) el jugador cuenta como quieto.")]
    [Min(0f)] public float velocidadQuieto = 0.3f;
    [Tooltip("Quieto y sin patear, comprar ni ganar monedas durante estos segundos = tiempo 'parado'.")]
    [Min(1f)] public float segundosParaParado = 8f;

    // Seguimiento de cada piedra que ha tocado el jugador.
    private class Seguimiento
    {
        public float primeraPatada;
        public int patadas;
        public float desgasteInicial;
    }

    // Por la propia piedra (las destruidas se quitan al meterlas o al hacer limpieza).
    private readonly Dictionary<Rigidbody, Seguimiento> piedras = new Dictionary<Rigidbody, Seguimiento>();

    // Totales de la sesión.
    private int totalPiedrasMetidas, totalPiedrasJugador, totalPatadas, totalCaidas, totalEsferas, totalCompras;
    private int totalMonedasEscupidas, totalMonedasGanadas, totalMonedasGastadas, totalMonedasCompras;
    private float totalPureza, totalSegundosPiedra, totalPatadasPiedra, totalMetros;
    private float segundosPausa, segundosParado, segundosJuego;

    // Desde la última muestra.
    private int muestraPatadas, muestraMetidas, muestraEscupidas, muestraGanadas, muestraGastadas, muestraCompras;
    private float muestraMetros, muestraPausa, muestraParado;

    private float siguienteMuestra;
    private float ultimaAccion;
    private Vector3 posicionAnterior;
    private bool tienePosicion;
    private float minutoInicio;

    private Cartera cartera;
    private ContadorGasolinera tanque;
    private GestorEquipamiento equipamiento;
    private GuardadoPartidaJuego guardado;
    private Transform jugador;

    private string rutaMuestras, rutaPiedras, rutaResumen;
    private bool cabeceraMuestras, cabeceraPiedras;

    // =====================================================
    // CREACIÓN AUTOMÁTICA
    // =====================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        CrearSiHaceFalta();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        CrearSiHaceFalta();
    }

    private static void CrearSiHaceFalta()
    {
        if (FindAnyObjectByType<TelemetriaPartida>() != null) return;
        if (FindAnyObjectByType<SistemaConstruccion>() == null) return; // solo en la escena de juego
        new GameObject("TelemetriaPartida").AddComponent<TelemetriaPartida>();
    }

    // =====================================================
    // CICLO DE VIDA
    // =====================================================

    private void OnEnable()
    {
        SistemaPatada.OnPiedraPateada += AlPatear;
        AgujeroSimple.OnPiedraRecibida += AlMeterPiedra;
        AgujeroSimple.OnMonedasEscupidas += AlEscupirMonedas;
        Cartera.OnMonedasGanadas += AlGanarMonedas;
        Cartera.OnMonedasGastadas += AlGastarMonedas;
        EventosEconomia.OnCompraRealizada += AlComprar;
        RescateVacioPiedra.OnPiedraCaida += AlCaerPiedra;
        DesgastePiedra.OnAlgunaEsferaPerfecta += AlConseguirEsfera;
    }

    private void OnDisable()
    {
        SistemaPatada.OnPiedraPateada -= AlPatear;
        AgujeroSimple.OnPiedraRecibida -= AlMeterPiedra;
        AgujeroSimple.OnMonedasEscupidas -= AlEscupirMonedas;
        Cartera.OnMonedasGanadas -= AlGanarMonedas;
        Cartera.OnMonedasGastadas -= AlGastarMonedas;
        EventosEconomia.OnCompraRealizada -= AlComprar;
        RescateVacioPiedra.OnPiedraCaida -= AlCaerPiedra;
        DesgastePiedra.OnAlgunaEsferaPerfecta -= AlConseguirEsfera;
    }

    private void Start()
    {
        cartera = FindAnyObjectByType<Cartera>();
        tanque = FindAnyObjectByType<ContadorGasolinera>();
        equipamiento = FindAnyObjectByType<GestorEquipamiento>();
        guardado = FindAnyObjectByType<GuardadoPartidaJuego>();
        MovimientoPersonaje movimiento = FindAnyObjectByType<MovimientoPersonaje>();
        if (movimiento != null) jugador = movimiento.transform;

        string carpeta = Path.Combine(Application.persistentDataPath, "PiedrasIncr", "Telemetria");
        string fecha = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        rutaMuestras = Path.Combine(carpeta, "telemetria_" + fecha + "_muestras.csv");
        rutaPiedras = Path.Combine(carpeta, "telemetria_" + fecha + "_piedras.csv");
        rutaResumen = Path.Combine(carpeta, "telemetria_" + fecha + "_resumen.txt");

        minutoInicio = Minuto;
        siguienteMuestra = Time.time + intervaloMuestra;
        ultimaAccion = Time.time;

        if (activa)
        {
            try { Directory.CreateDirectory(carpeta); }
            catch (Exception ex) { Debug.LogWarning("[TELEMETRIA] No se puede crear la carpeta: " + ex.Message); activa = false; }
        }
        if (activa) LogJuego.Info("[TELEMETRIA] Registrando en " + carpeta);
    }

    private void Update()
    {
        // En pausa (tiendas, menús): Time.time no avanza, se cuenta aparte.
        if (Time.timeScale < 0.01f)
        {
            segundosPausa += Time.unscaledDeltaTime;
            muestraPausa += Time.unscaledDeltaTime;
            tienePosicion = false;
            return;
        }

        float dt = Time.deltaTime;
        segundosJuego += dt;

        // Metros andados y tiempo parado.
        bool quieto = true;
        if (jugador != null)
        {
            Vector3 p = jugador.position;
            if (tienePosicion)
            {
                float metros = Vector3.Distance(p, posicionAnterior);
                if (metros < 20f) // teletransportes y cargas no cuentan
                {
                    totalMetros += metros;
                    muestraMetros += metros;
                    quieto = dt > 0f && metros / dt < velocidadQuieto;
                }
            }
            posicionAnterior = p;
            tienePosicion = true;
        }

        if (!quieto) ultimaAccion = Time.time;
        if (Time.time - ultimaAccion > segundosParaParado)
        {
            segundosParado += dt;
            muestraParado += dt;
        }

        if (Time.time >= siguienteMuestra)
        {
            siguienteMuestra = Time.time + intervaloMuestra;
            EscribirMuestra();
            EscribirResumen();
        }
    }

    private void OnApplicationQuit()
    {
        EscribirMuestra();
        EscribirResumen();
    }

    private float Minuto
    {
        get
        {
            double segundos = guardado != null ? guardado.SegundosJugados : Time.timeSinceLevelLoad;
            return (float)(segundos / 60.0);
        }
    }

    // =====================================================
    // EVENTOS
    // =====================================================

    private void AlPatear(Rigidbody piedra)
    {
        if (piedra == null) return;
        totalPatadas++;
        muestraPatadas++;
        ultimaAccion = Time.time;

        Seguimiento s;
        if (!piedras.TryGetValue(piedra, out s))
        {
            if (piedras.Count > 500) LimpiarPiedrasDestruidas();
            DesgastePiedra desgaste = piedra.GetComponent<DesgastePiedra>();
            s = new Seguimiento
            {
                primeraPatada = Time.time,
                desgasteInicial = desgaste != null ? desgaste.Desgaste : 0f
            };
            piedras.Add(piedra, s);
        }
        s.patadas++;
    }

    private void LimpiarPiedrasDestruidas()
    {
        List<Rigidbody> fuera = new List<Rigidbody>();
        foreach (Rigidbody rb in piedras.Keys)
            if (rb == null) fuera.Add(rb);
        foreach (Rigidbody rb in fuera)
            piedras.Remove(rb);
    }

    private void AlMeterPiedra(GameObject piedra, float pureza, int monedas)
    {
        if (piedra == null) return;
        totalPiedrasMetidas++;
        muestraMetidas++;
        totalPureza += pureza;
        ultimaAccion = Time.time;

        Rigidbody rb = piedra.GetComponentInParent<Rigidbody>();
        Seguimiento s = null;
        if (rb != null && piedras.TryGetValue(rb, out s))
            piedras.Remove(rb);

        bool delJugador = s != null;
        float segundos = delJugador ? Time.time - s.primeraPatada : 0f;
        if (delJugador)
        {
            totalPiedrasJugador++;
            totalSegundosPiedra += segundos;
            totalPatadasPiedra += s.patadas;
        }

        if (!activa) return;
        StringBuilder sb = new StringBuilder();
        if (!cabeceraPiedras)
        {
            cabeceraPiedras = true;
            sb.AppendLine("Minuto;Pureza %;Monedas;Origen;Patadas;Segundos desde la 1a patada;Desgaste al empezar %");
        }
        sb.Append(F(Minuto)).Append(';')
          .Append(F(pureza * 100f)).Append(';')
          .Append(monedas).Append(';')
          .Append(delJugador ? "jugador" : "otro (arañas, cinta, lanzapiedras...)").Append(';')
          .Append(delJugador ? s.patadas.ToString(CultureInfo.InvariantCulture) : "").Append(';')
          .Append(delJugador ? F(segundos) : "").Append(';')
          .Append(delJugador ? F(s.desgasteInicial * 100f) : "").AppendLine();
        Anadir(rutaPiedras, sb.ToString());
    }

    private void AlEscupirMonedas(AgujeroSimple agujero, Vector3 salida, int cantidad)
    {
        totalMonedasEscupidas += cantidad;
        muestraEscupidas += cantidad;
    }

    private void AlGanarMonedas(int cantidad)
    {
        totalMonedasGanadas += cantidad;
        muestraGanadas += cantidad;
        ultimaAccion = Time.time;
    }

    private void AlGastarMonedas(int cantidad)
    {
        totalMonedasGastadas += cantidad;
        muestraGastadas += cantidad;
        ultimaAccion = Time.time;
    }

    private void AlComprar(string id, int nivel, int coste)
    {
        totalCompras++;
        muestraCompras++;
        totalMonedasCompras += Mathf.Max(0, coste);
        ultimaAccion = Time.time;
    }

    private void AlCaerPiedra(RescateVacioPiedra piedra)
    {
        totalCaidas++;
    }

    private void AlConseguirEsfera(DesgastePiedra piedra)
    {
        totalEsferas++;
    }

    // =====================================================
    // ESCRITURA
    // =====================================================

    private void EscribirMuestra()
    {
        if (!activa) return;

        StringBuilder sb = new StringBuilder();
        if (!cabeceraMuestras)
        {
            cabeceraMuestras = true;
            sb.AppendLine("Minuto;Monedas;Gasolina %;Piedras en el mundo;Herramienta;Metros andados;Patadas;Piedras metidas;" +
                          "Monedas escupidas;Monedas ganadas;Monedas gastadas;Compras;Segundos en pausa;Segundos parado;" +
                          "Arañas;Arañas trabajando");
        }

        int aranas = 0, trabajando = 0;
        GestorBots bots = GestorBots.Instancia;
        if (bots != null)
        {
            foreach (ConfiguracionBot c in bots.ObtenerBotsOrdenados())
            {
                if (c == null) continue;
                aranas++;
                if (c.modoActual == ConfiguracionBot.ModoBot.Trabajar) trabajando++;
            }
        }

        sb.Append(F(Minuto)).Append(';')
          .Append(cartera != null ? cartera.Monedas : 0).Append(';')
          .Append(tanque != null ? F(tanque.FraccionActual * 100f) : "").Append(';')
          .Append(GestorPiedras.Instancia != null ? GestorPiedras.Instancia.CantidadPiedras : 0).Append(';')
          .Append(equipamiento != null ? equipamiento.ObtenerEquipamientoActual().ToString() : "").Append(';')
          .Append(F(muestraMetros)).Append(';')
          .Append(muestraPatadas).Append(';')
          .Append(muestraMetidas).Append(';')
          .Append(muestraEscupidas).Append(';')
          .Append(muestraGanadas).Append(';')
          .Append(muestraGastadas).Append(';')
          .Append(muestraCompras).Append(';')
          .Append(F(muestraPausa)).Append(';')
          .Append(F(muestraParado)).Append(';')
          .Append(aranas).Append(';')
          .Append(trabajando).AppendLine();
        Anadir(rutaMuestras, sb.ToString());

        muestraPatadas = muestraMetidas = muestraEscupidas = muestraGanadas = muestraGastadas = muestraCompras = 0;
        muestraMetros = muestraPausa = muestraParado = 0f;
    }

    private void EscribirResumen()
    {
        if (!activa) return;

        float minutos = Mathf.Max(0.01f, segundosJuego / 60f);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("TELEMETRÍA · " + SceneManager.GetActiveScene().name + " · " + DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
        sb.AppendLine("Minuto de la partida: " + F(minutoInicio) + " → " + F(Minuto) + " (" + F(minutos) + " min jugados en esta sesión, sin pausas)");
        sb.AppendLine();
        sb.AppendLine("PIEDRAS");
        sb.AppendLine("  Metidas en el agujero: " + totalPiedrasMetidas + " (" + F(totalPiedrasMetidas / minutos) + " por minuto)");
        sb.AppendLine("  Traídas por el jugador: " + totalPiedrasJugador + " · por otros (arañas, cinta...): " + (totalPiedrasMetidas - totalPiedrasJugador));
        sb.AppendLine("  Pureza media: " + F(totalPiedrasMetidas > 0 ? totalPureza / totalPiedrasMetidas * 100f : 0f) + " %");
        sb.AppendLine("  Patadas por piedra del jugador: " + F(totalPiedrasJugador > 0 ? totalPatadasPiedra / totalPiedrasJugador : 0f));
        sb.AppendLine("  Segundos por piedra del jugador (de la 1a patada a meterla): " + F(totalPiedrasJugador > 0 ? totalSegundosPiedra / totalPiedrasJugador : 0f));
        sb.AppendLine("  Patadas totales: " + totalPatadas + " (" + F(totalPatadas / minutos) + " por minuto)");
        sb.AppendLine("  Desgaste medio por patada: " + F(DesgastePiedra.MediaDesgastePorPatada * 100f) + " % · " +
                      F(DesgastePiedra.MediaMetrosPorPatada) + " m rodando (Excel: 20 m · 2,5 %)");
        sb.AppendLine("  Caídas al vacío: " + totalCaidas + " · esferas perfectas: " + totalEsferas);
        sb.AppendLine();
        sb.AppendLine("MONEDAS");
        sb.AppendLine("  Escupidas por el agujero: " + totalMonedasEscupidas);
        sb.AppendLine("  Ganadas (recogidas, de cualquier origen): " + totalMonedasGanadas + " (" + F(totalMonedasGanadas / minutos) + " por minuto)");
        sb.AppendLine("  Recogidas / escupidas: " + F(totalMonedasEscupidas > 0 ? 100f * totalMonedasGanadas / totalMonedasEscupidas : 0f) +
                      " % (Excel: 60 % a mano; puede pasar de 100 % si hay otras fuentes)");
        sb.AppendLine("  Gastadas: " + totalMonedasGastadas + " · en compras: " + totalMonedasCompras +
                      " · en otras cosas (disparos, lanzar a construcciones...): " + Mathf.Max(0, totalMonedasGastadas - totalMonedasCompras));
        sb.AppendLine("  Compras: " + totalCompras);
        sb.AppendLine();
        sb.AppendLine("TIEMPO");
        sb.AppendLine("  En pausa (tiendas, menús): " + F(segundosPausa / 60f) + " min");
        sb.AppendLine("  Parado (quieto y sin hacer nada " + F(segundosParaParado) + " s o más): " + F(segundosParado / 60f) + " min (" +
                      F(100f * segundosParado / Mathf.Max(1f, segundosJuego)) + " %)");
        sb.AppendLine("  Metros andados: " + F(totalMetros) + " (" + F(totalMetros / minutos) + " por minuto)");

        try { File.WriteAllText(rutaResumen, sb.ToString(), new UTF8Encoding(true)); }
        catch (Exception ex) { Debug.LogWarning("[TELEMETRIA] No se pudo escribir el resumen: " + ex.Message); }
    }

    private static void Anadir(string ruta, string texto)
    {
        try { File.AppendAllText(ruta, texto, new UTF8Encoding(true)); }
        catch (Exception ex) { Debug.LogWarning("[TELEMETRIA] No se pudo escribir " + ruta + ": " + ex.Message); }
    }

    // Formato de Excel en español: coma decimal.
    private static string F(float valor)
    {
        return valor.ToString("0.##", CultureInfo.GetCultureInfo("es-ES"));
    }
}
