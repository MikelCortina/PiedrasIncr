using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Gizmos de depuración y cadena con la procesadora.
// Parte de BotRecolector (partial class): mismo componente, solo repartido en archivos por tema.
public partial class BotRecolector
{
    // =====================================================
    // GIZMOS
    // =====================================================

    private void OnDrawGizmosSelected()
    {
        // =================================================
        // PREVISUALIZACIÓN PERMANENTE DEL LANZAMIENTO
        // =================================================
        //
        // Amarillo = trayectoria hasta la boca.
        // Rojo     = caída visual dentro del agujero.
        // Verde    = inicio.
        // Blanco   = centro de la boca.
        // =================================================

        if (mostrarDebugTrazadaLanzamiento &&
            puntoAgarre != null &&
            puntoEntradaAgujero != null)
        {
            Vector3 inicioDebug =
                puntoAgarre.position;


            Vector3 bocaDebug =
                puntoEntradaAgujero.position;


            Vector3 interiorDebug =
                bocaDebug +
                Vector3.down *
                Mathf.Max(
                    0f,
                    profundidadVisualAgujero
                );


            float alturaDebug =
                Mathf.Min(
                    Mathf.Max(
                        0f,
                        alturaArcoLanzamiento
                    ),
                    Mathf.Max(
                        0f,
                        alturaMaximaArcoEntrega
                    )
                );


            int segmentos =
                Mathf.Max(
                    4,
                    segmentosDebugTrazadaLanzamiento
                );


            Vector3 anterior =
                inicioDebug;


            Gizmos.color =
                Color.yellow;


            for (int i = 1;
                 i <= segmentos;
                 i++)
            {
                float t =
                    i /
                    (float)segmentos;


                Vector3 posicion =
                    Vector3.Lerp(
                        inicioDebug,
                        bocaDebug,
                        t
                    );


                posicion.y +=
                    Mathf.Sin(
                        t * Mathf.PI
                    )
                    *
                    alturaDebug;


                Gizmos.DrawLine(
                    anterior,
                    posicion
                );


                anterior =
                    posicion;
            }


            Gizmos.color =
                Color.red;


            Gizmos.DrawLine(
                bocaDebug,
                interiorDebug
            );


            Gizmos.color =
                Color.green;


            Gizmos.DrawWireSphere(
                inicioDebug,
                0.08f
            );


            Gizmos.color =
                Color.white;


            Gizmos.DrawWireSphere(
                bocaDebug,
                0.10f
            );


            Gizmos.color =
                Color.red;


            Gizmos.DrawWireSphere(
                interiorDebug,
                0.08f
            );
        }


        if (piedraObjetivo != null)
        {
            Gizmos.color =
                Color.cyan;


            Gizmos.DrawLine(
                transform.position,
                piedraObjetivo.position
            );


            Gizmos.DrawWireSphere(
                piedraObjetivo.position,
                0.4f
            );
        }


        if (puntoLlegadaReservado != null)
        {
            Gizmos.color =
                Color.green;


            Gizmos.DrawWireSphere(
                puntoLlegadaReservado.position,
                0.5f
            );
        }


        if (puntoEsperaReservado != null)
        {
            Gizmos.color =
                Color.magenta;


            Gizmos.DrawWireSphere(
                puntoEsperaReservado.position,
                0.5f
            );
        }
    }
    // La procesadora cuenta solo si existe, está activa en escena y desbloqueada.
    // En la demo (Desgastadora desactivada) siempre es false.
    private bool ProcesadoraDisponible()
    {
        return maquinaErosion != null &&
               maquinaErosion.isActiveAndEnabled &&
               maquinaErosion.ProcesadoraDesbloqueada;
    }

    // El agujero solo se traga piedras al 100 % (AgujeroSimple.soloPiedrasAl100): las demás las escupe.
    private bool PiedraListaParaAgujero(
        Rigidbody piedra)
    {
        if (piedra == null)
            return false;

        if (agujeroDestino != null &&
            !agujeroDestino.soloPiedrasAl100)
            return true;

        DesgastePiedra estado =
            piedra.GetComponentInParent<DesgastePiedra>();

        return estado != null &&
               estado.EsEsferaPerfecta;
    }

