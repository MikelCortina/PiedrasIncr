using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Recoger la piedra, llevarla, entregarla, lanzarla al agujero y aparcar.
// Parte de BotRecolector (partial class): mismo componente, solo repartido en archivos por tema.
public partial class BotRecolector
{
    // =====================================================
    // RECOGER
    // =====================================================

    private void RecogerPiedra()
    {
        if (piedraObjetivo == null ||
            puntoAgarre == null)
        {
            CancelarObjetivo();

            return;
        }


        // =====================================================
        // GUARDAR PUREZA ANTES DE DESACTIVAR LA PIEDRA
        // =====================================================

        float purezaRecogida =
            ObtenerPurezaPiedra(
                piedraObjetivo
            );


        // =====================================================
        // DETENER BOT
        // =====================================================

        DetenerAgente();


        // =====================================================
        // PARAR FÍSICAS
        // =====================================================

        if (!piedraObjetivo.isKinematic)
        {
            piedraObjetivo.linearVelocity =
                Vector3.zero;


            piedraObjetivo.angularVelocity =
                Vector3.zero;
        }


        // =====================================================
        // DESACTIVAR DEFORMACIÓN
        // =====================================================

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


        // =====================================================
        // HACER KINEMATIC
        // =====================================================

        piedraObjetivo.isKinematic =
            true;


        // =====================================================
        // DESACTIVAR COLLIDERS
        // =====================================================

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


        // =====================================================
        // COLOCAR EN EL PUNTO DE AGARRE
        // =====================================================

        ColgarPiedraDelAgarre(piedraObjetivo);


        piedraObjetivo.transform.localPosition =
            Vector3.zero;


        piedraObjetivo.transform.localRotation =
            Quaternion.identity;


        // =====================================================
        // REGISTRAR ESTADÍSTICA
        // =====================================================

        if (estadisticasBot != null)
        {
            estadisticasBot
                .RegistrarPiedraRecogida(
                    purezaRecogida
                );
        }


        // =====================================================
        // CAMBIAR ESTADO
        // =====================================================

        estadoActual =
            EstadoBot.LlevandoPiedra;
        LimpiarConexionEscaladaObjetivo();

        ResetearAntiAtasco();
    }


    // =====================================================
    // LLEVAR PIEDRA
    // =====================================================

    private void ComportamientoLlevarPiedra()
    {
        if (piedraObjetivo == null)
        {
            CancelarObjetivo();

            return;
        }


        if (puntoAgarre == null)
        {
            CancelarObjetivo();

            return;
        }


        // Mantener la piedra en las manos.
        piedraObjetivo.transform.position =
            puntoAgarre.position;


        piedraObjetivo.transform.rotation =
            puntoAgarre.rotation;


        // =====================================================
        // DESTINO: PROCESADORA
        // =====================================================

        if (destinoPiedraActual ==
            ConfiguracionBot
                .DestinoTrabajo
                .Procesadora)
        {
            ComportamientoLlevarProcesadora();

            return;
        }

        // =====================================================
        // DESTINO: ZONA PIEDRAS (almacén físico)
        // =====================================================
        if (destinoPiedraActual == ConfiguracionBot.DestinoTrabajo.ZonaPiedras)
        {
            ComportamientoLlevarZonaPiedras();
            return;
        }

        // =====================================================
        // DESTINO: AGUJERO
        // =====================================================

        if (!IntentarReservarPuntoEntrega())
        {
            DetenerAgente();

            return;
        }

        // También utiliza conexiones cuando transporta piedras al agujero.
        if (GestionarConexionEscaladaHaciaPiedra()) return;

        if (!IrHaciaPuntoEntrega())
            return;


        if (HaLlegadoAlPuntoEntrega())
        {
            estadoActual =
                EstadoBot.EntregandoPiedra;


            DetenerAgente();


            ResetearAntiAtasco();


            StartCoroutine(
                LanzarPiedraAlAgujero()
            );
        }
    }


    // =====================================================
    // ZONA PIEDRAS - desplazamiento y entrega
    // =====================================================


