using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using H = TiendaHolografica;

/// <summary>
/// Tienda holográfica de ESTRUCTURAS (rampa, pared, libre, procesadora, ventilador...).
/// Es la interfaz de TiendaEdificiosTrigger, con el mismo estilo que la tienda principal (TiendaHolografica):
///
/// - En el suelo, junto a la tienda, hay un PROYECTOR que se enciende al acercarte.
/// - Al pulsar E el holograma sale del proyector y se queda a pantalla completa. Con E, Esc o X se cierra.
/// - Una tarjeta por estructura: nombre, descripción, modelo 3D girando con efecto holograma,
///   unidades en la mochila, precio y botón (COMPRAR / SIN FONDOS / LLENO / AGOTADO).
/// - Las compras las hace InventarioEdificios (precios, máximo en la mochila, economía del Excel).
///
/// No hay que montar nada: se añade sola a cada TiendaEdificiosTrigger. Para ajustar valores y que se
/// guarden, añadid el componente a mano en el objeto de la tienda (o usad
/// Tools > PiedrasIncr > Crear tienda holográfica de estructuras en la escena, que además crea el panel
/// en la escena para moverlo y cambiarle colores, tamaños y fuentes a mano).
/// Desactivar este componente = la tienda vuelve a usar su panel antiguo (panelTienda).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TiendaEdificiosTrigger))]
public class TiendaHolograficaEdificios : MonoBehaviour
{
    [System.Serializable]
    public class Edificio
    {
        public SistemaConstruccion.TipoEdificio tipo;
        [Tooltip("Desmarcado: esta estructura no sale en la tienda.")]
        public bool mostrar = true;
        [Tooltip("Nombre en la tarjeta.")]
        public string nombre;
        [Tooltip("Frase corta debajo del nombre (vacío = nada).")]
        public string descripcion;
        [Tooltip("Modelo del holograma. Vacío = el primer 'prefab real' de esta estructura en el catálogo de SistemaConstruccion.")]
        public GameObject modelo;
        [Tooltip("Giro del modelo dentro de su tarjeta (grados), por si sale de lado o tumbado.")]
        public Vector3 rotacionModelo;
        [Tooltip("Tamaño del modelo dentro de la tarjeta (1 = normal).")]
        [Min(0.1f)] public float escalaModelo = 1f;
    }

    [Header("Referencias (vacío = se buscan solas)")]
    public TiendaEdificiosTrigger trigger;
    public InventarioEdificios inventario;

    [Header("Panel en la escena (para editarlo a mano)")]
    [Tooltip(
        "El panel de la tienda ya creado en la escena. Se crea con " +
        "Tools > PiedrasIncr > Crear tienda holográfica de estructuras en la escena, y luego se puede mover, " +
        "cambiar de tamaño, de color, de fuente... como cualquier menú. " +
        "Vacío = el panel se crea solo al darle a Play.")]
    public Canvas interfaz;

    [Header("Estructuras (en el orden de las tarjetas, máximo 6)")]
    public List<Edificio> edificios = new List<Edificio>
    {
        new Edificio { tipo = SistemaConstruccion.TipoEdificio.Rampa, nombre = "Rampa", descripcion = "Lleva las piedras rodando" },
        new Edificio { tipo = SistemaConstruccion.TipoEdificio.Pared, nombre = "Pared", descripcion = "Frena y desvía las piedras" },
        new Edificio { tipo = SistemaConstruccion.TipoEdificio.Libre, nombre = "Libre", descripcion = "Pieza libre para construir" },
        new Edificio { tipo = SistemaConstruccion.TipoEdificio.Procesadora, nombre = "Procesadora", descripcion = "Pule las piedras" },
        new Edificio { tipo = SistemaConstruccion.TipoEdificio.Ventilador, nombre = "Ventilador", descripcion = "Empuja las piedras" },
    };

    [Header("Textos")]
    [Tooltip("Título grande arriba a la izquierda.")]
    public string titulo = "TIENDA DE ESTRUCTURAS";
    [Tooltip("Nombre de la moneda (se usa en {moneda}).")]
    public string nombreMoneda = "MONEDAS";
    [Tooltip("Contador de arriba a la derecha. {moneda} = nombre de la moneda, {monedas} = las que tienes.")]
    public string plantillaMonedas = "{moneda}: {monedas}";
    [Tooltip("Ayuda de abajo del todo.")]
    public string textoAyuda = "COLÓCALAS CON EL MARTILLO  ·  E / ESC  CERRAR";
    [Tooltip("Texto del botón de cerrar (arriba a la derecha).")]
    public string textoBotonCerrar = "X";

    [Header("Textos - Tarjetas")]
    [Tooltip("Unidades en la mochila. {unidades} = las que llevas, {maximo} = las que caben.")]
    public string plantillaMochila = "EN LA MOCHILA  {unidades}/{maximo}";
    [Tooltip("Precio. {precio} = número de monedas, {moneda} = nombre de la moneda.")]
    public string plantillaPrecio = "{precio} {moneda}";
    [Tooltip("Botón para comprar una unidad.")]
    public string textoBotonComprar = "COMPRAR";
    [Tooltip("Botón cuando no tienes monedas suficientes.")]
    public string textoBotonSinFondos = "SIN FONDOS";
    [Tooltip("Botón cuando la mochila ya está llena de esta estructura.")]
    public string textoBotonLleno = "LLENO";
    [Tooltip("Precio y botón cuando ya se han comprado todas las que permite la economía.")]
    public string textoAgotado = "AGOTADO";
    [Tooltip("Precio cuando la estructura no está configurada en InventarioEdificios.")]
    public string textoNoDisponible = "NO DISPONIBLE";
    [Tooltip("Botón cuando la estructura no está configurada.")]
    public string textoBotonNoDisponible = "—";
    [Tooltip("Precio de las estructuras que no están en la demo (InventarioEdificios.soloVentiladorEnDemo).")]
    public string textoVersionCompleta = "VERSIÓN COMPLETA";
    [Tooltip("Botón de las estructuras que no están en la demo. Al pulsarlo sale un aviso que se desvanece.")]
    public string textoBotonVersionCompleta = "PRÓXIMAMENTE";

    [Header("Proyector del suelo")]
    public bool crearProyector = true;
    [Tooltip("Desplazamiento desde el punto del suelo bajo la tienda (metros, en el mundo).")]
    public Vector3 desplazamientoProyector = Vector3.zero;
    [Min(0.1f)] public float radioProyector = 0.55f;

    [Header("Tema")]
    [Tooltip("Usa los colores y la fuente del TemaUINeon (igual que la tienda principal) en vez de los de abajo.")]
    public bool usarTemaUINeon = true;

