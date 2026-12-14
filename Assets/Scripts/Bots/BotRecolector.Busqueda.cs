using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Búsqueda de piedras: prioridad, pureza, NavMesh, piedras ignoradas e ir a la piedra.
// Parte de BotRecolector (partial class): mismo componente, solo repartido en archivos por tema.
public partial class BotRecolector
{
    // =====================================================
    // BÚSQUEDA
    // =====================================================

    private void ComportamientoBuscar()
    {
        temporizadorBusqueda -=
            Time.deltaTime;


        if (temporizadorBusqueda > 0f)
            return;


        temporizadorBusqueda =
            tiempoEntreBusquedas;


        bool encontro =
            BuscarPiedra();


        if (!encontro)
        {
            EntrarEnEspera();
        }
    }


    // =====================================================
    // BÚSQUEDA GLOBAL REAL
    // =====================================================

    private bool BuscarPiedra()
    {
        if (agente == null ||
            !agente.isOnNavMesh)
        {
            return false;
        }


        if (gestorPiedras == null)
        {
            gestorPiedras =
                GestorPiedras.Instancia;


            if (gestorPiedras == null)
            {
                return false;
            }
        }


        LimpiarPiedrasIgnoradas();


        // =====================================================
        // TODAS LAS PIEDRAS DISPONIBLES DEL MAPA
        // =====================================================

        List<Rigidbody> piedras =
            gestorPiedras.ObtenerPiedrasDisponibles(
                this
            );


        // Guardaremos aquí solamente las que
        // realmente puede considerar este Bot.
        List<Rigidbody> candidatas =
            new List<Rigidbody>();


        // Además guardamos la pureza una sola vez
        // para no recalcularla continuamente durante Sort.
        Dictionary<Rigidbody, float> purezas =
            new Dictionary<Rigidbody, float>();


        // =====================================================
        // FILTRAR
        // =====================================================

        foreach (Rigidbody piedra in piedras)
        {
            if (piedra == null)
                continue;


            if (!piedra.gameObject.activeInHierarchy)
                continue;


            // =================================================
            // TAG
            // =================================================

            if (!piedra.CompareTag(tagPiedra))
                continue;

            // Las piedras guardadas en Zona Piedras no vuelven a elegirse.
            if (piedra.GetComponent<PiedraDepositadaZonaPiedras>() != null)
                continue;

            // =================================================
            // YA LA ESTÁ TRANSPORTANDO ALGUIEN
            // =================================================

            if (piedra.transform.parent != null)
                continue;


            // =================================================
            // RESERVADA POR OTRO BOT
            // =================================================

            if (gestorPiedras.EstaReservadaPorOtro(
                    piedra,
                    this))
            {
                continue;
            }


            // =================================================
            // TEMPORALMENTE INACCESIBLE
            // =================================================

            if (EstaPiedraTemporalmenteIgnorada(
                    piedra))
            {
                continue;
            }


            // =================================================
            // MOVIÉNDOSE
            // =================================================

            if (configuracionBot != null &&
                configuracionBot
                    .PiedraEstaDemasiadoMovida(
                        piedra))
            {
                continue;
            }


            // =================================================
            // PUREZA
            // =================================================

            float pureza =
                ObtenerPurezaPiedra(
                    piedra
                );

            // =====================================================
            // ¿LA PROCESADORA PUEDE ACEPTARLA?
            // =====================================================

            if (configuracionBot != null &&
                configuracionBot.destinoTrabajo ==
                    ConfiguracionBot
                        .DestinoTrabajo
                        .Procesadora)
            {
                // Sin procesadora disponible (demo) se llevará al agujero.
                if (ProcesadoraDisponible() &&
                    !maquinaErosion.PuedeAceptarPiedra(
                        piedra))
                {
                    continue;
                }
            }

            // =================================================
            // FILTRO MÍNIMO / MÁXIMO
            // =================================================

            if (configuracionBot != null &&
                !configuracionBot.PurezaPermitida(
                    pureza))
            {
                if (debugBusqueda)
                {
                    LogJuego.Info(
                        name +
                        " descarta " +
                        piedra.name +
                        " por pureza: " +
                        pureza.ToString("0.0") +
                        "%"
                    );
                }


                continue;
            }


            // =================================================
            // AGUJERO: SOLO PIEDRAS AL 100 %
            // Si esta piedra acabaría en el agujero y aún no está
            // al 100 %, el agujero la escupiría: se deja para el
            // jugador (o para cuando haya procesadora).
            // =================================================

            if (!PiedraListaParaAgujero(piedra) &&
                CalcularDestinoPiedra(piedra) ==
                    ConfiguracionBot.DestinoTrabajo.Agujero)
            {
                continue;
            }


            purezas[piedra] =
                pureza;


            candidatas.Add(
                piedra
            );
        }


        // =====================================================
        // ORDENAR
        // =====================================================

        OrdenarSegunPrioridad(
            candidatas,
            purezas
        );


        // =====================================================
        // PROBAR LA MEJOR, DESPUÉS LA SIGUIENTE...
        // =====================================================

        foreach (Rigidbody piedra in candidatas)
        {
            if (piedra == null)
                continue;


            // =================================================
            // ¿PODEMOS LLEGAR?
            // =================================================

            if (!IntentarCalcularRutaPiedraConConexion(
                    piedra,
                    out NavMeshHit puntoNavMesh,
                    out NavMeshPath camino,
                    out ConexionEscalada conexionRuta,
                    out SentidoConexionEscaladaObjetivo sentidoRuta,
                    out Vector3 puntoEntradaRuta))
            {
                MarcarPiedraInaccesible(
                    piedra
                );


                if (debugBusqueda)
                {
                    LogJuego.Info(
                        name +
                        " descarta " +
                        piedra.name +
                        " porque no tiene ruta directa ni conexión de escalada válida."
                    );
                }


                continue;
            }


            // =================================================
            // INTENTAR RESERVAR
            // =================================================

            if (!gestorPiedras.IntentarReservarPiedra(
                    piedra,
                    this))
            {
                continue;
            }


            // =================================================
            // PIEDRA ELEGIDA
            // =================================================

            LiberarPuntoEspera();


            piedraObjetivo =
                piedra;

            destinoPiedraActual =
    CalcularDestinoPiedra(
        piedraObjetivo
    );


            estadoActual =
                EstadoBot.YendoAPiedra;


            temporizadorRevalidacionObjetivo =
                intervaloRevalidacionObjetivo;


            conexionEscaladaObjetivo =
                conexionRuta;

            sentidoConexionEscaladaObjetivo =
                sentidoRuta;

            puntoEntradaConexionEscaladaObjetivo =
                puntoEntradaRuta;


            ResetearAntiAtasco();


            agente.SetDestination(
                conexionEscaladaObjetivo != null
                    ? puntoEntradaConexionEscaladaObjetivo
                    : puntoNavMesh.position
            );


            if (debugConexionesEscalada &&
                conexionEscaladaObjetivo != null)
            {
                LogJuego.Info(
                    name +
                    " | PIEDRA EN OTRA ISLA: " +
                    piedra.name +
                    " | Conexion = " +
                    conexionEscaladaObjetivo.name +
                    " | Sentido = " +
                    sentidoConexionEscaladaObjetivo
                );
            }


            if (debugBusqueda)
            {
                LogJuego.Info(
                    name +
                    " ELIGE " +
                    piedra.name +
                    " | Pureza: " +
                    purezas[piedra].ToString("0.0") +
                    "%"
                );
            }


            return true;
        }


        return false;
    }


