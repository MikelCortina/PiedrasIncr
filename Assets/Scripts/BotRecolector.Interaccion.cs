using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Menú, interacción con el jugador, cancelar, restaurar, detener, anti-atascos y destrucción.
// Parte de BotRecolector (partial class): mismo componente, solo repartido en archivos por tema.
public partial class BotRecolector
{
    // =====================================================
    // CONFIGURACIÓN DEL MENÚ
    // =====================================================

    public void ConfigurarModoTrabajar()
    {
        pausaForzada =
            false;


        parkingForzado =
            false;


        LiberarPuntoEspera();


        // Si está en mitad de la cadena de la procesadora,
        // no rompemos esa tarea: debe terminarla primero.
        if (EstaEnCadenaProcesadora())
        {
            ResetearAntiAtasco();

            return;
        }


        if (piedraObjetivo == null)
        {
            estadoActual =
                EstadoBot.Buscando;


            temporizadorBusqueda =
                0f;
        }


        ResetearAntiAtasco();
    }


    public void ConfigurarModoPausa()
    {
        pausaForzada =
            true;


        parkingForzado =
            false;


        // Si iba simplemente hacia una piedra,
        // liberamos esa piedra para los demás Bots.
        if (estadoActual ==
                EstadoBot.YendoAPiedra ||
            estadoActual ==
                EstadoBot.PreparandoEscalada)
        {
            CancelarObjetivo();
        }


        DetenerAgente();
    }


    public void ConfigurarModoParking()
    {
        pausaForzada =
            false;


        parkingForzado =
            true;


        if (estadoActual ==
                EstadoBot.YendoAPiedra ||
            estadoActual ==
                EstadoBot.PreparandoEscalada)
        {
            CancelarObjetivo();

            EntrarEnEspera();

            return;
        }


        // Si lleva una piedra o está completando la cadena
        // de la procesadora, termina esa tarea antes de aparcar.
        if (estadoActual ==
                EstadoBot.Escalando ||
            estadoActual ==
                EstadoBot.LlevandoPiedra ||
            estadoActual ==
                EstadoBot.EntregandoPiedra ||
            estadoActual ==
                EstadoBot.YendoAEsperaSalidaProcesadora ||
            estadoActual ==
                EstadoBot.EsperandoSalidaProcesadora ||
            estadoActual ==
                EstadoBot.YendoAPiedraProcesada)
        {
            return;
        }


        EntrarEnEspera();
    }


    // =====================================================
    // INTERACCIÓN
    // =====================================================

    public void IniciarInteraccion(
        Transform jugador)
    {
        enInteraccion =
            true;


        jugadorInteraccion =
            jugador;


        if (agente != null &&
            agente.isOnNavMesh)
        {
            agente.isStopped =
                true;
        }


        MantenerPiedraEnAgarre();
    }


    public void FinalizarInteraccion()
    {
        enInteraccion =
            false;


        jugadorInteraccion =
            null;


        if (agente != null &&
            agente.isOnNavMesh &&
            !pausaForzada)
        {
            agente.isStopped =
                false;
        }


        if (!pausaForzada)
        {
            ReanudarDespuesDeInteraccion();
        }
    }


