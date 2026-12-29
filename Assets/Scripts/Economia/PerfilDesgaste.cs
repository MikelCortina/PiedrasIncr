using UnityEngine;

/// <summary>
/// Cómo se desgasta un tipo de objeto. Cada objeto (piedra, y en el futuro otros) puede llevar su propio perfil
/// en DesgastePiedra.perfil; si no lleva ninguno usa el de la piedra:
///   1) un asset llamado "PerfilDesgastePiedra" dentro de cualquier carpeta Resources, si existe;
///   2) si no, los valores por defecto de esta clase (6 patadas = 100 %).
/// Crear uno: botón derecho en Project > Create > PiedrasIncr > Perfil de desgaste.
///
/// El desgaste va por PATADAS: la patada k de N deja la piedra en curvaProgreso(k / N).
/// La curva por defecto quita trozos grandes al principio (se rompen las esquinas) y pule menos al final:
/// 24 % · 46 % · 65 % · 81 % · 93 % · 100 %.
///
/// La unidad común es la DUREZA (una patada sin mejoras quita 1): todo lo que desgasta pasa por
/// DesgastePiedra.QuitarDureza. Las botas no cambian la dureza de la piedra: hacen que cada patada quite más.
/// </summary>
[CreateAssetMenu(fileName = "PerfilDesgastePiedra", menuName = "PiedrasIncr/Perfil de desgaste")]
public class PerfilDesgaste : ScriptableObject
{
    [Header("Patadas")]
    [Tooltip("Dureza de la piedra: patadas sin mejoras que hacen falta para llegar al 100 %.")]
    [Min(1)] public int patadasParaCompletar = 6;
    [Tooltip("X = patadas dadas / patadas necesarias (0..1). Y = desgaste (0..1). Debe ir de (0,0) a (1,1) y subir siempre.")]
    public AnimationCurve curvaProgreso = CurvaPorDefecto();
    [Tooltip("Segundos mínimos entre dos patadas que cuentan en la MISMA piedra (que spamear contra una pared no la complete en medio segundo).")]
    [Min(0f)] public float segundosMinimosEntrePatadas = 0.2f;

    [Header("Otras fuentes de desgaste")]
    [Tooltip("Desgaste por metros rodando o arrastrada.")]
    public bool desgastePorRodar = false;
    [Tooltip("Desgaste al chocar con el suelo o paredes (deforma la malla en el punto de contacto).")]
    public bool desgastePorChoques = false;
    [Tooltip("Desgaste mientras está dentro de un torbellino.")]
    public bool desgastePorTorbellino = false;
    [Tooltip("Procesadoras y máquinas de erosión (pulido uniforme).")]
    public bool desgastePorMaquinas = true;

    [Header("Forma al patear")]
    [Tooltip("Cuánto se concentra el trozo que salta en el lado golpeado (más alto = mordisco más localizado).")]
    [Range(0.5f, 8f)] public float concentracionGolpe = 2.5f;
    [Tooltip("Parte de cada patada que se reparte por toda la piedra (0 = solo el lado golpeado).")]
    [Range(0f, 1f)] public float repartoGlobal = 0.15f;
    [Tooltip("Cuánto se priorizan las esquinas y salientes (lo que más sobresale salta antes).")]
    [Range(0f, 3f)] public float prioridadSalientes = 1.2f;
    [Tooltip("Irregularidad de los trozos que saltan (0 = corte limpio).")]
    [Range(0f, 1f)] public float irregularidadTrozos = 0.6f;
    [Tooltip("Tamaño del ruido de los trozos (más alto = trozos más pequeños).")]
    [Min(0.1f)] public float escalaTrozos = 3f;

    [Header("Feedback de cada patada")]
    [Tooltip("Duración de la animación de la malla al recibir la patada (s).")]
    [Min(0f)] public float duracionAnimacion = 0.16f;
    [Tooltip("Aplastamiento momentáneo de la piedra en la dirección de la patada.")]
    [Range(0f, 0.4f)] public float aplastamiento = 0.12f;
    public bool esquirlas = true;
    [Min(0)] public int esquirlasMinimas = 3;
    [Min(0)] public int esquirlasMaximas = 9;
    [Tooltip("Texto encima de la piedra al patearla (patadas y %).")]
    public bool textoProgreso = false;
    public bool sonido = true;
    [Range(0f, 1f)] public float volumen = 0.55f;

    // ---------------------------------------------------------------- Mejoras (futuro)

