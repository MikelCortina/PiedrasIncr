using UnityEngine;

/// <summary>
/// Un tipo de piedra del juego final (lunar, arenisca, hielo...). Un asset por tipo, en Resources/TiposPiedra.
/// Añadir o ajustar un tipo es tocar su asset: ningún script tiene una lista de tipos escrita a mano.
/// Crear uno: botón derecho en Project > Create > PiedrasIncr > Tipo de piedra.
/// </summary>
[CreateAssetMenu(fileName = "TipoPiedra", menuName = "PiedrasIncr/Tipo de piedra")]
public class TipoPiedra : ScriptableObject
{
    [Tooltip("Orden de aparición: 1 = la primera. El misil N pide el tipo N y la luna suelta el N+1.")]
    [Min(1)] public int numero = 1;
    public string nombre = "Lunar";
    public string nombreIngles = "Lunar";

    [Header("Números")]
    [Tooltip("Golpes normales (de dureza 1) para llegar al 100 %.")]
    [Min(1)] public int dureza = 6;
    [Tooltip("Monedas que paga el agujero.")]
    [Min(0)] public int monedas = 5;
    [Tooltip("Litros que echa al tanque.")]
    [Min(0f)] public float litros = 100f;

    [Header("Aspecto")]
    [Tooltip("Material del exterior. Vacío = el de la piedra normal teñido con 'color' (provisional hasta tener el arte).")]
    public Material material;
    [Tooltip("Color del exterior, de las esquirlas y de los contadores.")]
    public Color color = Color.gray;

    [Header("Desgaste")]
    [Tooltip("Curva, esquirlas y demás reglas de desgaste. Vacío = las de la piedra normal. " +
             "La dureza sale siempre de aquí arriba, no del perfil.")]
    public PerfilDesgaste perfilBase;

    private PerfilDesgaste perfil;

    /// <summary>Perfil de desgaste con la dureza de este tipo (una sola copia para todas sus piedras).</summary>
    public PerfilDesgaste Perfil
    {
        get
        {
            if (perfil == null)
            {
                perfil = Instantiate(perfilBase != null ? perfilBase : PerfilDesgaste.PiedraPorDefecto);
                perfil.name = "Desgaste " + nombre;
                perfil.hideFlags = HideFlags.DontSave;
            }
            perfil.patadasParaCompletar = Mathf.Max(1, dureza); // en cada lectura: se puede ajustar jugando
            return perfil;
        }
    }
}