    private ConfiguracionBot.DestinoTrabajo
    CalcularDestinoPiedra(
        Rigidbody piedra)
    {
        if (configuracionBot == null)
        {
            return ConfiguracionBot
                .DestinoTrabajo
                .Agujero;
        }


        // =====================================================
        // FORZADO AL AGUJERO
        // =====================================================

        if (configuracionBot.destinoTrabajo ==
            ConfiguracionBot.DestinoTrabajo.Agujero)
        {
            return ConfiguracionBot
                .DestinoTrabajo
                .Agujero;
        }


        // =====================================================
        // ZONA PIEDRAS: almacenar sin procesar y sin consumir.
        // =====================================================
        if (configuracionBot.destinoTrabajo ==
            ConfiguracionBot.DestinoTrabajo.ZonaPiedras)
        {
            return ConfiguracionBot.DestinoTrabajo.ZonaPiedras;
        }

        // =====================================================
        // FORZADO A PROCESADORA
        // =====================================================

        if (configuracionBot.destinoTrabajo ==
            ConfiguracionBot.DestinoTrabajo.Procesadora)
        {
            return ProcesadoraDisponible()
                ? ConfiguracionBot.DestinoTrabajo.Procesadora
                : ConfiguracionBot.DestinoTrabajo.Agujero;
        }


        // =====================================================
        // AUTOMÁTICO
        // =====================================================

        float pureza =
            ObtenerPurezaPiedra(
                piedra
            );


        // Ya es suficientemente buena (y el agujero solo acepta piedras al 100 %).
        if (pureza >=
            configuracionBot.purezaDirectaAgujero &&
            PiedraListaParaAgujero(piedra))
        {
            return ConfiguracionBot
                .DestinoTrabajo
                .Agujero;
        }


        // Todavía merece procesarse.
        if (ProcesadoraDisponible() &&
            maquinaErosion
                .PuedeAceptarPiedra(
                    piedra))
        {
            return ConfiguracionBot
                .DestinoTrabajo
                .Procesadora;
        }


        // Si la procesadora no está disponible
        // o no acepta esa piedra, usamos el agujero.
        return ConfiguracionBot
            .DestinoTrabajo
            .Agujero;
    }

    private void ComportamientoLlevarProcesadora()
    {
        if (piedraObjetivo == null)
        {
            CancelarObjetivo();
            return;
        }


        // =====================================================
        // COMPROBAR PROCESADORA
        // =====================================================

        if (maquinaErosion == null)
        {
            DetenerAgente();

            Debug.LogError(
                name +
                ": MaquinaErosion no está asignada."
            );

            return;
        }


        if (!maquinaErosion.ProcesadoraDesbloqueada)
        {
            DetenerAgente();

            Debug.LogError(
                name +
                ": la procesadora está bloqueada."
            );

            return;
        }


        if (maquinaErosion.puntoEntregaBot == null)
        {
            DetenerAgente();

            Debug.LogError(
                name +
                ": PuntoEntregaBot no está asignado."
            );

            return;
        }


        if (maquinaErosion.puntoEntrada == null)
        {
            DetenerAgente();

            Debug.LogError(
                name +
                ": PuntoEntrada de la procesadora no está asignado."
            );

            return;
        }


        if (agente == null ||
            !agente.isOnNavMesh)
        {
            return;
        }


        // =====================================================
        // PUNTO NAVMESH DE ENTREGA
        // =====================================================

        if (!NavMesh.SamplePosition(
                maquinaErosion.puntoEntregaBot.position,
                out NavMeshHit hit,
                3f,
                NavMesh.AllAreas))
        {
            DetenerAgente();

            Debug.LogError(
                name +
                ": no hay NavMesh cerca del PuntoEntregaBot."
            );

            return;
        }


        NavMeshPath caminoProcesadora =
            new NavMeshPath();


        bool rutaCompletaProcesadora =
            agente.CalculatePath(
                hit.position,
                caminoProcesadora
            ) &&
            caminoProcesadora.status ==
                NavMeshPathStatus.PathComplete;


        if (!rutaCompletaProcesadora)
        {
            IntentarIniciarDescensoAutomatico();

            return;
        }


        agente.isStopped = false;

        agente.SetDestination(
            hit.position
        );


        float distancia =
            Vector3.Distance(
                transform.position,
                hit.position
            );


        if (distancia >
            distanciaEntregaProcesadora)
        {
            return;
        }


        // =====================================================
        // HA LLEGADO A LA PROCESADORA
        // =====================================================

        DetenerAgente();


        estadoActual =
            EstadoBot.EntregandoPiedra;


        ResetearAntiAtasco();


        StartCoroutine(
            LanzarPiedraAProcesadora()
        );
    }


