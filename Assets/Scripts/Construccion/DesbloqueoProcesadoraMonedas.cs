using UnityEngine;

/// <summary>
/// Se coloca en un objeto SIEMPRE ACTIVO con un Collider marcado Is Trigger.
/// Recibe monedas disparadas (ProyectilArma + Moneda) para construir la
/// desgastadora y para pagar sus mejoras de nivel. La tienda usa el MISMO
/// saldo de progreso a través de ComprarMejoraDesdeTienda().
/// A diferencia de la ametralladora y la diana, si está construida y su nivel los guarda
/// MaquinaErosion; lo común (pago, antena, animaciones) está en ConstruccionMonedasBase.
/// </summary>
public class DesbloqueoProcesadoraMonedas : ConstruccionMonedasBase
{
    [System.Serializable]
    public class PiezasEvolucion : NivelConstruccionMonedas { }

    [Header("Procesadora")]
    [Tooltip("Objeto visual PADRE de las ruinas enteras.")]
    public GameObject ruinasVisual;
    [Tooltip("El contenedor padre de toda la máquina. Ayuda a organizar la jerarquía.")]
    public GameObject maquinaDesbloqueada;
    public MaquinaErosion maquinaErosion;

    [Header("Evolución Visual (Niveles Superiores)")]
    public PiezasEvolucion piezasNivel2;
    public PiezasEvolucion piezasNivel3;

    [Header("Pagos (los guarda la partida)")]
    [SerializeField, Min(0)] private int monedasRecibidas = 0;
    [SerializeField, Min(0)] private int monedasMejoraRecibidas = 0;
    [SerializeField] private int nivelDeMejoraEnPago = 2;

    // Nombres de siempre (los usan el guardado, la matriz de economía y las pruebas).
    /// <summary>Piezas de la máquina inicial (Nivel 1) = Partes Arma Desbloqueada.</summary>
    public GameObject[] piezasMaquinaBase
    {
        get => partesArmaDesbloqueada;
        set => partesArmaDesbloqueada = value;
    }

    /// <summary>Precio de construirla = Precio Construccion.</summary>
    public int monedasNecesarias
    {
        get => precioConstruccion;
        set => precioConstruccion = value;
    }

    public int MonedasRecibidas => monedasRecibidas;
    public int MonedasNecesarias => precioConstruccion;
    public int MonedasMejoraRecibidas => monedasMejoraRecibidas;

    public int PrecioMejoraActual
    {
        get
        {
            if (maquinaErosion == null || !maquinaErosion.ProcesadoraDesbloqueada) return 0;
            if (maquinaErosion.NivelProcesado == 1) return precioNivel2;
            if (maquinaErosion.NivelProcesado == 2) return precioNivel3;
            return 0;
        }
    }

    public int PrecioMejoraRestante => Mathf.Max(0, PrecioMejoraActual - monedasMejoraRecibidas);

    // ---------------------------------------------------------------------
    // Lo que define esta construcción
    // ---------------------------------------------------------------------

    protected override string IdEconomiaConstruccion => "";
    protected override string NombreMostrado => "DESGASTADORA";
    protected override string NombreLog => "Desgastadora";
    protected override bool PrimeraPiezaDeGolpe => false;

    protected override NivelConstruccionMonedas Nivel(int nivel) =>
        nivel == 2 ? piezasNivel2 : nivel == 3 ? piezasNivel3 : null;

    protected override void BuscarObjetivo()
    {
        if (maquinaErosion == null) maquinaErosion = GetComponentInParent<MaquinaErosion>();
        if (maquinaDesbloqueada == null && maquinaErosion != null) maquinaDesbloqueada = maquinaErosion.gameObject;
    }

    // MaquinaErosion aplica sola la velocidad de cada nivel.
    protected override void AplicarEstadisticasNivel(int nivel) { }

    protected override void ValidarNiveles()
    {
        monedasRecibidas = Mathf.Clamp(monedasRecibidas, 0, precioConstruccion);
        monedasMejoraRecibidas = Mathf.Max(0, monedasMejoraRecibidas);
    }

    // ---------------------------------------------------------------------
    // Estado: vive en MaquinaErosion
    // ---------------------------------------------------------------------

    protected override bool EstadoConstruida => maquinaErosion != null && maquinaErosion.ProcesadoraDesbloqueada;
    protected override int EstadoNivel => maquinaErosion != null ? maquinaErosion.NivelProcesado : 1;

    protected override int EstadoAportadas
    {
        get => EstadoConstruida ? monedasMejoraRecibidas : monedasRecibidas;
        set
        {
            if (EstadoConstruida) monedasMejoraRecibidas = value;
            else monedasRecibidas = value;
        }
    }

    public override int PrecioActual => EstadoConstruida ? PrecioMejoraActual : precioConstruccion;

    protected override bool SubirEtapa()
    {
        if (maquinaErosion == null) return false;

        if (!maquinaErosion.ProcesadoraDesbloqueada)
        {
            // El pago de construcción se queda completo (así lo espera el guardado).
            monedasRecibidas = precioConstruccion;
            maquinaErosion.DesbloquearProcesadora();
        }
        else if (!maquinaErosion.MejorarProcesado())
        {
            return false;
        }

        nivelDeMejoraEnPago = maquinaErosion.NivelProcesado + 1;
        monedasMejoraRecibidas = 0;
        return true;
    }