    [Header("Colores (si no se usa el tema)")]
    public Color colorHolograma = new Color(0.30f, 0.92f, 1f, 1f);
    public Color colorTexto = new Color(0.86f, 1f, 1f, 1f);
    public Color colorFondo = new Color(0.02f, 0.07f, 0.11f, 0.86f);
    public Color colorListo = new Color(0.45f, 1f, 0.72f, 1f);
    public Color colorAviso = new Color(1f, 0.32f, 0.36f, 1f);

    [Header("Sonidos (opcionales)")]
    public AudioClip sonidoAbrir;
    public AudioClip sonidoCerrar;
    public AudioClip sonidoComprar;
    public AudioClip sonidoError;
    [Range(0f, 1f)] public float volumen = 0.7f;

    // =====================================================
    // ESTADO
    // =====================================================

    private enum Estado { Cerrada, Abriendo, Abierta, Cerrando }
    private Estado estado = Estado.Cerrada;
    private float tEstado;
    private const float DuracionAbrir = 0.5f;
    private const float DuracionCerrar = 0.3f;

    private const int Columnas = 3;
    private const int MaxTarjetas = 6;
    private static readonly Vector2 TamPanel = new Vector2(1500f, 860f);
    private static readonly Vector2 TamTarjeta = new Vector2(440f, 330f);

    private class Tarjeta
    {
        public Edificio datos;
        public int indice;

        public RectTransform raiz;
        public Vector2 posicionBase;
        public Image fondo;
        public Color colorFondoBase;
        public Image[] marco;
        public Color[] coloresMarco;
        public TextMeshProUGUI mochila;
        public TextMeshProUGUI precio;
        public TextMeshProUGUI etiquetaBoton;
        public Image fondoBoton;
        public Button boton;
        public RawImage vista;
        public bool sinFondos;
        public bool soloVersionCompleta;

        public Transform modelo;
        public float giroExtra;
        public float destello;
        public float temblor;
        public Color colorDestello;
    }

    private readonly List<Tarjeta> tarjetas = new List<Tarjeta>();

    private Canvas lienzo;
    private RectTransform panel;
    private CanvasGroup grupoPanel;
    private RawImage barrido;
    private Image velo;
    private TextMeshProUGUI textoMonedas;
    private AudioSource audioSource;
    private Cartera carteraEscuchada;

    private Vector2 panelPosicionBase;
    private Vector3 panelEscalaBase = Vector3.one;
    private Color colorVeloBase;

    private Material materialHolo;
    private Camera camaraEstudio;
    private RenderTexture texturaEstudio;
    private Transform estudio;
    private int capaEstudio = -1;

    private Transform proyector;
    private Renderer[] anillos;
    private Renderer rayos;
    private Renderer haz;
    private float intensidadProyector;
    private MaterialPropertyBlock bloque;

