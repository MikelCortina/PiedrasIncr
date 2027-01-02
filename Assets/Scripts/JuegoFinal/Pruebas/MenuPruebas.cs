#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Menú de pruebas del juego final (F1): dinero, niveles, piedras, luna, misiles, máquinas, isla y un almacén de prueba.
/// Se crea solo en cualquier escena de juego y no entra en la versión que se publica.
/// </summary>
public class MenuPruebas : MonoBehaviour
{
    private const KeyCode Tecla = KeyCode.F1;
    private static readonly string[] Pestanas = { "Mejoras", "Piedras", "Luna y misiles", "Máquinas y mundo" };

    private bool abierto;
    private int pestana;
    private Vector2 scroll;
    private string mensaje = "";
    private Cartera cartera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        GameObject go = new GameObject("Menú de pruebas (F1)");
        DontDestroyOnLoad(go);
        go.AddComponent<MenuPruebas>();
    }

    private string resultadoCarga = "";
    private float resultadoHasta;

    private void OnEnable() { GuardadoPartidaJuego.PartidaCargada += AlCargarPartida; }
    private void OnDisable() { GuardadoPartidaJuego.PartidaCargada -= AlCargarPartida; }

    private void AlCargarPartida(int ranura)
    {
        if (!JuegoFinal.Activo) return;
        List<string> diferencias = ComprobadorGuardado.Comparar(ranura);
        resultadoCarga = diferencias.Count == 0 ? "CARGA COMPROBADA: todo ha vuelto igual que se guardó."
            : "AL CARGAR NO HA VUELTO IGUAL:\n" + string.Join("\n", diferencias);
        resultadoHasta = Time.unscaledTime + 15f;
        if (diferencias.Count > 0) Debug.LogWarning("[PRUEBAS] " + resultadoCarga);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(Tecla)) return;
        if (abierto) Cerrar();
        else if (!MenuTienda.HayMenuAbierto && Time.timeScale > 0f && HayPartida()) { abierto = true; MenuTienda.Abrir(); }
    }

    private void Cerrar()
    {
        if (!abierto) return;
        abierto = false;
        MenuTienda.Cerrar();
    }

    private bool HayPartida()
    {
        if (cartera == null) cartera = FindAnyObjectByType<Cartera>();
        return cartera != null && Camera.main != null;
    }

    // ---------------------------------------------------------------- Dibujo

    private void OnGUI()
    {
        float e = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(e, e, 1f));
        float ancho = Screen.width / e;

        if (!abierto)
        {
            if (JuegoFinal.Activo && !MenuTienda.HayMenuAbierto) GUI.Label(new Rect(10f, 696f, 300f, 22f), "F1 · menú de pruebas");
            if (Time.unscaledTime < resultadoHasta)
            {
                GUI.Box(new Rect((ancho - 760f) * 0.5f, 60f, 760f, resultadoCarga.Contains("\n") ? 260f : 30f), GUIContent.none);
                GUI.Label(new Rect((ancho - 740f) * 0.5f, 64f, 740f, 250f), resultadoCarga);
            }
            return;
        }

        Rect panel = new Rect((ancho - 760f) * 0.5f, 40f, 760f, 640f);
        GUI.color = new Color(0f, 0f, 0f, 0.9f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUILayout.BeginArea(new Rect(panel.x + 14f, panel.y + 10f, panel.width - 28f, panel.height - 20f));
        GUILayout.BeginHorizontal();
        GUILayout.Label("MENÚ DE PRUEBAS · el juego está en pausa: cierra para ver el resultado");
        if (GUILayout.Button("Cerrar (F1)", GUILayout.Width(110f))) Cerrar();
        GUILayout.EndHorizontal();

        if (!JuegoFinal.Activo)
        {
            GUILayout.Label("Esta escena es la DEMO: lo nuevo no está activo.\nSal de Play y usa Tools > PiedrasIncr > Juego final > Convertirla en juego final.");
        }
        else
        {
            pestana = GUILayout.Toolbar(pestana, Pestanas, GUILayout.Height(28f));
            scroll = GUILayout.BeginScrollView(scroll);
            if (pestana == 0) DibujarMejoras();
            else if (pestana == 1) DibujarPiedras();
            else if (pestana == 2) DibujarLuna();
            else DibujarMundo();
            GUILayout.EndScrollView();
            GUILayout.Label(mensaje);
        }
        GUILayout.EndArea();
    }

    private static bool Boton(string texto, float ancho = 0f) =>
        ancho > 0f ? GUILayout.Button(texto, GUILayout.Width(ancho)) : GUILayout.Button(texto);

    // ---------------------------------------------------------------- Mejoras

    private void DibujarMejoras()
    {
        EconomiaJuego e = JuegoFinal.Economia;
        GUILayout.BeginHorizontal();
        GUILayout.Label("Monedas: " + cartera.Monedas.ToString("N0"), GUILayout.Width(190f));
        if (Boton("+1.000")) cartera.AnadirMonedas(1000);
        if (Boton("+100.000")) cartera.AnadirMonedas(100000);
        if (Boton("Dejar a 0")) cartera.RestaurarMonedas(0);
        if (Boton("TODO AL MÁXIMO"))
        {
            foreach (PrecioMejora p in e.precios) if (p.pagaCon == PagoMejora.Monedas) MejorasJuego.Aplicar(p.id, p.nivelesMax);
            mensaje = "Todo al máximo.";
        }
        GUILayout.EndHorizontal();
        GUILayout.Label("Comprar cobra de verdad. − y + cambian el nivel gratis.");

        foreach (PrecioMejora p in e.precios)
        {
            if (p.pagaCon != PagoMejora.Monedas) continue;
            int nivel = NivelesMejoras.Nivel(p.id);
            int precio = MejorasJuego.PrecioSiguiente(p.id);
            // Estos dos no se pueden volver a bloquear una vez dados: como poco, nivel 1.
            int minimo = nivel > 0 && (p.id == EconomiaDemo.Ids.Torbellino || p.id == EconomiaDemo.Ids.FusilMonedas) ? 1 : 0;

            GUILayout.BeginHorizontal();
            GUILayout.Label(EconomiaDemo.NombreVisible(p.id), GUILayout.Width(250f));
            GUILayout.Label("nivel " + nivel + " / " + p.nivelesMax, GUILayout.Width(110f));
            if (Boton("−", 40f) && nivel > minimo) MejorasJuego.Aplicar(p.id, nivel - 1);
            if (Boton("+", 40f) && nivel < p.nivelesMax) MejorasJuego.Aplicar(p.id, nivel + 1);
            if (Boton("Máx.", 60f)) MejorasJuego.Aplicar(p.id, p.nivelesMax);
            if (Boton(precio < 0 ? "MAX" : "Comprar · " + precio.ToString("N0"), 160f) && precio >= 0)
                mensaje = MejorasJuego.Comprar(p.id, cartera) ? "Comprado: " + EconomiaDemo.NombreVisible(p.id) : "No te llega el dinero.";
            GUILayout.EndHorizontal();
        }

        GUILayout.Label("Teclas: 1 manos · 2 mazo · 3 fusil · 4 cadena · 5 láser · 6 torbellino · 7 cinturón · 8 bola imán · 9 portal (R cambia la salida) · rueda del ratón · mantén Tab para la rueda de armas");
    }

    // ---------------------------------------------------------------- Piedras

    private void DibujarPiedras()
    {
        EconomiaJuego e = JuegoFinal.Economia;
        GUILayout.Label("Salen delante de ti al cerrar el menú.");
        for (int i = 1; i <= e.CantidadTipos; i++)
        {
            TipoPiedra tipo = e.Tipo(i);
            GUILayout.BeginHorizontal();
            GUILayout.Label(i + ". " + tipo.nombre, GUILayout.Width(120f));
            GUILayout.Label("dureza " + tipo.dureza + " · " + tipo.monedas + " monedas · " + tipo.litros + " L", GUILayout.Width(250f));
            if (Boton("1")) Sacar(tipo, 1, false, false);
            if (Boton("10")) Sacar(tipo, 10, false, false);
            if (Boton("30")) Sacar(tipo, 30, false, false);
            if (Boton("5 al 100 %")) Sacar(tipo, 5, true, false);
            if (Boton("Dorada")) Sacar(tipo, 1, false, true);
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        if (Boton("Pulir al 100 % todas las del suelo"))
            foreach (DesgastePiedra d in FindObjectsByType<DesgastePiedra>()) d.QuitarDureza(100000f);
        if (Boton("Borrar todas las piedras"))
            foreach (DesgastePiedra d in FindObjectsByType<DesgastePiedra>()) Destroy(d.gameObject);
        if (Boton("Borrar monedas del suelo"))
            foreach (Moneda m in FindObjectsByType<Moneda>()) Destroy(m.gameObject);
        GUILayout.EndHorizontal();
        GUILayout.Label("Piedras en el mundo: " + FindObjectsByType<DesgastePiedra>().Length + " (la lluvia espera con " + e.maximoPiedrasSueltas + ")");
    }

    private void Sacar(TipoPiedra tipo, int cantidad, bool perfecta, bool dorada)
    {
        Vector3 centro = Delante(4f) + Vector3.up * 1.5f;
        for (int i = 0; i < cantidad; i++)
            SacarPiedra(tipo, centro + new Vector3(Random.Range(-1.5f, 1.5f), 0.7f * (i / 4), Random.Range(-1.5f, 1.5f)), perfecta, dorada);
        mensaje = cantidad + " × " + tipo.nombre + (dorada ? " dorada" : perfecta ? " al 100 %" : "");
    }

    /// <summary>Crea una piedra suelta. La usa también la ventana del editor.</summary>
    public static GameObject SacarPiedra(TipoPiedra tipo, Vector3 posicion, bool perfecta, bool dorada)
    {
        LluviaMeteoritos lluvia = FindAnyObjectByType<LluviaMeteoritos>();
        if (lluvia == null || lluvia.PrefabPiedraBase == null) { Debug.LogWarning("Menú de pruebas: no hay LluviaMeteoritos en la escena, no sé qué piedra crear."); return null; }
        GameObject piedra = Instantiate(lluvia.PrefabPiedraBase, posicion, Random.rotation);
        if (piedra.TryGetComponent(out MeteoritoVisual visual)) visual.MarcarComoAterrizado();
        if (piedra.TryGetComponent(out Rigidbody rb))
        {
            rb.useGravity = true;
            rb.isKinematic = false;
            if (GestorPiedras.Instancia != null) GestorPiedras.Instancia.RegistrarPiedra(rb);
        }
        PiedraConTipo.Poner(piedra, tipo, dorada);
        if (perfecta && piedra.TryGetComponent(out DesgastePiedra desgaste)) desgaste.Restaurar(1f, true);
        return piedra;
    }

    // ---------------------------------------------------------------- Luna y misiles

    private void DibujarLuna()
    {
        GestorFasesLunares luna = FindAnyObjectByType<GestorFasesLunares>();
        int fases = luna != null && luna.fases != null ? luna.fases.Length : 0;
        GUILayout.Label("Misiles lanzados: " + (luna != null ? luna.FaseActual : 0) + " de " + Mathf.Max(0, fases - 1) + ". Hay 3 modelos de luna: cambia con el 1.º y el 4.º.");
        GUILayout.BeginHorizontal();
        if (Boton("DAME UN MISIL (delante de ti)")) CrearMisil();
        if (Boton("Construir el lanzamisiles e ir")) IrAlLanzamisiles();
        GUILayout.EndHorizontal();
        GUILayout.Label("Poner la luna como si ya hubieras lanzado:");
        GUILayout.BeginHorizontal();
        for (int i = 0; i < fases; i++)
            if (Boton(i.ToString())) { JuegoFinal.MisilesDePrueba = -1; luna.RestaurarFase(i); mensaje = "Luna con " + i + " misiles lanzados."; }
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);
        if (Boton("La próxima piedra que caiga o salga de la diana será DORADA")) { PiedraConTipo.ProximaDorada = true; mensaje = "Cierra el menú y espera a la siguiente piedra."; }
        GUILayout.Label("Qué cae del cielo (ahora: " + JuegoFinal.TipoDeLaLluvia.nombre + ")");
        GUILayout.BeginHorizontal();
        if (Boton("Según la luna")) JuegoFinal.MisilesDePrueba = -1;
        for (int i = 1; i <= JuegoFinal.Economia.CantidadTipos; i++)
            if (Boton(JuegoFinal.Economia.Tipo(i).nombre)) JuegoFinal.MisilesDePrueba = i - 1;
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);
        Fisionador f = FindAnyObjectByType<Fisionador>();
        if (f == null) { GUILayout.Label("No hay Fisionador en la escena."); return; }
        GUILayout.Label("Fisionador: " + (!f.Desbloqueado ? "bloqueado" : f.Completado ? "terminado" :
            "misil " + f.NumeroMisilSiguiente + " · " + f.EsferasActuales + " / " + f.EsferasNecesarias + " de " + f.TipoPedido.nombre));
        GUILayout.BeginHorizontal();
        if (Boton("Desbloquear") && !f.Desbloqueado) f.Desbloquear();
        if (Boton("Echarle 1 esfera buena")) StartCoroutine(Alimentar(f, 1));
        if (Boton("Echarle las que faltan menos 1")) StartCoroutine(Alimentar(f, f.EsferasNecesarias - f.EsferasActuales - 1));
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Ir al misil:", GUILayout.Width(90f));
        for (int i = 1; i <= 6; i++)
            if (Boton(i.ToString())) { f.RestaurarEstado(true, 0, false, 0, i - 1); mensaje = "El Fisionador pide el misil " + i; }
        GUILayout.EndHorizontal();
    }

    // Empieza en ruinas hasta fabricar el primer misil: aquí se construye sin esperar.
    private void IrAlLanzamisiles()
    {
        if (ObjetivosDemo.Instancia != null) ObjetivosDemo.Instancia.DesbloquearLanzamisiles();
        CargadorMisil cargador = FindAnyObjectByType<CargadorMisil>(FindObjectsInactive.Include);
        if (cargador == null) { mensaje = "Eso no está en la escena."; return; }
        // Delante de las puertas. Desde el edificio y no desde el cargador: al salir de las ruinas crece desde tamaño 0.
        Transform edificio = cargador.transform.parent != null ? cargador.transform.parent : cargador.transform;
        IrA(edificio.position + edificio.forward * 9f + Vector3.up * 3f);
    }

    private void CrearMisil()
    {
        Fisionador f = FindAnyObjectByType<Fisionador>();
        if (f == null || f.prefabMisilGrande == null) { mensaje = "No encuentro el misil (Fisionador > Prefab Misil Grande)."; return; }
        JuegoFinal.MisilesDePrueba = -1; // que lo que cae dependa de los misiles de verdad
        Instantiate(f.prefabMisilGrande, Delante(3f) + Vector3.up, f.prefabMisilGrande.transform.rotation);
        mensaje = "Misil delante de ti. Manos libres (1) y clic derecho para cogerlo.";
    }

    // De una en una: todas a la vez chocarían y rebotarían fuera.
    private IEnumerator Alimentar(Fisionador f, int cantidad)
    {
        mensaje = "Caerán " + Mathf.Max(0, cantidad) + " esferas en el Fisionador al cerrar.";
        TipoPiedra tipo = f.TipoPedido;
        for (int i = 0; i < cantidad; i++)
        {
            if (f == null || !SalidaPiedras.AlFisionador(out Vector3 punto)) yield break;
            SacarPiedra(tipo, punto, true, false);
            yield return new WaitForSeconds(0.15f);
        }
    }

    // ---------------------------------------------------------------- Máquinas y mundo

    private void DibujarMundo()
    {
        ContadorGasolinera tanque = FindAnyObjectByType<ContadorGasolinera>();
        if (tanque != null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Tanque: " + tanque.LitrosActuales.ToString("N0") + " L", GUILayout.Width(190f));
            foreach (int porcentaje in new[] { 0, 50, 99, 100 }) if (Boton(porcentaje + " %")) tanque.Restaurar(porcentaje / 100f);
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8f);
        GUILayout.Label("Aparecen delante de ti, con cajas de colores porque aún no hay modelos. No se guardan.");
        if (Boton("ALMACÉN de prueba: pared con todo a la venta (míralo de cerca y haz clic)")) CrearAlmacen();
        if (Boton("FUSIONADORA de prueba: 3 esferas iguales dan 1 del tipo siguiente")) { CrearMaquina<Fusionadora>("FUSIONADORA", new Color(1f, 0.5f, 0.1f)); mensaje = "Solo funde tipos anteriores al que cae del cielo (Luna y misiles > Qué cae)."; }
        if (Boton("DESGASTADORA de prueba: pule cualquier piedra y la deja en la cesta")) CrearDesgastadora();
        if (Boton("REFINERÍA de prueba: una esfera da el triple de gasolina")) CrearMaquina<Refineria>("REFINERÍA", new Color(0.2f, 0.9f, 0.5f));
        if (Boton("ISLA de prueba: sube del vacío a 30 m delante de ti")) CrearIsla();
        if (Boton("Quitar todo lo de prueba")) { foreach (GameObject o in creados) if (o != null) Destroy(o); creados.Clear(); }

        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        if (Boton("Cámara al generador dentro de 5 s (coge una piedra mientras)")) StartCoroutine(CamaraAlGenerador());
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Ir a:", GUILayout.Width(50f));
        if (Boton("Agujero")) IrA(FindAnyObjectByType<DetectorAgujero>());
        if (Boton("Fisionador")) IrA(FindAnyObjectByType<Fisionador>());
        if (Boton("Diana")) IrA(FindAnyObjectByType<DianaBloop>());
        if (Boton("Zona del tipo")) IrA(FindAnyObjectByType<ZonaTipoDiana>());
        if (Boton("Disparo automático")) IrA(FindAnyObjectByType<ConstruccionAmetralladoraMonedas>());
        GUILayout.EndHorizontal();
    }

    // Con espera: da tiempo a cerrar el menú y coger una piedra antes de que la cámara se vaya.
    private IEnumerator CamaraAlGenerador()
    {
        ConstruccionDianaBloopMonedas generador = FindAnyObjectByType<ConstruccionDianaBloopMonedas>();
        if (generador == null) { mensaje = "Eso no está en la escena."; yield break; }
        Cerrar();
        yield return new WaitForSeconds(5f);
        SecuenciaIntro.PlanoAbierto(new Bounds(generador.transform.position + Vector3.up * 3f, Vector3.one * 8f), "Generador (prueba)", 3f);
    }

    private readonly List<GameObject> creados = new List<GameObject>();

    private void CrearAlmacen()
    {
        List<string> ids = new List<string>();
        foreach (PrecioMejora p in JuegoFinal.Economia.precios) if (p.pagaCon == PagoMejora.Monedas) ids.Add(p.id);

        const int columnas = 6;
        GameObject pared = new GameObject("Almacén de prueba");
        Quaternion giro = MirandoAlJugador();
        pared.transform.SetPositionAndRotation(Suelo(Delante(4.5f)), giro);
        creados.Add(pared);
        for (int i = 0; i < ids.Count; i++)
        {
            Vector3 sitio = new Vector3((i % columnas - (columnas - 1) * 0.5f) * 0.95f, 2.6f - i / columnas * 0.85f, 0f);
            GameObject hueco = Caja(pared.transform, sitio, new Vector3(0.75f, 0.6f, 0.1f), Color.HSVToRGB(i / (float)ids.Count, 0.55f, 0.9f), true);
            hueco.name = ids[i];
            // Apagado mientras se rellena: el puesto lee su id al activarse.
            hueco.SetActive(false);
            PuestoAlmacen puesto = hueco.AddComponent<PuestoAlmacen>();
            puesto.id = ids[i];
            puesto.distancia = 6f;
            puesto.selloMax = new GameObject("Sello MAX");
            puesto.selloMax.transform.SetParent(pared.transform, false);
            Cartel(puesto.selloMax.transform, "MAX", sitio + new Vector3(0f, -0.2f, 0.08f), 0.051f);
            if (ids[i] == EconomiaJuego.IdsJuego.Fusionadora) puesto.descripcion = "3 esferas iguales dan 1 del tipo siguiente";
            else if (ids[i] == EconomiaJuego.IdsJuego.Refineria) puesto.descripcion = "Triple de gasolina, sin monedas";
            hueco.SetActive(true);
            Cartel(pared.transform, EconomiaDemo.NombreVisible(ids[i]), sitio + new Vector3(0f, 0f, 0.07f), 0.03f);
        }
        mensaje = "Almacén delante de ti.";
    }

    private void CrearDesgastadora()
    {
        Color color = new Color(0.3f, 0.6f, 1f);
        Desgastadora d = CrearMaquina<Desgastadora>("DESGASTADORA", color);
        Transform t = d.transform;
        // La cesta, a un lado: base y cuatro lados bajos para coger las esferas por encima.
        Vector3 cesta = new Vector3(3f, 0f, 0f);
        Caja(t, cesta + new Vector3(0f, 0.05f, 0f), new Vector3(3f, 0.1f, 3f), color, true);
        for (int lado = -1; lado <= 1; lado += 2)
        {
            Caja(t, cesta + new Vector3(1.5f * lado, 0.35f, 0f), new Vector3(0.1f, 0.7f, 3f), color, true);
            Caja(t, cesta + new Vector3(0f, 0.35f, 1.5f * lado), new Vector3(3f, 0.7f, 0.1f), color, true);
        }
        d.salida = new GameObject("Salida").transform;
        d.salida.SetParent(t, false);
        d.salida.localPosition = cesta + Vector3.up * 2f;

        TMPro.TextMeshPro pantalla = new GameObject("Pantalla").AddComponent<TMPro.TextMeshPro>();
        pantalla.transform.SetParent(t, false);
        pantalla.transform.localPosition = cesta + new Vector3(0f, 1.6f, -1.6f);
        pantalla.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        pantalla.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
        pantalla.alignment = TMPro.TextAlignmentOptions.Center;
        pantalla.fontSize = 3f;
        d.pantalla = pantalla;

        if (MejorasJuego.Nivel(EconomiaJuego.IdsJuego.Desgastadora) == 0) MejorasJuego.Aplicar(EconomiaJuego.IdsJuego.Desgastadora, 1);
        mensaje = "Desgastadora delante de ti. En Mejoras puedes subirle el nivel para que acepte más tipos.";
    }

    private T CrearMaquina<T>(string nombreMaquina, Color color) where T : BocaMaquina
    {
        GameObject maquina = new GameObject(nombreMaquina + " de prueba");
        maquina.transform.SetPositionAndRotation(Suelo(Delante(5f)), MirandoAlJugador());
        creados.Add(maquina);
        // Un cuenco: base y tres lados. Se entra por delante o por arriba.
        Caja(maquina.transform, new Vector3(0f, 0.05f, 0f), new Vector3(2.4f, 0.1f, 2.4f), color, true);
        Caja(maquina.transform, new Vector3(0f, 0.7f, -1.2f), new Vector3(2.4f, 1.4f, 0.1f), color, true);
        Caja(maquina.transform, new Vector3(-1.2f, 0.7f, 0f), new Vector3(0.1f, 1.4f, 2.4f), color, true);
        Caja(maquina.transform, new Vector3(1.2f, 0.7f, 0f), new Vector3(0.1f, 1.4f, 2.4f), color, true);
        BoxCollider boca = maquina.AddComponent<BoxCollider>();
        boca.isTrigger = true;
        boca.center = new Vector3(0f, 0.6f, -0.1f);
        boca.size = new Vector3(2f, 1f, 1.8f);
        T componente = maquina.AddComponent<T>();
        Cartel(maquina.transform, nombreMaquina, new Vector3(0f, 1.8f, -1.1f), 0.08f);
        mensaje = nombreMaquina + " delante de ti.";
        return componente;
    }

    private void CrearIsla()
    {
        GameObject isla = new GameObject("Isla de prueba");
        isla.SetActive(false); // que lea su sitio y su id ya puestos
        Vector3 pies = Jugador != null ? Jugador.transform.position : Camera.main.transform.position;
        Vector3 sitio = Delante(30f);
        sitio.y = pies.y - 1f;
        isla.transform.position = sitio;
        creados.Add(isla);
        Caja(isla.transform, Vector3.down * 0.5f, new Vector3(10f, 1f, 10f), new Color(0.45f, 0.75f, 0.4f), true);
        IslaEmergente emergente = isla.AddComponent<IslaEmergente>();
        emergente.id = "prueba " + System.Guid.NewGuid();
        emergente.condicion = IslaEmergente.Condicion.PiedrasEnAgujero;
        emergente.cantidad = int.MaxValue;
        isla.SetActive(true);
        emergente.SubirYa();
        mensaje = "Cierra el menú y mira al frente.";
    }

    // ---------------------------------------------------------------- Ayudas

    private MovimientoPersonaje jugador;
    private MovimientoPersonaje Jugador => jugador != null ? jugador : jugador = FindAnyObjectByType<MovimientoPersonaje>();

    private static Vector3 DireccionPlana()
    {
        Vector3 d = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
        return d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward;
    }

    private static Vector3 Delante(float metros) => Camera.main.transform.position + DireccionPlana() * metros;
    private static Quaternion MirandoAlJugador() => Quaternion.LookRotation(-DireccionPlana());

    private Vector3 Suelo(Vector3 punto)
    {
        if (Physics.Raycast(punto + Vector3.up * 2f, Vector3.down, out RaycastHit golpe, 12f, ~0, QueryTriggerInteraction.Ignore)) return golpe.point;
        if (Jugador != null) punto.y = Jugador.transform.position.y - 1f;
        return punto;
    }

    private void IrA(Component destino)
    {
        if (destino == null || Jugador == null) { mensaje = "Eso no está en la escena."; return; }
        IrA(destino.transform.position + Vector3.right * 4f + Vector3.up * 3f);
    }

    private void IrA(Vector3 punto)
    {
        if (Jugador == null) { mensaje = "No encuentro al jugador."; return; }
        CharacterController cuerpo = Jugador.GetComponent<CharacterController>();
        cuerpo.enabled = false; // encendido, deshace el cambio de posición
        Jugador.transform.position = punto;
        cuerpo.enabled = true;
        Cerrar();
    }

    private static GameObject Caja(Transform padre, Vector3 posicion, Vector3 tamano, Color color, bool solida)
    {
        GameObject caja = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (!solida) Destroy(caja.GetComponent<Collider>());
        caja.transform.SetParent(padre, false);
        caja.transform.localPosition = posicion;
        caja.transform.localScale = tamano;
        MaterialPropertyBlock bloque = new MaterialPropertyBlock();
        bloque.SetColor("_BaseColor", color);
        caja.GetComponent<Renderer>().SetPropertyBlock(bloque);
        return caja;
    }

    private static void Cartel(Transform padre, string texto, Vector3 posicion, float tamano)
    {
        TextMesh cartel = new GameObject("Cartel").AddComponent<TextMesh>();
        cartel.transform.SetParent(padre, false);
        cartel.transform.localPosition = posicion;
        cartel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // TextMesh se lee por detrás
        cartel.text = texto;
        cartel.fontSize = 48;
        cartel.characterSize = tamano * 0.6f;
        cartel.anchor = TextAnchor.MiddleCenter;
        cartel.color = Color.black;
        if (tamano > 0.05f) cartel.color = Color.white;
    }
}
#endif
