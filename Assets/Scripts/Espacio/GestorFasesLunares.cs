using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class GestorFasesLunares : MonoBehaviour
{
    [Serializable]
    public class FaseLunar
    {
        [Header("Fase")]
        public string nombreFase;

        [Tooltip("El objeto raíz de esta fase (el que contiene todo)")]
        public GameObject visualFase;

        public Transform puntoImpactoMisil;

        // --- NUEVO: Lista de objetos específicos a vibrar ---
        [Header("Vibración")]
        [Tooltip("Arrastra aquí SOLAMENTE las mallas/modelos 3D de esta luna que deben temblar, para no afectar a la raíz ni a las partículas.")]
        public Transform[] objetosVibracion;

        [Header("Forma del Cinturón")]
        public CinturonAsteroides.FormaAnillo formaCinturon = new CinturonAsteroides.FormaAnillo
        {
            cantidadAsteroides = 200,
            radioInterior = 40f,
            radioExterior = 60f,
            elevacionCinturon = 10f,
            grosorAltura = 5f,
            escalaHumo = new Vector3(100f, 100f, 100f)
        };

        [Header("Efectos Visuales")]
        public ParticleSystem[] particulasExplosion;

        [Header("Meteoritos")]
        public bool lluviaActiva = true;
        public float tiempoEntreSpawns = 2f;
        [Min(1)] public int cantidadPorOleada = 1;
        [Tooltip("Piedra que cae en esta fase (p. ej. 'Piedra nivel 2' tras agrietarse). Vacío = la del LluviaMeteoritos.")]
        public GameObject prefabPiedraFase;
    }

    [Header("Fases")]
    public FaseLunar[] fases;

    [Header("Meteoritos y Cinturón")]
    public LluviaMeteoritos lluviaMeteoritos;
    public CinturonAsteroides cinturonAsteroides;

    [Header("Sistema de Misil (Mortero)")]
    public GameObject prefabMisil;
    public Transform puntoLanzamientoMisil;
    public float velocidadMisil = 100f;
    public float alturaArcoMisil = 80f;
    public AnimationCurve curvaAceleracionMisil = AnimationCurve.Linear(0f, 2f, 1f, 0.5f);

    [Header("Efectos del Misil")]
    public GameObject prefabImpactoMisil;
    public AudioClip sonidoLanzamientoMisil;
    public AudioClip sonidoImpactoMisil;

    [Header("Vibración de Impacto en la Luna")]
    public float duracionVibracionLuna = 0.25f;
    public float magnitudVibracionLuna = 0.5f;

    [Header("Rotura de la luna (solo juego final)")]
    public RoturaLuna.Ajustes rotura = new RoturaLuna.Ajustes();

    [Header("Controles y Tiempos")]
    public KeyCode teclaAvanzarFase = KeyCode.K;
    public KeyCode teclaResetFase = KeyCode.R;
    public float retrasoCambioModelo = 0.25f;

    [Header("Alineación de la Luna")]
    public KeyCode teclaAlinearLuna = KeyCode.L;
    public Vector3 rotacionFijada = Vector3.zero;

    [Header("Estado actual")]
    [SerializeField] private int faseActual = 0;

    public int FaseActual => faseActual;
    public event Action<int> OnFaseCambiada;

    private bool enTransicion = false;
    private bool lunaAlineada = false;
    private AudioSource audioSource;

    /// <summary>Hay un misil volando o la luna está cambiando: todavía no admite otro.</summary>
    public bool EnTransicion => enTransicion;

    private void Awake()
    {
        if (JuegoFinal.Activo) RepartirFases(ProveedorEconomia.Actual.NivelesMax(EconomiaDemo.Ids.MisilGrande) + 1);
    }

    // Juego final: una fase por misil (7) aunque la escena tenga menos lunas modeladas. Los aspectos que hay se
    // reparten: con 3, el primer misil ya la rompe y el cuarto la vuelve a cambiar. Con 7 en la escena no hace nada.
    private void RepartirFases(int total)
    {
        if (fases == null || fases.Length < 2 || fases.Length >= total) return;

        FaseLunar[] aspectos = fases;
        FaseLunar conLluvia = Array.Find(aspectos, f => f.lluviaActiva) ?? aspectos[1];
        Transform impacto = null;
        fases = new FaseLunar[total];
        for (int i = 0; i < total; i++)
        {
            FaseLunar aspecto = aspectos[Mathf.CeilToInt(i * (aspectos.Length - 1) / (float)(total - 1))];
            if (aspecto.puntoImpactoMisil != null) impacto = aspecto.puntoImpactoMisil;
            // Tras el primer misil siempre llueve: cada fase suelta un tipo de piedra nuevo.
            FaseLunar lluvia = i > 0 && !aspecto.lluviaActiva ? conLluvia : aspecto;
            fases[i] = new FaseLunar
            {
                nombreFase = "Fase " + (i + 1),
                visualFase = aspecto.visualFase,
                puntoImpactoMisil = impacto,
                objetosVibracion = aspecto.objetosVibracion,
                formaCinturon = aspecto.formaCinturon,
                particulasExplosion = aspecto.particulasExplosion,
                lluviaActiva = i > 0 || aspecto.lluviaActiva,
                tiempoEntreSpawns = lluvia.tiempoEntreSpawns,
                cantidadPorOleada = lluvia.cantidadPorOleada,
                prefabPiedraFase = aspecto.prefabPiedraFase
            };
        }
    }

    private void Start()
    {
        audioSource = GetComponent<AudioSource>();

        if (fases != null)
        {
            foreach (FaseLunar fase in fases)
            {
                if (fase.particulasExplosion != null)
                {
                    foreach (ParticleSystem ps in fase.particulasExplosion)
                    {
                        if (ps != null) ps.gameObject.SetActive(false);
                    }
                }
            }

            if (cinturonAsteroides != null && fases.Length > 0)
            {
                cinturonAsteroides.AplicarFormaInmediata(fases[0].formaCinturon);
            }
        }

        AplicarFaseActual();
    }

    // Teclas de depuración (K avanzar, R resetear, L alinear): solo en el Editor y en Development Build.
    // Los campos de las teclas siguen fuera del #if para no cambiar la serialización entre builds.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (Input.GetKeyDown(teclaAvanzarFase) && !enTransicion)
        {
            if (fases != null && faseActual < fases.Length - 1)
            {
                StartCoroutine(RutinaLanzarMisilMortero());
            }
            else
            {
                LogJuego.Info("La Luna ya está en su fase máxima.");
            }
        }

        if (Input.GetKeyDown(teclaAlinearLuna) && !enTransicion && !lunaAlineada)
        {
            AlinearLuna();
        }

        // En modo construcción la tecla se usa para girar estructuras (por defecto ambas son la R).
        bool construyendo = SistemaConstruccion.Instancia != null && SistemaConstruccion.Instancia.modoConstruccion;
        // En el juego final la R es del portal (cambia por dónde salen las piedras).
        if (Input.GetKeyDown(teclaResetFase) && !enTransicion && !construyendo && !JuegoFinal.Activo)
        {
            ResetearFase();
        }
    }
