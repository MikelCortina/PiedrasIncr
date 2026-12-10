
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mochila de piezas de construccion.
/// Comprar cuesta monedas; colocar consume una unidad.
/// La restauracion no realiza compras ni construcciones.
/// </summary>
public class InventarioEdificios : MonoBehaviour
{
    [Serializable]
    public class Articulo
    {
        public SistemaConstruccion.TipoEdificio tipo;

        [Min(1)] public int precioMonedas = 1;
        [Min(1)] public int maximoEnMochila = 5;

        [SerializeField, Min(0)]
        private int unidades = 0;

        public int Unidades => unidades;

        [SerializeField, Min(0)]
        private int compradasTotal = 0;

        public int CompradasTotal => compradasTotal;

        internal void RegistrarCompra()
        {
            compradasTotal++;
        }

        internal void RestaurarCompradasTotal(int cantidad)
        {
            compradasTotal = Mathf.Max(0, cantidad);
        }

        public void AjustarValores()
        {
            precioMonedas = Mathf.Max(1, precioMonedas);
            maximoEnMochila = Mathf.Max(1, maximoEnMochila);

            // No perder compras existentes al reducir el limite.
            unidades = Mathf.Max(0, unidades);
        }

        public bool Añadir()
        {
            if (unidades >= maximoEnMochila)
                return false;

            unidades++;
            return true;
        }

        public bool Sacar()
        {
            if (unidades <= 0)
                return false;

            unidades--;
            return true;
        }

        // NUEVO: asignacion directa para restaurar guardados.
        // No realiza compras ni aplica el limite de mochila.
        internal void RestaurarUnidadesSinCompra(int cantidad)
        {
            if (cantidad < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cantidad),
                    "Las unidades no pueden ser negativas."
                );
            }

