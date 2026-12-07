using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Escalar la pared, coronar el borde y descender.
// Parte de BotRecolector (partial class): mismo componente, solo repartido en archivos por tema.
public partial class BotRecolector
{
    // =====================================================
    // ENTRAR EN ESCALANDO
    // =====================================================

    private void EntrarEnEscalando()
    {
        if (piedraObjetivo == null)
        {
            return;
        }


        // Guardamos el punto inferior ANTES de desactivar el NavMesh.
        // Si después recogemos una piedra arriba, este será el punto
        // al que regresaremos al terminar el descenso.
        puntoNavMeshInferiorEscalada =
            transform.position;

        datosDescensoDisponibles =
            false;


        // =================================================
        // NAVMESH FUERA DURANTE LA ESCALADA
        // =================================================
        //
        // El NavMesh del escenario está pensado para el suelo. Mientras
        // estamos pegados a una pared vertical movemos el Bot raíz de forma
        // manual. Más adelante, al volver al suelo, reactivaremos el Agent.
        // =================================================

        if (agente != null &&
            agente.enabled)
        {
            if (agente.isOnNavMesh)
            {
                agente.isStopped =
                    true;


                if (agente.hasPath)
                {
                    agente.ResetPath();
                }
            }


            agente.enabled =
                false;
        }


        estadoActual =
            EstadoBot.Escalando;


        entradaEscaladaNaturalEnCurso =
            false;

        tiempoEntradaEscaladaNatural =
            0f;


        posicionInicioMovimientoEscalada =
            transform.position;


        distanciaRecorridaEscalada =
            0f;


        paredPresenteDuranteEscalada =
            true;


        escaladaDetenidaEnPrueba =
            false;


        mensajeFinPruebaEscaladaMostrado =
            false;


        bordeSuperiorDetectado =
            false;

        puntoSueloSuperior =
            Vector3.zero;

        normalSueloSuperior =
            Vector3.up;


        salidaEscaladaPreparada =
            false;

        tiempoSalidaEscalada =
            0f;
        esperandoApoyosDelanteros = false;
        coronacionConApoyos = false;
        apoyosDelanterosDetectadosCoronacion = false;
        temporizadorApoyoDelantero = 0f;
        LiberarApoyosCoronacion();

        navMeshSalidaEncontrado =
            false;

        puntoNavMeshSalida =
            Vector3.zero;


        ResetearAntiAtasco();


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | ESCALANDO | NavMesh desactivado temporalmente. " +
                "Velocidad: " +
                velocidadEscalada.ToString("0.00") +
                " m/s."
            );
        }
    }


    // =====================================================
    // COMPORTAMIENTO ESCALANDO
    // =====================================================

    private void ComportamientoEscalando()
    {
        if (piedraObjetivo == null)
        {
            escaladaDetenidaEnPrueba =
                true;


            if (debugEscalada &&
                !mensajeFinPruebaEscaladaMostrado)
            {
                mensajeFinPruebaEscaladaMostrado =
                    true;


                Debug.LogWarning(
                    name +
                    " | ESCALADA detenida: se perdió la piedra objetivo."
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


        Vector3 direccionSubida =
            ObtenerDireccionSubidaPared(
                normalPared
            );


        if (direccionSubida.sqrMagnitude <
            0.0001f)
        {
            return;
        }


        // Si ya habíamos detectado el borde pero la salida fue detenida
        // (por ejemplo, falta NavMesh), no repetir la búsqueda cada frame.
        if (bordeSuperiorDetectado && escaladaDetenidaEnPrueba)
            return;

        // =================================================
        // CORONACIÓN ANTICIPADA: LOS TARGETS DELANTEROS VEN EL SUELO
        // ANTES DE QUE EL CENTRO DEL CUERPO PIERDA LA PARED.
        // =================================================
        if (usarCoronacionNatural && detectarBordeSuperior &&
            BuscarApoyosDelanterosCoronacion(normalPared,
                out RaycastHit apoyoFL, out RaycastHit apoyoFR))
        {
            bordeSuperiorDetectado = true;
            apoyosDelanterosDetectadosCoronacion = true;
            apoyoDelanteroIzquierdo = apoyoFL.point +
                apoyoFL.normal * gestorPatasArana.pataFL.offsetSuelo;
            apoyoDelanteroDerecho = apoyoFR.point +
                apoyoFR.normal * gestorPatasArana.pataFR.offsetSuelo;
            puntoSueloSuperior = (apoyoFL.point + apoyoFR.point) * 0.5f;
            normalSueloSuperior = (apoyoFL.normal + apoyoFR.normal).normalized;
            escaladaDetenidaEnPrueba = true;

            if (debugEscalada)
                LogJuego.Info(name + " | CORONACIÓN: suelo superior detectado " +
                    "por las patas delanteras. El cuerpo espera sus apoyos.");

            if (salirAutomaticamenteAlDetectarBorde)
                EntrarEnSalidaEscalada();
            return;
        }

        // =================================================
        // COMPROBAR QUE LA PARED SIGUE EXISTIENDO
        // =================================================

        paredPresenteDuranteEscalada =
            ComprobarParedDuranteEscalada(
                normalPared,
                out RaycastHit hitPared
            );


        if (!paredPresenteDuranteEscalada)
        {
            // =================================================
            // PASO 5A: ¿HEMOS LLEGADO AL BORDE SUPERIOR?
            // =================================================
            //
            // De momento NO hacemos todavía la salida completa.
            // Solo comprobamos que:
            // 1) la pared se ha terminado,
            // 2) existe una superficie válida por encima y hacia
            //    el interior de la pared.
            //
            // Si la encontramos, paramos la araña y dejamos el
            // punto guardado para el siguiente subpaso.
            // =================================================

            if (detectarBordeSuperior &&
                ComprobarSueloSuperiorEscalada(
                    normalPared,
                    direccionSubida,
                    out RaycastHit hitSueloSuperior))
            {
                bordeSuperiorDetectado =
                    true;

                puntoSueloSuperior =
                    hitSueloSuperior.point;

                normalSueloSuperior =
                    hitSueloSuperior.normal.normalized;

                escaladaDetenidaEnPrueba =
                    true;


                if (debugEscalada &&
                    !mensajeFinPruebaEscaladaMostrado)
                {
                    mensajeFinPruebaEscaladaMostrado =
                        true;

                    LogJuego.Info(
                        name +
                        " | ESCALADA PASO 5A: BORDE SUPERIOR DETECTADO. " +
                        "Punto = " +
                        puntoSueloSuperior +
                        " | Normal = " +
                        normalSueloSuperior
                    );
                }


                if (salirAutomaticamenteAlDetectarBorde)
                {
                    EntrarEnSalidaEscalada();
                }


                return;
            }


            escaladaDetenidaEnPrueba =
                true;


            if (debugEscalada &&
                !mensajeFinPruebaEscaladaMostrado)
            {
                mensajeFinPruebaEscaladaMostrado =
                    true;


                Debug.LogWarning(
                    name +
                    " | ESCALADA: se terminó la pared, pero NO se encontró " +
                    "una superficie superior válida. Revisa Capa Suelo Salida Escalada " +
                    "y los valores de sondeo."
                );
            }


            return;
        }


        // =================================================
        // LÍMITE TEMPORAL DE ESTA PRUEBA
        // =================================================

        if (limitarDistanciaPruebaEscalada &&
            distanciaRecorridaEscalada >=
                Mathf.Max(
                    0.1f,
                    distanciaMaximaPruebaEscalada
                ))
        {
            escaladaDetenidaEnPrueba =
                true;


            if (debugEscalada &&
                !mensajeFinPruebaEscaladaMostrado)
            {
                mensajeFinPruebaEscaladaMostrado =
                    true;


                LogJuego.Info(
                    name +
                    " | ESCALADA: distancia de prueba completada (" +
                    distanciaRecorridaEscalada.ToString("0.00") +
                    " m). Se queda quieto en la pared."
                );
            }


            return;
        }


        if (escaladaDetenidaEnPrueba)
        {
            return;
        }


        // =================================================
        // SUBIR POR LA PARED
        // =================================================
        //
        // Movemos el Bot raíz en una dirección tangente a la pared.
        // No añadimos componente hacia/desde la pared, por lo que en una
        // pared plana conserva exactamente la separación que acabamos de
        // ajustar durante PreparandoEscalada.
        // =================================================

        float desplazamiento =
            Mathf.Max(
                0f,
                velocidadEscalada
            ) *
            Time.deltaTime;


        transform.position +=
            direccionSubida *
            desplazamiento;


        distanciaRecorridaEscalada =
            Vector3.Distance(
                posicionInicioMovimientoEscalada,
                transform.position
            );


        // =================================================
        // DEBUG
        // =================================================

        if (debugEscalada)
        {
            Vector3 origenDebug =
                spiderVisual != null
                ? spiderVisual.position
                : transform.position;


            Debug.DrawRay(
                origenDebug,
                direccionSubida * 1.0f,
                Color.green
            );


            Debug.DrawRay(
                hitPared.point,
                normalPared * 0.7f,
                Color.cyan
            );


            Debug.DrawLine(
                origenDebug,
                hitPared.point,
                Color.yellow
            );
        }
    }


    // =====================================================
    // DIRECCIÓN DE SUBIDA POR LA PARED
    // =====================================================

    private Vector3 ObtenerDireccionSubidaPared(
        Vector3 normalPared)
    {
        Vector3 direccionSubida =
            Vector3.ProjectOnPlane(
                Vector3.up,
                normalPared
            );


        if (direccionSubida.sqrMagnitude <
            0.0001f)
        {
            if (spiderVisual != null)
            {
                direccionSubida =
                    Vector3.ProjectOnPlane(
                        spiderVisual.forward,
                        normalPared
                    );
            }
        }


        if (direccionSubida.sqrMagnitude <
            0.0001f)
        {
            return Vector3.zero;
        }


        return direccionSubida.normalized;
    }


    // =====================================================
    // COMPROBAR CONTACTO CON LA PARED
    // =====================================================

    private bool ComprobarParedDuranteEscalada(
        Vector3 normalPared,
        out RaycastHit hit)
    {
        Vector3 centroVisual =
            spiderVisual != null
            ? spiderVisual.position
            : transform.position;


        // Sacamos el origen hacia fuera de la superficie y lanzamos
        // el raycast de vuelta hacia la pared.
        Vector3 origen =
            centroVisual +
            normalPared *
            Mathf.Max(
                0f,
                separacionOrigenRaycastEscalada
            );


        Vector3 direccion =
            -normalPared;


        int mascara =
            detectorEscalada != null
            ? detectorEscalada.capaEscalable.value
            : Physics.DefaultRaycastLayers;


        bool encontro =
            Physics.Raycast(
                origen,
                direccion,
                out hit,
                Mathf.Max(
                    0.1f,
                    distanciaComprobacionParedEscalada
                ),
                mascara,
                QueryTriggerInteraction.Ignore
            );


        if (debugEscalada)
        {
            Debug.DrawRay(
                origen,
                direccion *
                Mathf.Max(
                    0.1f,
                    distanciaComprobacionParedEscalada
                ),
                encontro
                    ? Color.yellow
                    : Color.red
            );
        }


        return encontro;
    }


    // =====================================================
    // PASO 5A - BUSCAR SUELO EN EL BORDE SUPERIOR
    // =====================================================

    // Cada pata delantera busca una zona horizontal de la plataforma,
    // y solo damos por válido el apoyo si realmente queda al alcance del IK.
    private bool BuscarApoyosDelanterosCoronacion(
        Vector3 normalPared,
        out RaycastHit hitFL,
        out RaycastHit hitFR)
    {
        hitFL = default;
        hitFR = default;

        if (gestorPatasArana == null ||
            gestorPatasArana.pataFL == null ||
            gestorPatasArana.pataFR == null)
            return false;

        return BuscarApoyoCoronacion(gestorPatasArana.pataFL, normalPared,
                   out hitFL) &&
               BuscarApoyoCoronacion(gestorPatasArana.pataFR, normalPared,
                   out hitFR);
    }

    private bool BuscarApoyoCoronacion(
        PataProcedural pata, Vector3 normalPared, out RaycastHit hit)
    {
        hit = default;
        if (pata == null || pata.objetivo == null)
            return false;

        Vector3 origen = pata.objetivo.position +
            Vector3.up * Mathf.Max(0.1f, alturaSondeoBorde) -
            normalPared.normalized * Mathf.Max(0f, avanceSondeoBorde);

        int mascara = capaSueloSalidaEscalada.value != 0
            ? capaSueloSalidaEscalada.value : Physics.DefaultRaycastLayers;

        bool encontrado = Physics.Raycast(
            origen, Vector3.down, out hit,
            Mathf.Max(0.1f, distanciaRaycastSueloSuperior),
            mascara, QueryTriggerInteraction.Ignore);

        if (debugEscalada)
            Debug.DrawRay(origen, Vector3.down * distanciaRaycastSueloSuperior,
                encontrado ? Color.green : Color.red);

        if (!encontrado || Vector3.Dot(hit.normal, Vector3.up) < 0.65f)
            return false;

        // No confundir la plataforma superior con el suelo inferior.
        if (hit.point.y <= posicionInicioMovimientoEscalada.y + 0.15f)
            return false;

        return pata.PuedeAlcanzarApoyo(
            hit.point + hit.normal * pata.offsetSuelo, 0.97f);
    }

    private void LiberarApoyosCoronacion()
    {
        if (gestorPatasArana == null) return;
        if (gestorPatasArana.pataFL != null)
            gestorPatasArana.pataFL.LiberarApoyoSuperior();
        if (gestorPatasArana.pataFR != null)
            gestorPatasArana.pataFR.LiberarApoyoSuperior();
    }

    private bool ComprobarSueloSuperiorEscalada(
        Vector3 normalPared,
        Vector3 direccionSubida,
        out RaycastHit hitSuelo)
    {
        hitSuelo =
            default;


        if (normalPared.sqrMagnitude <
            0.0001f)
        {
            return false;
        }


        Vector3 centroVisual =
            spiderVisual != null
            ? spiderVisual.position
            : transform.position;


        Vector3 haciaInterior =
            -normalPared.normalized;


        // Nos colocamos virtualmente un poco por encima del cuerpo y
        // un poco hacia el interior de la plataforma. Desde ahí
        // lanzamos un rayo vertical hacia abajo.
        Vector3 origen =
            centroVisual +
            Vector3.up *
            Mathf.Max(
                0f,
                alturaSondeoBorde
            ) +
            haciaInterior *
            Mathf.Max(
                0f,
                avanceSondeoBorde
            );


        int mascara =
            capaSueloSalidaEscalada.value != 0
            ? capaSueloSalidaEscalada.value
            : Physics.DefaultRaycastLayers;


        bool encontro =
            Physics.Raycast(
                origen,
                Vector3.down,
                out hitSuelo,
                Mathf.Max(
                    0.1f,
                    distanciaRaycastSueloSuperior
                ),
                mascara,
                QueryTriggerInteraction.Ignore
            );


        // Para esta primera versión solo aceptamos una superficie
        // razonablemente orientada hacia arriba. Así no confundimos
        // otra pared vertical con el suelo de salida.
        if (encontro)
        {
            float verticalidad =
                Vector3.Dot(
                    hitSuelo.normal.normalized,
                    Vector3.up
                );


            if (verticalidad <
                0.45f)
            {
                encontro =
                    false;
            }
        }


        if (debugEscalada)
        {
            Debug.DrawRay(
                origen,
                Vector3.down *
                Mathf.Max(
                    0.1f,
                    distanciaRaycastSueloSuperior
                ),
                encontro
                    ? Color.green
                    : Color.red
            );


            Debug.DrawRay(
                origen,
                haciaInterior *
                0.35f,
                Color.magenta
            );


            if (encontro)
            {
                Debug.DrawRay(
                    hitSuelo.point,
                    hitSuelo.normal *
                    0.6f,
                    Color.blue
                );
            }
        }


        return encontro;
    }


    // =====================================================
    // PASO 5B - ENTRAR EN SALIDA DE ESCALADA
    // =====================================================

    private void EntrarEnSalidaEscalada()
    {
        if (piedraObjetivo == null ||
            spiderVisual == null ||
            gestorPatasArana == null ||
            normalParedEscalada.sqrMagnitude < 0.0001f)
        {
            return;
        }


        Vector3 normalPared =
            normalParedEscalada.normalized;


        Vector3 haciaInterior =
            -normalPared;


        // Punto aproximado sobre la plataforma.
        Vector3 puntoDeseado =
            puntoSueloSuperior +
            haciaInterior *
            Mathf.Max(
                0f,
                distanciaEntradaSueloSuperior
            );


        // Buscamos NavMesh ANTES de empezar a mover el Bot.
        // Así nunca terminamos la animación en un sitio desde el que
        // luego no podamos reactivar el agente.
        int mascaraAreas =
            agente != null
            ? agente.areaMask
            : NavMesh.AllAreas;


        navMeshSalidaEncontrado =
            NavMesh.SamplePosition(
                puntoDeseado,
                out NavMeshHit hitNavMesh,
                Mathf.Max(
                    0.1f,
                    radioBuscarNavMeshSalida
                ),
                mascaraAreas
            );


        if (navMeshSalidaEncontrado)
        {
            puntoNavMeshSalida =
                hitNavMesh.position;

            posicionObjetivoRaizSalida =
                hitNavMesh.position;
        }
        else
        {
            puntoNavMeshSalida =
                puntoDeseado;

            posicionObjetivoRaizSalida =
                puntoDeseado;

            // El raycast de borde nos da la altura física del suelo.
            posicionObjetivoRaizSalida.y =
                puntoSueloSuperior.y;


            if (exigirNavMeshEnSalida)
            {
                escaladaDetenidaEnPrueba =
                    true;


                if (debugEscalada)
                {
                    Debug.LogWarning(
                        name +
                        " | PASO 5B detenido: hay suelo superior, " +
                        "pero NO se encontró NavMesh cerca del punto de salida. " +
                        "Amplía Radio Buscar NavMesh Salida o revisa el bake del NavMesh."
                    );
                }


                return;
            }
        }


        posicionInicioRaizSalida =
            transform.position;


        posicionInicioLocalVisualSalida =
            spiderVisual.localPosition;

        rotacionInicioLocalVisualSalida =
            spiderVisual.localRotation;


        // Guardamos la pose EXACTA en la que la araña estaba pegada
        // a la pared justo antes de pasar al suelo superior.
        // El descenso reutiliza estos datos para invertir la maniobra.
        puntoRaizParedSuperiorDescenso =
            posicionInicioRaizSalida;

        rotacionRaizParedDescenso =
            transform.rotation;

        posicionLocalVisualParedDescenso =
            posicionInicioLocalVisualSalida;

        rotacionLocalVisualParedDescenso =
            rotacionInicioLocalVisualSalida;


        // Seguridad si por cualquier motivo Start no pudo guardar la pose.
        if (!poseLocalVisualSueloGuardada)
        {
            posicionLocalVisualSuelo =
                Vector3.zero;

            rotacionLocalVisualSuelo =
                Quaternion.identity;

            poseLocalVisualSueloGuardada =
                true;
        }


        tiempoSalidaEscalada =
            0f;

        salidaEscaladaPreparada =
            true;

        escaladaDetenidaEnPrueba =
            false;


        // Preapoyo: primero colocamos los pies delanteros sobre puntos
        // fijos del suelo superior. El cuerpo queda QUIETO mientras tanto.
        coronacionConApoyos = usarCoronacionNatural &&
            apoyosDelanterosDetectadosCoronacion;
        esperandoApoyosDelanteros = coronacionConApoyos;
        temporizadorApoyoDelantero = 0f;

        if (coronacionConApoyos)
        {
            gestorPatasArana.pataFL.FijarApoyoSuperior(apoyoDelanteroIzquierdo);
            gestorPatasArana.pataFR.FijarApoyoSuperior(apoyoDelanteroDerecho);
            gestorPatasArana.pataFL.EstablecerNormalSuperficie(Vector3.up);
            gestorPatasArana.pataFR.EstablecerNormalSuperficie(Vector3.up);
        }
        else
        {
            // Ruta tradicional de seguridad cuando no hay apoyos cercanos.
            gestorPatasArana.IniciarTransicionASuelo(
                duracionTransicionSalidaSuelo);
        }


        estadoActual =
            EstadoBot.SaliendoEscalada;


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | ESCALADA PASO 5B: empieza salida pared -> suelo. " +
                "NavMesh superior encontrado = " +
                navMeshSalidaEncontrado +
                " | Destino = " +
                posicionObjetivoRaizSalida
            );
        }
    }


    // =====================================================
    // PASO 5B - TRANSICIÓN PARED -> SUELO
    // =====================================================

    private void ComportamientoSalidaEscalada()
    {
        if (!salidaEscaladaPreparada ||
            spiderVisual == null)
        {
            return;
        }


        if (piedraObjetivo == null)
        {
            if (debugEscalada)
            {
                Debug.LogWarning(
                    name +
                    " | PASO 5B cancelado: se perdió la piedra objetivo."
                );
            }

            return;
        }


        if (esperandoApoyosDelanteros)
        {
            // El gestor puede ordenar los pasos de las delanteras mientras
            // el cuerpo permanece en la pared, sin elevar su raíz.
            temporizadorApoyoDelantero += Time.deltaTime;
            bool flApoyada = gestorPatasArana.pataFL != null &&
                             gestorPatasArana.pataFL.ApoyoSuperiorAlcanzado;
            bool frApoyada = gestorPatasArana.pataFR != null &&
                             gestorPatasArana.pataFR.ApoyoSuperiorAlcanzado;

            if (flApoyada && frApoyada)
            {
                esperandoApoyosDelanteros = false;
                tiempoSalidaEscalada = 0f;
                gestorPatasArana.IniciarTransicionASueloPorGrupos(
                    duracionTransicionSalidaSuelo);
                if (debugEscalada)
                    LogJuego.Info(name + " | CORONACIÓN: ambas patas delanteras " +
                        "apoyadas; ahora avanza el cuerpo.");
            }
            else if (temporizadorApoyoDelantero >= tiempoMaximoApoyoDelantero)
            {
                // Evitar bloqueo permanente si la geometría no deja
                // completar el paso. Avisar y usar ruta anterior.
                Debug.LogWarning(name + " | CORONACIÓN: apoyo delantero " +
                    "no completado. Se usa salida tradicional; revisa " +
                    "distancia de sondeo y alcance de las patas.");
                esperandoApoyosDelanteros = false;
                coronacionConApoyos = false;
                LiberarApoyosCoronacion();
                tiempoSalidaEscalada = 0f;
                gestorPatasArana.IniciarTransicionASuelo(
                    duracionTransicionSalidaSuelo);
            }
            return;
        }

        tiempoSalidaEscalada +=
            Time.deltaTime;


        float duracion =
            Mathf.Max(
                0.05f,
                duracionTransicionSalidaSuelo
            );


        float tTiempo =
            Mathf.Clamp01(
                tiempoSalidaEscalada /
                duracion
            );


        // Si el Gestor existe, usamos también su progreso para que
        // cuerpo y patas terminen prácticamente al mismo tiempo.
        float tPatas =
            gestorPatasArana != null
            ? gestorPatasArana.ProgresoTransicionSuperficie
            : tTiempo;


        float t =
            Mathf.Clamp01(
                Mathf.Min(
                    tTiempo,
                    tPatas + 0.02f
                )
            );


        float tSuave =
            t * t *
            (3f - 2f * t);


        // =================================================
        // MOVER BOT RAÍZ POR ENCIMA DEL BORDE
        // =================================================

        Vector3 posicionRaiz =
            Vector3.Lerp(
                posicionInicioRaizSalida,
                posicionObjetivoRaizSalida,
                tSuave
            );


        // Con los pies delanteros ya apoyados, el arco vertical debe ser
        // casi nulo: evita elevar el cuerpo innecesariamente.
        float arcoPermitido = coronacionConApoyos
            ? Mathf.Min(alturaArcoSalidaBorde, arcoMaximoCoronacion)
            : alturaArcoSalidaBorde;
        posicionRaiz += Vector3.up *
            Mathf.Sin(Mathf.PI * tSuave) * Mathf.Max(0f, arcoPermitido);


        transform.position =
            posicionRaiz;


        // =================================================
        // DEVOLVER SPIDERVISUAL A SU POSE NORMAL DE SUELO
        // =================================================
        //
        // Usamos LOCAL position/rotation porque el Bot raíz también
        // se está moviendo durante la salida.
        // =================================================

        spiderVisual.localPosition =
            Vector3.Lerp(
                posicionInicioLocalVisualSalida,
                posicionLocalVisualSuelo,
                tSuave
            );


        spiderVisual.localRotation =
            Quaternion.Slerp(
                rotacionInicioLocalVisualSalida,
                rotacionLocalVisualSuelo,
                tSuave
            );


        if (debugEscalada)
        {
            Debug.DrawLine(
                posicionInicioRaizSalida,
                posicionObjetivoRaizSalida,
                Color.green
            );


            Debug.DrawRay(
                transform.position,
                Vector3.up * 0.7f,
                Color.blue
            );


            Debug.DrawRay(
                transform.position,
                -normalParedEscalada.normalized * 0.7f,
                Color.magenta
            );
        }


        bool patasTerminadas =
            gestorPatasArana == null ||
            !gestorPatasArana.TransicionSuperficieEnCurso;


        if (tTiempo >= 1f &&
            patasTerminadas)
        {
            FinalizarSalidaEscalada();
        }
    }


    // =====================================================
    // PASO 5B - FINALIZAR Y VOLVER A NAVMESH
    // =====================================================

    private void FinalizarSalidaEscalada()
    {
        // Posición exacta final.
        transform.position =
            posicionObjetivoRaizSalida;


        if (spiderVisual != null &&
            poseLocalVisualSueloGuardada)
        {
            spiderVisual.localPosition =
                posicionLocalVisualSuelo;

            spiderVisual.localRotation =
                rotacionLocalVisualSuelo;
        }


        if (gestorPatasArana != null)
        {
            gestorPatasArana.RestaurarNormalSuelo();
        }

        // Los targets normales vuelven a tomar el control de las patas.
        LiberarApoyosCoronacion();
        esperandoApoyosDelanteros = false;
        coronacionConApoyos = false;
        apoyosDelanterosDetectadosCoronacion = false;

        // Volvemos a comprobar NavMesh por seguridad porque durante
        // la transición hemos movido manualmente el Transform.
        int mascaraAreas =
            agente != null
            ? agente.areaMask
            : NavMesh.AllAreas;


        bool encontroNavMeshFinal =
            NavMesh.SamplePosition(
                posicionObjetivoRaizSalida,
                out NavMeshHit hitNavFinal,
                Mathf.Max(
                    0.1f,
                    radioBuscarNavMeshSalida
                ),
                mascaraAreas
            );


        if (!encontroNavMeshFinal)
        {
            escaladaDetenidaEnPrueba =
                true;


            if (debugEscalada)
            {
                Debug.LogWarning(
                    name +
                    " | PASO 5B: transición visual completada, " +
                    "pero no se pudo reactivar NavMesh porque no hay superficie navegable cerca."
                );
            }


            return;
        }


        transform.position =
            hitNavFinal.position;

        puntoNavMeshSalida =
            hitNavFinal.position;

        navMeshSalidaEncontrado =
            true;


        // A partir de este momento tenemos una ruta física segura
        // para regresar por la MISMA pared.
        puntoNavMeshSuperiorDescenso =
            hitNavFinal.position;

        datosDescensoDisponibles =
            true;


        if (agente != null)
        {
            if (!agente.enabled)
            {
                agente.enabled =
                    true;
            }


            agente.updateRotation =
                !usarGiroProgresivo;


            agente.speed =
                velocidadBaseAgente;


            if (agente.isOnNavMesh)
            {
                agente.Warp(
                    hitNavFinal.position
                );

                agente.isStopped =
                    false;
            }
        }


        // Limpiar estado temporal de escalada.
        salidaEscaladaPreparada =
            false;

        tiempoSalidaEscalada =
            0f;

        transicionPatasEscaladaSolicitada =
            false;

        mensajeTransicionPatasTerminada =
            false;

        transicionVisualEscaladaPreparada =
            false;

        escaladaDetenidaEnPrueba =
            false;

        bordeSuperiorDetectado =
            false;

        paredPresenteDuranteEscalada =
            false;


        ResetearAntiAtasco();


        // Cruzada una conexión, la ruta debe recalcularse desde la nueva isla.
        LimpiarConexionEscaladaObjetivo();
        bool llevaPiedraSalida = piedraObjetivo != null &&
            puntoAgarre != null && piedraObjetivo.transform.parent == puntoAgarre;
        if (llevaPiedraSalida)
            estadoActual = EstadoBot.LlevandoPiedra;
        else if (piedraObjetivo != null)
        {
            estadoActual = EstadoBot.YendoAPiedra;
            temporizadorRevalidacionObjetivo = 0f;
        }
        else
            estadoActual = EstadoBot.Buscando;


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | ESCALADA PASO 5B COMPLETADO: suelo recuperado, " +
                "NavMesh reactivado y objetivo conservado."
            );
        }
    }


    // =====================================================
    // PASO 6 - INICIAR DESCENSO AUTOMÁTICO
    // =====================================================

    private bool IntentarIniciarDescensoAutomatico()
    {
        if (!permitirDescensoAutomatico ||
            !datosDescensoDisponibles ||
            piedraObjetivo == null ||
            agente == null ||
            !agente.enabled ||
            !agente.isOnNavMesh)
        {
            return false;
        }


        // El punto superior guardado pertenece al NavMesh en el que
        // terminamos la subida. Volvemos primero a ese punto.
        if (!NavMesh.SamplePosition(
                puntoNavMeshSuperiorDescenso,
                out NavMeshHit hitSuperior,
                Mathf.Max(
                    0.1f,
                    radioNavMeshDescenso
                ),
                agente.areaMask))
        {
            if (debugEscalada)
            {
                Debug.LogWarning(
                    name +
                    " | DESCENSO: no se encuentra el NavMesh superior guardado."
                );
            }


            return false;
        }


        NavMeshPath caminoBorde =
            new NavMeshPath();


        bool puedeVolverAlBorde =
            agente.CalculatePath(
                hitSuperior.position,
                caminoBorde
            ) &&
            caminoBorde.status ==
                NavMeshPathStatus.PathComplete;


        if (!puedeVolverAlBorde)
        {
            if (debugEscalada)
            {
                Debug.LogWarning(
                    name +
                    " | DESCENSO: no hay ruta hasta el borde por el que subió."
                );
            }


            return false;
        }


        puntoNavMeshSuperiorDescenso =
            hitSuperior.position;


        estadoActual =
            EstadoBot.YendoABordeDescenso;


        agente.isStopped =
            false;


        agente.SetDestination(
            puntoNavMeshSuperiorDescenso
        );


        ResetearAntiAtasco();


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | DESCENSO PASO 6: destino inferior en otra isla de NavMesh. " +
                "Regresa al borde de la misma pared."
            );
        }


        return true;
    }


    // =====================================================
    // PASO 6A - VOLVER AL BORDE SUPERIOR
    // =====================================================

    private void ComportamientoYendoABordeDescenso()
    {
        MantenerPiedraEnAgarre();


        if (!datosDescensoDisponibles ||
            piedraObjetivo == null ||
            agente == null ||
            !agente.enabled ||
            !agente.isOnNavMesh)
        {
            return;
        }


        float distancia =
            Vector3.Distance(
                transform.position,
                puntoNavMeshSuperiorDescenso
            );


        bool llegoPorDistancia =
            distancia <=
            Mathf.Max(
                0.05f,
                distanciaLlegadaBordeDescenso
            );


        bool llegoPorNavMesh =
            !agente.pathPending &&
            agente.hasPath &&
            agente.remainingDistance <=
            Mathf.Max(
                distanciaLlegadaBordeDescenso,
                agente.stoppingDistance +
                0.05f
            );


        if (llegoPorDistancia ||
            llegoPorNavMesh)
        {
            EntrarEnPreparandoDescenso();

            return;
        }


        if (!agente.pathPending &&
            (!agente.hasPath ||
             agente.pathStatus !=
                NavMeshPathStatus.PathComplete))
        {
            NavMeshPath camino =
                new NavMeshPath();


            if (agente.CalculatePath(
                    puntoNavMeshSuperiorDescenso,
                    camino) &&
                camino.status ==
                    NavMeshPathStatus.PathComplete)
            {
                agente.SetDestination(
                    puntoNavMeshSuperiorDescenso
                );
            }
        }
    }


    // =====================================================
    // PASO 6B - SUELO SUPERIOR -> PARED
    // =====================================================

    private void EntrarEnPreparandoDescenso()
    {
        if (!datosDescensoDisponibles ||
            piedraObjetivo == null ||
            spiderVisual == null ||
            gestorPatasArana == null ||
            normalParedEscalada.sqrMagnitude <
                0.0001f)
        {
            return;
        }


        if (agente != null &&
            agente.enabled)
        {
            if (agente.isOnNavMesh)
            {
                agente.isStopped =
                    true;


                if (agente.hasPath)
                {
                    agente.ResetPath();
                }
            }


            agente.enabled =
                false;
        }


        posicionInicioRaizEntradaDescenso =
            transform.position;

        rotacionInicioRaizEntradaDescenso =
            transform.rotation;


        posicionInicioLocalVisualEntradaDescenso =
            spiderVisual.localPosition;

        rotacionInicioLocalVisualEntradaDescenso =
            spiderVisual.localRotation;


        // La pose guardada corresponde a la SUBIDA, con la araña mirando
        // hacia arriba. Para bajar mantenemos el mismo Up apoyado en la pared,
        // pero invertimos su Forward 180º alrededor de su eje local Y.
        rotacionLocalVisualParedDescensoCabezaPrimero =
            bajarCabezaPrimero
            ? rotacionLocalVisualParedDescenso *
              Quaternion.Euler(0f, 180f, 0f)
            : rotacionLocalVisualParedDescenso;


        tiempoTransicionDescenso =
            0f;

        descensoPreparado =
            true;


        gestorPatasArana.IniciarTransicionSuperficie(
            normalParedEscalada.normalized,
            duracionEntradaDescenso
        );


        estadoActual =
            EstadoBot.PreparandoDescenso;


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | DESCENSO PASO 6B: transición suelo superior -> pared."
            );
        }
    }


    private void ComportamientoPreparandoDescenso()
    {
        if (!descensoPreparado ||
            spiderVisual == null)
        {
            return;
        }


        MantenerPiedraEnAgarre();


        tiempoTransicionDescenso +=
            Time.deltaTime;


        float duracion =
            Mathf.Max(
                0.05f,
                duracionEntradaDescenso
            );


        float tTiempo =
            Mathf.Clamp01(
                tiempoTransicionDescenso /
                duracion
            );


        float tPatas =
            gestorPatasArana != null
            ? gestorPatasArana.ProgresoTransicionSuperficie
            : tTiempo;


        float t =
            Mathf.Clamp01(
                Mathf.Min(
                    tTiempo,
                    tPatas + 0.02f
                )
            );


        float tSuave =
            t * t *
            (3f - 2f * t);


        Vector3 posicionRaiz =
            Vector3.Lerp(
                posicionInicioRaizEntradaDescenso,
                puntoRaizParedSuperiorDescenso,
                tSuave
            );


        // Repetimos el pequeño arco del Paso 5B para salvar
        // el canto de la plataforma al volver a la pared.
        posicionRaiz +=
            Vector3.up *
            Mathf.Sin(
                Mathf.PI * tSuave
            ) *
            Mathf.Max(
                0f,
                alturaArcoSalidaBorde
            );


        transform.position =
            posicionRaiz;


        transform.rotation =
            Quaternion.Slerp(
                rotacionInicioRaizEntradaDescenso,
                rotacionRaizParedDescenso,
                tSuave
            );


        spiderVisual.localPosition =
            Vector3.Lerp(
                posicionInicioLocalVisualEntradaDescenso,
                posicionLocalVisualParedDescenso,
                tSuave
            );


        spiderVisual.localRotation =
            Quaternion.Slerp(
                rotacionInicioLocalVisualEntradaDescenso,
                rotacionLocalVisualParedDescensoCabezaPrimero,
                tSuave
            );


        if (debugEscalada)
        {
            Debug.DrawLine(
                posicionInicioRaizEntradaDescenso,
                puntoRaizParedSuperiorDescenso,
                Color.magenta
            );
        }


        bool patasTerminadas =
            gestorPatasArana == null ||
            !gestorPatasArana.TransicionSuperficieEnCurso;


        if (tTiempo >= 1f &&
            patasTerminadas)
        {
            transform.position =
                puntoRaizParedSuperiorDescenso;

            transform.rotation =
                rotacionRaizParedDescenso;


            spiderVisual.localPosition =
                posicionLocalVisualParedDescenso;

            spiderVisual.localRotation =
                rotacionLocalVisualParedDescensoCabezaPrimero;


            tiempoTransicionDescenso =
                0f;


            estadoActual =
                EstadoBot.Descendiendo;


            if (debugEscalada)
            {
                LogJuego.Info(
                    name +
                    " | DESCENSO PASO 6C: empieza la bajada manual por la pared. " +
                    (bajarCabezaPrimero
                        ? "Cabeza orientada hacia abajo."
                        : "Orientación original de subida.")
                );
            }
        }
    }


    // =====================================================
    // PASO 6C - BAJAR POR LA PARED
    // =====================================================

    private void ComportamientoDescendiendo()
    {
        if (!datosDescensoDisponibles ||
            piedraObjetivo == null)
        {
            return;
        }


        MantenerPiedraEnAgarre();


        // Seguridad adicional: en cuanto estamos en 6C, la araña debe
        // mirar físicamente hacia el suelo, no reutilizar la orientación
        // de subida ni dejar que otro sistema la corrija.
        if (bloquearOrientacionDescenso &&
            bajarCabezaPrimero &&
            spiderVisual != null &&
            normalParedEscalada.sqrMagnitude > 0.0001f)
        {
            Vector3 normalPared =
                normalParedEscalada.normalized;

            Vector3 direccionBajada =
                -ObtenerDireccionSubidaPared(
                    normalPared
                );

            if (direccionBajada.sqrMagnitude > 0.0001f)
            {
                spiderVisual.rotation =
                    Quaternion.LookRotation(
                        direccionBajada.normalized,
                        normalPared
                    );
            }
        }


        float distanciaRestante =
            Vector3.Distance(
                transform.position,
                puntoNavMeshInferiorEscalada
            );


        // No esperamos a que el centro del Bot llegue al suelo.
        // Empezamos la transición un poco antes para que las patas delanteras
        // puedan buscar apoyo horizontal mientras el cuerpo sigue mirando abajo.
        if (distanciaRestante <=
            Mathf.Max(
                0.10f,
                distanciaInicioSalidaNaturalDescenso
            ))
        {
            EntrarEnSaliendoDescenso();

            return;
        }


        float paso =
            Mathf.Max(
                0.05f,
                velocidadDescenso
            ) *
            Time.deltaTime;


        transform.position =
            Vector3.MoveTowards(
                transform.position,
                puntoNavMeshInferiorEscalada,
                paso
            );


        if (debugEscalada)
        {
            Debug.DrawLine(
                transform.position,
                puntoNavMeshInferiorEscalada,
                Color.yellow
            );


            Debug.DrawRay(
                transform.position,
                -ObtenerDireccionSubidaPared(
                    normalParedEscalada.normalized
                ) * 0.8f,
                Color.green
            );
        }
    }


    // =====================================================
    // PASO 6D - PARED -> SUELO INFERIOR
    // =====================================================

    private void EntrarEnSaliendoDescenso()
    {
        if (spiderVisual == null ||
            normalParedEscalada.sqrMagnitude < 0.0001f)
        {
            return;
        }


        posicionInicioRaizSalidaDescenso =
            transform.position;

        rotacionInicioRaizSalidaDescenso =
            transform.rotation;


        posicionInicioLocalVisualEntradaDescenso =
            spiderVisual.localPosition;

        rotacionInicioLocalVisualEntradaDescenso =
            spiderVisual.localRotation;


        rotacionInicioVisualMundoSalidaDescenso =
            spiderVisual.rotation;


        Vector3 normalPared =
            normalParedEscalada.normalized;


        // Objetivo visual NATURAL al llegar al suelo:
        //
        // forward = alejándose de la pared, sobre el suelo
        // up      = Vector3.up
        //
        // Así la araña no hace ningún giro lateral extraño:
        // pasa de mirar hacia ABAJO a mirar hacia DELANTE.
        rotacionObjetivoVisualMundoSalidaDescenso =
            Quaternion.LookRotation(
                normalPared,
                Vector3.up
            );


        // Calculamos qué rotación debe tener el Bot raíz para que,
        // al restaurar la pose local normal de SpiderVisual, el resultado
        // mundial siga siendo exactamente "mirando hacia delante".
        rotacionObjetivoRaizSalidaDescenso =
            rotacionObjetivoVisualMundoSalidaDescenso *
            Quaternion.Inverse(
                rotacionLocalVisualSuelo
            );


        tiempoTransicionDescenso =
            0f;


        // IMPORTANTE:
        // Aquí NO usamos IniciarTransicionASuelo(), porque esa función
        // cambiaría las seis patas a la vez.
        //
        // En este paso vamos a hacerlo por grupos:
        // delanteras -> medias -> traseras.
        estadoActual =
            EstadoBot.SaliendoDescenso;


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | DESCENSO PASO 6D: empieza salida natural. " +
                "Primero apoyan patas delanteras; después baja el cuerpo."
            );
        }
    }


    private void ComportamientoSaliendoDescenso()
    {
        if (spiderVisual == null ||
            normalParedEscalada.sqrMagnitude < 0.0001f)
        {
            return;
        }


        MantenerPiedraEnAgarre();


        tiempoTransicionDescenso +=
            Time.deltaTime;


        float duracion =
            Mathf.Max(
                0.05f,
                duracionSalidaDescenso
            );


        float t =
            Mathf.Clamp01(
                tiempoTransicionDescenso /
                duracion
            );


        // =================================================
        // 1. PATAS: DELANTERAS -> MEDIAS -> TRASERAS
        // =================================================
        //
        // Esto permite que durante unos instantes las patas delanteras
        // ya estén buscando el suelo mientras las traseras todavía
        // consideran la pared como superficie de apoyo.
        // =================================================

        AplicarNormalesSalidaDescensoPorFases(
            t
        );


        // =================================================
        // 2. CUERPO
        // =================================================
        //
        // Dejamos una pequeña ventaja a las patas delanteras.
        // El cuerpo empieza a bajar/girar un poco después.
        // =================================================

        float tCuerpo =
            Mathf.InverseLerp(
                0.12f,
                1f,
                t
            );


        tCuerpo =
            Mathf.Clamp01(
                tCuerpo
            );


        float tSuave =
            tCuerpo *
            tCuerpo *
            (3f - 2f * tCuerpo);


        // El Bot raíz termina exactamente en el punto inferior seguro
        // que guardamos antes de empezar la subida.
        transform.position =
            Vector3.Lerp(
                posicionInicioRaizSalidaDescenso,
                puntoNavMeshInferiorEscalada,
                tSuave
            );


        // La raíz puede reajustar su orientación internamente, pero el
        // SpiderVisual se controla EN MUNDO para evitar giros raros.
        transform.rotation =
            Quaternion.Slerp(
                rotacionInicioRaizSalidaDescenso,
                rotacionObjetivoRaizSalidaDescenso,
                tSuave
            );


        // Recuperamos progresivamente el offset normal de suelo.
        spiderVisual.localPosition =
            Vector3.Lerp(
                posicionInicioLocalVisualEntradaDescenso,
                posicionLocalVisualSuelo,
                tSuave
            );


        // MUY IMPORTANTE:
        // visualmente solo hacemos el movimiento natural:
        //
        // cabeza abajo
        //      ->
        // cabeza hacia delante sobre el suelo
        //
        // Sin volver a mirar hacia arriba ni girar de lado.
        spiderVisual.rotation =
            Quaternion.Slerp(
                rotacionInicioVisualMundoSalidaDescenso,
                rotacionObjetivoVisualMundoSalidaDescenso,
                tSuave
            );


        if (debugEscalada)
        {
            Debug.DrawRay(
                spiderVisual.position,
                spiderVisual.forward * 0.8f,
                Color.green
            );


            Debug.DrawRay(
                spiderVisual.position,
                spiderVisual.up * 0.6f,
                Color.blue
            );
        }


        if (t >= 1f)
        {
            // Estado final exacto.
            transform.position =
                puntoNavMeshInferiorEscalada;

            transform.rotation =
                rotacionObjetivoRaizSalidaDescenso;


            spiderVisual.localPosition =
                posicionLocalVisualSuelo;

            spiderVisual.localRotation =
                rotacionLocalVisualSuelo;


            if (gestorPatasArana != null)
            {
                gestorPatasArana.RestaurarNormalSuelo();
            }


            FinalizarDescenso();
        }
    }


    // =====================================================
    // PASO 6D - APOYO DE PATAS POR FASES
    // =====================================================

    private void AplicarNormalesSalidaDescensoPorFases(
        float progreso)
    {
        if (gestorPatasArana == null ||
            normalParedEscalada.sqrMagnitude < 0.0001f)
        {
            return;
        }


        Vector3 normalPared =
            normalParedEscalada.normalized;


        float tDelanteras =
            Suavizar01(
                Mathf.InverseLerp(
                    0.00f,
                    0.38f,
                    progreso
                )
            );


        float tMedias =
            Suavizar01(
                Mathf.InverseLerp(
                    0.25f,
                    0.72f,
                    progreso
                )
            );


        float tTraseras =
            Suavizar01(
                Mathf.InverseLerp(
                    0.55f,
                    1.00f,
                    progreso
                )
            );


        Vector3 normalDelante =
            Vector3.Slerp(
                normalPared,
                Vector3.up,
                tDelanteras
            ).normalized;


        Vector3 normalMedia =
            Vector3.Slerp(
                normalPared,
                Vector3.up,
                tMedias
            ).normalized;


        Vector3 normalTrasera =
            Vector3.Slerp(
                normalPared,
                Vector3.up,
                tTraseras
            ).normalized;


        // Delanteras primero.
        if (gestorPatasArana.pataFL != null)
            gestorPatasArana.pataFL.EstablecerNormalSuperficie(
                normalDelante
            );

        if (gestorPatasArana.pataFR != null)
            gestorPatasArana.pataFR.EstablecerNormalSuperficie(
                normalDelante
            );


        // Medias después.
        if (gestorPatasArana.pataML != null)
            gestorPatasArana.pataML.EstablecerNormalSuperficie(
                normalMedia
            );

        if (gestorPatasArana.pataMR != null)
            gestorPatasArana.pataMR.EstablecerNormalSuperficie(
                normalMedia
            );


        // Traseras al final.
        if (gestorPatasArana.pataBL != null)
            gestorPatasArana.pataBL.EstablecerNormalSuperficie(
                normalTrasera
            );

        if (gestorPatasArana.pataBR != null)
            gestorPatasArana.pataBR.EstablecerNormalSuperficie(
                normalTrasera
            );
    }


    private float Suavizar01(
        float t)
    {
        t =
            Mathf.Clamp01(
                t
            );


        return
            t *
            t *
            (3f - 2f * t);
    }


    // =====================================================
    // PASO 6E - RECUPERAR NAVMESH INFERIOR
    // =====================================================

    private void FinalizarDescenso()
    {
        int mascaraAreas =
            agente != null
            ? agente.areaMask
            : NavMesh.AllAreas;


        bool encontroNavMesh =
            NavMesh.SamplePosition(
                puntoNavMeshInferiorEscalada,
                out NavMeshHit hitInferior,
                Mathf.Max(
                    0.1f,
                    radioNavMeshDescenso
                ),
                mascaraAreas
            );


        if (!encontroNavMesh)
        {
            if (debugEscalada)
            {
                Debug.LogWarning(
                    name +
                    " | DESCENSO: llegó abajo, pero no encontró NavMesh inferior."
                );
            }


            return;
        }


        transform.position =
            hitInferior.position;


        if (spiderVisual != null &&
            poseLocalVisualSueloGuardada)
        {
            spiderVisual.localPosition =
                posicionLocalVisualSuelo;

            spiderVisual.localRotation =
                rotacionLocalVisualSuelo;
        }


        if (gestorPatasArana != null)
        {
            gestorPatasArana.RestaurarNormalSuelo();
        }


        if (agente != null)
        {
            if (!agente.enabled)
            {
                agente.enabled =
                    true;
            }


            agente.updateRotation =
                !usarGiroProgresivo;


            agente.speed =
                velocidadBaseAgente;


            if (agente.isOnNavMesh)
            {
                agente.Warp(
                    hitInferior.position
                );

                agente.isStopped =
                    false;
            }
        }


        descensoPreparado =
            false;

        tiempoTransicionDescenso =
            0f;

        datosDescensoDisponibles =
            false;

        escaladaDetenidaEnPrueba =
            false;

        bordeSuperiorDetectado =
            false;

        paredPresenteDuranteEscalada =
            false;


        ResetearAntiAtasco();
        LimpiarConexionEscaladaObjetivo();

        // El descenso puede haberse iniciado llevando una piedra
        // o simplemente para llegar hasta una piedra reservada abajo.
        bool llevaPiedra =
            piedraObjetivo != null &&
            puntoAgarre != null &&
            piedraObjetivo.transform.parent ==
                puntoAgarre;


        if (llevaPiedra)
        {
            estadoActual =
                EstadoBot.LlevandoPiedra;
        }
        else if (piedraObjetivo != null)
        {
            estadoActual =
                EstadoBot.YendoAPiedra;

            temporizadorRevalidacionObjetivo =
                0f;
        }
        else
        {
            estadoActual =
                EstadoBot.Buscando;
        }


        if (debugEscalada)
        {
            LogJuego.Info(
                name +
                " | DESCENSO PASO 6 COMPLETADO: NavMesh inferior recuperado. " +
                "Continúa con la misma piedra hacia su destino."
            );
        }
    }


}