    private bool SeleccionarPuntoEntregaZonaPiedras()
    {
        if (puntoReservadoEsZonaPiedras &&
            zonaPiedras != null &&
            zonaPiedras.isActiveAndEnabled &&
            zonaPiedras.PuntoLlegada != null &&
            puntoLlegadaReservado == zonaPiedras.PuntoLlegada)
        {
            return true;
        }

        ZonaPiedras[] zonas =
            FindObjectsByType<ZonaPiedras>(
                FindObjectsSortMode.None
            );

        ZonaPiedras mejorZona = null;
        float mejorDistancia = float.MaxValue;
        int mejorPrioridad = int.MaxValue;

        bool agenteDisponible =
            agente != null &&
            agente.enabled &&
            agente.isOnNavMesh;

        foreach (ZonaPiedras zona in zonas)
        {
            if (zona == null ||
                !zona.isActiveAndEnabled ||
                zona.PuntoLlegada == null)
            {
                continue;
            }

            if (!NavMesh.SamplePosition(
                zona.PuntoLlegada.position,
                out NavMeshHit puntoNav,
                3f,
                NavMesh.AllAreas))
            {
                continue;
            }

            float distancia = Vector3.Distance(
                transform.position,
                puntoNav.position
            );

            int prioridad = 2;

            if (agenteDisponible)
            {
                NavMeshPath camino = new NavMeshPath();

                if (agente.CalculatePath(
                    puntoNav.position,
                    camino
                ) &&
                    camino.status ==
                        NavMeshPathStatus.PathComplete)
                {
                    prioridad = 0;
                    distancia = 0f;

                    Vector3[] esquinas = camino.corners;

                    for (int i = 1; i < esquinas.Length; i++)
                    {
                        distancia += Vector3.Distance(
                            esquinas[i - 1],
                            esquinas[i]
                        );
                    }
                }
                else if (
                    usarConexionesEscaladaParaPiedras &&
                    PlanificadorConexionesArana.BuscarPrimeraConexion(
                        agente.nextPosition,
                        puntoNav.position,
                        agente.areaMask,
                        out ConexionEscalada conexion,
                        out bool subir,
                        out Vector3 entrada,
                        out NavMeshPath caminoEntrada))
                {
                    prioridad = 1;

                    distancia =
                        Vector3.Distance(
                            agente.nextPosition,
                            entrada
                        ) +
                        Vector3.Distance(
                            entrada,
                            puntoNav.position
                        );
                }
                else
                {
                    continue;
                }
            }

            if (prioridad < mejorPrioridad ||
                (prioridad == mejorPrioridad &&
                 distancia < mejorDistancia))
            {
                mejorZona = zona;
                mejorDistancia = distancia;
                mejorPrioridad = prioridad;
            }
        }

        if (mejorZona == null)
            return false;

        LiberarPuntoEntrega();

        zonaPiedras = mejorZona;
        puntoLlegadaReservado = mejorZona.PuntoLlegada;
        puntoReservadoEsZonaPiedras = true;

        LogJuego.Info(
            "[BOT] " + name +
            " | Zona seleccionada: " +
            zonaPiedras.name
        );

        return true;
    }


    private void ComportamientoLlevarZonaPiedras()
    {
        if (!SeleccionarPuntoEntregaZonaPiedras())
        {
            DetenerAgente();
            return;
        }

        // Conserva el planificador de conexiones y los descensos ya existentes.
        if (GestionarConexionEscaladaHaciaPiedra()) return;
        if (!IrHaciaPuntoEntrega()) return;
        if (!HaLlegadoAlPuntoEntrega()) return;

        estadoActual = EstadoBot.EntregandoPiedra;
        DetenerAgente();
        ResetearAntiAtasco();
        StartCoroutine(LanzarPiedraAZonaPiedras());
    }