    /// <summary>
    /// Patadas de menos para TODOS los perfiles (mejoras de botas, objetivos...). Se pone desde fuera;
    /// las patadas necesarias nunca bajan de 1.
    /// </summary>
    public static int PatadasMenosGlobal { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        PatadasMenosGlobal = 0;
        piedraPorDefecto = null;
    }

    public int PatadasNecesarias => Mathf.Max(1, patadasParaCompletar - PatadasMenosGlobal);

    /// <summary>Dureza total de la piedra. No depende de las botas: es la misma para todas las armas.</summary>
    public float Dureza => Mathf.Max(1, patadasParaCompletar);

    /// <summary>Dureza que quita una patada: 1 sin botas; con botas, lo justo para completarla en 'PatadasNecesarias'.</summary>
    public float DurezaPorPatada => Dureza / PatadasNecesarias;

    // ---------------------------------------------------------------- Cálculo

    /// <summary>Desgaste (0..1) tras dar 'patadas' patadas desde 0 (admite fracciones).</summary>
    public float DesgasteTrasPatadas(float patadas)
    {
        float t = Mathf.Clamp01(patadas / PatadasNecesarias);
        if (t >= 0.9999f) return 1f;
        return Mathf.Clamp01(Evaluar(t));
    }

    /// <summary>Patadas equivalentes (con fracción) a un desgaste dado. Sirve si una máquina ya pulió algo.</summary>
    public float PatadasEquivalentes(float desgaste)
    {
        float patadas = Avance(desgaste) * PatadasNecesarias;
        float entero = Mathf.Round(patadas);
        if (Mathf.Abs(patadas - entero) < 0.02f) patadas = entero; // redondeos de la búsqueda
        return patadas;
    }

    // Parte de la dureza ya quitada (0..1) para un desgaste dado: la curva al revés. Sin redondear, para que el
    // daño continuo (muy poca dureza por frame) no se quede atascado en los números enteros.
    private float Avance(float desgaste)
    {
        if (desgaste <= 0f) return 0f;
        if (desgaste >= 0.9999f) return 1f;

        float lo = 0f, hi = 1f;
        for (int i = 0; i < 24; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (Evaluar(mid) < desgaste) lo = mid; else hi = mid;
        }
        return (lo + hi) * 0.5f;
    }

    /// <summary>
    /// Desgaste que queda al quitar 'dureza' a una piedra con 'desgasteActual'.
    /// Va por la misma curva que las patadas: quitar 3 de golpe deja la piedra igual que quitar 1 tres veces.
    /// </summary>
    public float DesgasteTrasDureza(float desgasteActual, float dureza)
    {
        if (dureza <= 0f) return desgasteActual;
        float avance = Avance(desgasteActual) + dureza / Dureza;
        return Mathf.Max(desgasteActual, DesgasteTrasPatadas(avance * PatadasNecesarias));
    }

    private float Evaluar(float t)
    {
        if (curvaProgreso == null || curvaProgreso.length < 2) return t;
        return curvaProgreso.Evaluate(t);
    }

    /// <summary>1 - (1 - t)^1,5: trozos grandes al principio, pulido fino al final.</summary>
    public static AnimationCurve CurvaPorDefecto()
    {
        const int muestras = 13;
        Keyframe[] claves = new Keyframe[muestras];
        for (int i = 0; i < muestras; i++)
        {
            float t = i / (float)(muestras - 1);
            float valor = 1f - Mathf.Pow(1f - t, 1.5f);
            float pendiente = 1.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - t));
            claves[i] = new Keyframe(t, valor, pendiente, pendiente);
        }
        return new AnimationCurve(claves);
    }

    // ---------------------------------------------------------------- Perfil de la piedra

    private static PerfilDesgaste piedraPorDefecto;

    /// <summary>Perfil de las piedras normales: Resources/PerfilDesgastePiedra o, si no existe, los valores por defecto.</summary>
    public static PerfilDesgaste PiedraPorDefecto
    {
        get
        {
            if (piedraPorDefecto != null) return piedraPorDefecto;
            piedraPorDefecto = Resources.Load<PerfilDesgaste>("PerfilDesgastePiedra");
            if (piedraPorDefecto == null)
            {
                piedraPorDefecto = CreateInstance<PerfilDesgaste>();
                piedraPorDefecto.name = "PerfilDesgastePiedra (por defecto)";
                piedraPorDefecto.hideFlags = HideFlags.DontSave;
            }
            return piedraPorDefecto;
        }
    }

    private void OnValidate()
    {
        if (esquirlasMaximas < esquirlasMinimas) esquirlasMaximas = esquirlasMinimas;
    }
}
