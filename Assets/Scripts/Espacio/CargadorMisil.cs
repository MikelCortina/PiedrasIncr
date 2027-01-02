using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class CargadorMisil : MonoBehaviour
{
    [Header("Configuración de Arrastre Final")]
    [Tooltip("El punto exacto hacia donde será arrastrado el misil")]
    public Transform puntoDestinoMisil;
    [Tooltip("Velocidad a la que el misil es arrastrado hacia el destino")]
    public float velocidadArrastre = 2f;

    [Tooltip("Juego final: segundos que tarda el misil en entrar solo desde donde esté")]
    [Min(0.1f)] public float segundosEntradaSola = 1.4f;

    [Tooltip("Tiempo (en segundos) que espera DESPUÉS de cerrarse las puertas antes de disparar")]
    public float retrasoLanzamiento = 1.5f;

    [Header("Conexiones (Obligatorias)")]
    [Tooltip("Arrastra aquí el script de la Palanca. Si no están abiertas las puertas, no tragará el misil")]
    public PalancaTirador palancaAsociada;
    [Tooltip("Arrastra aquí el Gestor Lunar para disparar el misil original de tu script al terminar")]
    public GestorFasesLunares gestorLunar;

    private bool procesandoMisil = false;

    /// <summary>Hay un misil ya tragado que todavía no ha salido hacia la luna. Para el guardado: aún no cuenta como lanzado.</summary>
    public bool MisilTragado { get; private set; }

    private Rigidbody misilEnZona; // uno suelto delante de las puertas

    // Juego final: un misil suelto en la zona también entra solo en cuanto se abren las puertas.
    private void Update()
    {
        if (misilEnZona == null || !JuegoFinal.Activo || !PuedeRecibirMisil()) return;
        // En la mano va sin colisiones: de ese se encarga AgarreLanzamiento.
        if (misilEnZona.isKinematic || !misilEnZona.detectCollisions) return;
        misilEnZona.isKinematic = true;
        misilEnZona.detectCollisions = false;
        RecibirMisil(misilEnZona.transform);
        misilEnZona = null;
    }

    private static bool EsMisil(Collider other) =>
        other.attachedRigidbody != null && other.attachedRigidbody.CompareTag("Misil");

    private void OnTriggerEnter(Collider other)
    {
        if (EsMisil(other)) misilEnZona = other.attachedRigidbody;

        if (other.CompareTag("Player") || other.CompareTag("MainCamera"))
        {
            AgarreLanzamiento agarre = other.GetComponentInChildren<AgarreLanzamiento>();
            if (agarre != null) agarre.EntrarZonaCarga(this);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (EsMisil(other) && other.attachedRigidbody == misilEnZona) misilEnZona = null;

        if (other.CompareTag("Player") || other.CompareTag("MainCamera"))
        {
            AgarreLanzamiento agarre = other.GetComponentInChildren<AgarreLanzamiento>();
            if (agarre != null) agarre.SalirZonaCarga();
        }
    }

    public bool PuedeRecibirMisil()
    {
        if (procesandoMisil) return false;

        if (palancaAsociada != null && !palancaAsociada.EstanPuertasAbiertas)
        {
            return false;
        }

        return true;
    }

    public void RecibirMisil(Transform misilSuelto)
    {
        if (procesandoMisil) return;
        procesandoMisil = true;

        StartCoroutine(RutinaTragarMisil(misilSuelto));
    }

    private IEnumerator RutinaTragarMisil(Transform misil)
    {
        bool entraSolo = JuegoFinal.Activo;
        Vector3 posicionInicial = misil.position;
        Vector3 escalaInicial = misil.localScale;
        Vector3 destinoPos = puntoDestinoMisil != null ? puntoDestinoMisil.position : misil.position;

        float t = 0f;
        while (t < 1f)
        {
            if (misil == null) { procesandoMisil = false; yield break; }

            if (entraSolo)
            {
                // Arranca despacio, coge velocidad y solo encoge al final, ya entre las puertas.
                t += Time.deltaTime / segundosEntradaSola;
                misil.position = Vector3.Lerp(posicionInicial, destinoPos, Mathf.SmoothStep(0f, 1f, t));
                misil.localScale = Vector3.Lerp(escalaInicial, Vector3.zero, Mathf.InverseLerp(0.75f, 1f, t));
            }
            else
            {
                t += Time.deltaTime * velocidadArrastre;
                misil.position = Vector3.Lerp(misil.position, destinoPos, t);
                misil.localScale = Vector3.Lerp(escalaInicial, Vector3.zero, t);
            }

            yield return null;
        }

        if (misil != null) Destroy(misil.gameObject);
        MisilTragado = true;

        // 1. Damos la orden de cerrar las puertas
        if (palancaAsociada != null)
        {
            palancaAsociada.CerrarPuertasMecanismo();

            // 2. PAUSAMOS la corrutina y esperamos a que las puertas estén completamente cerradas
            yield return new WaitUntil(() => palancaAsociada.EstanPuertasCerradas);
        }

        // 3. NUEVO: Esperamos el tiempo extra que hayas configurado en el inspector
        if (retrasoLanzamiento > 0f)
        {
            yield return new WaitForSeconds(retrasoLanzamiento);
        }

        // 4. Cuando terminan de cerrarse y ha pasado el tiempo de gracia, disparamos el misil lunar
        if (gestorLunar != null)
        {
            // Si el misil anterior aún vuela, espera su turno: antes este se perdía.
            yield return new WaitUntil(() => !gestorLunar.EnTransicion);
            gestorLunar.DispararMisilDesdeCargador();
        }
        MisilTragado = false;

        procesandoMisil = false;
    }
}