    private IEnumerator LanzarPiedraAProcesadora()
    {
        if (piedraObjetivo == null ||
            maquinaErosion == null ||
            maquinaErosion.puntoEntrada == null)
        {
            CancelarObjetivo();
            yield break;
        }


        Rigidbody piedraEntregada =
            piedraObjetivo;


        // =====================================================
        // SOLTAR DEL BOT
        // =====================================================

        SoltarPiedraDelAgarre(piedraEntregada);


        piedraEntregada.isKinematic =
            true;


        Collider[] colliders =
            piedraEntregada
                .GetComponentsInChildren<Collider>();


        foreach (Collider col in colliders)
        {
            if (col != null)
            {
                col.enabled =
                    false;
            }
        }


        // =====================================================
        // INICIO Y DESTINO DEL LANZAMIENTO
        // =====================================================

        Vector3 inicio =
            piedraEntregada.position;


        Vector3 final =
            maquinaErosion
                .puntoEntrada
                .position;


        float tiempo =
            0f;


        // =====================================================
        // LANZAMIENTO VISUAL
        // =====================================================

        while (tiempo <
               duracionLanzamiento)
        {
            if (enInteraccion ||
                pausaForzada)
            {
                yield return null;

                continue;
            }


            if (piedraEntregada == null)
            {
                yield break;
            }


            tiempo +=
                Time.deltaTime;


            float t =
                Mathf.Clamp01(
                    tiempo /
                    Mathf.Max(
                        0.01f,
                        duracionLanzamiento
                    )
                );


            Vector3 posicion =
                Vector3.Lerp(
                    inicio,
                    final,
                    t
                );


            // =================================================
            // ARCO
            // =================================================

            posicion.y +=
                Mathf.Sin(
                    t * Mathf.PI
                )
                *
                alturaArcoLanzamiento;


            piedraEntregada.position =
                posicion;


            // =================================================
            // GIRO
            // =================================================

            piedraEntregada.transform.Rotate(
                Vector3.one *
                velocidadGiroLanzamiento *
                Time.deltaTime,
                Space.World
            );


            yield return null;
        }


        // =====================================================
        // LLEGADA EXACTA A LA ENTRADA
        // =====================================================

        if (piedraEntregada == null)
        {
            yield break;
        }


        piedraEntregada.position =
            final;


        // =====================================================
        // ENTREGAR A LA PROCESADORA
        // =====================================================

        bool aceptada =
            maquinaErosion
                .RecibirPiedraBot(
                    piedraEntregada,
                    this
                );


        // =====================================================
        // SI LA RECHAZA
        // =====================================================

        if (!aceptada)
        {
            Debug.LogWarning(
                name +
                ": la procesadora rechazó la piedra."
            );


            // Volver a cogerla.
            ColgarPiedraDelAgarre(piedraEntregada);


            piedraEntregada.transform.localPosition =
                Vector3.zero;


            piedraEntregada.transform.localRotation =
                Quaternion.identity;


            piedraObjetivo =
                piedraEntregada;


            estadoActual =
                EstadoBot.LlevandoPiedra;


            yield break;
        }


        // =====================================================
        // ESTADÍSTICA - PROCESADA CORRECTAMENTE
        // =====================================================

        if (estadisticasBot != null)
        {
            estadisticasBot
                .RegistrarPiedraProcesada();
        }


        // =====================================================
        // ENTREGA CORRECTA
        // =====================================================

        // La piedra ya pertenece temporalmente a la máquina.
        // El Bot recuerda exactamente cuál es para recuperarla
        // cuando MaquinaErosion notifique su salida.
        piedraObjetivo =
            null;


        piedraEsperadaProcesadora =
            piedraEntregada;


        temporizadorEsperaProcesadora =
            tiempoMaximoEsperaProcesadora;


        temporizadorRetardoProcesada =
            0f;


        if (gestorPiedras != null)
        {
            gestorPiedras.LiberarReserva(
                piedraEntregada,
                this
            );
        }


        // =====================================================
        // IR AL PUNTO DE ESPERA DE LA SALIDA
        // =====================================================

        estadoActual =
            EstadoBot.YendoAEsperaSalidaProcesadora;


        ResetearAntiAtasco();


        if (debugBusqueda)
        {
            LogJuego.Info(
                name +
                ": piedra aceptada por la procesadora. " +
                "Esperando su salida."
            );
        }
    }

