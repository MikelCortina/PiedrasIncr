using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ayuda de controles para la piedra del meteorito inicial (la primera que ve el jugador).
///
/// Al acercarse a la piedra aparecen, bajo la mira, unas "chapas" de HUD con el icono del ratón:
///  - AGARRAR  (mantén clic derecho)       → se enciende cuando la miras y está a tu alcance.
///  - GOLPEAR  (clic izquierdo / espacio)  → se enciende cuando está a tiro de patada.
///  - LANZAR   (suelta clic derecho)       → solo mientras la tienes en la mano.
/// Si no está a tiro, la chapa se ve apagada y dice "ACÉRCATE" / "MÍRALA".
/// En el suelo, un anillo marca la piedra y se ilumina cuando la patada llega.
///
/// Cada chapa desaparece para siempre (con un ✓) la primera vez que el jugador hace esa acción,
/// con esta o con cualquier otra piedra. Cuando ha hecho las tres, el componente se apaga.
/// No hay que montar nada: se añade solo junto al MeteoritoInicial. En partidas cargadas no sale.
/// </summary>
[DisallowMultipleComponent]
public class AyudaControlesPiedra : MonoBehaviour
{
    [Header("Cuándo se ve")]
    [Tooltip("Metros a la piedra para empezar a mostrar la ayuda.")]
    [Min(1f)] public float distanciaMostrar = 15f;
    [Tooltip("Segundos que tarda en aparecer / desaparecer.")]
    [Min(0.01f)] public float fundido = 0.2f;
    [Tooltip("Segundos que se queda el ✓ antes de irse.")]
    [Min(0.1f)] public float duracionCompletado = 1.3f;

    [Header("Posición")]
    [Tooltip("Distancia bajo la mira (píxeles a 1080p).")]
    public float alturaBajoMira = 120f;
    [Min(0.3f)] public float escala = 1f;

    [Header("Anillo en el suelo")]
    public bool mostrarAnillo = true;
    [Tooltip("Radio extra del anillo alrededor de la piedra (m).")]
    public float margenAnillo = 0.35f;

    [Header("Textos")]
    public string textoAgarrar = "AGARRAR";
    public string subAgarrar = "MANTÉN";
    public string textoLanzar = "LANZAR";
    public string subLanzar = "SUELTA";
    public string textoGolpear = "GOLPEAR";
    public string subGolpear = "CLIC";
    public string textoTeclaAlternativa = "ESPACIO";
    public string textoAcercate = "ACÉRCATE";
    public string textoMirala = "MÍRALA";
    public string textoCabecera = "CONTROLES";
    public string textoHecho = "COMPLETADO";

    private static readonly Color VerdeHecho = new Color(0.45f, 1f, 0.72f, 1f);

    private enum Accion { Agarrar, Lanzar, Golpear }

    // Estado de cada chapa.
    private class Chapa
    {
        public bool aprendida;
        public float tiempoHecha = -1f; // Time.unscaledTime al hacerla (para el ✓)
        public float alfa;              // visibilidad
        public float encendido;         // 0 apagada (fuera de alcance), 1 disponible
    }

    private readonly Chapa agarrar = new Chapa();
    private readonly Chapa lanzar = new Chapa();
    private readonly Chapa golpear = new Chapa();

    private AgarreLanzamiento agarre;
    private SistemaPatada patada;
    private GestorEquipamiento equipamiento;
    private Camera cam;

    private bool sosteniendo;
    private bool sosteniaAntes;
    private float alfaGeneral;
    private float tiempoFin = -1f;
    private bool terminada;
    private float alfaAnillo;
    private float anilloListo;
    private Rigidbody piedra;
    private Collider colPiedra;

    private GUIStyle estiloVerbo;
    private GUIStyle estiloSub;
    private GUIStyle estiloCabecera;