#endif

    private void ResetearFase()
    {
        if (fases == null || fases.Length == 0) return;

        faseActual = 0;
        lunaAlineada = false;

        if (cinturonAsteroides != null)
        {
            cinturonAsteroides.rotacionPausada = false;
            cinturonAsteroides.AplicarFormaInmediata(fases[0].formaCinturon);
        }

        AplicarFaseActual();

        LogJuego.Info("Simulación reseteada. Volviendo a la fase: " + fases[faseActual].nombreFase);
        OnFaseCambiada?.Invoke(faseActual);
    }

    private void AlinearLuna()
    {
        lunaAlineada = true;
        if (fases[faseActual].visualFase != null)
        {
            fases[faseActual].visualFase.transform.rotation = Quaternion.Euler(rotacionFijada);
        }
        if (cinturonAsteroides != null)
        {
            cinturonAsteroides.rotacionPausada = true;
        }
    }

    private IEnumerator RutinaLanzarMisilMortero()
    {
        enTransicion = true;

        if (prefabMisil != null && puntoLanzamientoMisil != null && fases[faseActual].puntoImpactoMisil != null)
        {
            if (sonidoLanzamientoMisil != null && audioSource != null)
            {
                audioSource.PlayOneShot(sonidoLanzamientoMisil);
            }

            Vector3 origen = puntoLanzamientoMisil.position;
            Vector3 destino = fases[faseActual].puntoImpactoMisil.position;

            Vector3 puntoControl = origen + (destino - origen) / 2f + (Vector3.up * alturaArcoMisil);
            float distanciaTotal = Vector3.Distance(origen, destino);

            GameObject misil = Instantiate(prefabMisil, origen, Quaternion.identity);
            float t = 0f;

            while (misil != null && t < 1f)
            {
                float multiplicadorVelocidad = curvaAceleracionMisil.Evaluate(t);
                float velocidadFotograma = velocidadMisil * multiplicadorVelocidad;

                t += (velocidadFotograma / distanciaTotal) * Time.deltaTime;
                if (t > 1f) t = 1f;

                float u = 1f - t;
                Vector3 siguientePosicion = (u * u * origen) + (2f * u * t * puntoControl) + (t * t * destino);

                Vector3 direccionMovimiento = (siguientePosicion - misil.transform.position).normalized;
                if (direccionMovimiento != Vector3.zero)
                {
                    misil.transform.rotation = Quaternion.LookRotation(direccionMovimiento);
                }

                misil.transform.position = siguientePosicion;
                yield return null;
            }

            if (misil != null) Destroy(misil);

            // Juego final: silencio antes del estallido; el destello, la onda y el temblor los pone RoturaLuna.
            if (JuegoFinal.Activo)
            {
                RoturaLuna efecto = RoturaLuna.Crear(destino, rotura);
                yield return new WaitUntil(() => efecto == null || efecto.Estallando);
            }

            if (prefabImpactoMisil != null)
            {
                GameObject impacto = Instantiate(prefabImpactoMisil, destino, Quaternion.identity);
                Destroy(impacto, 8f);
            }

            if (sonidoImpactoMisil != null && audioSource != null)
            {
                audioSource.PlayOneShot(sonidoImpactoMisil);
            }
        }

        // --- SOLUCIÓN ACTUALIZADA: Guardamos las posiciones originales de TODOS los objetos a vibrar ---
        Transform[] objetosAVibrar = fases[faseActual].objetosVibracion;
        Vector3[] posicionesGuardadas = new Vector3[0];
        Quaternion[] rotacionesGuardadas = new Quaternion[0];
        Coroutine corrutinaVibracion = null;

        if (objetosAVibrar != null && objetosAVibrar.Length > 0)
        {
            posicionesGuardadas = new Vector3[objetosAVibrar.Length];
            rotacionesGuardadas = new Quaternion[objetosAVibrar.Length];

            for (int i = 0; i < objetosAVibrar.Length; i++)
            {
                if (objetosAVibrar[i] != null)
                {
                    posicionesGuardadas[i] = objetosAVibrar[i].localPosition;
                    rotacionesGuardadas[i] = objetosAVibrar[i].localRotation;
                }
            }

            corrutinaVibracion = StartCoroutine(RutinaVibrarObjetos(objetosAVibrar, posicionesGuardadas, rotacionesGuardadas, duracionVibracionLuna, magnitudVibracionLuna));
        }

        yield return StartCoroutine(RutinaAvanzarFase(corrutinaVibracion, objetosAVibrar, posicionesGuardadas, rotacionesGuardadas));
    }

    // --- NUEVO: Corrutina que hace vibrar listas de objetos al unísono ---
    private IEnumerator RutinaVibrarObjetos(Transform[] objetos, Vector3[] posOriginales, Quaternion[] rotOriginales, float duracion, float magnitud)
    {
        float tiempoTranscurrido = 0f;

        while (tiempoTranscurrido < duracion)
        {
            // Calculamos un solo desfase (offset) global para este fotograma
            // Así todos los objetos se mueven en la misma dirección sin separarse
            float x = UnityEngine.Random.Range(-1f, 1f) * magnitud;
            float y = UnityEngine.Random.Range(-1f, 1f) * magnitud;
            float z = UnityEngine.Random.Range(-1f, 1f) * magnitud;

            float rotMag = magnitud * 4f;
            float rX = UnityEngine.Random.Range(-1f, 1f) * rotMag;
            float rY = UnityEngine.Random.Range(-1f, 1f) * rotMag;
            float rZ = UnityEngine.Random.Range(-1f, 1f) * rotMag;

            Vector3 posOffset = new Vector3(x, y, z);
            Quaternion rotOffset = Quaternion.Euler(rX, rY, rZ);

            // Aplicamos el desfase a todos los objetos
            for (int i = 0; i < objetos.Length; i++)
            {
                if (objetos[i] != null)
                {
                    objetos[i].localPosition = posOriginales[i] + posOffset;
                    objetos[i].localRotation = rotOriginales[i] * rotOffset;
                }
            }

            tiempoTranscurrido += Time.deltaTime;
            yield return null;
        }

        // Restauramos al final si la rutina termina de forma natural
        for (int i = 0; i < objetos.Length; i++)
        {
            if (objetos[i] != null)
            {
                objetos[i].localPosition = posOriginales[i];
                objetos[i].localRotation = rotOriginales[i];
            }
        }
    }

    // --- ACTUALIZADO ---
    private IEnumerator RutinaAvanzarFase(Coroutine vibracion, Transform[] objetosVibrando, Vector3[] posicionesOriginales, Quaternion[] rotacionesOriginales)
    {
        int proximaFase = faseActual + 1;

        if (fases[faseActual].particulasExplosion != null)
        {
            foreach (ParticleSystem psOriginal in fases[faseActual].particulasExplosion)
            {
                if (psOriginal != null)
                {
                    ParticleSystem psClon = Instantiate(psOriginal, psOriginal.transform.position, psOriginal.transform.rotation);
                    psClon.transform.SetParent(null);
                    psClon.gameObject.SetActive(true);
                    psClon.Play(true);
                    Destroy(psClon.gameObject, 10f);
                }
            }
        }

        if (cinturonAsteroides != null)
        {
            cinturonAsteroides.CambiarForma(fases[proximaFase].formaCinturon);
            cinturonAsteroides.ExplotarCinturon();
        }

        yield return new WaitForSeconds(retrasoCambioModelo);

        // --- SEGURIDAD: Paramos la vibración y restauramos todos los objetos que temblaban ---
        if (vibracion != null) StopCoroutine(vibracion);

        if (objetosVibrando != null)
        {
            for (int i = 0; i < objetosVibrando.Length; i++)
            {
                if (objetosVibrando[i] != null)
                {
                    objetosVibrando[i].localPosition = posicionesOriginales[i];
                    objetosVibrando[i].localRotation = rotacionesOriginales[i];
                }
            }
        }

        // Como visualFase (la raíz) ya no tiembla, leer su rotación es 100% seguro y limpio
        Quaternion rotacionLimpia = Quaternion.identity;
        if (fases[faseActual].visualFase != null)
        {
            rotacionLimpia = fases[faseActual].visualFase.transform.rotation;
        }

        faseActual = proximaFase;

        if (fases[faseActual].visualFase != null)
        {
            fases[faseActual].visualFase.transform.rotation = rotacionLimpia;
        }

        AplicarFaseActual();

        lunaAlineada = false;
        if (cinturonAsteroides != null)
        {
            cinturonAsteroides.rotacionPausada = false;
        }

        LogJuego.Info("Luna avanzada a: " + fases[faseActual].nombreFase);
        OnFaseCambiada?.Invoke(faseActual);

        enTransicion = false;
    }

    private void AplicarFaseActual()
    {
        if (fases == null || fases.Length == 0 || faseActual < 0 || faseActual >= fases.Length) return;

        // Varias fases pueden compartir el mismo modelo de luna: se apagan los que no son el de ahora.
        GameObject visualActual = fases[faseActual].visualFase;
        for (int i = 0; i < fases.Length; i++)
        {
            GameObject visual = fases[i].visualFase;
            if (visual != null && visual != visualActual) visual.SetActive(false);
        }
        if (visualActual != null)
        {
            visualActual.SetActive(true);
            if (cinturonAsteroides != null) cinturonAsteroides.objetivoOrbita = visualActual.transform;
        }

        if (lluviaMeteoritos != null)
        {
            FaseLunar fase = fases[faseActual];
            lluviaMeteoritos.ConfigurarLluvia(fase.tiempoEntreSpawns, fase.cantidadPorOleada, fase.prefabPiedraFase);
            lluviaMeteoritos.ActivarLluvia(fase.lluviaActiva);
        }
    }

    [Header("Reacción al Arma Lunar (sin cambiar de fase)")]
    [Tooltip("Sonido raro de la luna. Vacío = el sonido de impacto del misil.")]
    public AudioClip sonidoReaccionLuna;
    public float duracionReaccionLuna = 1.5f;
    public float magnitudReaccionLuna = 0.25f;
    public bool particulasEnReaccion = true;

    /// <summary>La luna se resiente (temblor, grieta de partículas y sonido) sin avanzar de fase.</summary>
    public void ReaccionarSinAvanzar()
    {
        if (enTransicion || fases == null || fases.Length == 0) return;

        FaseLunar fase = fases[faseActual];

        AudioClip clip = sonidoReaccionLuna != null ? sonidoReaccionLuna : sonidoImpactoMisil;
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip);

        if (particulasEnReaccion && fase.particulasExplosion != null)
            foreach (ParticleSystem ps in fase.particulasExplosion)
                if (ps != null) ps.Play();

        Transform[] objetos = fase.objetosVibracion;
        if (objetos == null || objetos.Length == 0) return;

        Vector3[] posiciones = new Vector3[objetos.Length];
        Quaternion[] rotaciones = new Quaternion[objetos.Length];
        for (int i = 0; i < objetos.Length; i++)
        {
            if (objetos[i] == null) continue;
            posiciones[i] = objetos[i].localPosition;
            rotaciones[i] = objetos[i].localRotation;
        }
        StartCoroutine(RutinaVibrarObjetos(objetos, posiciones, rotaciones, duracionReaccionLuna, magnitudReaccionLuna));
    }

    /// <summary>
    /// Guardado (F9): pone la luna directamente en la fase indicada, sin misil ni animación.
    /// </summary>
    public void RestaurarFase(int fase)
    {
        if (fases == null || fases.Length == 0) return;

        StopAllCoroutines();
        enTransicion = false;
        lunaAlineada = false;
        faseActual = Mathf.Clamp(fase, 0, fases.Length - 1);

        if (cinturonAsteroides != null)
        {
            cinturonAsteroides.rotacionPausada = false;
            cinturonAsteroides.AplicarFormaInmediata(fases[faseActual].formaCinturon);
        }

        AplicarFaseActual();
        OnFaseCambiada?.Invoke(faseActual);
    }

    public void DispararMisilDesdeCargador()
    {
        if (!enTransicion && fases != null && faseActual < fases.Length - 1)
        {
            StartCoroutine(RutinaLanzarMisilMortero());
        }
    }
}