    private void MantenerBotDuranteInteraccion()
    {
        MantenerPiedraEnAgarre();


        if (jugadorInteraccion == null)
            return;


        Vector3 direccion =
            jugadorInteraccion.position -
            transform.position;


        direccion.y =
            0f;


        if (direccion.sqrMagnitude <
            0.001f)
        {
            return;
        }


        transform.rotation =
            Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(
                    direccion.normalized
                ),
                Time.deltaTime *
                velocidadGiroInteraccion
            );
    }


    private void MantenerPiedraEnAgarre()
    {
        if (piedraObjetivo == null ||
            puntoAgarre == null ||
            estadoActual !=
                EstadoBot.LlevandoPiedra)
        {
            return;
        }


        piedraObjetivo.transform.position =
            puntoAgarre.position;


        piedraObjetivo.transform.rotation =
            puntoAgarre.rotation;
    }


    private void ReanudarDespuesDeInteraccion()
    {
        if (estadoActual ==
                EstadoBot.YendoAPiedra ||
            estadoActual ==
                EstadoBot.LlevandoPiedra)
        {
            RecalcularRutaActual();
        }
    }


    // =====================================================
    // CANCELAR OBJETIVO
    // =====================================================

    private void CancelarObjetivo()
    {
        LimpiarConexionEscaladaObjetivo();


        if (piedraObjetivo != null)
        {
            if (gestorPiedras != null)
            {
                gestorPiedras.LiberarReserva(
                    piedraObjetivo,
                    this
                );
            }


            if (estadoActual ==
                    EstadoBot.LlevandoPiedra ||
                estadoActual ==
                    EstadoBot.EntregandoPiedra ||
                piedraObjetivo.transform.parent ==
                    puntoAgarre)
            {
                RestaurarPiedraFisica(
                    piedraObjetivo
                );
            }
        }


        piedraObjetivo =
            null;


        piedraEsperadaProcesadora =
            null;


        temporizadorEsperaProcesadora =
            0f;


        temporizadorRetardoProcesada =
            0f;


        LiberarPuntoEntrega();


        DetenerAgente();


        estadoActual =
            EstadoBot.Buscando;


        temporizadorBusqueda =
            0f;


        ResetearAntiAtasco();
    }


    // =====================================================
    // RESTAURAR PIEDRA
    // =====================================================

    private void RestaurarPiedraFisica(
        Rigidbody piedra)
    {
        if (piedra == null)
            return;


        SoltarPiedraDelAgarre(piedra);


        Collider[] colliders =
            piedra.GetComponentsInChildren<
                Collider
            >();


        foreach (Collider col in colliders)
        {
            col.enabled =
                true;
        }


        piedra.isKinematic =
            false;


        piedra.linearVelocity =
            Vector3.zero;


        piedra.angularVelocity =
            Vector3.zero;


        DeformacionPiedra deformacion =
            piedra.GetComponent<
                DeformacionPiedra
            >();


        if (deformacion != null)
        {
            deformacion.enabled =
                true;


            deformacion.Despertar();
        }
    }


    // =====================================================
    // DETENER
    // =====================================================

    private void DetenerAgente()
    {
        RestaurarVelocidadMovimiento();


        if (agente != null &&
            agente.isOnNavMesh &&
            agente.hasPath)
        {
            agente.ResetPath();
        }
    }


    // =====================================================
    // ANTI ATASCO
    // =====================================================

    private void ResetearAntiAtasco()
    {
        ultimaPosicionAntiAtasco =
            transform.position;


        temporizadorAntiAtasco =
            0f;


        tiempoAtascado =
            0f;


        reintentosRuta =
            0;
    }


    private void ComprobarAntiAtasco()
    {
        if (estadoActual !=
                EstadoBot.YendoAPiedra &&
            estadoActual !=
                EstadoBot.LlevandoPiedra)
        {
            temporizadorAntiAtasco =
                0f;

            tiempoAtascado =
                0f;

            ultimaPosicionAntiAtasco =
                transform.position;

            return;
        }


        if (agente == null ||
            !agente.isOnNavMesh ||
            agente.pathPending)
        {
            return;
        }


        temporizadorAntiAtasco +=
            Time.deltaTime;


        if (temporizadorAntiAtasco <
            intervaloComprobacionAtasco)
        {
            return;
        }


        float distanciaMovida =
            Vector3.Distance(
                transform.position,
                ultimaPosicionAntiAtasco
            );


        if (distanciaMovida >=
            distanciaMinimaAvance)
        {
            tiempoAtascado =
                0f;


            reintentosRuta =
                0;
        }
        else
        {
            bool deberiaMoverse =
                agente.hasPath &&
                agente.remainingDistance >
                agente.stoppingDistance +
                0.2f;


            if (deberiaMoverse)
            {
                tiempoAtascado +=
                    intervaloComprobacionAtasco;
            }
            else
            {
                tiempoAtascado =
                    0f;
            }
        }


        ultimaPosicionAntiAtasco =
            transform.position;


        temporizadorAntiAtasco =
            0f;


        if (agente.hasPath &&
            (agente.isPathStale ||
             agente.pathStatus !=
             NavMeshPathStatus.PathComplete))
        {
            ResolverAtasco();

            return;
        }


        if (tiempoAtascado >=
            tiempoMaximoAtascado)
        {
            ResolverAtasco();
        }
    }


    private void ResolverAtasco()
    {
        tiempoAtascado =
            0f;


        reintentosRuta++;


        if (reintentosRuta <=
            maxReintentosRuta)
        {
            RecalcularRutaActual();

            return;
        }


        if (estadoActual ==
            EstadoBot.YendoAPiedra)
        {
            AbandonarPiedraInaccesible();

            return;
        }


        if (estadoActual ==
            EstadoBot.LlevandoPiedra)
        {
            RecolocarBotEnNavMesh();


            reintentosRuta =
                0;


            RecalcularRutaActual();
        }
    }


    private void RecalcularRutaActual()
    {
        if (agente == null ||
            !agente.isOnNavMesh)
        {
            return;
        }


        DetenerAgente();


        if (estadoActual ==
            EstadoBot.YendoAPiedra)
        {
            if (piedraObjetivo == null)
            {
                CancelarObjetivo();

                return;
            }


            if (!IntentarCalcularRutaPiedra(
                    piedraObjetivo,
                    out NavMeshHit hit,
                    out NavMeshPath camino))
            {
                AbandonarPiedraInaccesible();

                return;
            }


            agente.SetDestination(
                hit.position
            );


            return;
        }


        if (estadoActual ==
            EstadoBot.LlevandoPiedra)
        {
            if (destinoPiedraActual ==
                ConfiguracionBot
                    .DestinoTrabajo
                    .Procesadora)
            {
                if (maquinaErosion == null ||
                    maquinaErosion.puntoEntregaBot == null)
                {
                    destinoPiedraActual =
                        ConfiguracionBot
                            .DestinoTrabajo
                            .Agujero;

                    return;
                }


                if (NavMesh.SamplePosition(
                        maquinaErosion
                            .puntoEntregaBot
                            .position,
                        out NavMeshHit hitProcesadora,
                        2f,
                        NavMesh.AllAreas))
                {
                    agente.SetDestination(
                        hitProcesadora.position
                    );
                }


                return;
            }


            if (destinoPiedraActual == ConfiguracionBot.DestinoTrabajo.ZonaPiedras)
                SeleccionarPuntoEntregaZonaPiedras();
            else
                IntentarReservarPuntoEntrega();

            IrHaciaPuntoEntrega();
        }
    }


    private void RecolocarBotEnNavMesh()
    {
        if (agente == null)
            return;


        if (NavMesh.SamplePosition(
                transform.position,
                out NavMeshHit hit,
                2f,
                NavMesh.AllAreas))
        {
            agente.Warp(
                hit.position
            );
        }
    }


    // =====================================================
    // DEBUG - TRAZADA LANZAMIENTO AL AGUJERO
    // =====================================================

    private void DibujarDebugTrazadaLanzamiento(
        Vector3 inicio,
        Vector3 bocaAgujero,
        Vector3 interiorAgujero,
        float alturaArco)
    {
        if (!mostrarDebugTrazadaLanzamiento)
            return;


        int segmentos =
            Mathf.Max(
                4,
                segmentosDebugTrazadaLanzamiento
            );


        float duracion =
            Mathf.Max(
                0f,
                duracionDebugTrazada
            );


        Vector3 anterior =
            inicio;


        // Amarillo: arco real hasta la boca.
        for (int i = 1;
             i <= segmentos;
             i++)
        {
            float t =
                i /
                (float)segmentos;


            Vector3 posicion =
                Vector3.Lerp(
                    inicio,
                    bocaAgujero,
                    t
                );


            posicion.y +=
                Mathf.Sin(
                    t * Mathf.PI
                )
                *
                alturaArco;


            Debug.DrawLine(
                anterior,
                posicion,
                Color.yellow,
                duracion,
                false
            );


            anterior =
                posicion;
        }


        // Rojo: pequeña caída visual que hacemos dentro del agujero.
        Debug.DrawLine(
            bocaAgujero,
            interiorAgujero,
            Color.red,
            duracion,
            false
        );
    }


    // =====================================================
    // DESTROY
    // =====================================================

    private void OnDestroy()
    {
        if (gestorPiedras != null)
        {
            gestorPiedras.LiberarReservasDeBot(
                this
            );
        }


        if (piedraObjetivo != null &&
            puntoAgarre != null &&
            piedraObjetivo.transform.parent ==
                puntoAgarre)
        {
            RestaurarPiedraFisica(
                piedraObjetivo
            );
        }


        LiberarPuntoEntrega();

        LiberarPuntoEspera();
    }


}