    // =====================================================
    // ORDENAR SEGÚN PRIORIDAD
    // =====================================================
    private void OrdenarSegunPrioridad(
        List<Rigidbody> piedras,
        Dictionary<Rigidbody, float> purezas)
    {
        if (piedras == null ||
            piedras.Count <= 1)
        {
            return;
        }


        ConfiguracionBot.PrioridadRecogida prioridad =
            ConfiguracionBot
                .PrioridadRecogida
                .MasCercana;


        if (configuracionBot != null)
        {
            prioridad =
                configuracionBot.prioridadRecogida;
        }


        // =====================================================
        // ALEATORIA
        // =====================================================

        if (prioridad ==
            ConfiguracionBot.PrioridadRecogida.Aleatoria)
        {
            MezclarLista(
                piedras
            );


            return;
        }


        // =====================================================
        // ORDENAR
        // =====================================================

        piedras.Sort(
            (a, b) =>
            {
                if (a == null &&
                    b == null)
                {
                    return 0;
                }


                if (a == null)
                    return 1;


                if (b == null)
                    return -1;


                float distanciaA =
                    (
                        a.position -
                        transform.position
                    ).sqrMagnitude;


                float distanciaB =
                    (
                        b.position -
                        transform.position
                    ).sqrMagnitude;


                // =============================================
                // MÁS CERCANA
                // =============================================

                if (prioridad ==
                    ConfiguracionBot
                        .PrioridadRecogida
                        .MasCercana)
                {
                    return distanciaA.CompareTo(
                        distanciaB
                    );
                }


                float purezaA =
                    purezas.TryGetValue(
                        a,
                        out float valorA)
                    ?
                    valorA
                    :
                    0f;


                float purezaB =
                    purezas.TryGetValue(
                        b,
                        out float valorB)
                    ?
                    valorB
                    :
                    0f;


                // =============================================
                // MAYOR PUREZA
                // =============================================

                if (prioridad ==
                    ConfiguracionBot
                        .PrioridadRecogida
                        .MayorPureza)
                {
                    int resultado =
                        purezaB.CompareTo(
                            purezaA
                        );


                    // Si tienen exactamente la misma pureza,
                    // escogemos la más cercana.
                    if (resultado == 0)
                    {
                        return distanciaA.CompareTo(
                            distanciaB
                        );
                    }


                    return resultado;
                }


                // =============================================
                // MENOR PUREZA
                // =============================================

                if (prioridad ==
                    ConfiguracionBot
                        .PrioridadRecogida
                        .MenorPureza)
                {
                    int resultado =
                        purezaA.CompareTo(
                            purezaB
                        );


                    if (resultado == 0)
                    {
                        return distanciaA.CompareTo(
                            distanciaB
                        );
                    }


                    return resultado;
                }


                return 0;
            }
        );
    }