            unidades = cantidad;
        }
    }

    [Header("Cartera del jugador")]
    public Cartera cartera;

    [Header("Economía demo v2")]
    [Tooltip("Todas las estructuras (Rampa = Cinta, Pared, Libre, Procesadora, Ventilador): la unidad k cuesta " +
             "EconomiaDemo.Coste(id, k). Con 'sin límite' en su fila no se agotan nunca y el precio sube por escalones. " +
             "Sin su fila en el Excel se usa 'precioMonedas'.")]
    public bool usarEconomiaDemo = true;

    [Tooltip("Solo para filas del Excel SIN 'sin límite'. Se pueden comprar unidades sin fin: pasado el último nivel del Excel, cada unidad cuesta " +
             "lo mismo que la del último nivel. Desmarcado = al llegar al último nivel sale AGOTADO. " +
             "(El máximo en la mochila se sigue respetando.)")]
    public bool comprasInfinitas = true;

    public static string IdEconomia(SistemaConstruccion.TipoEdificio tipo)
    {
        switch (tipo)
        {
            case SistemaConstruccion.TipoEdificio.Rampa: return EconomiaDemo.Ids.Cinta;
            case SistemaConstruccion.TipoEdificio.Pared: return EconomiaDemo.Ids.Pared;
            case SistemaConstruccion.TipoEdificio.Libre: return EconomiaDemo.Ids.Libre;
            case SistemaConstruccion.TipoEdificio.Procesadora: return EconomiaDemo.Ids.Procesadora;
            case SistemaConstruccion.TipoEdificio.Ventilador: return EconomiaDemo.Ids.Ventilador;
            default: return null;
        }
    }

    private bool UsaEconomia(SistemaConstruccion.TipoEdificio tipo)
    {
        string id = IdEconomia(tipo);
        return usarEconomiaDemo && id != null && ProveedorEconomia.Actual.Tiene(id);
    }

    public int PrecioSiguiente(SistemaConstruccion.TipoEdificio tipo)
    {
        Articulo a = Obtener(tipo);
        if (a == null) return -1;
        if (!UsaEconomia(tipo)) return a.precioMonedas;

        string id = IdEconomia(tipo);
        int k = a.CompradasTotal + 1;

        // Sin límite: se compran todas las que se quiera y el precio sube por escalones.
        if (ProveedorEconomia.Actual.SinLimite(id)) return ProveedorEconomia.Actual.Coste(id, k);

        int maximo = ProveedorEconomia.Actual.NivelesMax(id);
        if (k > maximo)
        {
            if (!comprasInfinitas) return -1;
            k = maximo; // pasado el último nivel, cuesta lo mismo que el último
        }
        return ProveedorEconomia.Actual.Coste(id, k);
    }

    public bool Agotado(SistemaConstruccion.TipoEdificio tipo)
    {
        return Obtener(tipo) != null && PrecioSiguiente(tipo) < 0;
    }

    public int CompradasTotal(SistemaConstruccion.TipoEdificio tipo)
    {
        Articulo a = Obtener(tipo);
        return a != null ? a.CompradasTotal : 0;
    }

    public void RestaurarCompradasTotal(SistemaConstruccion.TipoEdificio tipo, int cantidad)
    {
        Articulo a = Obtener(tipo);
        if (a != null) a.RestaurarCompradasTotal(cantidad);
    }

    [Header("Pruebas / tráiler")]
    [Tooltip("Se puede colocar cualquier estructura sin haberla comprado y sin gastar unidades.")]
    public bool construccionInfinita = false;

    [Header("Precio y limite INDEPENDIENTE de cada edificio")]
    [Tooltip(
        "Por defecto todos cuestan 1 moneda " +
        "y caben 5 unidades de cada tipo."
    )]
    public List<Articulo> articulos = new List<Articulo>();

    public event Action InventarioCambiado;

    /// <summary>Se ha colocado una estructura en el mundo (para los objetivos de ObjetivosDemo).</summary>
    public static event Action<SistemaConstruccion.TipoEdificio> OnEstructuraColocada;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEventos()
    {
        OnEstructuraColocada = null;
        instanciaDemo = null;
    }

    [Header("Demo")]
    [Tooltip("En la demo solo se puede comprar y colocar el ventilador; el resto enseña 'Disponible en la versión completa'.")]
    public bool soloVentiladorEnDemo = true;

    private static InventarioEdificios instanciaDemo;

    /// <summary>¿Se puede comprar / colocar esta estructura en la demo?</summary>
    public static bool PermitidoEnDemo(SistemaConstruccion.TipoEdificio tipo)
    {
        if (instanciaDemo == null) instanciaDemo = FindAnyObjectByType<InventarioEdificios>();
        bool soloVentilador = instanciaDemo == null || instanciaDemo.soloVentiladorEnDemo;
        return !soloVentilador || tipo == SistemaConstruccion.TipoEdificio.Ventilador;
    }

    public const string TextoVersionCompleta = "Disponible en la versión completa";

    private void Reset()
    {
        CrearArticulosQueFaltan();
    }

    private void Awake()
    {
        CrearArticulosQueFaltan();

        if (cartera == null)
            cartera = GetComponentInParent<Cartera>();
    }

    private void OnValidate()
    {
        CrearArticulosQueFaltan();

        foreach (Articulo a in articulos)
        {
            if (a != null)
                a.AjustarValores();
        }
    }

    private void CrearArticulosQueFaltan()
    {
        if (articulos == null)
            articulos = new List<Articulo>();

        foreach (
            SistemaConstruccion.TipoEdificio tipo
            in Enum.GetValues(
                typeof(SistemaConstruccion.TipoEdificio)
            )
        )
        {
            if (Obtener(tipo) != null)
                continue;

            articulos.Add(
                new Articulo
                {
                    tipo = tipo,
                    precioMonedas = 1,
                    maximoEnMochila = 5
                }
            );
        }
    }

    public Articulo Obtener(
        SistemaConstruccion.TipoEdificio tipo)
    {
        if (articulos == null)
            return null;

        foreach (Articulo a in articulos)
        {
            if (a != null && a.tipo == tipo)
                return a;
        }

        return null;
    }

    public bool TieneUnidad(
        SistemaConstruccion.TipoEdificio tipo)
    {
        if (construccionInfinita) return true;

        Articulo a = Obtener(tipo);

        return a != null && a.Unidades > 0;
    }

    public bool ConsumirUnidad(
        SistemaConstruccion.TipoEdificio tipo)
    {
        // Con construcción infinita colocar no gasta nada.
        if (construccionInfinita)
        {
            OnEstructuraColocada?.Invoke(tipo);
            return true;
        }

        Articulo a = Obtener(tipo);

        if (a == null || !a.Sacar())
            return false;

        InventarioCambiado?.Invoke();
        OnEstructuraColocada?.Invoke(tipo);

        return true;
    }

    public bool ComprarUnidad(
        SistemaConstruccion.TipoEdificio tipo,
        out string mensaje)
    {
        Articulo a = Obtener(tipo);

        if (!PermitidoEnDemo(tipo))
        {
            mensaje = TextoVersionCompleta + ".";
            return false;
        }

        if (a == null)
        {
            mensaje =
                "Este edificio no esta configurado en la mochila.";

            return false;
        }

        if (a.Unidades >= a.maximoEnMochila)
        {
            mensaje =
                tipo + ": mochila llena (" +
                a.Unidades + "/" +
                a.maximoEnMochila + ").";

            return false;
        }

        if (cartera == null)
        {
            mensaje =
                "Falta asignar la Cartera del Player " +
                "en InventarioEdificios.";

            return false;
        }

        int precio = PrecioSiguiente(tipo);

        if (precio < 0)
        {
            mensaje =
                tipo + ": ya has comprado el máximo (" +
                a.CompradasTotal + ").";

            return false;
        }

        if (!cartera.GastarMonedas(precio))
        {
            mensaje =
                "No tienes monedas suficientes. Cuesta " +
                precio + ".";

            return false;
        }

        a.Añadir();
        a.RegistrarCompra();

        string idEconomia = IdEconomia(tipo);
        if (idEconomia != null)
            EventosEconomia.NotificarCompra(idEconomia, a.CompradasTotal, precio);

        mensaje =
            "Comprado: " + tipo +
            " (" + a.Unidades +
            "/" + a.maximoEnMochila + ")";

        InventarioCambiado?.Invoke();

        return true;
    }

    // =====================================================
    // NUEVO: RESTAURAR INVENTARIO DESDE UN GUARDADO
    // =====================================================

    public void RestaurarUnidadesGuardadas(
        Dictionary<SistemaConstruccion.TipoEdificio, int>
            cantidades)
    {
        if (cantidades == null)
        {
            throw new ArgumentNullException(
                nameof(cantidades)
            );
        }

        if (articulos == null)
        {
            throw new InvalidOperationException(
                "No existe el catalogo de edificios."
            );
        }

        Array tipos = Enum.GetValues(
            typeof(SistemaConstruccion.TipoEdificio)
        );

        if (cantidades.Count != tipos.Length)
        {
            throw new InvalidOperationException(
                "El guardado no contiene todos los tipos " +
                "de edificios."
            );
        }

        // Comprobar la configuracion del inventario.
        HashSet<SistemaConstruccion.TipoEdificio> registrados =
            new HashSet<SistemaConstruccion.TipoEdificio>();

        foreach (Articulo articulo in articulos)
        {
            if (articulo == null)
            {
                throw new InvalidOperationException(
                    "Hay un articulo nulo en el inventario."
                );
            }

            if (!Enum.IsDefined(
                typeof(SistemaConstruccion.TipoEdificio),
                articulo.tipo))
            {
                throw new InvalidOperationException(
                    "El inventario contiene un tipo desconocido."
                );
            }

            if (!registrados.Add(articulo.tipo))
            {
                throw new InvalidOperationException(
                    "Hay tipos duplicados en el inventario: " +
                    articulo.tipo
                );
            }
        }

        // VALIDAR TODO ANTES DE MODIFICAR UNA SOLA UNIDAD.
        foreach (
            SistemaConstruccion.TipoEdificio tipo in tipos
        )
        {
            int unidades;

            if (!cantidades.TryGetValue(tipo, out unidades))
            {
                throw new InvalidOperationException(
                    "Faltan las unidades del tipo " + tipo
                );
            }

            if (unidades < 0)
            {
                throw new InvalidOperationException(
                    "Cantidad negativa para " + tipo
                );
            }

            if (Obtener(tipo) == null)
            {
                throw new InvalidOperationException(
                    "No existe el articulo " + tipo +
                    " en el inventario."
                );
            }
        }

        // APLICAR LOS VALORES EXACTOS DEL GUARDADO.
        // No se llama a ComprarUnidad ni a ConsumirUnidad.
        foreach (
            SistemaConstruccion.TipoEdificio tipo in tipos
        )
        {
            Articulo articulo = Obtener(tipo);

            articulo.RestaurarUnidadesSinCompra(
                cantidades[tipo]
            );
        }

        // Notificar una unica vez para actualizar la UI.
        InventarioCambiado?.Invoke();
    }
}