    private IEnumerator LanzarPiedraAZonaPiedras()
    {
        if (piedraObjetivo == null || zonaPiedras == null)
        {
            CancelarObjetivo();
            yield break;
        }

        Rigidbody piedraEntregada = piedraObjetivo;
        Vector3 destino = zonaPiedras.ElegirPuntoDeposito();

        // Primero orientamos la araña hacia el montón, como con el agujero.
        if (orientarAntesDeLanzar)
        {
            float restante = Mathf.Max(0f, tiempoMaximoOrientacionEntrega);
            while (restante > 0f)
            {
                if (enInteraccion || pausaForzada) { yield return null; continue; }
                if (piedraEntregada == null) { CancelarObjetivo(); yield break; }

                Vector3 dir = destino - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude <= 0.0001f) break;

                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(dir.normalized, Vector3.up),
                    Mathf.Max(0f, velocidadGiroEntrega) * Time.deltaTime);

                // El LateUpdate del bot mantiene la piedra en PuntoAgarre.
                if (puntoAgarre != null)
                {
                    piedraEntregada.transform.position = puntoAgarre.position;
                    piedraEntregada.transform.rotation = puntoAgarre.rotation;
                }
                restante -= Time.deltaTime;
                yield return null;
            }
        }

        if (piedraEntregada == null) { CancelarObjetivo(); yield break; }
        SoltarPiedraDelAgarre(piedraEntregada);
        piedraEntregada.isKinematic = true;
        Vector3 origen = piedraEntregada.position;

        float duracion = Mathf.Max(0.05f, duracionLanzamientoZonaPiedras);
        float tiempo = 0f;
        while (tiempo < duracion)
        {
            if (enInteraccion || pausaForzada) { yield return null; continue; }
            if (piedraEntregada == null) { CancelarObjetivo(); yield break; }

            tiempo += Time.deltaTime;
            float t = Mathf.Clamp01(tiempo / duracion);
            float suave = t * t * (3f - 2f * t);
            Vector3 pos = Vector3.Lerp(origen, destino, suave);
            pos.y += Mathf.Sin(t * Mathf.PI) * Mathf.Max(0f, alturaArcoZonaPiedras);
            piedraEntregada.position = pos;
            piedraEntregada.transform.Rotate(
                Vector3.one * velocidadGiroLanzamiento * Time.deltaTime,
                Space.World);
            yield return null;
        }

        if (piedraEntregada == null) { CancelarObjetivo(); yield break; }
        piedraEntregada.position = destino;

        // Marcamos y desregistramos ANTES de reactivar físicas para que el bot
        // no reserve la misma piedra en el siguiente ciclo de búsqueda.
        if (piedraEntregada.GetComponent<PiedraDepositadaZonaPiedras>() == null)
            piedraEntregada.gameObject.AddComponent<PiedraDepositadaZonaPiedras>();

        if (gestorPiedras != null)
            gestorPiedras.DesregistrarPiedra(piedraEntregada);

        piedraObjetivo = null;
        RestaurarPiedraFisica(piedraEntregada);
        piedraEntregada.detectCollisions = true;
        piedraEntregada.useGravity = true;

        LiberarPuntoEntrega();
        if (parkingForzado)
            EntrarEnEspera();
        else
        {
            estadoActual = EstadoBot.Buscando;
            temporizadorBusqueda = 0f;
        }
        ResetearAntiAtasco();
    }

    // =====================================================
    // ENTREGA
    // =====================================================

    private bool IntentarReservarPuntoEntrega()
    {
        if (puntoLlegadaReservado != null)
            return true;


        if (gestorPuntosEntrega == null)
            return false;


        puntoLlegadaReservado =
            gestorPuntosEntrega.ReservarPunto(
                this
            );

        puntoReservadoEsZonaPiedras = false;

        return puntoLlegadaReservado != null;
    }


    private bool IrHaciaPuntoEntrega()
    {
        if (puntoLlegadaReservado == null ||
            agente == null ||
            !agente.isOnNavMesh)
        {
            return false;
        }


        if (!NavMesh.SamplePosition(
                puntoLlegadaReservado.position,
                out NavMeshHit hit,
                3f,
                NavMesh.AllAreas))
        {
            return false;
        }


        // Antes de enviar el Agent comprobamos que el destino
        // pertenece a la misma isla de NavMesh.
        NavMeshPath caminoEntrega =
            new NavMeshPath();


        bool rutaCompleta =
            agente.CalculatePath(
                hit.position,
                caminoEntrega
            ) &&
            caminoEntrega.status ==
                NavMeshPathStatus.PathComplete;


        if (!rutaCompleta)
        {
            // El cálculo de varias conexiones es relativamente costoso.
            // Reintentamos con un intervalo, no en cada Update.
            if (Time.time < siguienteIntentoPlanEntrega) return false;
            siguienteIntentoPlanEntrega = Time.time + 0.8f;

            if (usarConexionesEscaladaParaPiedras &&
                PlanificadorConexionesArana.BuscarPrimeraConexion(
                    agente.nextPosition, hit.position, agente.areaMask,
                    out ConexionEscalada conexionRuta,
                    out bool subirRuta,
                    out Vector3 entradaRuta,
                    out NavMeshPath caminoEntradaRuta))
            {
                conexionEscaladaObjetivo = conexionRuta;
                sentidoConexionEscaladaObjetivo = subirRuta
                    ? SentidoConexionEscaladaObjetivo.Subir
                    : SentidoConexionEscaladaObjetivo.Bajar;
                puntoEntradaConexionEscaladaObjetivo = entradaRuta;
                agente.isStopped = false;
                agente.SetDestination(entradaRuta);
                if (debugConexionesEscalada)
                    LogJuego.Info(name + " | ENTREGA MULTINIVEL: usando " +
                        conexionRuta.name + " (" + sentidoConexionEscaladaObjetivo + ")");
                return false;
            }

            // Compatibilidad: si no existe ruta nueva, intentar la pared
            // de regreso guardada durante la subida.
            IntentarIniciarDescensoAutomatico();
            return false;
        }


        agente.isStopped =
            false;


        agente.SetDestination(
            hit.position
        );


        return true;
    }


    private bool HaLlegadoAlPuntoEntrega()
    {
        if (puntoLlegadaReservado == null)
            return false;


        float distancia =
            Vector3.Distance(
                transform.position,
                puntoLlegadaReservado.position
            );


        float umbralLlegada = puntoReservadoEsZonaPiedras
            ? distanciaEntregaZonaPiedras
            : distanciaEntrega;

        if (distancia <= umbralLlegada)
            return true;


        if (agente == null ||
            !agente.isOnNavMesh ||
            agente.pathPending ||
            !agente.hasPath)
        {
            return false;
        }


        return agente.remainingDistance <=
               Mathf.Max(
                   umbralLlegada,
                   agente.stoppingDistance +
                   0.05f
               );
    }


    private void LiberarPuntoEntrega()
    {
        // Zona Piedras no ocupa puntos en el gestor de entregas al agujero.
        if (!puntoReservadoEsZonaPiedras && gestorPuntosEntrega != null)
        {
            gestorPuntosEntrega.LiberarPunto(this);
        }

        puntoLlegadaReservado = null;
        puntoReservadoEsZonaPiedras = false;
    }


    // =====================================================
    // LANZAR AL AGUJERO
    // =====================================================

    private IEnumerator LanzarPiedraAlAgujero()
    {
        if (piedraObjetivo == null ||
            puntoEntradaAgujero == null ||
            agujeroDestino == null)
        {
            CancelarObjetivo();

            yield break;
        }


        Rigidbody piedraEntregada =
            piedraObjetivo;


        // =====================================================
        // 1. ORIENTAR EL BOT HACIA LA BOCA DEL AGUJERO
        // =====================================================
        //
        // La piedra todavía sigue en PuntoAgarre durante esta fase.
        // De esta forma el lanzamiento nace visualmente desde delante
        // del Bot y no desde un lateral extraño.
        // =====================================================

        if (orientarAntesDeLanzar)
        {
            float tiempoOrientando =
                0f;


            while (tiempoOrientando <
                   Mathf.Max(
                       0f,
                       tiempoMaximoOrientacionEntrega
                   ))
            {
                if (enInteraccion ||
                    pausaForzada)
                {
                    yield return null;

                    continue;
                }


                if (piedraEntregada == null)
                {
                    LiberarPuntoEntrega();

                    yield break;
                }


                Vector3 direccionAgujero =
                    puntoEntradaAgujero.position -
                    transform.position;


                direccionAgujero.y =
                    0f;


                if (direccionAgujero.sqrMagnitude <
                    0.0001f)
                {
                    break;
                }


                Quaternion rotacionObjetivo =
                    Quaternion.LookRotation(
                        direccionAgujero.normalized,
                        Vector3.up
                    );


                transform.rotation =
                    Quaternion.RotateTowards(
                        transform.rotation,
                        rotacionObjetivo,
                        Mathf.Max(
                            0f,
                            velocidadGiroEntrega
                        ) *
                        Time.deltaTime
                    );


                // Mientras el cuerpo gira, mantenemos la piedra
                // exactamente en el punto de agarre.
                if (puntoAgarre != null)
                {
                    piedraEntregada.transform.position =
                        puntoAgarre.position;

                    piedraEntregada.transform.rotation =
                        puntoAgarre.rotation;
                }


                float anguloRestante =
                    Quaternion.Angle(
                        transform.rotation,
                        rotacionObjetivo
                    );


                if (anguloRestante <= 3f)
                {
                    break;
                }


                tiempoOrientando +=
                    Time.deltaTime;


                yield return null;
            }
        }


        if (piedraEntregada == null)
        {
            LiberarPuntoEntrega();

            yield break;
        }


        // =====================================================
        // 2. SOLTAR LA PIEDRA Y PREPARAR EL LANZAMIENTO CONTROLADO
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


        Vector3 inicio =
            piedraEntregada.position;


        // PuntoEntradaAgujero debe estar en el centro real de la boca.
        Vector3 bocaAgujero =
            puntoEntradaAgujero.position;


        // Segundo destino invisible calculado por código.
        // Está por debajo de la boca para que SIEMPRE veamos
        // que la piedra entra antes de contar la entrega.
        Vector3 interiorAgujero =
            bocaAgujero +
            Vector3.down *
            Mathf.Max(
                0f,
                profundidadVisualAgujero
            );


        // Aunque AlturaArcoLanzamiento venga de una configuración
        // antigua con valor 2, limitamos el arco del Bot para que
        // no lance la piedra absurdamente alto.
        float alturaArcoReal =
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


        // =====================================================
        // DEBUG: DIBUJAR LA TRAZADA QUE VA A HACER LA PIEDRA
        // =====================================================

        DibujarDebugTrazadaLanzamiento(
            inicio,
            bocaAgujero,
            interiorAgujero,
            alturaArcoReal
        );


        // =====================================================
        // 3. ARCO CORTO HASTA EL CENTRO DE LA BOCA
        // =====================================================

        float tiempo =
            0f;


        while (tiempo < duracionLanzamiento)
        {
            // Hablar o pausar congela el lanzamiento.
            if (enInteraccion ||
                pausaForzada)
            {
                yield return null;

                continue;
            }


            if (piedraEntregada == null)
            {
                LiberarPuntoEntrega();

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


            // SmoothStep evita que la piedra salga y llegue
            // con una sensación demasiado robótica.
            float tSuave =
                t * t *
                (3f - 2f * t);


            Vector3 posicion =
                Vector3.Lerp(
                    inicio,
                    bocaAgujero,
                    tSuave
                );


            posicion.y +=
                Mathf.Sin(
                    t * Mathf.PI
                ) *
                alturaArcoReal;


            piedraEntregada.position =
                posicion;


            piedraEntregada.transform.Rotate(
                Vector3.one *
                velocidadGiroLanzamiento *
                Time.deltaTime,
                Space.World
            );


            yield return null;
        }


        if (piedraEntregada == null)
        {
            LiberarPuntoEntrega();

            yield break;
        }


        // Garantizamos un frame real en el centro de la boca.
        piedraEntregada.position =
            bocaAgujero;


        yield return null;


        // =====================================================
        // 4. CAÍDA VISIBLE DENTRO DEL AGUJERO
        // =====================================================
        //
        // Aquí está la corrección principal del problema:
        // NO contamos la entrega cuando la piedra simplemente
        // termina el arco. Primero debe verse entrando.
        // =====================================================

        float tiempoCaida =
            0f;


        float duracionCaida =
            Mathf.Max(
                0.01f,
                duracionCaidaDentroAgujero
            );


        while (tiempoCaida < duracionCaida)
        {
            if (enInteraccion ||
                pausaForzada)
            {
                yield return null;

                continue;
            }


            if (piedraEntregada == null)
            {
                LiberarPuntoEntrega();

                yield break;
            }


            tiempoCaida +=
                Time.deltaTime;


            float t =
                Mathf.Clamp01(
                    tiempoCaida /
                    duracionCaida
                );


            float tSuave =
                t * t *
                (3f - 2f * t);


            piedraEntregada.position =
                Vector3.Lerp(
                    bocaAgujero,
                    interiorAgujero,
                    tSuave
                );


            piedraEntregada.transform.Rotate(
                Vector3.one *
                velocidadGiroLanzamiento *
                Time.deltaTime,
                Space.World
            );


            yield return null;
        }


        if (piedraEntregada == null)
        {
            LiberarPuntoEntrega();

            yield break;
        }


        piedraEntregada.position =
            interiorAgujero;


        // =====================================================
        // 5. SOLO AHORA CONTAMOS LA ENTREGA
        // =====================================================

        if (gestorPiedras != null)
        {
            gestorPiedras.DesregistrarPiedra(
                piedraEntregada
            );
        }


        piedraObjetivo =
            null;


        agujeroDestino.RecibirPiedra(
            piedraEntregada.gameObject
        );


        if (estadisticasBot != null)
        {
            estadisticasBot
                .RegistrarEntregaAgujero();
        }


        LiberarPuntoEntrega();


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
    }



    // =====================================================
    // PARKING
    // =====================================================

    private bool ColocarEnParkingInicial()
    {
        if (gestorPuntosEspera == null)
            return false;


        puntoEsperaReservado =
            gestorPuntosEspera.ReservarPunto(
                this
            );


        if (puntoEsperaReservado == null)
            return false;


        if (!NavMesh.SamplePosition(
                puntoEsperaReservado.position,
                out NavMeshHit hit,
                1f,
                NavMesh.AllAreas))
        {
            LiberarPuntoEspera();

            return false;
        }


        if (agente != null &&
            agente.enabled)
        {
            if (!agente.Warp(
                    hit.position))
            {
                transform.position =
                    hit.position;
            }
        }
        else
        {
            transform.position =
                hit.position;
        }


        transform.rotation =
            puntoEsperaReservado.rotation;


        estadoActual =
            EstadoBot.Esperando;


        temporizadorBusquedaEnEspera =
            intervaloBusquedaEnEspera;


        if (empezarEnPausa)
        {
            pausaForzada =
                true;


            if (configuracionBot != null)
            {
                configuracionBot.modoActual =
                    ConfiguracionBot.ModoBot.Pausa;
            }
        }


        ResetearAntiAtasco();


        return true;
    }


    private void EntrarEnEspera()
    {
        estadoActual =
            EstadoBot.Esperando;


        temporizadorBusquedaEnEspera =
            intervaloBusquedaEnEspera;


        IntentarReservarPuntoEspera();


        ResetearAntiAtasco();
    }


    private bool IntentarReservarPuntoEspera()
    {
        if (puntoEsperaReservado != null)
            return true;


        if (gestorPuntosEspera == null)
            return false;


        puntoEsperaReservado =
            gestorPuntosEspera.ReservarPunto(
                this
            );


        return puntoEsperaReservado != null;
    }


    private void ComportamientoEsperar()
    {
        if (IntentarReservarPuntoEspera())
        {
            IrHaciaPuntoEspera();
        }
        else
        {
            DetenerAgente();
        }


        if (parkingForzado)
            return;


        temporizadorBusquedaEnEspera -=
            Time.deltaTime;


        if (temporizadorBusquedaEnEspera > 0f)
            return;


        temporizadorBusquedaEnEspera =
            intervaloBusquedaEnEspera;


        BuscarPiedra();
    }


    private void IrHaciaPuntoEspera()
    {
        if (puntoEsperaReservado == null ||
            agente == null ||
            !agente.isOnNavMesh)
        {
            return;
        }


        if (!NavMesh.SamplePosition(
                puntoEsperaReservado.position,
                out NavMeshHit hit,
                1f,
                NavMesh.AllAreas))
        {
            LiberarPuntoEspera();

            return;
        }


        float distancia =
            Vector3.Distance(
                transform.position,
                hit.position
            );


        if (distancia <=
            distanciaLlegadaParking)
        {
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
            LiberarPuntoEspera();

            return;
        }


        agente.SetDestination(
            hit.position
        );
    }


    private void LiberarPuntoEspera()
    {
        if (gestorPuntosEspera != null)
        {
            gestorPuntosEspera.LiberarPunto(
                this
            );
        }


        puntoEsperaReservado =
            null;
    }


}