    // =====================================================
    // INSTALACIÓN AUTOMÁTICA
    // =====================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        AnadirATodas();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        AnadirATodas();
    }

    private static void AnadirATodas()
    {
        foreach (TiendaEdificiosTrigger t in FindObjectsByType<TiendaEdificiosTrigger>(FindObjectsInactive.Include))
        {
            if (t != null && t.GetComponent<TiendaHolograficaEdificios>() == null)
                t.gameObject.AddComponent<TiendaHolograficaEdificios>();
        }
    }

    // =====================================================
    // CICLO DE VIDA
    // =====================================================

    private void Start()
    {
        AplicarTema();
        BuscarReferencias();

        bloque = new MaterialPropertyBlock();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerPause = true;

        Shader shader = Shader.Find("PiedrasIncr/HologramaTienda");
        if (shader == null) shader = Resources.Load<Shader>("HologramaTienda");
        if (shader != null)
        {
            materialHolo = new Material(shader) { name = "HologramaTiendaEdificios (instancia)" };
            materialHolo.SetColor("_Color", colorHolograma);
        }
        else
        {
            Debug.LogWarning("TiendaHolograficaEdificios: no encuentro el shader PiedrasIncr/HologramaTienda.", this);
        }

        DefinirTarjetas();
        if (crearProyector) CrearProyector();

        // Si el panel de la escena se quedó encendido al editarlo, que no tape el juego al empezar.
        if (interfaz != null) interfaz.gameObject.SetActive(false);
    }

    private void BuscarReferencias()
    {
        if (trigger == null) trigger = GetComponent<TiendaEdificiosTrigger>();
        if (inventario == null && trigger != null) inventario = trigger.inventario;
        if (inventario == null && SistemaConstruccion.Instancia != null) inventario = SistemaConstruccion.Instancia.inventarioEdificios;
        if (inventario == null) inventario = FindAnyObjectByType<InventarioEdificios>(FindObjectsInactive.Include);
    }

    private void OnDestroy()
    {
        Escuchar(false);
        if (texturaEstudio != null) texturaEstudio.Release();
        if (estudio != null) Destroy(estudio.gameObject);
        if (proyector != null) Destroy(proyector.gameObject);
        if (lienzo != null && lienzo != interfaz) Destroy(lienzo.gameObject);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Shader.SetGlobalFloat("_HoloTiempo", Time.unscaledTime);

        ActualizarProyector(dt);

        if (estado == Estado.Cerrada) return;

        tEstado += dt;
        AnimarPanel();
        AnimarTarjetas(dt);
        AnimarAvisoAyuda();

        if (barrido != null)
        {
            Rect uv = barrido.uvRect;
            uv.y = Mathf.Repeat(uv.y - dt * 0.15f, 1f);
            barrido.uvRect = uv;
        }
    }

    // =====================================================
    // ABRIR / CERRAR (lo llama TiendaEdificiosTrigger)
    // =====================================================

    public bool EstaVisible => estado != Estado.Cerrada;

    public void Mostrar()
    {
        BuscarReferencias();
        if (lienzo == null) EnlazarUI(interfaz != null ? interfaz : ConstruirUI());
        if (lienzo == null) return;
        if (estudio == null) ConstruirEstudio();

        lienzo.gameObject.SetActive(true);
        if (camaraEstudio != null)
        {
            if (capaEstudio >= 0) camaraEstudio.cullingMask = 1 << capaEstudio;
            camaraEstudio.enabled = true;
        }
        estado = Estado.Abriendo;
        tEstado = 0f;
        Escuchar(true);
        Refrescar();
        Sonar(sonidoAbrir);
    }

    public void Ocultar()
    {
        if (estado == Estado.Cerrada || estado == Estado.Cerrando) return;
        estado = Estado.Cerrando;
        tEstado = 0f;
        Escuchar(false);
        Sonar(sonidoCerrar);
    }

    private void Cerrar()
    {
        if (trigger != null && trigger.EstaAbierta) trigger.CerrarTienda();
        else Ocultar();
    }

    private void Sonar(AudioClip clip)
    {
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, volumen);
    }

    // Mientras está abierta se refresca sola si cambian las monedas o la mochila.
    private void Escuchar(bool activar)
    {
        if (inventario != null)
        {
            inventario.InventarioCambiado -= Refrescar;
            if (activar) inventario.InventarioCambiado += Refrescar;
        }

        if (carteraEscuchada != null) carteraEscuchada.OnMonedasCambiadas -= AlCambiarMonedas;
        carteraEscuchada = activar && inventario != null ? inventario.cartera : null;
        if (carteraEscuchada != null) carteraEscuchada.OnMonedasCambiadas += AlCambiarMonedas;
    }

    private void AlCambiarMonedas(int monedas) => Refrescar();

    // =====================================================
    // AVISO EN LA LÍNEA DE AYUDA (aparece y se desvanece)
    // =====================================================

    private TextMeshProUGUI ayudaAviso;
    private string textoAyudaOriginal;
    private Color colorAyudaOriginal;
    private float avisoAyudaDesde = -1f;
    private const float DuracionAvisoAyuda = 2.5f;

    private void AvisoEnAyuda(string mensaje)
    {
        if (ayudaAviso == null)
        {
            ayudaAviso = panel != null ? H.Buscar<TextMeshProUGUI>(panel, "Ayuda") : null;
            if (ayudaAviso == null) return;
        }
        if (avisoAyudaDesde < 0f)
        {
            textoAyudaOriginal = ayudaAviso.text;
            colorAyudaOriginal = ayudaAviso.color;
        }
        ayudaAviso.text = mensaje.ToUpperInvariant();
        avisoAyudaDesde = Time.unscaledTime;
    }

    private void AnimarAvisoAyuda()
    {
        if (avisoAyudaDesde < 0f || ayudaAviso == null) return;
        float t = Time.unscaledTime - avisoAyudaDesde;
        if (t >= DuracionAvisoAyuda)
        {
            ayudaAviso.text = textoAyudaOriginal;
            ayudaAviso.color = colorAyudaOriginal;
            avisoAyudaDesde = -1f;
            return;
        }
        float entrada = Mathf.Clamp01(t / 0.15f);
        float salida = Mathf.Clamp01((DuracionAvisoAyuda - t) / 0.6f);
        ayudaAviso.color = H.ConAlfa(colorAviso, Mathf.Min(entrada, salida));
    }

    // =====================================================
    // TARJETAS
    // =====================================================

    private void DefinirTarjetas()
    {
        tarjetas.Clear();
        if (edificios == null) return;
        foreach (Edificio e in edificios)
        {
            if (e == null || !e.mostrar) continue;
            if (tarjetas.Count >= MaxTarjetas)
            {
                Debug.LogWarning("TiendaHolograficaEdificios: caben " + MaxTarjetas + " tarjetas; '" + e.nombre + "' no sale.", this);
                break;
            }
            tarjetas.Add(new Tarjeta { datos = e, indice = tarjetas.Count });
        }
    }

    // Nombre del objeto de cada tarjeta en la jerarquía. Así la encuentra el script: no lo cambiéis.
    private static string NombreTarjeta(SistemaConstruccion.TipoEdificio tipo) => "Tarjeta_" + tipo;

    private string Precio(int monedas)
    {
        return (plantillaPrecio ?? "").Replace("{precio}", monedas.ToString()).Replace("{moneda}", nombreMoneda);
    }

    private int Monedas => inventario != null && inventario.cartera != null ? inventario.cartera.Monedas : 0;

    private Color colorFondoOpaco => new Color(colorFondo.r, colorFondo.g, colorFondo.b, 1f);

    private void Refrescar()
    {
        if (lienzo == null) return;

        int monedas = Monedas;
        if (textoMonedas != null)
            textoMonedas.text = (plantillaMonedas ?? "").Replace("{moneda}", nombreMoneda).Replace("{monedas}", monedas.ToString());

        foreach (Tarjeta t in tarjetas)
        {
            InventarioEdificios.Articulo a = inventario != null ? inventario.Obtener(t.datos.tipo) : null;

            string mochila = "";
            string precio;
            string boton;
            Color colorBoton;
            Color colorPrecio = colorTexto;
            bool activo;
            t.sinFondos = false;
            t.soloVersionCompleta = false;

            if (a == null)
            {
                precio = textoNoDisponible; boton = textoBotonNoDisponible; colorBoton = H.ConAlfa(colorTexto, 0.35f); activo = false;
            }
            else if (!InventarioEdificios.PermitidoEnDemo(t.datos.tipo))
            {
                // Demo: se ve pero no se compra; al pulsar sale el aviso de la versión completa.
                precio = textoVersionCompleta; boton = textoBotonVersionCompleta; colorBoton = H.ConAlfa(colorTexto, 0.5f);
                colorPrecio = H.ConAlfa(colorTexto, 0.6f);
                t.soloVersionCompleta = true;
                t.sinFondos = true; // mismo aspecto apagado que "sin fondos"
                activo = true;
            }
            else
            {
                mochila = (plantillaMochila ?? "").Replace("{unidades}", a.Unidades.ToString()).Replace("{maximo}", a.maximoEnMochila.ToString());
                int coste = inventario.PrecioSiguiente(t.datos.tipo);
                bool lleno = a.Unidades >= a.maximoEnMochila;

                if (coste < 0)
                {
                    precio = textoAgotado; boton = textoAgotado; colorBoton = H.ConAlfa(colorTexto, 0.35f); activo = false;
                }
                else if (lleno)
                {
                    precio = Precio(coste); boton = textoBotonLleno; colorBoton = colorListo; colorPrecio = colorListo; activo = false;
                }
                else
                {
                    precio = Precio(coste);
                    t.sinFondos = coste > monedas;
                    if (t.sinFondos) { boton = textoBotonSinFondos; colorBoton = colorAviso; }
                    else { boton = textoBotonComprar; colorBoton = colorHolograma; }
                    activo = true;
                }
            }

            if (t.mochila != null) t.mochila.text = mochila;
            if (t.precio != null)
            {
                t.precio.text = precio;
                t.precio.color = colorPrecio;
            }
            if (t.etiquetaBoton != null)
            {
                t.etiquetaBoton.text = boton;
                t.etiquetaBoton.color = activo && !t.sinFondos ? colorFondoOpaco : colorBoton;
            }
            if (t.fondoBoton != null)
                t.fondoBoton.color = activo && !t.sinFondos ? H.ConAlfa(colorBoton, 0.85f) : H.ConAlfa(colorBoton, 0.12f);
            if (t.boton != null) t.boton.interactable = activo;
        }
    }

    private void AlPulsar(Tarjeta t)
    {
        if (inventario == null) return;

        if (t.soloVersionCompleta)
        {
            t.temblor = 1f;
            Sonar(sonidoError);
            AvisoEnAyuda(InventarioEdificios.TextoVersionCompleta);
            return;
        }

        if (t.sinFondos)
        {
            t.temblor = 1f;
            t.destello = 1f;
            t.colorDestello = colorAviso;
            Sonar(sonidoError);
            return;
        }

        if (inventario.ComprarUnidad(t.datos.tipo, out string mensaje))
        {
            t.destello = 1f;
            t.colorDestello = colorListo;
            t.giroExtra = 720f;
            if (t.modelo != null) t.modelo.localScale = Vector3.one * 1.2f;
            Sonar(sonidoComprar);
        }
        else
        {
            t.temblor = 1f;
            Sonar(sonidoError);
            LogJuego.Info("Tienda de estructuras: " + mensaje, this);
        }
        Refrescar();
    }

    // =====================================================
    // ANIMACIONES
    // =====================================================

    private void AnimarPanel()
    {
        if (panel == null) return;

        float k;
        if (estado == Estado.Abriendo)
        {
            k = Mathf.Clamp01(tEstado / DuracionAbrir);
            if (k >= 1f) estado = Estado.Abierta;
        }
        else if (estado == Estado.Cerrando)
        {
            k = 1f - Mathf.Clamp01(tEstado / DuracionCerrar);
            if (k <= 0f)
            {
                estado = Estado.Cerrada;
                lienzo.gameObject.SetActive(false);
                if (camaraEstudio != null) camaraEstudio.enabled = false;
                return;
            }
        }
        else
        {
            k = 1f;
        }

        // Sale del proyector (su punto en pantalla) y crece hasta el centro.
        Vector2 origen = PuntoProyectorEnLienzo();
        float salida = H.EaseOutBack(k);
        panel.anchoredPosition = Vector2.LerpUnclamped(origen, panelPosicionBase, Mathf.Clamp01(k * 1.15f));
        panel.localScale = Vector3.Scale(panelEscalaBase,
            new Vector3(Mathf.Lerp(0.04f, 1f, salida), Mathf.Lerp(0.01f, 1f, Mathf.Clamp01(k * 1.6f)) * Mathf.Lerp(0.04f, 1f, salida), 1f));

        // Parpadeo de holograma al encenderse/apagarse y un leve temblor de señal.
        float parpadeo = k < 1f ? (Mathf.PerlinNoise(Time.unscaledTime * 40f, 0f) > 0.35f ? 1f : 0.35f) : 1f;
        float senal = 0.96f + 0.04f * Mathf.Sin(Time.unscaledTime * 31f) * Mathf.Sin(Time.unscaledTime * 7.7f);
        grupoPanel.alpha = Mathf.Clamp01(k * 1.4f) * parpadeo * senal;
        if (velo != null) velo.color = H.ConAlfa(colorVeloBase, colorVeloBase.a * k);
        grupoPanel.interactable = estado == Estado.Abierta;
        grupoPanel.blocksRaycasts = estado != Estado.Cerrando;
    }

    private void AnimarTarjetas(float dt)
    {
        foreach (Tarjeta t in tarjetas)
        {
            if (t.modelo != null)
            {
                float velocidad = 35f + t.giroExtra * 2.5f;
                t.modelo.Rotate(0f, velocidad * dt, 0f, Space.Self);
                t.modelo.localScale = Vector3.Lerp(t.modelo.localScale, Vector3.one, dt * 10f);
                t.giroExtra = Mathf.MoveTowards(t.giroExtra, 0f, dt * 600f);
            }

            if (t.raiz != null && t.temblor > 0f)
            {
                t.temblor = Mathf.MoveTowards(t.temblor, 0f, dt * 3f);
                float desplazamiento = Mathf.Sin(Time.unscaledTime * 60f) * 10f * t.temblor;
                t.raiz.anchoredPosition = t.posicionBase + new Vector2(desplazamiento, 0f);
            }

            // Destello al comprar: parte del color que tenga en la escena y vuelve a él.
            t.destello = Mathf.MoveTowards(t.destello, 0f, dt * 2f);
            for (int j = 0; j < t.marco.Length; j++)
            {
                Color baseMarco = t.coloresMarco[j];
                t.marco[j].color = Color.Lerp(baseMarco, H.ConAlfa(t.colorDestello, baseMarco.a), t.destello);
            }
            if (t.fondo != null)
                t.fondo.color = Color.Lerp(t.colorFondoBase, H.ConAlfa(t.colorDestello, 0.35f), t.destello * 0.6f);
        }
    }

    private Vector2 PuntoProyectorEnLienzo()
    {
        Camera cam = Camera.main;
        if (cam == null || lienzo == null) return new Vector2(0f, -400f);
        Vector3 mundo = proyector != null ? proyector.position + Vector3.up * 0.8f : transform.position;
        Vector3 pantalla = cam.WorldToScreenPoint(mundo);
        if (pantalla.z <= 0f) return new Vector2(0f, -400f);

        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)lienzo.transform, pantalla, null, out Vector2 local);
        return local;
    }

    // =====================================================
    // CONSTRUCCIÓN DE LA INTERFAZ
    // =====================================================

    // Crea todo el panel, sin conectar los botones (eso lo hace EnlazarUI).
    private Canvas ConstruirUI()
    {
        GameObject go = new GameObject("TiendaEstructurasUI", typeof(RectTransform));
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 500;
        CanvasScaler escalador = go.AddComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        Image veloNuevo = H.Crear<Image>("Velo", go.transform);
        H.Estirar(veloNuevo.rectTransform);
        veloNuevo.color = new Color(0f, 0.02f, 0.04f, 0.45f);
        veloNuevo.raycastTarget = true;

        RectTransform panelNuevo = H.Crear<RectTransform>("Panel", go.transform);
        panelNuevo.sizeDelta = TamPanel;
        panelNuevo.gameObject.AddComponent<CanvasGroup>();

        Image fondo = H.Crear<Image>("Fondo", panelNuevo);
        H.Estirar(fondo.rectTransform);
        fondo.color = colorFondo;

        RawImage lineas = H.Crear<RawImage>("LineasBarrido", panelNuevo);
        H.Estirar(lineas.rectTransform);
        if (Application.isPlaying) lineas.texture = H.TexturaLineas();
        lineas.uvRect = new Rect(0f, 0f, 1f, TamPanel.y / 4f);
        lineas.color = H.ConAlfa(colorHolograma, 0.07f);
        lineas.raycastTarget = false;

        H.Marco(panelNuevo, TamPanel, 3f, H.ConAlfa(colorHolograma, 0.9f));
        H.Marco(panelNuevo, TamPanel + new Vector2(18f, 18f), 9f, H.ConAlfa(colorHolograma, 0.08f)); // halo
        H.Esquinas(panelNuevo, TamPanel, 34f, 5f, colorHolograma, 12f);

        TextMeshProUGUI tituloTexto = Texto("Titulo", panelNuevo, titulo, 46f, colorHolograma, TextAlignmentOptions.Left, FontStyles.Bold);
        H.Colocar(tituloTexto.rectTransform, new Vector2(-TamPanel.x * 0.5f + 60f, TamPanel.y * 0.5f - 60f), new Vector2(900f, 70f), new Vector2(0f, 0.5f));
        tituloTexto.characterSpacing = 6f;

        TextMeshProUGUI monedas = Texto("Monedas", panelNuevo, "", 36f, colorTexto, TextAlignmentOptions.Right, FontStyles.Bold);
        H.Colocar(monedas.rectTransform, new Vector2(TamPanel.x * 0.5f - 140f, TamPanel.y * 0.5f - 60f), new Vector2(600f, 60f), new Vector2(1f, 0.5f));

        Boton("Cerrar", panelNuevo, new Vector2(TamPanel.x * 0.5f - 70f, TamPanel.y * 0.5f - 60f), new Vector2(64f, 64f), textoBotonCerrar, 38f, out Image fondoCerrar, out TextMeshProUGUI _);
        fondoCerrar.color = H.ConAlfa(colorHolograma, 0.85f);

        Image linea = H.Crear<Image>("LineaCabecera", panelNuevo);
        H.Colocar(linea.rectTransform, new Vector2(0f, TamPanel.y * 0.5f - 108f), new Vector2(TamPanel.x - 120f, 2f), new Vector2(0.5f, 0.5f));
        linea.color = H.ConAlfa(colorHolograma, 0.6f);

        TextMeshProUGUI ayuda = Texto("Ayuda", panelNuevo, textoAyuda, 18f, H.ConAlfa(colorHolograma, 0.6f), TextAlignmentOptions.Center, FontStyles.Normal);
        H.Colocar(ayuda.rectTransform, new Vector2(0f, -TamPanel.y * 0.5f + 26f), new Vector2(900f, 30f), new Vector2(0.5f, 0.5f));
        ayuda.characterSpacing = 4f;

        for (int i = 0; i < tarjetas.Count; i++) ConstruirTarjeta(tarjetas[i], panelNuevo);

        return c;
    }

    // Rejilla de 3 columnas; la última fila, si tiene menos tarjetas, va centrada.
    private Vector2 PosicionTarjeta(int indice)
    {
        int filas = Mathf.Max(1, Mathf.CeilToInt(tarjetas.Count / (float)Columnas));
        int fila = indice / Columnas, col = indice % Columnas;
        int enFila = Mathf.Min(Columnas, tarjetas.Count - fila * Columnas);
        float separacionX = TamTarjeta.x + 30f, separacionY = TamTarjeta.y + 26f;
        return new Vector2((col - (enFila - 1) * 0.5f) * separacionX, -40f - (fila - (filas - 1) * 0.5f) * separacionY);
    }

    private void ConstruirTarjeta(Tarjeta t, RectTransform padre)
    {
        RectTransform raiz = H.Crear<RectTransform>(NombreTarjeta(t.datos.tipo), padre);
        H.Colocar(raiz, PosicionTarjeta(t.indice), TamTarjeta, new Vector2(0.5f, 0.5f));

        Image fondo = H.Crear<Image>("Fondo", raiz);
        H.Estirar(fondo.rectTransform);
        fondo.color = H.ConAlfa(colorFondo, 0.55f);
        H.Marco(raiz, TamTarjeta, 2f, H.ConAlfa(colorHolograma, 0.85f));

        float arriba = TamTarjeta.y * 0.5f;
        TextMeshProUGUI nombre = Texto("Nombre", raiz, (t.datos.nombre ?? "").ToUpperInvariant(), 26f, colorTexto, TextAlignmentOptions.Center, FontStyles.Bold);
        H.Colocar(nombre.rectTransform, new Vector2(0f, arriba - 26f), new Vector2(TamTarjeta.x - 20f, 40f), new Vector2(0.5f, 0.5f));
        nombre.characterSpacing = 3f;

        TextMeshProUGUI descripcion = Texto("Descripcion", raiz, t.datos.descripcion ?? "", 16f, H.ConAlfa(colorTexto, 0.7f), TextAlignmentOptions.Center, FontStyles.Normal);
        H.Colocar(descripcion.rectTransform, new Vector2(0f, arriba - 54f), new Vector2(TamTarjeta.x - 30f, 22f), new Vector2(0.5f, 0.5f));

        // Vista 3D (celda de la textura del estudio, se pone al darle a Play).
        Vector2 tamVista = new Vector2(240f, 130f);
        RawImage vista = H.Crear<RawImage>("Vista", raiz);
        H.Colocar(vista.rectTransform, new Vector2(0f, arriba - 135f), tamVista, new Vector2(0.5f, 0.5f));
        vista.raycastTarget = false;
        vista.color = Application.isPlaying ? Color.white : H.ConAlfa(colorHolograma, 0.08f);
        H.Esquinas(vista.rectTransform, tamVista, 14f, 2f, H.ConAlfa(colorHolograma, 0.6f), 4f);

        // Mochila, precio y botón: el texto de ejemplo cambia solo al darle a Play.
        TextMeshProUGUI mochila = Texto("Mochila", raiz, (plantillaMochila ?? "").Replace("{unidades}", "0").Replace("{maximo}", "5"),
                                        17f, H.ConAlfa(colorHolograma, 0.85f), TextAlignmentOptions.Center, FontStyles.Normal);
        H.Colocar(mochila.rectTransform, new Vector2(0f, arriba - 220f), new Vector2(TamTarjeta.x - 20f, 26f), new Vector2(0.5f, 0.5f));
        mochila.characterSpacing = 2f;

        TextMeshProUGUI precio = Texto("Precio", raiz, Precio(10), 26f, colorTexto, TextAlignmentOptions.Center, FontStyles.Bold);
        H.Colocar(precio.rectTransform, new Vector2(0f, arriba - 252f), new Vector2(TamTarjeta.x - 20f, 32f), new Vector2(0.5f, 0.5f));

        Boton("Comprar", raiz, new Vector2(0f, -TamTarjeta.y * 0.5f + 36f), new Vector2(300f, 50f), textoBotonComprar, 22f, out Image _, out TextMeshProUGUI _);
    }

    // =====================================================
    // ENLAZAR EL PANEL (el de la escena o el recién creado)
    // Busca cada pieza por su nombre y conecta los botones. Se puede mover, cambiar de tamaño
    // o de color lo que se quiera; lo único que no hay que cambiar son los NOMBRES de los objetos.
    // =====================================================

    private void EnlazarUI(Canvas c)
    {
        if (c == null) return;

        Transform raiz = c.transform;
        RectTransform panelEncontrado = H.Buscar<RectTransform>(raiz, "Panel");
        if (panelEncontrado == null)
        {
            Debug.LogWarning("TiendaHolograficaEdificios: el panel de la escena no tiene un objeto llamado 'Panel'. Uso el panel por defecto.", c);
            if (c != interfaz) return;
            interfaz = null;
            EnlazarUI(ConstruirUI());
            return;
        }

        lienzo = c;
        panel = panelEncontrado;
        velo = H.Buscar<Image>(raiz, "Velo");
        grupoPanel = panel.GetComponent<CanvasGroup>();
        if (grupoPanel == null) grupoPanel = panel.gameObject.AddComponent<CanvasGroup>();

        barrido = H.Buscar<RawImage>(panel, "LineasBarrido");
        if (barrido != null && barrido.texture == null) barrido.texture = H.TexturaLineas();

        textoMonedas = H.Buscar<TextMeshProUGUI>(panel, "Monedas");
        Button cerrar = H.Buscar<Button>(panel, "Cerrar");
        if (cerrar != null) cerrar.onClick.AddListener(Cerrar);

        panelPosicionBase = panel.anchoredPosition;
        panelEscalaBase = panel.localScale;
        colorVeloBase = velo != null ? velo.color : Color.clear;

        // Tarjetas: las que no estén en el panel no salen; las que sobren se esconden.
        for (int i = tarjetas.Count - 1; i >= 0; i--)
        {
            if (!EnlazarTarjeta(tarjetas[i]))
            {
                Debug.LogWarning("TiendaHolograficaEdificios: no encuentro '" + NombreTarjeta(tarjetas[i].datos.tipo) + "' en el panel; esa tarjeta no saldrá.", c);
                tarjetas.RemoveAt(i);
            }
        }
        foreach (SistemaConstruccion.TipoEdificio tipo in System.Enum.GetValues(typeof(SistemaConstruccion.TipoEdificio)))
        {
            if (tarjetas.Exists(t => t.datos.tipo == tipo)) continue;
            Transform sobrante = H.BuscarTransform(panel, NombreTarjeta(tipo));
            if (sobrante != null) sobrante.gameObject.SetActive(false);
        }

        AplicarTextosFijos(raiz);
        AplicarBrilloTexto(raiz);

        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        c.gameObject.SetActive(false);
    }

    private bool EnlazarTarjeta(Tarjeta t)
    {
        t.raiz = H.Buscar<RectTransform>(panel, NombreTarjeta(t.datos.tipo));
        if (t.raiz == null) return false;

        t.posicionBase = t.raiz.anchoredPosition;
        t.colorDestello = colorListo;

        t.fondo = H.Buscar<Image>(t.raiz, "Fondo");
        t.colorFondoBase = t.fondo != null ? t.fondo.color : Color.clear;

        // Marco = los "Borde" que cuelgan directamente de la tarjeta.
        List<Image> bordes = new List<Image>();
        foreach (Transform hijo in t.raiz)
        {
            Image img = hijo.name == "Borde" ? hijo.GetComponent<Image>() : null;
            if (img != null) bordes.Add(img);
        }
        t.marco = bordes.ToArray();
        t.coloresMarco = new Color[t.marco.Length];
        for (int i = 0; i < t.marco.Length; i++) t.coloresMarco[i] = t.marco[i].color;

        t.vista = H.Buscar<RawImage>(t.raiz, "Vista");
        if (t.vista != null) t.vista.color = Color.white;

        t.mochila = H.Buscar<TextMeshProUGUI>(t.raiz, "Mochila");
        t.precio = H.Buscar<TextMeshProUGUI>(t.raiz, "Precio");

        t.boton = H.Buscar<Button>(t.raiz, "Comprar");
        t.fondoBoton = t.boton != null ? t.boton.GetComponent<Image>() : null;
        t.etiquetaBoton = t.boton != null ? t.boton.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        if (t.boton != null) t.boton.onClick.AddListener(() => AlPulsar(t));
        return true;
    }

    // Pone los textos fijos del Inspector (título, ayuda, X, nombres y descripciones) en el panel.
    private void AplicarTextosFijos(Transform raiz)
    {
        if (raiz == null) return;
        H.PonerTexto(H.Buscar<TextMeshProUGUI>(raiz, "Titulo"), titulo);
        H.PonerTexto(H.Buscar<TextMeshProUGUI>(raiz, "Ayuda"), textoAyuda);
        Button cerrar = H.Buscar<Button>(raiz, "Cerrar");
        if (cerrar != null) H.PonerTexto(cerrar.GetComponentInChildren<TextMeshProUGUI>(true), textoBotonCerrar);

        if (edificios == null) return;
        foreach (Edificio e in edificios)
        {
            if (e == null) continue;
            Transform tarjeta = H.BuscarTransform(raiz, NombreTarjeta(e.tipo));
            if (tarjeta == null) continue;
            H.PonerTexto(H.Buscar<TextMeshProUGUI>(tarjeta, "Nombre"), (e.nombre ?? "").ToUpperInvariant());
            H.PonerTexto(H.Buscar<TextMeshProUGUI>(tarjeta, "Descripcion"), e.descripcion ?? "");
        }
    }