    // =====================================================
    // PUREZA
    // =====================================================

    private float ObtenerPurezaPiedra(
        Rigidbody piedra)
    {
        if (piedra == null)
            return 0f;


        DeformacionPiedra deformacion =
            piedra.GetComponent<
                DeformacionPiedra
            >();


        if (deformacion == null)
        {
            deformacion =
                piedra.GetComponentInParent<
                    DeformacionPiedra
                >();
        }


        if (deformacion == null)
            return 0f;


        return deformacion
            .ObtenerPorcentajeDesgasteHaciaEsfera();
    }


    // =====================================================
    // ALEATORIO
    // =====================================================

    private void MezclarLista(
        List<Rigidbody> lista)
    {
        for (int i = lista.Count - 1;
             i > 0;
             i--)
        {
            int j =
                Random.Range(
                    0,
                    i + 1
                );


            Rigidbody temporal =
                lista[i];


            lista[i] =
                lista[j];


            lista[j] =
                temporal;
        }
    }


    // =====================================================
    // NAVMESH
    // =====================================================

    private bool IntentarCalcularRutaPiedra(
        Rigidbody piedra,
        out NavMeshHit puntoNavMesh,
        out NavMeshPath camino)
    {
        puntoNavMesh =
            new NavMeshHit();


        camino =
            new NavMeshPath();


        if (piedra == null)
            return false;


        if (agente == null ||
            !agente.isOnNavMesh)
        {
            return false;
        }


        if (!NavMesh.SamplePosition(
                piedra.position,
                out puntoNavMesh,
                distanciaMaximaPiedraANavMesh,
                NavMesh.AllAreas))
        {
            return false;
        }


        if (!agente.CalculatePath(
                puntoNavMesh.position,
                camino))
        {
            return false;
        }


        return camino.status ==
               NavMeshPathStatus.PathComplete;
    }



    // =====================================================
    // NAVMESH + CONEXIONES DE ESCALADA
    // =====================================================

