using UnityEngine;

public class GestorEquipamiento : MonoBehaviour
{
    public enum TipoEquipamiento
    {
        ManosVacias,
        ArmaLanzadora,
        Torbellino,
        Construccion,
        MonedaEnMano, // sin el fusil: una moneda en la mano que se lanza despacio
        PulsoAire     // cañón de aire: empuja piedras y al jugador (va al final para no cambiar los valores guardados)
    }

    [Header("Desbloqueos")]
    [SerializeField] private bool armaLanzadoraDesbloqueada = false;
    [SerializeField] private bool torbellinoDesbloqueado = false;
    [SerializeField] private bool pulsoAireDesbloqueado = false;
    // El martillo (modo construcción) ya no se desbloquea: está disponible desde el principio.

    [Header("Estado")]
    [SerializeField]
    private TipoEquipamiento equipamientoActual =
        TipoEquipamiento.ManosVacias;

    [Header("Referencias")]
    public AgarreLanzamiento agarreLanzamiento;
    public ArmaLanzadora armaLanzadora;
    public HerramientaTorbellino herramientaTorbellino;
    public SistemaConstruccion sistemaConstruccion;
    [Tooltip("Sin el fusil, la tecla del fusil saca una moneda en la mano. Vacío = se crea sola.")]
    public LanzamientoMonedaMano lanzamientoMoneda;
    public bool monedaEnManoSinFusil = true;
    [Tooltip("Arma de pulso de aire. Vacío = se busca en el jugador y, si no está, se crea sola (con un modelo provisional).")]
    public HerramientaPulsoAire herramientaPulsoAire;

    [Header("Controles")]
    public KeyCode teclaArmaLanzadora = KeyCode.Alpha3;
    public KeyCode teclaTorbellino = KeyCode.Alpha4;
    public KeyCode teclaConstruccion = KeyCode.B;
    public KeyCode teclaPulsoAire = KeyCode.Alpha5;

    public bool ManosLibres =>
        equipamientoActual == TipoEquipamiento.ManosVacias;

    private void Start()
    {
        if (lanzamientoMoneda == null && monedaEnManoSinFusil)
        {
            lanzamientoMoneda = GetComponentInChildren<LanzamientoMonedaMano>(true);
            if (lanzamientoMoneda == null) lanzamientoMoneda = gameObject.AddComponent<LanzamientoMonedaMano>();
        }
        if (lanzamientoMoneda != null && armaLanzadora != null)
        {
            if (lanzamientoMoneda.prefabMoneda == null) lanzamientoMoneda.prefabMoneda = armaLanzadora.prefabProyectil;
            if (lanzamientoMoneda.cartera == null) lanzamientoMoneda.cartera = armaLanzadora.cartera;
        }
        if (herramientaPulsoAire == null)
        {
            herramientaPulsoAire = GetComponentInChildren<HerramientaPulsoAire>(true);
            if (herramientaPulsoAire == null) herramientaPulsoAire = gameObject.AddComponent<HerramientaPulsoAire>();
        }
        AplicarEstado();
    }

    private void Update()
    {
        // Moneda en la mano y se acaba la última: la mano baja y parecía que tenías las manos libres, pero el clic
        // seguía en modo moneda (no pateaba ni agarraba). Ahora vuelve sola a manos vacías.
        if (equipamientoActual == TipoEquipamiento.MonedaEnMano && lanzamientoMoneda != null && lanzamientoMoneda.SinMonedas)
        {
            equipamientoActual = TipoEquipamiento.ManosVacias;
            AplicarEstado();
        }

        // ARMA DE LA LUNA
        if (Input.GetKeyDown(teclaArmaLanzadora))
        {
            if (armaLanzadoraDesbloqueada)
            {
                AlternarEquipamiento(TipoEquipamiento.ArmaLanzadora);
            }
            else if (monedaEnManoSinFusil && lanzamientoMoneda != null)
            {
                // Sin monedas no se saca la moneda (la mano saldría vacía y el clic dejaría de patear y agarrar).
                if (equipamientoActual != TipoEquipamiento.MonedaEnMano && !lanzamientoMoneda.TieneMonedas)
                {
                    if (HUDCasco.Instancia != null) HUDCasco.Aviso("SIN MONEDAS", "METE PIEDRAS EN EL AGUJERO PARA CONSEGUIR MAS");
                    LogJuego.Info("No tienes monedas para sacar en la mano.");
                }
                else
                {
                    AlternarEquipamiento(TipoEquipamiento.MonedaEnMano);
                }
            }
            else
            {
                LogJuego.Info("El Arma de la Luna todavía no está desbloqueada.");
            }
        }

        // TORBELLINO
        if (Input.GetKeyDown(teclaTorbellino))
        {
            if (torbellinoDesbloqueado)
            {
                AlternarEquipamiento(TipoEquipamiento.Torbellino);
            }
            else
            {
                LogJuego.Info("El Torbellino todavía no está desbloqueado.");
            }
        }

        // MARTILLO / CONSTRUCCIÓN
        if (Input.GetKeyDown(teclaConstruccion))
        {
            AlternarEquipamiento(TipoEquipamiento.Construccion);
        }

        // PULSO DE AIRE
        if (Input.GetKeyDown(teclaPulsoAire))
        {
            if (pulsoAireDesbloqueado)
            {
                AlternarEquipamiento(TipoEquipamiento.PulsoAire);
            }
            else
            {
                LogJuego.Info("El Pulso de aire todavía no está desbloqueado.");
            }
        }
    }