#if UNITY_EDITOR
    // Al cambiar un texto en el Inspector se ve al momento en el panel (sin Play, el de la escena;
    // jugando, la tienda abierta).
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall -= AplicarTextosDesdeInspector;
        UnityEditor.EditorApplication.delayCall += AplicarTextosDesdeInspector;
    }

    private void AplicarTextosDesdeInspector()
    {
        if (this == null || UnityEditor.EditorUtility.IsPersistent(this)) return;

        if (!Application.isPlaying)
        {
            if (interfaz != null) AplicarTextosFijos(interfaz.transform);
            return;
        }

        if (lienzo == null) return;
        AplicarTextosFijos(lienzo.transform);
        Refrescar();
    }

    /// <summary>
    /// Lo usa Tools > PiedrasIncr > Crear tienda holográfica de estructuras en la escena: crea el panel
    /// como objetos normales de la escena para poder editarlo a mano (sin darle a Play).
    /// </summary>
    public Canvas CrearInterfazEnEditor()
    {
        // Los colores del tema se usan para crear el panel, sin cambiar los del Inspector.
        Color[] guardados = { colorHolograma, colorTexto, colorFondo, colorListo, colorAviso };
        AplicarTema();
        DefinirTarjetas();

        Canvas c = ConstruirUI();

        colorHolograma = guardados[0];
        colorTexto = guardados[1];
        colorFondo = guardados[2];
        colorListo = guardados[3];
        colorAviso = guardados[4];
        tarjetas.Clear();
        return c;
    }