    // La desgastadora no está en la matriz de economía: solo pide guardar la partida.
    protected override void AvisarCompra(int nivelComprado, int coste)
    {
        GuardadoPartidaJuego.PedirGuardadoTrasCompra();
    }

    protected override void PrepararPago() => SincronizarNivelPagado();

    protected override void AlSincronizarAspecto(bool estaConstruida)
    {
        if (ruinasVisual != null) ruinasVisual.SetActive(!estaConstruida);
        if (maquinaDesbloqueada != null) maquinaDesbloqueada.SetActive(estaConstruida);
    }

    protected override void AlEmpezarConstruccion()
    {
        if (maquinaDesbloqueada != null) maquinaDesbloqueada.SetActive(true);
    }

    protected override string TextoProgreso()
    {
        if (!EstadoConstruida)
            return "CONSTRUIR DESGASTADORA\n" + monedasRecibidas + " / " + precioConstruccion;
        if (!NivelMaximo)
            return "DESGASTADORA NIVEL " + EstadoNivel + " → " + (EstadoNivel + 1) + "\n" +
                   monedasMejoraRecibidas + " / " + PrecioMejoraActual;
        return "DESGASTADORA NIVEL MÁXIMO";
    }

    // ---------------------------------------------------------------------

    protected override void Start()
    {
        if (maquinaErosion == null || ruinasVisual == null || maquinaDesbloqueada == null ||
            partesArmaDesbloqueada == null || partesArmaDesbloqueada.Length == 0)
        {
            Debug.LogError(name + ": Faltan asignar referencias en el inspector (MaquinaErosion, RuinasVisual, MaquinaDesbloqueada o Partes Arma Desbloqueada).", this);
            enabled = false;
            return;
        }

        // Al desactivar estos objetos el detector de monedas debe seguir activo.
        if (transform.IsChildOf(ruinasVisual.transform) || transform.IsChildOf(maquinaDesbloqueada.transform))
        {
            Debug.LogError(name + ": mueve este componente/trigger fuera de Ruinas y de la máquina. Debe permanecer activo.", this);
            enabled = false;
            return;
        }

        if (maquinaErosion.ProcesadoraDesbloqueada) monedasRecibidas = precioConstruccion;
        SincronizarNivelPagado();

        base.Start();
    }

    private void SincronizarNivelPagado()
    {
        if (maquinaErosion == null || !maquinaErosion.ProcesadoraDesbloqueada) return;
        int nivelEsperado = maquinaErosion.NivelProcesado + 1;
        if (nivelEsperado != nivelDeMejoraEnPago)
        {
            // Una mejora externa ha cambiado el nivel: evitamos trasladar pagos
            // hechos para el nivel anterior a otro nivel accidentalmente.
            nivelDeMejoraEnPago = nivelEsperado;
            monedasMejoraRecibidas = 0;
        }
        monedasMejoraRecibidas = Mathf.Clamp(monedasMejoraRecibidas, 0, PrecioMejoraActual);
    }

    public void ActualizarTexto() => ActualizarPresentacion();

    public void RefrescarTienda()
    {
        if (tiendaTrabajo != null) tiendaTrabajo.RefrescarTienda();
    }

    // =====================================================
    // RESTAURAR PAGOS Y ASPECTO DESDE GUARDADO
    // =====================================================

    public void RestaurarPagosYAspecto(ProcessorSaveData datos)
    {
        // Validar antes de modificar nada.
        ProcessorSaveAdapter.Validate(datos);

        if (!Application.isPlaying || !isActiveAndEnabled)
            throw new System.InvalidOperationException("La restauracion requiere la procesadora activa en Play.");

        if (maquinaErosion == null)
            throw new System.InvalidOperationException("No hay una MaquinaErosion asociada.");

        if (EnTransicion)
            throw new System.InvalidOperationException("No se puede restaurar durante una animacion.");

        if (!EscalasRegistradas)
            throw new System.InvalidOperationException("La procesadora todavia no ha inicializado sus piezas.");

        // El estado de MaquinaErosion debe restaurarse primero.
        if (maquinaErosion.ProcesadoraDesbloqueada != datos.desbloqueada ||
            maquinaErosion.NivelProcesado != datos.nivelProcesado)
            throw new System.InvalidOperationException("Primero hay que restaurar el estado de MaquinaErosion.");

        // Evitar aplicar pagos a precios diferentes.
        if (precioConstruccion != datos.monedasConstruccionNecesarias ||
            PrecioMejoraActual != datos.precioSiguienteMejora)
            throw new System.InvalidOperationException("Los precios actuales no coinciden con el guardado.");

        // Una construccion terminada debe tener el pago completo.
        if (datos.desbloqueada && datos.monedasConstruccionAportadas != precioConstruccion)
            throw new System.InvalidOperationException("El pago de construccion no esta completo.");

        if (!datos.desbloqueada && datos.monedasConstruccionAportadas >= precioConstruccion)
            throw new System.InvalidOperationException("La construccion figura pagada pero sigue bloqueada.");

        // Recuperar las monedas ya aportadas y asociar el pago a su nivel correcto.
        monedasRecibidas = datos.monedasConstruccionAportadas;
        monedasMejoraRecibidas = datos.monedasMejoraAportadas;
        nivelDeMejoraEnPago = maquinaErosion.NivelProcesado + 1;

        // Piezas, ruinas, antena, pantalla, LED y tienda, al instante y sin animaciones.
        RefrescarAlInstante();
    }
}