    private void AlternarEquipamiento(TipoEquipamiento nuevoEquipamiento)
    {
        // Si tenemos una piedra agarrada, no dejamos sacar ninguna herramienta.
        if (agarreLanzamiento != null &&
            agarreLanzamiento.EstaSosteniendoPiedra())
        {
            return;
        }

        // Si pulsamos de nuevo la herramienta equipada, volvemos a manos vacias.
        if (equipamientoActual == nuevoEquipamiento)
        {
            equipamientoActual = TipoEquipamiento.ManosVacias;
        }
        else
        {
            equipamientoActual = nuevoEquipamiento;
        }

        AplicarEstado();
    }

    private void AplicarEstado()
    {
        if (armaLanzadora != null)
        {
            armaLanzadora.SetEquipada(
                equipamientoActual == TipoEquipamiento.ArmaLanzadora);
        }

        if (herramientaTorbellino != null)
        {
            herramientaTorbellino.SetEquipada(
                equipamientoActual == TipoEquipamiento.Torbellino);
        }

        if (sistemaConstruccion != null)
        {
            sistemaConstruccion.SetModoConstruccion(
                equipamientoActual == TipoEquipamiento.Construccion);
        }

        if (lanzamientoMoneda != null)
        {
            lanzamientoMoneda.SetEquipada(
                equipamientoActual == TipoEquipamiento.MonedaEnMano);
        }

        if (herramientaPulsoAire != null)
        {
            herramientaPulsoAire.SetEquipada(
                equipamientoActual == TipoEquipamiento.PulsoAire);
        }
    }

    public bool PuedeUsarManos()
    {
        return ManosLibres;
    }

    public TipoEquipamiento ObtenerEquipamientoActual()
    {
        return equipamientoActual;
    }

    public void DesbloquearArmaLanzadora()
    {
        armaLanzadoraDesbloqueada = true;
        LogJuego.Info("¡Arma de la Luna desbloqueada!");

        // Si llevabas la moneda en la mano (la tecla del fusil antes del fusil), pasa a ser el fusil al momento.
        if (equipamientoActual == TipoEquipamiento.MonedaEnMano)
        {
            equipamientoActual = TipoEquipamiento.ArmaLanzadora;
            AplicarEstado();
        }
    }

    public bool ArmaLanzadoraDesbloqueada()
    {
        return armaLanzadoraDesbloqueada;
    }

    public void DesbloquearTorbellino()
    {
        torbellinoDesbloqueado = true;
        LogJuego.Info("¡Torbellino desbloqueado!");
    }

    public bool TorbellinoDesbloqueado()
    {
        return torbellinoDesbloqueado;
    }

    public void DesbloquearPulsoAire()
    {
        pulsoAireDesbloqueado = true;
        LogJuego.Info("¡Pulso de aire desbloqueado!");
    }

    public bool PulsoAireDesbloqueado()
    {
        return pulsoAireDesbloqueado;
    }

    /// <summary>El martillo ya no se desbloquea: siempre está disponible (se mantiene para la tienda, el guardado y los diálogos).</summary>
    public bool MartilloDesbloqueado()
    {
        return true;
    }

    /// <summary>
    /// Uso exclusivo del sistema de carga: restituye los desbloqueos
    /// SIN volver a comprarlos, SIN gastar monedas y SIN reproducir mensajes
    /// ni recompensas de desbloqueo. El jugador reaparece con manos vacias.
    /// (El martillo no se guarda: siempre está disponible.)
    /// </summary>
    public void RestaurarDesbloqueos(bool arma, bool torbellino, bool pulsoAire = false)
    {
        armaLanzadoraDesbloqueada = arma;
        torbellinoDesbloqueado = torbellino;
        pulsoAireDesbloqueado = pulsoAire;

        // No guardamos herramienta equipada (estado temporal). Tras cargar,
        // ninguna herramienta debe quedar activa involuntariamente.
        equipamientoActual = TipoEquipamiento.ManosVacias;
        AplicarEstado();
    }
}
