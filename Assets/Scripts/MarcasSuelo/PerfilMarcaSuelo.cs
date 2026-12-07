using System;
using UnityEngine;

/// <summary>
/// Cómo marca el suelo un emisor: qué canal, de qué grosor y con qué fuerza.
/// Solo datos: lo usa EmisorMarcaSuelo, y AsignadorEmisoresSuelo guarda uno por tipo de objeto.
/// </summary>
[Serializable]
public class PerfilMarcaSuelo
{
    [Header("Marca")]
    public CanalMarcaSuelo canal = CanalMarcaSuelo.Caminos;
    [Tooltip("Radio de la marca en metros (si 'Escalar con tamaño' está activo, es una fracción del radio del objeto).")]
    [Min(0.01f)] public float radio = 0.45f;
    [Tooltip("Desgaste añadido por cada metro recorrido. Los caminos aparecen al pasar muchas veces.")]
    [Min(0f)] public float intensidadPorMetro = 0.05f;
    [Tooltip("0 = borde muy difuminado, 1 = borde duro.")]
    [Range(0f, 1f)] public float dureza = 0.2f;

    [Header("Cuándo marca")]
    [Tooltip("Distancia recorrida entre dos sellos (metros). Más bajo = trazo más continuo y más coste.")]
    [Min(0.05f)] public float paso = 0.35f;
    [Tooltip("Velocidad mínima para marcar (m/s). 0 = siempre que se mueva.")]
    [Min(0f)] public float velocidadMinima = 0f;
    [Tooltip("Si tiene CharacterController, solo marca cuando este toca el suelo.")]
    public bool exigirCharacterControllerEnSuelo = true;

    [Header("Búsqueda del suelo")]
    [Tooltip("Lanza el rayo desde el centro de su collider (recomendado para jugador y piedras).")]
    public bool sondearDesdeCollider = true;
    [Tooltip("Sin collider: altura sobre el pivote desde la que se lanza el rayo.")]
    [Min(0f)] public float alturaSondeo = 1f;
    [Tooltip("Distancia extra bajo el objeto a la que todavía se considera que pisa el suelo.")]
    [Min(0.01f)] public float distanciaSuelo = 0.35f;

    [Header("Tamaño")]
    [Tooltip("Multiplica el radio por el radio horizontal del collider (piedras de distinto tamaño).")]
    public bool escalarConTamano = false;

    public PerfilMarcaSuelo Clonar() => (PerfilMarcaSuelo)MemberwiseClone();

    public static PerfilMarcaSuelo Pisadas(float radio, float intensidadPorMetro)
    {
        return new PerfilMarcaSuelo
        {
            canal = CanalMarcaSuelo.Caminos,
            radio = radio,
            intensidadPorMetro = intensidadPorMetro,
            dureza = 0.2f,
            paso = 0.35f
        };
    }

    public static PerfilMarcaSuelo SurcosPiedra()
    {
        return new PerfilMarcaSuelo
        {
            canal = CanalMarcaSuelo.Surcos,
            radio = 0.35f,
            intensidadPorMetro = 0.25f,
            dureza = 0.55f,
            paso = 0.2f,
            velocidadMinima = 0.5f,
            exigirCharacterControllerEnSuelo = false,
            sondearDesdeCollider = true,
            distanciaSuelo = 0.15f,
            escalarConTamano = true
        };
    }
}
