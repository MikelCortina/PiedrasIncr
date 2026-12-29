using UnityEngine;

/// <summary>
/// De qué tipo es esta piedra y si es dorada. Lo pone quien la crea (lluvia, diana, carga de partida, máquinas).
/// En la demo no se añade nunca. Una piedra del juego final sin este componente cuenta como lunar.
/// </summary>
[DisallowMultipleComponent]
public class PiedraConTipo : MonoBehaviour
{
    private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Color ColorDorado = new Color(1f, 0.72f, 0.12f);
    private static MaterialPropertyBlock bloque;

    [SerializeField] private TipoPiedra tipo;
    [SerializeField] private bool dorada;

    public TipoPiedra Tipo => tipo;
    public bool Dorada => dorada;

    /// <summary>Cae o sale una piedra dorada (campanilla, estela, Botro...).</summary>
    public static event System.Action<PiedraConTipo> OnDoradaCreada;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { OnDoradaCreada = null; bloque = null; }

    /// <summary>Prepara una piedra recién creada: le pone el tipo y sortea si es dorada. En la demo no hace nada.</summary>
    public static void AlNacer(GameObject piedra, TipoPiedra tipo)
    {
        if (piedra == null || tipo == null) return;
        bool toca = Random.value < JuegoFinal.Economia.ProbabilidadDorada;
        PiedraConTipo p = Poner(piedra, tipo, toca);
        if (toca) OnDoradaCreada?.Invoke(p);
    }

    /// <summary>Le pone tipo y dorada sin sorteo ni avisos (cargar partida, fusionadora).</summary>
    public static PiedraConTipo Poner(GameObject piedra, TipoPiedra tipo, bool dorada)
    {
        if (!piedra.TryGetComponent(out PiedraConTipo p)) p = piedra.AddComponent<PiedraConTipo>();
        p.tipo = tipo;
        p.dorada = dorada;
        p.Aplicar();
        return p;
    }

    /// <summary>Tipo de una piedra. En la demo, null; en el juego final, lunar si no lleva marca.</summary>
    public static TipoPiedra De(Component piedra)
    {
        if (piedra == null || !JuegoFinal.Activo) return null;
        PiedraConTipo p = piedra.GetComponentInParent<PiedraConTipo>();
        return p != null && p.tipo != null ? p.tipo : JuegoFinal.Economia.Tipo(1);
    }

    public static bool EsDorada(Component piedra)
    {
        PiedraConTipo p = piedra != null ? piedra.GetComponentInParent<PiedraConTipo>() : null;
        return p != null && p.dorada;
    }

    private void Aplicar()
    {
        if (tipo == null) return;

        if (!TryGetComponent(out DesgastePiedra desgaste)) desgaste = gameObject.AddComponent<DesgastePiedra>();
        desgaste.Perfil = tipo.Perfil;

        if (TryGetComponent(out MeshRenderer exterior) && tipo.material != null) exterior.sharedMaterial = tipo.material;
        Pintar();
    }

    // Start además de Aplicar: VariacionAlbedo pinta su propio tono al activarse y taparía el color.
    private void Start() { Pintar(); }

    private void Pintar()
    {
        if (tipo == null || !TryGetComponent(out MeshRenderer exterior)) return;
        if (tipo.material != null && !dorada) return; // el material definitivo ya trae su color

        if (bloque == null) bloque = new MaterialPropertyBlock();
        exterior.GetPropertyBlock(bloque, 0);
        bloque.SetColor(IdBaseColor, dorada ? ColorDorado : tipo.color);
        exterior.SetPropertyBlock(bloque, 0);
    }
}