    private bool IntentarCalcularRutaPiedraConConexion(
        Rigidbody piedra,
        out NavMeshHit puntoNavMeshPiedra,
        out NavMeshPath caminoInicial,
        out ConexionEscalada conexionElegida,
        out SentidoConexionEscaladaObjetivo sentidoElegido,
        out Vector3 puntoEntradaElegido)
    {
        conexionElegida =
            null;

        sentidoElegido =
            SentidoConexionEscaladaObjetivo.Ninguno;

        puntoEntradaElegido =
            Vector3.zero;


        // La ruta directa siempre tiene prioridad.
        if (IntentarCalcularRutaPiedra(
                piedra,
                out puntoNavMeshPiedra,
                out caminoInicial))
        {
            return true;
        }


        puntoNavMeshPiedra =
            new NavMeshHit();

        caminoInicial =
            new NavMeshPath();


        if (!usarConexionesEscaladaParaPiedras ||
            piedra == null ||
            agente == null ||
            !agente.enabled ||
            !agente.isOnNavMesh)
        {
            return false;
        }


        if (!NavMesh.SamplePosition(
                piedra.position,
                out puntoNavMeshPiedra,
                distanciaMaximaPiedraANavMesh,
                agente.areaMask))
        {
            return false;
        }


        IReadOnlyList<ConexionEscalada> conexiones =
            ConexionEscalada.ConexionesActivas;


        if (conexiones == null ||
            conexiones.Count == 0)
        {
            return false;
        }


        Vector3 origen =
            agente.nextPosition;

        // El planificador nuevo admite VARIAS conexiones encadenadas.
        // Devuelve solo la primera, para conservar las animaciones actuales.
        if (PlanificadorConexionesArana.BuscarPrimeraConexion(
                origen, puntoNavMeshPiedra.position, agente.areaMask,
                out ConexionEscalada primeraConexion,
                out bool primeraEsSubida,
                out Vector3 primeraEntrada,
                out NavMeshPath caminoPrimerTramo))
        {
            conexionElegida = primeraConexion;
            sentidoElegido = primeraEsSubida
                ? SentidoConexionEscaladaObjetivo.Subir
                : SentidoConexionEscaladaObjetivo.Bajar;
            puntoEntradaElegido = primeraEntrada;
            caminoInicial = caminoPrimerTramo;
            return true;
        }

        float mejorCoste =
            float.PositiveInfinity;


        NavMeshPath mejorCaminoInicial =
            null;


        foreach (ConexionEscalada conexion in conexiones)
        {
            if (conexion == null ||
                !conexion.isActiveAndEnabled)
            {
                continue;
            }


            if (!conexion.IntentarObtenerPuntosNavMesh(
                    agente.areaMask,
                    out NavMeshHit puntoInferior,
                    out NavMeshHit puntoSuperior))
            {
                continue;
            }


            // ---------------------------------------------
            // SUBIR
            // ---------------------------------------------

            NavMeshPath caminoHastaInferior =
                new NavMeshPath();

            NavMeshPath caminoSuperiorAPiedra =
                new NavMeshPath();


            bool puedeLlegarAbajo =
                NavMesh.CalculatePath(
                    origen,
                    puntoInferior.position,
                    agente.areaMask,
                    caminoHastaInferior
                ) &&
                caminoHastaInferior.status ==
                    NavMeshPathStatus.PathComplete;


            bool desdeArribaLlegaAPiedra =
                NavMesh.CalculatePath(
                    puntoSuperior.position,
                    puntoNavMeshPiedra.position,
                    agente.areaMask,
                    caminoSuperiorAPiedra
                ) &&
                caminoSuperiorAPiedra.status ==
                    NavMeshPathStatus.PathComplete;


            if (puedeLlegarAbajo &&
                desdeArribaLlegaAPiedra)
            {
                float coste =
                    CalcularLongitudCamino(
                        caminoHastaInferior
                    ) +
                    CalcularLongitudCamino(
                        caminoSuperiorAPiedra
                    ) +
                    Vector3.Distance(
                        puntoInferior.position,
                        puntoSuperior.position
                    );


                if (coste < mejorCoste)
                {
                    mejorCoste =
                        coste;

                    conexionElegida =
                        conexion;

                    sentidoElegido =
                        SentidoConexionEscaladaObjetivo.Subir;

                    puntoEntradaElegido =
                        puntoInferior.position;

                    mejorCaminoInicial =
                        caminoHastaInferior;
                }
            }


            // ---------------------------------------------
            // BAJAR
            // ---------------------------------------------

            if (!conexion.bidireccional ||
                !conexion.TieneDatosDescenso)
            {
                continue;
            }


            NavMeshPath caminoHastaSuperior =
                new NavMeshPath();

            NavMeshPath caminoInferiorAPiedra =
                new NavMeshPath();


            bool puedeLlegarArriba =
                NavMesh.CalculatePath(
                    origen,
                    puntoSuperior.position,
                    agente.areaMask,
                    caminoHastaSuperior
                ) &&
                caminoHastaSuperior.status ==
                    NavMeshPathStatus.PathComplete;


            bool desdeAbajoLlegaAPiedra =
                NavMesh.CalculatePath(
                    puntoInferior.position,
                    puntoNavMeshPiedra.position,
                    agente.areaMask,
                    caminoInferiorAPiedra
                ) &&
                caminoInferiorAPiedra.status ==
                    NavMeshPathStatus.PathComplete;


            if (puedeLlegarArriba &&
                desdeAbajoLlegaAPiedra)
            {
                float coste =
                    CalcularLongitudCamino(
                        caminoHastaSuperior
                    ) +
                    CalcularLongitudCamino(
                        caminoInferiorAPiedra
                    ) +
                    Vector3.Distance(
                        puntoInferior.position,
                        puntoSuperior.position
                    );


                if (coste < mejorCoste)
                {
                    mejorCoste =
                        coste;

                    conexionElegida =
                        conexion;

                    sentidoElegido =
                        SentidoConexionEscaladaObjetivo.Bajar;

                    puntoEntradaElegido =
                        puntoSuperior.position;

                    mejorCaminoInicial =
                        caminoHastaSuperior;
                }
            }
        }


        if (conexionElegida == null ||
            mejorCaminoInicial == null)
        {
            return false;
        }


        caminoInicial =
            mejorCaminoInicial;


        return true;
    }