    // =====================================================
    // CADENA: ESPERAR SALIDA DE PROCESADORA
    // =====================================================

    private bool EstaEnCadenaProcesadora()
    {
        return estadoActual ==
                   EstadoBot.YendoAEsperaSalidaProcesadora ||
               estadoActual ==
                   EstadoBot.EsperandoSalidaProcesadora ||
               estadoActual ==
                   EstadoBot.YendoAPiedraProcesada;
    }


    private bool ConsumirTiempoEsperaProcesadora()
    {
        temporizadorEsperaProcesadora -=
            Time.deltaTime;


        if (temporizadorEsperaProcesadora > 0f)
            return true;


        AbandonarCadenaProcesadora(
            "tiempo máximo de espera superado"
        );


        return false;
    }


    private void ComportamientoIrAEsperaSalidaProcesadora()
    {
        if (piedraEsperadaProcesadora == null)
        {
            AbandonarCadenaProcesadora(
                "se perdió la referencia de la piedra"
            );

            return;
        }


        if (!ConsumirTiempoEsperaProcesadora())
            return;


        if (maquinaErosion == null)
        {
            AbandonarCadenaProcesadora(
                "no existe MaquinaErosion"
            );

            return;
        }


        Transform puntoEspera =
            maquinaErosion.puntoEsperaSalidaBot != null
            ? maquinaErosion.puntoEsperaSalidaBot
            : maquinaErosion.puntoEntregaBot;


        if (puntoEspera == null)
        {
            // No rompemos el trabajo si falta el punto:
            // esperamos quietos en la posición actual.
            DetenerAgente();

            estadoActual =
                EstadoBot.EsperandoSalidaProcesadora;

            return;
        }


        if (agente == null ||
            !agente.isOnNavMesh)
        {
            return;
        }


        if (!NavMesh.SamplePosition(
                puntoEspera.position,
                out NavMeshHit hit,
                3f,
                NavMesh.AllAreas))
        {
            DetenerAgente();

            return;
        }


        agente.isStopped =
            false;


        agente.SetDestination(
            hit.position
        );


        float distancia =
            Vector3.Distance(
                transform.position,
                hit.position
            );


        if (distancia <=
            distanciaLlegadaEsperaProcesadora)
        {
            DetenerAgente();

            estadoActual =
                EstadoBot.EsperandoSalidaProcesadora;


            ResetearAntiAtasco();
        }
    }


    private void ComportamientoEsperarSalidaProcesadora()
    {
        DetenerAgente();


        if (piedraEsperadaProcesadora == null)
        {
            AbandonarCadenaProcesadora(
                "se perdió la referencia de la piedra"
            );

            return;
        }


        ConsumirTiempoEsperaProcesadora();
    }


    // MaquinaErosion llama a este método exactamente cuando
    // la MISMA piedra que entregó este Bot termina de salir.
    public void NotificarPiedraProcesadaLista(
        Rigidbody piedra)
    {
        if (piedra == null)
            return;


        if (piedraEsperadaProcesadora == null ||
            piedra != piedraEsperadaProcesadora)
        {
            return;
        }


        if (gestorPiedras == null)
        {
            gestorPiedras =
                GestorPiedras.Instancia;
        }


        // La máquina vuelve a registrar la piedra justo antes
        // de llamar aquí. La reservamos inmediatamente para
        // que ningún otro Bot pueda robársela.
        if (gestorPiedras != null)
        {
            if (!gestorPiedras.IntentarReservarPiedra(
                    piedra,
                    this))
            {
                AbandonarCadenaProcesadora(
                    "no se pudo reservar la piedra procesada"
                );

                return;
            }
        }


        piedraObjetivo =
            piedra;


        destinoPiedraActual =
            ConfiguracionBot
                .DestinoTrabajo
                .Agujero;


        temporizadorRetardoProcesada =
            retardoRecogidaProcesada;


        // Damos un tiempo nuevo para que pueda caer,
        // estabilizarse y ser recogida.
        temporizadorEsperaProcesadora =
            tiempoMaximoEsperaProcesadora;


        estadoActual =
            EstadoBot.YendoAPiedraProcesada;


        ResetearAntiAtasco();


        if (debugBusqueda)
        {
            LogJuego.Info(
                name +
                ": su piedra ha salido de la procesadora. " +
                "Va a recogerla y llevarla al agujero."
            );
        }
    }


