using System.Collections;
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instancia;

    // Con varios temblores a la vez, todos parten del mismo sitio: si no, la cámara se quedaba descolocada.
    private int activos;
    private Vector3 posicionOriginal;

    void OnDisable()
    {
        if (activos > 0) transform.localPosition = posicionOriginal;
        activos = 0;
        StopAllCoroutines();
    }

    void Awake()
    {
        if (Instancia == null) Instancia = this;
        else Destroy(this);
    }

    // Método público para llamar al temblor desde cualquier script
    public void Temblar(float duracion, float magnitud)
    {
        magnitud *= PiedrasIncr.Options.PiedrasOptionsService.CameraShake;
        if (magnitud <= 0f) return; // apagado en las opciones
        StartCoroutine(RutinaShake(duracion, magnitud));
    }

    IEnumerator RutinaShake(float duracion, float magnitud)
    {
        if (activos == 0) posicionOriginal = transform.localPosition;
        activos++;
        float tiempoTranscurrido = 0f;

        while (tiempoTranscurrido < duracion)
        {
            // Generamos un desplazamiento aleatorio dentro de una esfera en los ejes X y Y
            float offsetX = Random.Range(-1f, 1f) * magnitud;
            float offsetY = Random.Range(-1f, 1f) * magnitud;

            transform.localPosition = new Vector3(posicionOriginal.x + offsetX, posicionOriginal.y + offsetY, posicionOriginal.z);

            tiempoTranscurrido += Time.deltaTime;
            yield return null;
        }

        // Devolvemos la cámara exactamente a su sitio original
        activos--;
        if (activos == 0) transform.localPosition = posicionOriginal;
    }
}