    private float CalcularLongitudCamino(
        NavMeshPath camino)
    {
        if (camino == null ||
            camino.corners == null ||
            camino.corners.Length < 2)
        {
            return 0f;
        }


        float longitud =
            0f;


        for (int i = 1;
             i < camino.corners.Length;
             i++)
        {
            longitud +=
                Vector3.Distance(
                    camino.corners[i - 1],
                    camino.corners[i]
                );
        }


        return longitud;
    }


    // =====================================================
    // PIEDRAS IGNORADAS
    // =====================================================

    private bool EstaPiedraTemporalmenteIgnorada(
        Rigidbody piedra)
    {
        if (piedra == null)
            return false;


        if (!piedrasIgnoradasHasta.TryGetValue(
                piedra,
                out float tiempoFin))
        {
            return false;
        }


        if (Time.time >= tiempoFin)
        {
            piedrasIgnoradasHasta.Remove(
                piedra
            );

            return false;
        }


        return true;
    }


    private void MarcarPiedraInaccesible(
        Rigidbody piedra)
    {
        if (piedra == null)
            return;


        piedrasIgnoradasHasta[piedra] =
            Time.time +
            tiempoIgnorarPiedraInaccesible;


        if (gestorPiedras != null)
        {
            gestorPiedras.LiberarReserva(
                piedra,
                this
            );
        }
    }


    private void LimpiarPiedrasIgnoradas()
    {
        if (piedrasIgnoradasHasta.Count == 0)
            return;


        List<Rigidbody> eliminar =
            new List<Rigidbody>();


        foreach (
            KeyValuePair<Rigidbody, float> dato
            in piedrasIgnoradasHasta)
        {
            if (dato.Key == null ||
                Time.time >= dato.Value)
            {
                eliminar.Add(
                    dato.Key
                );
            }
        }


        foreach (Rigidbody piedra in eliminar)
        {
            piedrasIgnoradasHasta.Remove(
                piedra
            );
        }
    }


    // =====================================================
    // ABANDONAR INACCESIBLE
    // =====================================================

    private void AbandonarPiedraInaccesible()
    {
        Rigidbody piedraProblematica =
            piedraObjetivo;


        if (piedraProblematica != null)
        {
            MarcarPiedraInaccesible(
                piedraProblematica
            );
        }


        piedraObjetivo =
            null;


        LimpiarConexionEscaladaObjetivo();


        DetenerAgente();


        estadoActual =
            EstadoBot.Buscando;


        temporizadorBusqueda =
            0f;


        temporizadorRevalidacionObjetivo =
            0f;


        ResetearAntiAtasco();
    }