    private void ComportamientoIrAPiedraProcesada()
    {
        if (piedraObjetivo == null)
        {
            AbandonarCadenaProcesadora(
                "la piedra procesada dejó de existir"
            );

            return;
        }


        if (!ConsumirTiempoEsperaProcesadora())
            return;


        // Dejamos un instante para que la expulsión física
        // empiece a asentarse.
        if (temporizadorRetardoProcesada > 0f)
        {
            temporizadorRetardoProcesada -=
                Time.deltaTime;


            DetenerAgente();

            return;
        }


        if (agente == null ||
            !agente.isOnNavMesh)
        {
            return;
        }


        if (!NavMesh.SamplePosition(
                piedraObjetivo.position,
                out NavMeshHit hit,
                radioNavMeshPiedraProcesada,
                NavMesh.AllAreas))
        {
            // La piedra puede seguir en el aire.
            // No la damos por inaccesible todavía.
            DetenerAgente();

            return;
        }


        NavMeshPath camino =
            new NavMeshPath();


        if (!agente.CalculatePath(
                hit.position,
                camino) ||
            camino.status !=
                NavMeshPathStatus.PathComplete)
        {
            DetenerAgente();

            return;
        }


        agente.isStopped =
            false;


        agente.SetDestination(
            hit.position
        );


        float distancia =
            Vector3.Distance(
                transform.position,
                hit.position
            );


        if (distancia >
            distanciaRecogida)
        {
            return;
        }


        // No intentamos agarrarla si todavía sale disparada
        // a demasiada velocidad.
        if (!piedraObjetivo.isKinematic &&
            piedraObjetivo.linearVelocity.magnitude >
                velocidadMaximaRecogerProcesada)
        {
            return;
        }


        RecogerPiedraProcesada();
    }


    private void RecogerPiedraProcesada()
    {
        if (piedraObjetivo == null ||
            puntoAgarre == null)
        {
            AbandonarCadenaProcesadora(
                "no se puede recoger la piedra procesada"
            );

            return;
        }


        DetenerAgente();


        if (!piedraObjetivo.isKinematic)
        {
            piedraObjetivo.linearVelocity =
                Vector3.zero;


            piedraObjetivo.angularVelocity =
                Vector3.zero;
        }


        DeformacionPiedra deformacion =
            piedraObjetivo.GetComponent<
                DeformacionPiedra
            >();


        if (deformacion == null)
        {
            deformacion =
                piedraObjetivo.GetComponentInParent<
                    DeformacionPiedra
                >();
        }


        if (deformacion != null)
        {
            deformacion.enabled =
                false;
        }


        piedraObjetivo.isKinematic =
            true;


        Collider[] colliders =
            piedraObjetivo
                .GetComponentsInChildren<Collider>();


        foreach (Collider col in colliders)
        {
            if (col != null)
            {
                col.enabled =
                    false;
            }
        }


        ColgarPiedraDelAgarre(piedraObjetivo);


        piedraObjetivo.transform.localPosition =
            Vector3.zero;


        piedraObjetivo.transform.localRotation =
            Quaternion.identity;


        // Ya la hemos recuperado. A partir de aquí se trata
        // como una piedra normal transportada, pero el destino
        // queda FORZADO al agujero para no reprocesarla.
        piedraEsperadaProcesadora =
            null;


        temporizadorEsperaProcesadora =
            0f;


        temporizadorRetardoProcesada =
            0f;


        destinoPiedraActual =
            ConfiguracionBot
                .DestinoTrabajo
                .Agujero;


        estadoActual =
            EstadoBot.LlevandoPiedra;


        ResetearAntiAtasco();
    }


