using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Conexiones de escalada hacia piedras en otra isla, preparar la escalada y transición visual del cuerpo.
// Parte de BotRecolector (partial class): mismo componente, solo repartido en archivos por tema.
public partial class BotRecolector
{
    // =====================================================
    // EJECUTAR CONEXIÓN DE ESCALADA HACIA LA PIEDRA
    // =====================================================

    private bool GestionarConexionEscaladaHaciaPiedra()
    {
        if (conexionEscaladaObjetivo == null ||
            sentidoConexionEscaladaObjetivo ==
                SentidoConexionEscaladaObjetivo.Ninguno)
        {
            return false;
        }


        if (piedraObjetivo == null ||
            agente == null ||
            !agente.enabled ||
            !agente.isOnNavMesh)
        {
            return false;
        }


        // Si transporta la piedra, el objetivo es el agujero, NO la
        // piedra (que ahora está en sus propias manos).
        bool llevaPiedra = puntoAgarre != null &&
            piedraObjetivo.transform.parent == puntoAgarre;
        NavMeshHit puntoDirecto = new NavMeshHit();
        NavMeshPath caminoDirecto = new NavMeshPath();
        bool rutaDirecta = false;
        if (llevaPiedra && puntoLlegadaReservado != null)
        {
            if (NavMesh.SamplePosition(puntoLlegadaReservado.position,
                    out puntoDirecto, 3f, agente.areaMask))
            {
                rutaDirecta = agente.CalculatePath(
                    puntoDirecto.position, caminoDirecto) &&
                    caminoDirecto.status == NavMeshPathStatus.PathComplete;
            }
        }
        else if (!llevaPiedra)
        {
            rutaDirecta = IntentarCalcularRutaPiedra(
                piedraObjetivo, out puntoDirecto, out caminoDirecto);
        }

        if (rutaDirecta)
        {
            LimpiarConexionEscaladaObjetivo();
            agente.isStopped = false;
            agente.SetDestination(puntoDirecto.position);
            if (debugConexionesEscalada)
                LogJuego.Info(name + " | RUTA MULTINIVEL: NavMesh directo recuperado.");
            return false;
        }


        if (!conexionEscaladaObjetivo.IntentarObtenerPuntosNavMesh(
                agente.areaMask,
                out NavMeshHit puntoInferior,
                out NavMeshHit puntoSuperior))
        {
            AbandonarPiedraInaccesible();

            return true;
        }


        // =================================================
        // SUBIR
        // =================================================

        if (sentidoConexionEscaladaObjetivo ==
            SentidoConexionEscaladaObjetivo.Subir)
        {
            puntoEntradaConexionEscaladaObjetivo =
                puntoInferior.position;


            float distancia =
                Vector3.Distance(
                    transform.position,
                    puntoInferior.position
                );


            if (distancia <=
                Mathf.Max(
                    0.10f,
                    distanciaLlegadaConexionEscalada
                ))
            {
                Vector3 normal =
                    conexionEscaladaObjetivo.NormalPared;


                if (normal.sqrMagnitude >
                    0.0001f)
                {
                    normalParedEscalada =
                        normal.normalized;
                }


                EntrarEnPreparandoEscalada();

                return true;
            }


            agente.isStopped =
                false;

            agente.SetDestination(
                puntoInferior.position
            );


            return true;
        }


        // =================================================
        // BAJAR
        // =================================================

        if (sentidoConexionEscaladaObjetivo ==
            SentidoConexionEscaladaObjetivo.Bajar)
        {
            puntoEntradaConexionEscaladaObjetivo =
                puntoSuperior.position;


            float distancia =
                Vector3.Distance(
                    transform.position,
                    puntoSuperior.position
                );


            bool llegoPorNavMesh =
                !agente.pathPending &&
                agente.hasPath &&
                agente.remainingDistance <=
                Mathf.Max(
                    distanciaLlegadaConexionEscalada,
                    agente.stoppingDistance +
                    0.05f
                );


            if (distancia <=
                    Mathf.Max(
                        0.10f,
                        distanciaLlegadaConexionEscalada
                    ) ||
                llegoPorNavMesh)
            {
                if (!PrepararDatosDescensoDesdeConexion(
                        conexionEscaladaObjetivo,
                        puntoInferior.position,
                        puntoSuperior.position))
                {
                    AbandonarPiedraInaccesible();

                    return true;
                }


                EntrarEnPreparandoDescenso();

                return true;
            }


            agente.isStopped =
                false;

            agente.SetDestination(
                puntoSuperior.position
            );


            return true;
        }


        return false;
    }