    // =====================================================
    // INSTALACIÓN AUTOMÁTICA
    // =====================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        Anadir();
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo) { Anadir(); }

    private static void Anadir()
    {
        MeteoritoInicial meteorito = FindFirstObjectByType<MeteoritoInicial>(FindObjectsInactive.Include);
        if (meteorito != null && meteorito.GetComponent<AyudaControlesPiedra>() == null)
            meteorito.gameObject.AddComponent<AyudaControlesPiedra>();
    }

    // =====================================================
    // CICLO DE VIDA
    // =====================================================

    private void OnEnable() { SistemaPatada.OnPiedraPateada += AlPatear; }
    private void OnDisable() { SistemaPatada.OnPiedraPateada -= AlPatear; }

    private void Start()
    {
        // Partida cargada: el jugador ya sabe jugar.
        if (GuardadoPartidaJuego.InicioActual == GuardadoPartidaJuego.TipoInicio.PartidaCargada)
        {
            enabled = false;
            return;
        }
        agarre = FindFirstObjectByType<AgarreLanzamiento>();
        patada = FindFirstObjectByType<SistemaPatada>();
        equipamiento = FindFirstObjectByType<GestorEquipamiento>();
    }

    private void AlPatear(Rigidbody rb) { Aprender(golpear); }

    private void Aprender(Chapa c)
    {
        if (c.aprendida) return;
        c.aprendida = true;
        c.tiempoHecha = Time.unscaledTime;
    }

    private void Update()
    {
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;

        // Acciones aprendidas (con cualquier piedra).
        sosteniendo = agarre != null && agarre.EstaSosteniendoPiedra();
        if (sosteniendo) Aprender(agarrar);
        if (sosteniaAntes && !sosteniendo) Aprender(lanzar);
        sosteniaAntes = sosteniendo;

        // La ayuda se queda hasta que ha agarrado Y golpeado; entonces se va toda junta.
        bool todoAprendido = agarrar.aprendida && golpear.aprendida;
        if (todoAprendido && tiempoFin < 0f) tiempoFin = Time.unscaledTime;
        terminada = todoAprendido && Time.unscaledTime - tiempoFin > duracionCompletado;
        if (terminada && alfaGeneral <= 0f && agarrar.alfa + lanzar.alfa + golpear.alfa <= 0f)
        {
            enabled = false; // ya no hace falta nunca más
            return;
        }

        piedra = MeteoritoInicial.PiedraLanzada;
        if (piedra != null && (colPiedra == null || colPiedra.attachedRigidbody != piedra))
            colPiedra = piedra.GetComponentInChildren<Collider>();

        bool mostrar = !terminada && PuedeMostrarse();
        float dt = Time.unscaledDeltaTime;
        alfaGeneral = Mathf.MoveTowards(alfaGeneral, mostrar ? 1f : 0f, dt / fundido);

        bool aMano = mostrar && !sosteniendo && AlAlcanceDeAgarre();
        bool aTiro = mostrar && !sosteniendo && AlAlcanceDePatada();

        // Qué chapas se ven: agarrar y golpear con la piedra en el suelo; lanzar con ella en la mano.
        ActualizarChapa(agarrar, !sosteniendo, aMano, dt);
        ActualizarChapa(golpear, !sosteniendo, aTiro, dt);
        ActualizarChapa(lanzar, sosteniendo && !lanzar.aprendida, true, dt);

        bool anillo = mostrarAnillo && mostrar && !sosteniendo && !(agarrar.aprendida && golpear.aprendida);
        alfaAnillo = Mathf.MoveTowards(alfaAnillo, anillo ? 1f : 0f, dt / fundido);
        anilloListo = Mathf.MoveTowards(anilloListo, aTiro || aMano ? 1f : 0f, dt * 6f);
    }

    private void ActualizarChapa(Chapa c, bool toca, bool disponible, float dt)
    {
        // Las hechas se quedan en verde con su ✓ hasta que se completan las dos (agarrar y golpear).
        bool recienHecha = c.aprendida && Time.unscaledTime - c.tiempoHecha < duracionCompletado;
        bool visible = !terminada && (toca || recienHecha);
        c.alfa = Mathf.MoveTowards(c.alfa, visible ? 1f : 0f, dt / fundido);
        c.encendido = Mathf.MoveTowards(c.encendido, disponible || c.aprendida ? 1f : 0f, dt * 8f);
    }

    private bool? hayIntro;

    private bool PuedeMostrarse()
    {
        if (cam == null || Time.timeScale <= 0f) return false;
        if (Cursor.visible && Cursor.lockState == CursorLockMode.None) return false; // menú abierto
        if (equipamiento != null && !equipamiento.PuedeUsarManos()) return false;
        if (!CambioCamaraIntro.IntroTerminada)
        {
            if (hayIntro == null) hayIntro = FindFirstObjectByType<CambioCamaraIntro>() != null;
            if (hayIntro.Value) return false;
        }

        if (sosteniendo) return true; // "LANZAR" con cualquier piedra en la mano
        if (piedra == null || piedra.isKinematic) return false; // aún cayendo
        return (piedra.position - cam.transform.position).sqrMagnitude <= distanciaMostrar * distanciaMostrar;
    }

    // Igual que AgarreLanzamiento: mirándola (escáner o rayo) y a su distancia de agarre.
    private bool AlAlcanceDeAgarre()
    {
        if (agarre == null || piedra == null || cam == null) return false;

        Vector3 puntoCerca = colPiedra != null ? colPiedra.ClosestPoint(agarre.transform.position) : piedra.position;
        if (Vector3.Distance(agarre.transform.position, puntoCerca) > agarre.distanciaAgarre) return false;

        AimAssistVisual mira = AimAssistVisual.Instancia;
        if (mira != null && mira.objetivoActual != null && mira.objetivoActual.GetComponentInChildren<Rigidbody>() == piedra)
            return true;

        Ray rayo = cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
        foreach (RaycastHit h in Physics.SphereCastAll(rayo, agarre.radioDeAgarre, agarre.distanciaAgarre,
                                                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (h.collider != null && h.collider.attachedRigidbody == piedra) return true;
        return false;
    }

    // Igual que SistemaPatada: dentro de la esfera de golpe y delante de la cámara.
    private bool AlAlcanceDePatada()
    {
        if (patada == null || patada.puntoGolpe == null || piedra == null || cam == null) return false;

        Vector3 origen = patada.puntoGolpe.position;
        Vector3 cerca = colPiedra != null ? colPiedra.ClosestPoint(origen) : piedra.position;
        if ((cerca - origen).sqrMagnitude > patada.radioGolpe * patada.radioGolpe) return false;

        Vector3 frente = cam.transform.forward; frente.y = 0f;
        Vector3 hacia = (colPiedra != null ? colPiedra.bounds.center : piedra.position) - cam.transform.position; hacia.y = 0f;
        if (hacia.sqrMagnitude < 0.001f || frente.sqrMagnitude < 0.001f) return true;
        return Vector3.Angle(frente, hacia) <= patada.anguloVisionMaximo;
    }

    // =====================================================
    // DIBUJO
    // =====================================================

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || cam == null) return;
        if (alfaGeneral <= 0.001f && agarrar.alfa + lanzar.alfa + golpear.alfa <= 0.001f) return;

        PrepararEstilos();
        float e = Screen.height / 1080f * escala;

        if (alfaAnillo > 0.001f) DibujarAnillo(e);

        // Chapas visibles, centradas bajo la mira.
        Chapa[] orden = { agarrar, lanzar, golpear };
        Accion[] acciones = { Accion.Agarrar, Accion.Lanzar, Accion.Golpear };
        float ancho = 0f, hueco = 14f * e;
        float[] anchos = new float[3];
        for (int i = 0; i < 3; i++)
        {
            if (orden[i].alfa <= 0.001f) continue;
            anchos[i] = AnchoChapa(acciones[i], e) * Suave(orden[i].alfa);
            ancho += anchos[i] + hueco;
        }
        if (ancho <= 0f) return;
        ancho -= hueco;

        float alto = 64f * e;
        float x = Screen.width * 0.5f - ancho * 0.5f;
        float y = Screen.height * 0.5f + alturaBajoMira * e;

        // Cabecera fina sobre las chapas.
        float aCab = alfaGeneral * Mathf.Max(agarrar.alfa, Mathf.Max(lanzar.alfa, golpear.alfa));
        TemaUINeon tema = TemaUINeon.Actual;
        Rect cab = new Rect(Screen.width * 0.5f - 150f * e, y - 20f * e, 300f * e, 16f * e);
        EstiloNeonIMGUI.TextoNeon(estiloCabecera, cab, "—  " + textoCabecera + "  —", 12f * e, TextAnchor.MiddleCenter,
                                  EstiloNeonIMGUI.ConAlfa(tema.colorNeonAlto, 0.55f * aCab), 0.3f);

        for (int i = 0; i < 3; i++)
        {
            if (anchos[i] <= 0.5f) continue;
            DibujarChapa(new Rect(x, y, anchos[i], alto), acciones[i], orden[i], e);
            x += anchos[i] + hueco;
        }
    }

    private static float Suave(float t) { return t * t * (3f - 2f * t); }

    private void PrepararEstilos()
    {
        Font fuente = TemaUINeon.FuenteHUD();
        if (estiloVerbo == null || estiloVerbo.font != fuente)
        {
            estiloVerbo = new GUIStyle { font = fuente, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            estiloVerbo.normal.textColor = Color.white;
            estiloSub = new GUIStyle { font = fuente, clipping = TextClipping.Overflow };
            estiloSub.normal.textColor = Color.white;
            estiloCabecera = new GUIStyle { font = fuente, clipping = TextClipping.Overflow };
            estiloCabecera.normal.textColor = Color.white;
        }
    }

    private string Verbo(Accion a)
    {
        return a == Accion.Agarrar ? textoAgarrar : a == Accion.Lanzar ? textoLanzar : textoGolpear;
    }

    private float AnchoChapa(Accion a, float e)
    {
        estiloVerbo.fontSize = Mathf.Max(8, Mathf.RoundToInt(20f * e));
        float texto = estiloVerbo.CalcSize(new GUIContent(Verbo(a))).x;
        float extra = a == Accion.Golpear ? 78f * e : 0f; // "/ ESPACIO"
        return Mathf.Max(170f * e, 58f * e + texto + 22f * e + extra);
    }

    private void DibujarChapa(Rect r, Accion accion, Chapa c, float e)
    {
        TemaUINeon tema = TemaUINeon.Actual;
        float a = Suave(c.alfa) * alfaGeneral;
        if (a <= 0.001f) return;

        bool hecha = c.aprendida;
        float tHecha = hecha ? Mathf.Clamp01((Time.unscaledTime - c.tiempoHecha) / 0.25f) : 0f;
        float on = c.encendido;

        Color acento = hecha ? VerdeHecho : Color.Lerp(tema.colorNeon * 0.7f, tema.colorNeonAlto, on);
        Color texto = hecha ? VerdeHecho : Color.Lerp(new Color(0.7f, 0.68f, 0.78f), tema.colorNeon, on);
        float brillo = Mathf.Lerp(0.45f, 1f, on);

        // Pequeño "pop" al completar.
        if (hecha)
        {
            float pop = 1f + Mathf.Sin(tHecha * Mathf.PI) * 0.06f;
            r = new Rect(r.center.x - r.width * pop * 0.5f, r.center.y - r.height * pop * 0.5f, r.width * pop, r.height * pop);
        }

        // Placa, barrido y marco.
        EstiloNeonIMGUI.Rectangulo(new Rect(r.x + 3f * e, r.y + 5f * e, r.width, r.height), EstiloNeonIMGUI.ConAlfa(tema.colorSombra, tema.colorSombra.a * a), 6f * e);
        EstiloNeonIMGUI.Rectangulo(r, EstiloNeonIMGUI.ConAlfa(tema.colorPlaca, tema.colorPlaca.a * a), 6f * e);
        for (float ly = r.y + 3f * e; ly < r.yMax - 2f * e; ly += 3f * e)
            EstiloNeonIMGUI.Rectangulo(new Rect(r.x + 2f * e, ly, r.width - 4f * e, Mathf.Max(1f, 0.6f * e)), EstiloNeonIMGUI.ConAlfa(acento, 0.04f * a), 0f);
        EstiloNeonIMGUI.BordeNeon(r, EstiloNeonIMGUI.ConAlfa(acento, (0.3f + 0.5f * on) * a), e, 6f * e);
        AimAssistVisual.EsquinasHUD(r, EstiloNeonIMGUI.ConAlfa(acento, brillo * a), e);

        // Barra de estado a la izquierda (se llena al estar a tiro).
        Rect barra = new Rect(r.x + 6f * e, r.y + 10f * e, 3f * e, r.height - 20f * e);
        EstiloNeonIMGUI.Rectangulo(barra, EstiloNeonIMGUI.ConAlfa(acento, 0.15f * a), 1.5f * e);
        float lleno = hecha ? 1f : on;
        EstiloNeonIMGUI.Rectangulo(new Rect(barra.x, barra.yMax - barra.height * lleno, barra.width, barra.height * lleno),
                                   EstiloNeonIMGUI.ConAlfa(acento, 0.9f * a), 1.5f * e);

        // Icono: ratón con el botón que toca (o ✓ al completar).
        Rect icono = new Rect(r.x + 18f * e, r.y + (r.height - 36f * e) * 0.5f, 24f * e, 36f * e);
        if (hecha)
        {
            DibujarCheck(icono.center, 13f * e * Suave(tHecha), 3f * e, EstiloNeonIMGUI.ConAlfa(VerdeHecho, a));
        }
        else
        {
            int boton = accion == Accion.Golpear ? 0 : 1;
            // Agarrar: el botón se hunde y se queda (mantener). Lanzar: se suelta. Golpear: clic corto.
            float ciclo = Mathf.Repeat(Time.unscaledTime, 1.2f);
            float pulsado;
            if (accion == Accion.Agarrar) pulsado = ciclo < 0.85f ? Mathf.Clamp01(ciclo / 0.12f) : 0f;
            else if (accion == Accion.Lanzar) pulsado = ciclo < 0.6f ? 1f : 1f - Mathf.Clamp01((ciclo - 0.6f) / 0.08f);
            else pulsado = ciclo < 0.25f ? 1f - Mathf.Abs(ciclo / 0.25f * 2f - 1f) : 0f;
            DibujarRaton(icono, boton, pulsado * on, acento, tema.colorNeon, a * brillo, e);
        }

        // Texto: verbo grande y subtexto (cómo / o por qué no se puede todavía).
        float tx = icono.xMax + 14f * e;
        estiloVerbo.fontSize = Mathf.Max(8, Mathf.RoundToInt(20f * e));
        Rect rVerbo = new Rect(tx, r.y + 9f * e, r.xMax - tx - 8f * e, 26f * e);
        EstiloNeonIMGUI.TextoNeon(estiloVerbo, rVerbo, Verbo(accion), 20f * e, TextAnchor.MiddleLeft,
                                  EstiloNeonIMGUI.ConAlfa(texto, a), hecha || on > 0.5f ? 0.6f : 0.1f);

        string sub;
        if (hecha) sub = textoHecho;
        else if (on > 0.5f || accion == Accion.Lanzar)
            sub = accion == Accion.Agarrar ? subAgarrar + " CLIC DCHO" : accion == Accion.Lanzar ? subLanzar + " CLIC DCHO" : subGolpear + " IZQDO";
        else sub = accion == Accion.Agarrar && DistanciaPiedra() <= (agarre != null ? agarre.distanciaAgarre + 0.8f : 4f) ? textoMirala : textoAcercate;

        Rect rSub = new Rect(tx, r.y + 34f * e, r.xMax - tx - 8f * e, 18f * e);
        EstiloNeonIMGUI.TextoNeon(estiloSub, rSub, sub, 13f * e, TextAnchor.MiddleLeft,
                                  EstiloNeonIMGUI.ConAlfa(texto, 0.75f * a), 0.2f);

        // Golpear también con espacio: tecla al final.
        if (accion == Accion.Golpear && !hecha)
        {
            estiloSub.fontSize = Mathf.Max(8, Mathf.RoundToInt(11f * e));
            float anchoTecla = estiloSub.CalcSize(new GUIContent(textoTeclaAlternativa)).x + 14f * e;
            Rect tecla = new Rect(r.xMax - anchoTecla - 12f * e, r.center.y - 11f * e, anchoTecla, 22f * e);
            float pulsoTecla = on * (Mathf.Repeat(Time.unscaledTime + 0.6f, 1.2f) < 0.25f ? 1f : 0f);
            EstiloNeonIMGUI.Rectangulo(tecla, EstiloNeonIMGUI.ConAlfa(acento, (0.08f + 0.35f * pulsoTecla) * a), 4f * e);
            EstiloNeonIMGUI.BordeNeon(tecla, EstiloNeonIMGUI.ConAlfa(acento, 0.7f * a * brillo), e, 4f * e);
            EstiloNeonIMGUI.TextoNeon(estiloSub, tecla, textoTeclaAlternativa, 11f * e, TextAnchor.MiddleCenter,
                                      EstiloNeonIMGUI.ConAlfa(texto, a), 0.3f);
            EstiloNeonIMGUI.TextoNeon(estiloSub, new Rect(tecla.x - 18f * e, tecla.y, 16f * e, tecla.height), "/", 13f * e,
                                      TextAnchor.MiddleCenter, EstiloNeonIMGUI.ConAlfa(texto, 0.5f * a), 0f);
        }
    }

    private float DistanciaPiedra()
    {
        if (piedra == null || cam == null) return float.MaxValue;
        Vector3 desde = agarre != null ? agarre.transform.position : cam.transform.position;
        Vector3 cerca = colPiedra != null ? colPiedra.ClosestPoint(desde) : piedra.position;
        return Vector3.Distance(desde, cerca);
    }

    // Ratón visto desde arriba: cuerpo redondeado y el botón que toca iluminado.
    private static void DibujarRaton(Rect cuerpo, int boton, float pulsado, Color acento, Color linea, float a, float e)
    {
        TemaUINeon tema = TemaUINeon.Actual;
        float radio = cuerpo.width * 0.5f;
        float altoBotones = cuerpo.height * 0.42f;
        float grosor = Mathf.Max(1f, 1.6f * e);

        EstiloNeonIMGUI.Rectangulo(cuerpo, EstiloNeonIMGUI.ConAlfa(tema.colorPlaca, a), radio);

        bool derecho = boton != 0;
        float hundido = pulsado * 1.2f * e;
        Rect b = new Rect(derecho ? cuerpo.x + cuerpo.width * 0.5f : cuerpo.x, cuerpo.y + hundido, cuerpo.width * 0.5f, altoBotones - hundido);
        Vector4 radios = derecho ? new Vector4(0f, radio, 0f, 0f) : new Vector4(radio, 0f, 0f, 0f);
        Color relleno = EstiloNeonIMGUI.ConAlfa(acento, Mathf.Lerp(0.3f, 0.95f, pulsado) * a);
        GUI.DrawTexture(b, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, relleno, Vector4.zero, radios);
        if (pulsado > 0.01f)
        {
            Rect halo = new Rect(b.x - 2f * e, b.y - 2f * e, b.width + 4f * e, b.height + 4f * e);
            GUI.DrawTexture(halo, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                            EstiloNeonIMGUI.ConAlfa(acento, 0.22f * pulsado * a), Vector4.zero, radios + Vector4.one * 2f * e);
        }

        Color l = EstiloNeonIMGUI.ConAlfa(linea, 0.85f * a);
        EstiloNeonIMGUI.Rectangulo(new Rect(cuerpo.x + cuerpo.width * 0.5f - grosor * 0.5f, cuerpo.y, grosor, altoBotones), l, 0f);
        EstiloNeonIMGUI.Rectangulo(new Rect(cuerpo.x + grosor, cuerpo.y + altoBotones - grosor * 0.5f, cuerpo.width - grosor * 2f, grosor), l, 0f);
        EstiloNeonIMGUI.BordeNeon(cuerpo, l, e, radio);
    }

    private static void DibujarCheck(Vector2 c, float t, float grosor, Color color)
    {
        if (t <= 0.01f) return;
        Vector2 p0 = c + new Vector2(-0.8f, 0f) * t;
        Vector2 p1 = c + new Vector2(-0.25f, 0.55f) * t;
        Vector2 p2 = c + new Vector2(0.85f, -0.6f) * t;
        Segmento(p0, p1, grosor, color);
        Segmento(p1, p2, grosor, color);
    }

    // Anillo en el suelo alrededor de la piedra: discontinuo y girando; se cierra y brilla cuando está a tiro.
    private void DibujarAnillo(float e)
    {
        if (piedra == null || piedra.isKinematic) return;
        TemaUINeon tema = TemaUINeon.Actual;

        Bounds b = colPiedra != null ? colPiedra.bounds : new Bounds(piedra.position, Vector3.one);
        Vector3 centro = new Vector3(b.center.x, b.min.y + 0.03f, b.center.z);
        float radio = Mathf.Max(b.extents.x, b.extents.z) + margenAnillo;

        float a = Suave(alfaAnillo) * alfaGeneral;
        Color color = Color.Lerp(tema.colorNeonMedio, tema.colorNeonAlto, anilloListo);
        float pulso = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.04f * (1f + anilloListo);
        float giro = Time.unscaledTime * 0.15f;

        const int tramos = 12;
        float lleno = Mathf.Lerp(0.55f, 0.85f, anilloListo); // los huecos se cierran al estar a tiro
        for (int i = 0; i < tramos; i++)
        {
            float t0 = (i + giro) / tramos;
            float t1 = t0 + lleno / tramos;
            ArcoSuelo(centro, radio * pulso, t0, t1, 2.5f * e, EstiloNeonIMGUI.ConAlfa(color, 0.9f * a));
            ArcoSuelo(centro, radio * pulso, t0, t1, 8f * e, EstiloNeonIMGUI.ConAlfa(color, 0.12f * a * (0.5f + anilloListo)));
        }
        // Onda que sale cuando está a tiro.
        if (anilloListo > 0.01f)
        {
            float onda = Mathf.Repeat(Time.unscaledTime * 0.8f, 1f);
            ArcoSuelo(centro, radio * (1f + onda * 0.6f), 0f, 1f, 2f * e, EstiloNeonIMGUI.ConAlfa(color, (1f - onda) * 0.6f * a * anilloListo));
        }
    }

    private void ArcoSuelo(Vector3 centro, float radio, float t0, float t1, float grosor, Color color)
    {
        if (color.a <= 0.002f) return;
        int n = Mathf.Max(2, Mathf.CeilToInt((t1 - t0) * 64f));
        Vector2 anterior = Vector2.zero;
        bool hayAnterior = false;
        for (int i = 0; i <= n; i++)
        {
            float ang = Mathf.Lerp(t0, t1, (float)i / n) * Mathf.PI * 2f;
            Vector3 p = cam.WorldToScreenPoint(centro + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radio);
            if (p.z <= 0f) { hayAnterior = false; continue; }
            Vector2 g = new Vector2(p.x, Screen.height - p.y);
            if (hayAnterior) Segmento(anterior, g, grosor, color);
            anterior = g;
            hayAnterior = true;
        }
    }

    private static void Segmento(Vector2 a, Vector2 b, float grosor, Color color)
    {
        if (color.a <= 0.002f) return;
        Vector2 d = b - a;
        float largo = d.magnitude;
        if (largo < 0.01f) return;
        float angulo = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        Matrix4x4 anterior = GUI.matrix;
        GUIUtility.RotateAroundPivot(angulo, a);
        GUI.DrawTexture(new Rect(a.x, a.y - grosor * 0.5f, largo + grosor * 0.35f, grosor), Texture2D.whiteTexture,
                        ScaleMode.StretchToFill, true, 0f, color, 0f, grosor * 0.5f);
        GUI.matrix = anterior;
    }
}
