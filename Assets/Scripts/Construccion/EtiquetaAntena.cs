using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Nombre de lo que vas a comprar encima de la antena de precio de las construcciones que se pagan con monedas
/// (ametralladora, diana, desgastadora, generador de arañas, tienda de edificios...). La antena solo enseñaba
/// las monedas que faltan y en la demo no se sabía qué se estaba comprando.
///
/// Dos líneas: el nombre ("AMETRALLADORA") y, debajo, qué pasa al pagar ("CONSTRUIR", "MEJORA NIVEL 2", "NIVEL MAX").
/// Sigue a la antena (también cuando se esconde y renace al construir), mira siempre al jugador y solo se ve de cerca.
///
/// Lo añaden solas ConstruccionMonedasBase y ConstruccionConMonedas. Para ajustarlo, añadid este componente
/// al objeto de la construcción y cambiad los valores.
/// </summary>
[DisallowMultipleComponent]
public class EtiquetaAntena : MonoBehaviour
{
    public bool mostrar = true;
    [Tooltip("Alto de la línea del nombre, en fracción del alto de la antena.")]
    [Range(0.05f, 0.6f)] public float tamano = 0.16f;
    [Tooltip("Separación sobre la punta de la antena, en fracción de su alto.")]
    [Range(0f, 1f)] public float separacion = 0.12f;
    [Tooltip("Más lejos que esto (m) no se ve.")]
    public float distanciaMaxima = 40f;
    [Tooltip("De lejos crece un poco para que se siga leyendo (máximo, en veces).")]
    [Range(1f, 4f)] public float crecimientoLejos = 2f;

    private Func<Transform> antena;
    private Func<string> texto;
    private TextMeshPro etiqueta;
    private Renderer[] renders;
    private Transform antenaCacheada;
    private string ultimoTexto;
    private static Material materialContorno;

    /// <summary>Pone (o reutiliza) la etiqueta de una construcción. 'antena' y 'texto' se consultan cada frame.</summary>
    public static EtiquetaAntena Poner(Component construccion, Func<Transform> antena, Func<string> texto)
    {
        EtiquetaAntena e = construccion.GetComponent<EtiquetaAntena>();
        if (e == null) e = construccion.gameObject.AddComponent<EtiquetaAntena>();
        e.antena = antena;
        e.texto = texto;
        return e;
    }

    /// <summary>Texto estándar: nombre grande y la acción debajo, más pequeña y en el color de acento.</summary>
    public static string Formatear(string nombre, bool construida, bool maximo, int nivelSiguiente)
    {
        string accion = !construida ? "CONSTRUIR" : maximo ? "NIVEL MAX" : "MEJORA NIVEL " + nivelSiguiente;
        TemaUINeon tema = TemaUINeon.Actual;
        string acento = tema != null ? ColorUtility.ToHtmlStringRGB(maximo ? tema.colorNeonMedio : tema.colorNeonAlto) : "E99DFD";
        string n = SinTildes.Quitar((nombre ?? "").ToUpperInvariant());
        return n + "\n<size=55%><color=#" + acento + ">" + accion + "</color></size>";
    }

    private void LateUpdate()
    {
        Transform a = antena != null ? antena() : null;
        Camera cam = Camera.main;
        if (!mostrar || a == null || !a.gameObject.activeInHierarchy || cam == null || texto == null)
        {
            Ocultar();
            return;
        }

        if (a != antenaCacheada || renders == null)
        {
            antenaCacheada = a;
            renders = a.GetComponentsInChildren<Renderer>();
        }

        // Caja de la antena (cambia de tamaño al esconderse y renacer).
        bool hay = false;
        Bounds b = new Bounds(a.position, Vector3.zero);
        foreach (Renderer r in renders)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
            if (etiqueta != null && r.transform == etiqueta.transform) continue;
            if (!hay) { b = r.bounds; hay = true; }
            else b.Encapsulate(r.bounds);
        }
        float alto = b.size.y;
        if (!hay || alto < 0.05f)
        {
            Ocultar();
            return;
        }

        Vector3 pos = new Vector3(b.center.x, b.max.y + alto * separacion, b.center.z);
        float distancia = Vector3.Distance(cam.transform.position, pos);
        if (distancia > distanciaMaxima)
        {
            Ocultar();
            return;
        }

        Asegurar();
        if (!etiqueta.gameObject.activeSelf) etiqueta.gameObject.SetActive(true);

        string t = texto();
        if (t != ultimoTexto) { ultimoTexto = t; etiqueta.text = t; }

        // Mira al jugador (solo gira en horizontal, como un cartel) y crece algo de lejos.
        Vector3 hacia = pos - cam.transform.position;
        hacia.y = 0f;
        if (hacia.sqrMagnitude > 0.0001f) etiqueta.transform.rotation = Quaternion.LookRotation(hacia, Vector3.up);
        float lejos = Mathf.Clamp(distancia / Mathf.Max(0.5f, alto * 4f), 1f, crecimientoLejos);
        etiqueta.transform.position = pos;
        etiqueta.transform.localScale = Vector3.one * alto * tamano * lejos;
    }

    private void Asegurar()
    {
        if (etiqueta != null) return;

        // Sin padre: así la escala del edificio no deforma el texto (se destruye con el edificio en OnDestroy).
        GameObject go = new GameObject("EtiquetaAntena " + name);
        etiqueta = go.AddComponent<TextMeshPro>();
        etiqueta.alignment = TextAlignmentOptions.Bottom; // crece hacia arriba desde la punta de la antena
        etiqueta.rectTransform.pivot = new Vector2(0.5f, 0f);
        etiqueta.rectTransform.sizeDelta = new Vector2(20f, 3f);
        etiqueta.fontSize = 10f;
        etiqueta.textWrappingMode = TextWrappingModes.NoWrap;
        etiqueta.overflowMode = TextOverflowModes.Overflow;
        etiqueta.lineSpacing = -10f;
        etiqueta.characterSpacing = 4f;
        etiqueta.fontStyle = FontStyles.Bold;

        TemaUINeon tema = TemaUINeon.Actual;
        etiqueta.color = tema != null ? tema.colorNeon : Color.white;
        if (tema != null && tema.fuenteTMP != null) etiqueta.font = tema.fuenteTMP;

        // Contorno oscuro (como las placas del tema) para que se lea sobre el cielo y las rocas.
        if (materialContorno == null)
        {
            Material baseMat = etiqueta.font != null ? etiqueta.font.material : etiqueta.fontSharedMaterial;
            if (baseMat != null)
            {
                materialContorno = new Material(baseMat) { name = "EtiquetaAntena (contorno)" };
                materialContorno.EnableKeyword(ShaderUtilities.Keyword_Outline);
                materialContorno.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                materialContorno.SetColor(ShaderUtilities.ID_OutlineColor,
                    tema != null ? new Color(tema.colorPlaca.r, tema.colorPlaca.g, tema.colorPlaca.b, 1f) : Color.black);
                materialContorno.SetFloat(ShaderUtilities.ID_FaceDilate, 0.1f);
            }
        }
        if (materialContorno != null) etiqueta.fontSharedMaterial = materialContorno;
    }

    private void Ocultar()
    {
        if (etiqueta != null && etiqueta.gameObject.activeSelf) etiqueta.gameObject.SetActive(false);
    }

    private void OnDisable() => Ocultar();

    private void OnDestroy()
    {
        if (etiqueta != null) Destroy(etiqueta.gameObject);
    }
}