    private bool PrepararDatosDescensoDesdeConexion(
        ConexionEscalada conexion,
        Vector3 puntoInferior,
        Vector3 puntoSuperior)
    {
        if (conexion == null ||
            !conexion.TieneDatosDescenso ||
            spiderVisual == null)
        {
            return false;
        }


        Vector3 normal =
            conexion.NormalPared;


        if (normal.sqrMagnitude <
            0.0001f)
        {
            return false;
        }


        normal.Normalize();


        normalParedEscalada =
            normal;


        puntoNavMeshInferiorEscalada =
            puntoInferior;

        puntoNavMeshSuperiorDescenso =
            puntoSuperior;

        puntoRaizParedSuperiorDescenso =
            conexion.puntoParedSuperior.position;


        // La raíz mira hacia la pared.
        Vector3 haciaPared =
            -normal;

        haciaPared.y =
            0f;


        if (haciaPared.sqrMagnitude <
            0.0001f)
        {
            haciaPared =
                transform.forward;
        }


        haciaPared.Normalize();


        rotacionRaizParedDescenso =
            Quaternion.LookRotation(
                haciaPared,
                Vector3.up
            );


        // Reconstruimos la pose visual de pared a partir de la
        // misma configuración que utiliza la subida.
        Vector3 posicionVisualBaseMundo =
            puntoRaizParedSuperiorDescenso +
            rotacionRaizParedDescenso *
            posicionLocalVisualSuelo;


        Vector3 posicionVisualParedMundo =
            posicionVisualBaseMundo -
            normal *
            Mathf.Max(
                0f,
                acercamientoVisualPared
            ) +
            Vector3.up *
            Mathf.Max(
                0f,
                elevacionVisualTransicion
            );


        posicionLocalVisualParedDescenso =
            Quaternion.Inverse(
                rotacionRaizParedDescenso
            ) *
            (
                posicionVisualParedMundo -
                puntoRaizParedSuperiorDescenso
            );


        Vector3 direccionSubida =
            Vector3.ProjectOnPlane(
                Vector3.up,
                normal
            );


        if (direccionSubida.sqrMagnitude <
            0.0001f)
        {
            return false;
        }


        direccionSubida.Normalize();


        Quaternion rotacionVisualParedMundo =
            Quaternion.LookRotation(
                direccionSubida,
                normal
            );


        rotacionLocalVisualParedDescenso =
            Quaternion.Inverse(
                rotacionRaizParedDescenso
            ) *
            rotacionVisualParedMundo;


        datosDescensoDisponibles =
            true;


        if (debugConexionesEscalada)
        {
            LogJuego.Info(
                name +
                " | CONEXION ESCALADA: descenso preparado desde " +
                conexion.name
            );
        }


        return true;
    }


    private void LimpiarConexionEscaladaObjetivo()
    {
        conexionEscaladaObjetivo =
            null;

        sentidoConexionEscaladaObjetivo =
            SentidoConexionEscaladaObjetivo.Ninguno;

        puntoEntradaConexionEscaladaObjetivo =
            Vector3.zero;
    }


    // =====================================================
    // PREPARAR ESCALADA
    // =====================================================

    private bool DebePrepararEscalada()
    {
        if (detectorEscalada == null)
        {
            return false;
        }


        if (!detectorEscalada.HayParedEscalable)
        {
            return false;
        }


        return detectorEscalada.EstaFrenteAPared;
    }