    // =====================================================
    // IR A LA PIEDRA
    // =====================================================

    private void ComportamientoIrAPiedra()
    {
        if (piedraObjetivo == null)
        {
            CancelarObjetivo();

            return;
        }


        // Si la piedra está en otra isla de NavMesh,
        // primero resolvemos la conexión especial de escalada.
        if (GestionarConexionEscaladaHaciaPiedra())
        {
            return;
        }

        // Replanificación: tras cruzar una pared puede haber otra delante.
        if (conexionEscaladaObjetivo == null &&
            agente != null && agente.enabled && agente.isOnNavMesh &&
            !IntentarCalcularRutaPiedra(piedraObjetivo,
                out NavMeshHit puntoRutaDirecta,
                out NavMeshPath caminoRutaDirecta))
        {
            if (IntentarCalcularRutaPiedraConConexion(piedraObjetivo,
                    out NavMeshHit puntoDestinoRuta,
                    out NavMeshPath caminoRuta,
                    out ConexionEscalada nuevaConexion,
                    out SentidoConexionEscaladaObjetivo nuevoSentido,
                    out Vector3 nuevaEntrada) && nuevaConexion != null)
            {
                conexionEscaladaObjetivo = nuevaConexion;
                sentidoConexionEscaladaObjetivo = nuevoSentido;
                puntoEntradaConexionEscaladaObjetivo = nuevaEntrada;
                agente.isStopped = false;
                agente.SetDestination(nuevaEntrada);
                if (debugConexionesEscalada)
                    LogJuego.Info(name + " | RUTA MULTINIVEL: siguiente conexión " +
                        nuevaConexion.name + " (" + nuevoSentido + ")");
                return;
            }
        }

        // =====================================================
        // PARED ESCALABLE DELANTE
        // =====================================================
        //
        // IMPORTANTE:
        // Si ya tenemos una piedra reservada y el detector ve una pared
        // escalable delante, NO liberamos la piedra y NO buscamos otra.
        //
        // Cuando estamos lo bastante cerca, entramos en el estado
        // PreparandoEscalada. El movimiento real por la pared se añadirá
        // en el siguiente paso.
        // =====================================================

        if (DebePrepararEscalada())
        {
            EntrarEnPreparandoEscalada();

            return;
        }


        // Si ahora otro objeto ha hecho que se mueva mucho,
        // podemos abandonarla y elegir otra.
        if (configuracionBot != null &&
            configuracionBot
                .PiedraEstaDemasiadoMovida(
                    piedraObjetivo))
        {
            if (gestorPiedras != null)
            {
                gestorPiedras.LiberarReserva(
                    piedraObjetivo,
                    this
                );
            }


            piedraObjetivo =
                null;


            DetenerAgente();


            estadoActual =
                EstadoBot.Buscando;


            temporizadorBusqueda =
                0f;


            return;
        }


        temporizadorRevalidacionObjetivo -=
            Time.deltaTime;


        if (temporizadorRevalidacionObjetivo <= 0f)
        {
            temporizadorRevalidacionObjetivo =
                intervaloRevalidacionObjetivo;


            if (!IntentarCalcularRutaPiedra(
                    piedraObjetivo,
                    out NavMeshHit puntoNavMesh,
                    out NavMeshPath camino))
            {
                // Si la ruta de suelo falla pero tenemos una pared
                // escalable delante, conservamos el objetivo. No marcamos
                // la piedra como inaccesible porque precisamente vamos a
                // intentar llegar a ella mediante escalada.
                if (detectorEscalada != null &&
                    detectorEscalada.HayParedEscalable)
                {
                    EntrarEnPreparandoEscalada();

                    return;
                }


                AbandonarPiedraInaccesible();

                return;
            }


            agente.SetDestination(
                puntoNavMesh.position
            );
        }


        float distancia =
            Vector3.Distance(
                transform.position,
                piedraObjetivo.position
            );


        if (distancia <=
            distanciaRecogida)
        {
            RecogerPiedra();
        }
    }


}