#endif

    // El brillo neón de los textos es un material que se crea al jugar (no se guarda en la escena).
    private void AplicarBrilloTexto(Transform raiz)
    {
        if (!usarTemaUINeon) return;
        Material brillo = TemaUINeon.Actual.MaterialTexto;
        if (brillo == null) return;

        foreach (TextMeshProUGUI texto in raiz.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (texto.font == TemaUINeon.Actual.fuenteTMP && texto.fontSharedMaterial == texto.font.material)
                texto.fontSharedMaterial = brillo;
        }
    }

    // ----- utilidades de UI con los colores y la fuente de esta tienda -----

    private void AplicarTema()
    {
        if (!usarTemaUINeon) return;

        TemaUINeon tema = TemaUINeon.Actual;
        colorHolograma = tema.colorNeonAlto;
        colorTexto = tema.colorNeon;
        colorFondo = tema.colorPlaca;
        colorListo = tema.colorNeonMedio;
        colorAviso = tema.colorNeonBajo;
    }

    private TextMeshProUGUI Texto(string nombre, Transform padre, string texto, float tamano, Color color, TextAlignmentOptions alineacion, FontStyles estilo)
    {
        TextMeshProUGUI t = H.Crear<TextMeshProUGUI>(nombre, padre);
        if (usarTemaUINeon)
        {
            TemaUINeon tema = TemaUINeon.Actual;
            if (tema.fuenteTMP != null) t.font = tema.fuenteTMP;
            if (Application.isPlaying && tema.MaterialTexto != null) t.fontSharedMaterial = tema.MaterialTexto;
        }
        t.text = texto;
        t.fontSize = tamano;
        t.color = color;
        t.alignment = alineacion;
        t.fontStyle = estilo;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    private Button Boton(string nombre, Transform padre, Vector2 posicion, Vector2 tamano, string texto, float tamanoTexto,
                         out Image fondo, out TextMeshProUGUI etiqueta)
    {
        fondo = H.Crear<Image>(nombre, padre);
        H.Colocar(fondo.rectTransform, posicion, tamano, new Vector2(0.5f, 0.5f));
        fondo.color = H.ConAlfa(colorHolograma, 0.85f);
        H.Marco(fondo.rectTransform, tamano, 2f, colorHolograma);

        Button b = fondo.gameObject.AddComponent<Button>();
        b.targetGraphic = fondo;
        ColorBlock colores = b.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colores.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colores.disabledColor = new Color(1f, 1f, 1f, 0.6f);
        colores.colorMultiplier = 1.4f;
        b.colors = colores;

        etiqueta = Texto("Texto", fondo.transform, texto, tamanoTexto, colorFondoOpaco, TextAlignmentOptions.Center, FontStyles.Bold);
        H.Estirar(etiqueta.rectTransform);
        etiqueta.textWrappingMode = TextWrappingModes.Normal;
        etiqueta.characterSpacing = 2f;
        return b;
    }

    // =====================================================
    // ESTUDIO DE PREVISUALIZACIÓN (modelos 3D holográficos)
    // Una cámara ortográfica, lejos de todo (y lejos del estudio de la tienda principal), dibuja
    // los modelos en una textura (rejilla 3x2) y cada tarjeta enseña su celda.
    // =====================================================

    private void ConstruirEstudio()
    {
        capaEstudio = H.BuscarCapaLibre();

        estudio = new GameObject("TiendaEstructuras_Estudio").transform;
        estudio.position = new Vector3(0f, -4200f, 0f);

        texturaEstudio = new RenderTexture(1200, 600, 16, RenderTextureFormat.ARGB32) { name = "TiendaEstructurasVistas" };
        texturaEstudio.Create();

        GameObject goCamara = new GameObject("CamaraEstudio");
        goCamara.transform.SetParent(estudio, false);
        goCamara.transform.localPosition = new Vector3(0f, 0f, -10f);
        camaraEstudio = goCamara.AddComponent<Camera>();
        camaraEstudio.orthographic = true;
        camaraEstudio.orthographicSize = 0.75f; // rejilla de 3 x 2 celdas de 1 x 0,75
        camaraEstudio.aspect = 2f;
        camaraEstudio.nearClipPlane = 0.1f;
        camaraEstudio.farClipPlane = 20f;
        camaraEstudio.clearFlags = CameraClearFlags.SolidColor;
        camaraEstudio.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camaraEstudio.targetTexture = texturaEstudio;
        camaraEstudio.allowHDR = false;
        camaraEstudio.allowMSAA = false;
        camaraEstudio.enabled = false;
        if (capaEstudio >= 0)
        {
            camaraEstudio.cullingMask = 1 << capaEstudio;
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsInactive.Include))
                if (c != camaraEstudio && c.targetTexture == null) c.cullingMask &= ~(1 << capaEstudio);
        }

        foreach (Tarjeta t in tarjetas)
        {
            int col = t.indice % Columnas, fila = t.indice / Columnas;
            Vector3 centroCelda = new Vector3((col - 1f) * 1f, (0.5f - fila) * 0.75f, 0f);

            Transform pivote = new GameObject("Vista_" + t.datos.tipo).transform;
            pivote.SetParent(estudio, false);
            pivote.localPosition = centroCelda;
            pivote.localRotation = Quaternion.Euler(-18f, 0f, 0f);

            Transform giro = new GameObject("Giro").transform;
            giro.SetParent(pivote, false);
            t.modelo = giro;

            GameObject copia = CrearModelo(t.datos);
            if (copia != null)
            {
                H.Ajustar(copia.transform, giro, 0.62f * t.datos.escalaModelo);
                // Ajustar mete el modelo en un "Centro" que gira sobre el centro del modelo.
                if (copia.transform.parent != null) copia.transform.parent.localRotation = Quaternion.Euler(t.datos.rotacionModelo);
                H.AplicarCapa(copia, capaEstudio);
            }

            if (t.vista != null)
            {
                t.vista.texture = texturaEstudio;
                t.vista.uvRect = new Rect(col / 3f, (1 - fila) / 2f, 1f / 3f, 0.5f);
            }
        }
    }

    private GameObject CrearModelo(Edificio e)
    {
        GameObject fuente = e.modelo;
        if (fuente == null)
        {
            SistemaConstruccion sistema = SistemaConstruccion.Instancia != null ? SistemaConstruccion.Instancia : FindAnyObjectByType<SistemaConstruccion>();
            if (sistema != null && sistema.edificios != null)
            {
                foreach (SistemaConstruccion.InfoEdificio info in sistema.edificios)
                {
                    if (info.tipo != e.tipo || info.prefabsReales == null) continue;
                    foreach (GameObject p in info.prefabsReales)
                        if (p != null) { fuente = p; break; }
                    if (fuente != null) break;
                }
            }
        }

        GameObject copia = fuente != null ? (CopiarMallas(fuente, true) ?? CopiarMallas(fuente, false)) : null;
        if (copia == null) copia = FormaProvisional(e.tipo);
        return copia;
    }

    // Copia solo las mallas (sin scripts ni colliders) con el material holográfico.
    private GameObject CopiarMallas(GameObject fuente, bool soloVisibles)
    {
        GameObject raiz = new GameObject("Copia_" + fuente.name);
        Matrix4x4 aLocal = fuente.transform.worldToLocalMatrix;
        int piezas = 0;

        foreach (MeshFilter mf in fuente.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null) continue;
            if (soloVisibles && (!mr.enabled || !H.VisibleDentroDe(mf.transform, fuente.transform))) continue;
            Pieza(raiz.transform, mf.sharedMesh, aLocal * mf.transform.localToWorldMatrix);
            piezas++;
        }
        foreach (SkinnedMeshRenderer smr in fuente.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            if (soloVisibles && (!smr.enabled || !H.VisibleDentroDe(smr.transform, fuente.transform))) continue;
            Pieza(raiz.transform, smr.sharedMesh, aLocal * smr.transform.localToWorldMatrix);
            piezas++;
        }

        if (piezas == 0)
        {
            Destroy(raiz);
            return null;
        }
        return raiz;
    }

    private void Pieza(Transform padre, Mesh malla, Matrix4x4 m)
    {
        GameObject go = new GameObject("Pieza");
        go.transform.SetParent(padre, false);
        go.transform.localPosition = m.GetColumn(3);
        go.transform.localRotation = m.rotation;
        go.transform.localScale = m.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = materialHolo;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // Formas provisionales hechas con primitivas si la estructura no tiene modelo.
    private GameObject FormaProvisional(SistemaConstruccion.TipoEdificio tipo)
    {
        GameObject raiz = new GameObject("Provisional_" + tipo);
        switch (tipo)
        {
            case SistemaConstruccion.TipoEdificio.Rampa:
                Primitiva(raiz, PrimitiveType.Cube, Vector3.zero, new Vector3(0.6f, 0.06f, 0.3f), new Vector3(0f, 0f, 20f));
                break;
            case SistemaConstruccion.TipoEdificio.Pared:
                Primitiva(raiz, PrimitiveType.Cube, Vector3.zero, new Vector3(0.6f, 0.4f, 0.08f));
                break;
            case SistemaConstruccion.TipoEdificio.Ventilador:
                Primitiva(raiz, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.5f, 0.04f, 0.5f), new Vector3(90f, 0f, 0f));
                Primitiva(raiz, PrimitiveType.Cube, Vector3.zero, new Vector3(0.45f, 0.08f, 0.06f));
                Primitiva(raiz, PrimitiveType.Cube, Vector3.zero, new Vector3(0.08f, 0.45f, 0.06f));
                break;
            default:
                Primitiva(raiz, PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.4f, new Vector3(20f, 30f, 0f));
                break;
        }
        return raiz;
    }

    private void Primitiva(GameObject padre, PrimitiveType tipo, Vector3 posicion, Vector3 escala, Vector3? rotacion = null)
    {
        GameObject p = GameObject.CreatePrimitive(tipo);
        Collider col = p.GetComponent<Collider>();
        if (col != null) Destroy(col);
        p.transform.SetParent(padre.transform, false);
        p.transform.localPosition = posicion;
        p.transform.localScale = escala;
        if (rotacion.HasValue) p.transform.localRotation = Quaternion.Euler(rotacion.Value);
        Renderer r = p.GetComponent<Renderer>();
        r.sharedMaterial = materialHolo;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // =====================================================
    // PROYECTOR DEL SUELO (solo se ve cuando la tienda está construida)
    // =====================================================

    private void CrearProyector()
    {
        if (materialHolo == null) return;

        Vector3 punto = transform.position;
        Collider propio = GetComponent<Collider>();
        if (propio != null) punto = propio.bounds.center;

        if (Physics.Raycast(punto + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
            punto = hit.point;
        else if (propio != null)
            punto = new Vector3(punto.x, propio.bounds.min.y, punto.z);

        proyector = new GameObject("ProyectorTiendaEstructuras").transform;
        proyector.position = punto + desplazamientoProyector + Vector3.up * 0.01f;

        float r = radioProyector;

        GameObject disco = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Collider colDisco = disco.GetComponent<Collider>();
        if (colDisco != null) Destroy(colDisco);
        disco.name = "Base";
        disco.transform.SetParent(proyector, false);
        disco.transform.localScale = new Vector3(r * 2f, 0.025f, r * 2f);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        if (lit != null)
        {
            Material mBase = new Material(lit);
            mBase.color = new Color(0.06f, 0.08f, 0.1f, 1f);
            disco.GetComponent<Renderer>().sharedMaterial = mBase;
        }

        Material plano = new Material(materialHolo);
        plano.SetFloat("_Plano", 1f);
        plano.SetFloat("_Intensidad", 2f);

        anillos = new Renderer[3];
        anillos[0] = ObjetoMalla("Anillo1", H.Corona(r * 0.55f, r * 0.68f, 64, 1f, 1f), plano, 0.04f);
        anillos[1] = ObjetoMalla("Anillo2", H.Corona(r * 0.8f, r * 0.86f, 64, 1f, 1f), plano, 0.04f);
        anillos[2] = ObjetoMalla("Anillo3", H.Corona(r * 0.95f, r * 1.0f, 64, 1f, 1f), plano, 0.04f);
        rayos = ObjetoMalla("Rayos", H.Rayos(r * 1.05f, r * 2.6f, 36), plano, 0.03f);
        haz = ObjetoMalla("Haz", H.Cono(r * 0.9f, r * 0.35f, 1.7f, 48), plano, 0.05f);
    }

    private Renderer ObjetoMalla(string nombre, Mesh malla, Material material, float altura)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(proyector, false);
        go.transform.localPosition = new Vector3(0f, altura, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return mr;
    }

    private void ActualizarProyector(float dt)
    {
        if (proyector == null) return;

        // Mientras la tienda no está construida (TiendaEdificiosTrigger desactivado) no hay proyector.
        bool construida = trigger != null && trigger.isActiveAndEnabled;
        if (proyector.gameObject.activeSelf != construida) proyector.gameObject.SetActive(construida);
        if (!construida) return;

        bool cerca = trigger.JugadorCerca;
        float objetivo = estado != Estado.Cerrada ? 1f : (cerca ? 0.55f : 0f);
        intensidadProyector = Mathf.MoveTowards(intensidadProyector, objetivo, dt * 2.5f);
        float t = Time.unscaledTime;

        for (int i = 0; i < anillos.Length; i++)
        {
            float pulso = 0.45f + 0.35f * Mathf.Sin(t * 2.2f - i * 0.9f);
            Alfa(anillos[i], Mathf.Clamp01(pulso + intensidadProyector * 0.5f));
            anillos[i].transform.localRotation = Quaternion.Euler(0f, t * (i % 2 == 0 ? 20f : -14f), 0f);
        }

        Alfa(rayos, intensidadProyector * (0.75f + 0.25f * Mathf.Sin(t * 5f)));
        rayos.transform.localRotation = Quaternion.Euler(0f, t * (8f + 30f * intensidadProyector), 0f);
        float escalaRayos = Mathf.Lerp(0.6f, 1f, intensidadProyector);
        rayos.transform.localScale = new Vector3(escalaRayos, 1f, escalaRayos);

        Alfa(haz, Mathf.Clamp01(intensidadProyector * 2f - 1f) * 0.5f);
    }

    private void Alfa(Renderer r, float a)
    {
        if (r == null) return;
        r.enabled = a > 0.003f;
        r.GetPropertyBlock(bloque);
        bloque.SetFloat("_Alpha", a);
        r.SetPropertyBlock(bloque);
    }
}