    private void AbandonarCadenaProcesadora(
        string motivo)
    {
        Rigidbody piedraLiberar =
            piedraObjetivo;


        if (piedraLiberar != null &&
            gestorPiedras != null)
        {
            gestorPiedras.LiberarReserva(
                piedraLiberar,
                this
            );
        }


        piedraObjetivo =
            null;


        piedraEsperadaProcesadora =
            null;


        temporizadorEsperaProcesadora =
            0f;


        temporizadorRetardoProcesada =
            0f;


        DetenerAgente();


        if (parkingForzado)
        {
            EntrarEnEspera();
        }
        else
        {
            estadoActual =
                EstadoBot.Buscando;


            temporizadorBusqueda =
                0f;
        }


        ResetearAntiAtasco();


        if (debugBusqueda)
        {
            Debug.LogWarning(
                name +
                ": abandona la espera de procesadora: " +
                motivo
            );
        }
    }


    public void EstablecerVelocidadBase(float nuevaVelocidad)
    {
        float valor = Mathf.Clamp(nuevaVelocidad, 0.1f, 5f);

        if (agente == null)
            agente = GetComponent<NavMeshAgent>();

        if (configuracionBot == null)
            configuracionBot = GetComponent<ConfiguracionBot>();

        if (configuracionBot != null)
            configuracionBot.velocidadMovimiento = valor;

        velocidadBaseAgente = valor;

        if (agente != null)
        {
            float factor = usarGiroProgresivo
                ? Mathf.Clamp(factorVelocidadGiroActual, 0.05f, 1f)
                : 1f;


            agente.speed = valor * factor;

        }
    }


    public bool SoltarPiedraPorPatada(Vector3 direccionGolpe)
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            estadoActual != EstadoBot.LlevandoPiedra ||
            enInteraccion ||
            pausaForzada ||
            parkingForzado ||
            agente == null ||
            !agente.enabled ||
            !agente.isOnNavMesh ||
            piedraObjetivo == null ||
            puntoAgarre == null ||
            piedraObjetivo.transform.parent != puntoAgarre ||
            !piedraObjetivo.isKinematic)
        {
            return false;
        }

        Rigidbody piedraSoltada = piedraObjetivo;

        Vector3 direccionHorizontal =
            Vector3.ProjectOnPlane(direccionGolpe, Vector3.up);

        if (direccionHorizontal.sqrMagnitude < 0.0001f)
            direccionHorizontal =
                Vector3.ProjectOnPlane(transform.forward, Vector3.up);

        if (direccionHorizontal.sqrMagnitude < 0.0001f)
            direccionHorizontal = Vector3.forward;

        direccionHorizontal.Normalize();

        if (gestorPiedras == null)
            gestorPiedras = GestorPiedras.Instancia;

        CancelarObjetivo();

        if (piedraSoltada == null ||
            piedraSoltada.isKinematic ||
            piedraSoltada.transform.parent != null)
        {
            return false;
        }

        piedraSoltada.useGravity = true;
        piedraSoltada.WakeUp();

        Vector3 impulso =
            direccionHorizontal *
            Mathf.Max(0f, impulsoHorizontalDesprendimiento) +
            Vector3.up *
            Mathf.Max(0f, impulsoVerticalDesprendimiento);

        piedraSoltada.AddForce(
            impulso * piedraSoltada.mass,
            ForceMode.Impulse
        );

        if (impulsoAngularDesprendimiento > 0f)
        {
            piedraSoltada.AddTorque(
                UnityEngine.Random.onUnitSphere *
                impulsoAngularDesprendimiento *
                piedraSoltada.mass,
                ForceMode.Impulse
            );
        }

        piedrasIgnoradasHasta[piedraSoltada] =
            Time.time +
            Mathf.Max(0f, tiempoIgnorarPiedraInaccesible);

        LogJuego.Info(
            "[PATADA] " + name +
            " | Piedra desprendida: " +
            piedraSoltada.name
        );

        return true;
    }

    [ContextMenu("PROBAR DESPRENDIMIENTO POR PATADA")]
    private void ProbarDesprendimientoPorPatada()
    {
        if (!Application.isPlaying)
            return;

        if (!SoltarPiedraPorPatada(transform.forward))
        {
            Debug.LogWarning(
                "[PATADA] Desprendimiento rechazado: " +
                name
            );
        }
    }





}