    private void EntrarEnPreparandoEscalada()
    {
        if (piedraObjetivo == null)
        {
            CancelarObjetivo();

            return;
        }


        // No liberamos la reserva de la piedra.
        // No cambiamos piedraObjetivo.
        // No la añadimos a piedrasIgnoradasHasta.
        estadoActual =
            EstadoBot.PreparandoEscalada;


        DetenerAgente();


        if (agente != null &&
            agente.enabled &&
            agente.isOnNavMesh)
        {
            agente.isStopped =
                true;
        }


        // Guardamos la normal de la pared AHORA. De esta forma, aunque
        // el detector deje de verla durante la transición, las patas
        // siguen teniendo un objetivo estable.
        // Si estamos siguiendo una ConexionEscalada, su pared es la
        // referencia prioritaria: el detector puede estar viendo otra.
        Vector3 normalConexion = conexionEscaladaObjetivo != null
            ? conexionEscaladaObjetivo.NormalPared : Vector3.zero;
        if (normalConexion.sqrMagnitude > 0.0001f)
        {
            normalParedEscalada = normalConexion.normalized;
        }
        else if (detectorEscalada != null &&
            detectorEscalada.NormalPared.sqrMagnitude > 0.0001f)
        {
            normalParedEscalada = detectorEscalada.NormalPared.normalized;
        }


        transicionPatasEscaladaSolicitada =
            false;

        mensajeTransicionPatasTerminada =
            false;

        transicionVisualEscaladaPreparada =
            false;


        // Preparamos la pose objetivo del cuerpo.
        PrepararTransicionVisualEscalada();


        if (usarEntradaEscaladaNatural)
        {
            // No usamos la transición global del GestorPatasArana porque
            // queremos que las patas delanteras contacten primero.
            entradaEscaladaNaturalEnCurso =
                true;

            tiempoEntradaEscaladaNatural =
                0f;

            transicionPatasEscaladaSolicitada =
                true;
        }
        else
        {
            IniciarTransicionPatasHaciaPared();
        }


        ResetearAntiAtasco();


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | PREPARANDO ESCALADA | mantiene objetivo: " +
                piedraObjetivo.name
            );
        }
    }


    private void IniciarTransicionPatasHaciaPared()
    {
        if (transicionPatasEscaladaSolicitada)
            return;


        if (gestorPatasArana == null)
        {
            gestorPatasArana =
                GetComponentInChildren<GestorPatasArana>(
                    true
                );
        }


        if (gestorPatasArana == null)
        {
            if (debugEscalada)
            {
                Debug.LogWarning(
                    name +
                    " | ESCALADA: no se encontró GestorPatasArana."
                );
            }

            return;
        }


        if (normalParedEscalada.sqrMagnitude <
            0.0001f)
        {
            if (detectorEscalada != null &&
                detectorEscalada.NormalPared.sqrMagnitude >
                    0.0001f)
            {
                normalParedEscalada =
                    detectorEscalada.NormalPared.normalized;
            }
            else
            {
                return;
            }
        }


        // Si al entrar todavía no teníamos una normal válida,
        // la transición visual puede no estar preparada aún.
        if (!transicionVisualEscaladaPreparada)
        {
            PrepararTransicionVisualEscalada();
        }


        gestorPatasArana.IniciarTransicionSuperficie(
            normalParedEscalada,
            duracionTransicionPatasPared
        );


        transicionPatasEscaladaSolicitada =
            true;


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | ESCALADA: patas cambian normal " +
                "suelo -> pared en " +
                duracionTransicionPatasPared.ToString("0.00") +
                " s."
            );
        }
    }


    // =====================================================
    // PREPARAR TRANSICIÓN VISUAL DEL CUERPO
    // =====================================================

    private void PrepararTransicionVisualEscalada()
    {
        if (transicionVisualEscaladaPreparada)
            return;


        if (spiderVisual == null &&
            gestorPatasArana != null)
        {
            spiderVisual =
                gestorPatasArana.transform.parent;
        }


        if (spiderVisual == null)
        {
            if (debugEscalada)
            {
                Debug.LogWarning(
                    name +
                    " | ESCALADA: no se encontró SpiderVisual."
                );
            }

            return;
        }


        if (normalParedEscalada.sqrMagnitude <
            0.0001f)
        {
            return;
        }


        Vector3 normalPared =
            normalParedEscalada.normalized;


        // Guardamos la pose REAL desde la que parte SpiderVisual.
        posicionInicioVisualEscalada =
            spiderVisual.position;

        rotacionInicioVisualEscalada =
            spiderVisual.rotation;


        // =================================================
        // POSICIÓN FINAL
        // =================================================
        //
        // -normalPared apunta HACIA la pared.
        // Vector3.up hace que el cuerpo gane un poco de altura
        // mientras pivota, evitando barrer el suelo.
        // =================================================

        posicionObjetivoVisualEscalada =
            posicionInicioVisualEscalada
            -
            normalPared *
            Mathf.Max(
                0f,
                acercamientoVisualPared
            )
            +
            Vector3.up *
            Mathf.Max(
                0f,
                elevacionVisualTransicion
            );


        // =================================================
        // ROTACIÓN FINAL
        // =================================================
        //
        // En pared queremos:
        //
        // SpiderVisual.up      = normal de la pared
        // SpiderVisual.forward = dirección de subida
        //
        // La dirección de subida se obtiene proyectando el Up
        // mundial sobre el plano de la pared. Para una pared
        // vertical esto da exactamente Vector3.up.
        // =================================================

        Vector3 direccionSubida =
            Vector3.ProjectOnPlane(
                Vector3.up,
                normalPared
            );


        if (direccionSubida.sqrMagnitude <
            0.0001f)
        {
            // Seguridad para superficies extremas.
            direccionSubida =
                Vector3.ProjectOnPlane(
                    transform.forward,
                    normalPared
                );
        }


        if (direccionSubida.sqrMagnitude <
            0.0001f)
        {
            direccionSubida =
                Vector3.Cross(
                    normalPared,
                    transform.right
                );
        }


        direccionSubida.Normalize();


        rotacionObjetivoVisualEscalada =
            Quaternion.LookRotation(
                direccionSubida,
                normalPared
            );


        transicionVisualEscaladaPreparada =
            true;


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | ESCALADA: transición visual preparada. " +
                "SpiderVisual rotará y se acercará a la pared."
            );
        }
    }


    // =====================================================
    // ACTUALIZAR TRANSICIÓN VISUAL DEL CUERPO
    // =====================================================

    private void ActualizarTransicionVisualEscalada()
    {
        if (!transicionVisualEscaladaPreparada ||
            spiderVisual == null ||
            gestorPatasArana == null)
        {
            return;
        }


        // Usamos EXACTAMENTE el progreso de la transición de las patas.
        // Así el cambio de normal y la inclinación del cuerpo no pueden
        // desincronizarse.
        float t =
            Mathf.Clamp01(
                gestorPatasArana
                    .ProgresoTransicionSuperficie
            );


        // El Gestor también usa SmoothStep para la normal.
        // Repetimos la misma curva en posición y rotación.
        float tSuave =
            t * t *
            (3f - 2f * t);


        spiderVisual.position =
            Vector3.Lerp(
                posicionInicioVisualEscalada,
                posicionObjetivoVisualEscalada,
                tSuave
            );


        if (rotarVisualHaciaPared)
        {
            spiderVisual.rotation =
                Quaternion.Slerp(
                    rotacionInicioVisualEscalada,
                    rotacionObjetivoVisualEscalada,
                    tSuave
                );
        }


        // Debug de los ejes actuales del cuerpo visual.
        if (debugEscalada)
        {
            Debug.DrawRay(
                spiderVisual.position,
                spiderVisual.up * 0.7f,
                Color.blue
            );

            Debug.DrawRay(
                spiderVisual.position,
                spiderVisual.forward * 0.7f,
                Color.green
            );
        }
    }


    private void ComportamientoPrepararEscalada()
    {
        if (piedraObjetivo == null)
        {
            CancelarObjetivo();

            return;
        }


        // Durante toda la preparación el NavMesh permanece quieto.
        if (agente != null &&
            agente.enabled &&
            agente.isOnNavMesh)
        {
            agente.isStopped =
                true;

            if (agente.hasPath)
            {
                agente.ResetPath();
            }
        }


        RestaurarVelocidadMovimiento();


        // Si al entrar todavía no teníamos una normal válida, esperamos
        // hasta que DetectorEscalada la proporcione y arrancamos entonces.
        if (!transicionPatasEscaladaSolicitada)
        {
            if (detectorEscalada != null &&
                detectorEscalada.NormalPared.sqrMagnitude >
                    0.0001f)
            {
                normalParedEscalada =
                    detectorEscalada.NormalPared.normalized;

                PrepararTransicionVisualEscalada();


                if (usarEntradaEscaladaNatural)
                {
                    entradaEscaladaNaturalEnCurso =
                        true;

                    tiempoEntradaEscaladaNatural =
                        0f;

                    transicionPatasEscaladaSolicitada =
                        true;
                }
                else
                {
                    IniciarTransicionPatasHaciaPared();
                }
            }
        }


        // =====================================================
        // CUERPO + PATAS SINCRONIZADOS
        // =====================================================
        //
        // El GestorPatasArana cambia la normal de apoyo y nosotros
        // usamos exactamente su mismo progreso para rotar y acercar
        // SpiderVisual hacia la pared. El Bot raíz/NavMesh NO se mueve.
        // =====================================================

        if (usarEntradaEscaladaNatural &&
            entradaEscaladaNaturalEnCurso)
        {
            ActualizarEntradaEscaladaNatural();
        }
        else
        {
            ActualizarTransicionVisualEscalada();
        }


        // =====================================================
        // TRANSICIÓN TERMINADA -> EMPEZAR A SUBIR
        // =====================================================

        if (usarEntradaEscaladaNatural)
        {
            bool tiempoCompletado =
                entradaEscaladaNaturalEnCurso &&
                tiempoEntradaEscaladaNatural >=
                    Mathf.Max(
                        0.10f,
                        duracionEntradaEscaladaNatural
                    );


            if (tiempoCompletado &&
                !AlgunaPataMoviendoseEscalada() &&
                !mensajeTransicionPatasTerminada)
            {
                mensajeTransicionPatasTerminada =
                    true;

                entradaEscaladaNaturalEnCurso =
                    false;


                if (gestorPatasArana != null)
                {
                    // Dejamos el estado interno del gestor coherente con las
                    // normales individuales que hemos aplicado por fases.
                    gestorPatasArana.EstablecerNormalSuperficie(
                        normalParedEscalada
                    );
                }


                if (debugEscalada)
                {
                    LogJuego.Info(
                        name +
                        " | ESCALADA: patas delanteras apoyadas, " +
                        "entrada natural completada. Empieza la subida."
                    );
                }


                EntrarEnEscalando();

                return;
            }
        }
        else if (transicionPatasEscaladaSolicitada &&
                 gestorPatasArana != null &&
                 !gestorPatasArana.TransicionSuperficieEnCurso &&
                 !mensajeTransicionPatasTerminada)
        {
            mensajeTransicionPatasTerminada =
                true;


            if (debugEscalada)
            {
                LogJuego.Info(
                    name +
                    " | ESCALADA: transición terminada. " +
                    "Empieza el movimiento vertical por la pared. " +
                    "Normal actual = " +
                    gestorPatasArana.NormalSuperficieActual
                );
            }


            EntrarEnEscalando();

            return;
        }


        // Debug visual:
        // cyan    = Bot -> piedra que sigue siendo su objetivo.
        // magenta = Bot -> punto detectado de la pared.
        // azul    = normal de pared / Up actual de SpiderVisual.
        // verde   = Forward actual de SpiderVisual (dirección de subida).
        if (debugEscalada)
        {
            Debug.DrawLine(
                transform.position,
                piedraObjetivo.position,
                Color.cyan
            );


            if (detectorEscalada != null &&
                detectorEscalada.HayParedEscalable)
            {
                Debug.DrawLine(
                    transform.position,
                    detectorEscalada.PuntoPared,
                    Color.magenta
                );


                Debug.DrawRay(
                    detectorEscalada.PuntoPared,
                    normalParedEscalada * 0.8f,
                    Color.blue
                );
            }
        }
    }


    // =====================================================
    // ENTRADA NATURAL SUELO -> PARED
    // =====================================================

    private void ActualizarEntradaEscaladaNatural()
    {
        if (!entradaEscaladaNaturalEnCurso ||
            gestorPatasArana == null ||
            spiderVisual == null ||
            normalParedEscalada.sqrMagnitude < 0.0001f)
        {
            return;
        }


        tiempoEntradaEscaladaNatural +=
            Time.deltaTime;


        float duracion =
            Mathf.Max(
                0.10f,
                duracionEntradaEscaladaNatural
            );


        float t =
            Mathf.Clamp01(
                tiempoEntradaEscaladaNatural /
                duracion
            );


        Vector3 normalPared =
            normalParedEscalada.normalized;


        // -------------------------------------------------
        // PATAS DELANTERAS PRIMERO
        // -------------------------------------------------
        //
        // Delanteras: 0% -> 38%
        // Medias:     22% -> 68%
        // Traseras:   48% -> 92%
        //
        // Así las delanteras ya están buscando contacto con la
        // pared antes de que el cuerpo empiece a entrar en ella.
        // -------------------------------------------------

        float tDelanteras =
            Suavizar01Escalada(
                Mathf.InverseLerp(
                    0.00f,
                    0.38f,
                    t
                )
            );


        float tMedias =
            Suavizar01Escalada(
                Mathf.InverseLerp(
                    0.22f,
                    0.68f,
                    t
                )
            );


        float tTraseras =
            Suavizar01Escalada(
                Mathf.InverseLerp(
                    0.48f,
                    0.92f,
                    t
                )
            );


        Vector3 normalDelante =
            Vector3.Slerp(
                Vector3.up,
                normalPared,
                tDelanteras
            ).normalized;


        Vector3 normalMedia =
            Vector3.Slerp(
                Vector3.up,
                normalPared,
                tMedias
            ).normalized;


        Vector3 normalTrasera =
            Vector3.Slerp(
                Vector3.up,
                normalPared,
                tTraseras
            ).normalized;


        if (gestorPatasArana.pataFL != null)
            gestorPatasArana.pataFL.EstablecerNormalSuperficie(
                normalDelante
            );

        if (gestorPatasArana.pataFR != null)
            gestorPatasArana.pataFR.EstablecerNormalSuperficie(
                normalDelante
            );


        if (gestorPatasArana.pataML != null)
            gestorPatasArana.pataML.EstablecerNormalSuperficie(
                normalMedia
            );

        if (gestorPatasArana.pataMR != null)
            gestorPatasArana.pataMR.EstablecerNormalSuperficie(
                normalMedia
            );


        if (gestorPatasArana.pataBL != null)
            gestorPatasArana.pataBL.EstablecerNormalSuperficie(
                normalTrasera
            );

        if (gestorPatasArana.pataBR != null)
            gestorPatasArana.pataBR.EstablecerNormalSuperficie(
                normalTrasera
            );


        // -------------------------------------------------
        // CUERPO DESPUÉS DE LAS PATAS DELANTERAS
        // -------------------------------------------------

        float tCuerpo =
            Mathf.InverseLerp(
                Mathf.Clamp01(
                    retrasoCuerpoEntradaEscalada
                ),
                1f,
                t
            );


        tCuerpo =
            Suavizar01Escalada(
                tCuerpo
            );


        spiderVisual.position =
            Vector3.Lerp(
                posicionInicioVisualEscalada,
                posicionObjetivoVisualEscalada,
                tCuerpo
            );


        if (rotarVisualHaciaPared)
        {
            spiderVisual.rotation =
                Quaternion.Slerp(
                    rotacionInicioVisualEscalada,
                    rotacionObjetivoVisualEscalada,
                    tCuerpo
                );
        }


        if (debugEscalada)
        {
            Debug.DrawRay(
                spiderVisual.position,
                spiderVisual.forward * 0.75f,
                Color.green
            );

            Debug.DrawRay(
                spiderVisual.position,
                spiderVisual.up * 0.65f,
                Color.blue
            );
        }
    }


    private bool AlgunaPataMoviendoseEscalada()
    {
        if (gestorPatasArana == null)
            return false;


        return
            (gestorPatasArana.pataFL != null &&
             gestorPatasArana.pataFL.EstaDandoPaso) ||

            (gestorPatasArana.pataFR != null &&
             gestorPatasArana.pataFR.EstaDandoPaso) ||

            (gestorPatasArana.pataML != null &&
             gestorPatasArana.pataML.EstaDandoPaso) ||

            (gestorPatasArana.pataMR != null &&
             gestorPatasArana.pataMR.EstaDandoPaso) ||

            (gestorPatasArana.pataBL != null &&
             gestorPatasArana.pataBL.EstaDandoPaso) ||

            (gestorPatasArana.pataBR != null &&
             gestorPatasArana.pataBR.EstaDandoPaso);
    }


    private float Suavizar01Escalada(
        float valor)
    {
        valor =
            Mathf.Clamp01(
                valor
            );


        return
            valor *
            valor *
            (3f - 2f * valor);
    }


}
