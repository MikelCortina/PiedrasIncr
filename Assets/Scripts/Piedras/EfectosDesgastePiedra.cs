using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Feedback de cada patada que desgasta una piedra (lo llama DeformacionPiedra.RecibirPatada):
///  - Esquirlas: trocitos de la propia piedra que saltan desde el lado golpeado, rebotan en el suelo y se encogen.
///  - Texto sobre la piedra: "3/6" y el % de desgaste; en la última patada, "ESFERA" en dorado.
///  - "Crac" de piedra generado por código, un poco más agudo en cada patada, y un "ding" al llegar al 100 %.
/// Se crea solo (un único objeto en la escena). Los valores de cada objeto están en su PerfilDesgaste.
/// </summary>
public class EfectosDesgastePiedra : MonoBehaviour
{
    private static EfectosDesgastePiedra instancia;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        instancia = null;
        mallaEsquirla = null;
        materialTexto = null;
        clipsPicar = null;
    }

    private static EfectosDesgastePiedra Instancia
    {
        get
        {
            if (instancia == null)
            {
                GameObject go = new GameObject("EfectosDesgastePiedra");
                instancia = go.AddComponent<EfectosDesgastePiedra>();
            }
            return instancia;
        }
    }

    // ---------------------------------------------------------------- Colores

    private static readonly Color ColorProgreso = new Color(0.92f, 0.9f, 0.86f, 1f);
    private static readonly Color ColorCasi = new Color(1f, 0.78f, 0.16f, 1f);       // dorado de las monedas
    private static readonly Color ColorEsfera = new Color(1f, 0.97f, 0.72f, 1f);

    // ---------------------------------------------------------------- Entrada

    /// <summary>
    /// Una patada ha desgastado la piedra de 'antes' a 'despues' (0..1).
    /// 'punto' = dónde la ha tocado el pie (en el mundo); 'direccion' = hacia dónde sale la piedra.
    /// </summary>
    public static void Patada(DeformacionPiedra piedra, Vector3 punto, Vector3 direccion, float antes, float despues)
    {
        if (piedra == null) return;
        DesgastePiedra estado = piedra.Desgaste;
        PerfilDesgaste perfil = estado.Perfil;
        Instancia.Reproducir(piedra, estado, perfil, punto, direccion, antes, despues);
    }

    private void Reproducir(DeformacionPiedra piedra, DesgastePiedra estado, PerfilDesgaste perfil,
                            Vector3 punto, Vector3 direccion, float antes, float despues)
    {
        bool completa = despues >= 0.9999f;
        float paso = Mathf.Clamp01((despues - antes) / 0.25f); // cuánto se ha llevado esta patada (0..1 aprox.)
        int necesarias = estado.PatadasNecesarias;
        int patadas = Mathf.Clamp(Mathf.RoundToInt(estado.PatadasEquivalentes), 1, necesarias);

        Renderer render = piedra.GetComponent<Renderer>();
        float tamano = render != null ? Mathf.Max(0.2f, render.bounds.extents.magnitude * 0.6f) : 0.6f;

        if (perfil.esquirlas)
        {
            int cuantas = Mathf.RoundToInt(Mathf.Lerp(perfil.esquirlasMinimas, perfil.esquirlasMaximas, paso));
            if (completa) cuantas += perfil.esquirlasMaximas;
            Material material = render != null ? render.sharedMaterial : null;
            Vector3 normal = (punto - piedra.transform.position).sqrMagnitude > 0.0001f
                ? (punto - piedra.transform.position).normalized
                : -direccion.normalized;
            LanzarEsquirlas(piedra, material, punto, normal, direccion, tamano, cuantas, completa);
        }

        if (perfil.textoProgreso) CrearTexto(piedra.transform, tamano, patadas, necesarias, despues, completa);

        if (perfil.sonido && CercaDeLaCamara(punto))
        {
            SonidoProcedural.Reproducir(ClipPicar(Mathf.Clamp(patadas - 1, 0, 7)), perfil.volumen);
            if (completa)
            {
                SonidoProcedural.Reproducir(SonidoProcedural.Subir(8), perfil.volumen);
                SonidoProcedural.Reproducir(SonidoProcedural.Lista(), perfil.volumen * 0.8f);
            }
        }

        if (completa && CameraShake.Instancia != null && CercaDeLaCamara(punto))
            CameraShake.Instancia.Temblar(0.18f, 0.08f);
    }

    private static bool CercaDeLaCamara(Vector3 punto)
    {
        Camera cam = Camera.main;
        return cam == null || Vector3.Distance(cam.transform.position, punto) <= 30f;
    }

    // ---------------------------------------------------------------- Esquirlas

    private struct Esquirla
    {
        public Transform transform;
        public Vector3 velocidad;
        public Vector3 giro;
        public float edad;
        public float vida;
        public float escala;
        public Rigidbody origen;
    }

    private readonly List<Esquirla> esquirlas = new List<Esquirla>();
    private const float Gravedad = 18f;
    private const int MaximoEsquirlas = 120;

    private void LanzarEsquirlas(DeformacionPiedra piedra, Material material, Vector3 punto, Vector3 normal,
                                 Vector3 direccion, float tamano, int cuantas, bool completa)
    {
        Rigidbody rb = piedra.GetComponent<Rigidbody>();
        Vector3 dir = direccion.sqrMagnitude > 0.0001f ? direccion.normalized : Vector3.zero;

        for (int i = 0; i < cuantas && esquirlas.Count < MaximoEsquirlas; i++)
        {
            GameObject go = new GameObject("Esquirla");
            go.transform.position = punto + Random.insideUnitSphere * 0.15f * tamano;
            go.transform.rotation = Random.rotation;
            float escala = Random.Range(0.08f, 0.2f) * tamano * (completa ? 0.8f : 1f);
            go.transform.localScale = Vector3.one * escala;
            go.AddComponent<MeshFilter>().sharedMesh = MallaEsquirla();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (material != null) mr.sharedMaterial = material;

            // Saltan hacia fuera del lado golpeado, un poco hacia arriba y algo arrastradas por la patada.
            Vector3 salida = (normal + Vector3.up * 0.6f + Random.insideUnitSphere * 0.7f).normalized;
            if (completa) salida = (Random.onUnitSphere + Vector3.up).normalized; // estallido en todas direcciones
            float velocidad = Random.Range(3f, 6.5f) * Mathf.Sqrt(tamano + 0.3f);

            esquirlas.Add(new Esquirla
            {
                transform = go.transform,
                velocidad = salida * velocidad + dir * Random.Range(0.5f, 2f),
                giro = Random.insideUnitSphere * 720f,
                edad = 0f,
                vida = Random.Range(0.7f, 1.2f),
                escala = escala,
                origen = rb
            });
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = esquirlas.Count - 1; i >= 0; i--)
        {
            Esquirla e = esquirlas[i];
            if (e.transform == null) { esquirlas.RemoveAt(i); continue; }

            e.edad += dt;
            if (e.edad >= e.vida)
            {
                Destroy(e.transform.gameObject);
                esquirlas.RemoveAt(i);
                continue;
            }

            e.velocidad.y -= Gravedad * dt;
            Vector3 desde = e.transform.position;
            Vector3 movimiento = e.velocidad * dt;

            // Rebote sencillo contra el escenario (sin física: no empujan nada ni se cuelan en los triggers).
            if (Physics.Raycast(desde, movimiento.normalized, out RaycastHit golpe, movimiento.magnitude + 0.02f,
                                ~0, QueryTriggerInteraction.Ignore)
                && (e.origen == null || golpe.rigidbody != e.origen)
                && !golpe.collider.CompareTag("Player"))
            {
                e.transform.position = golpe.point + golpe.normal * 0.02f;
                e.velocidad = Vector3.Reflect(e.velocidad, golpe.normal) * 0.35f;
                e.giro *= 0.5f;
            }
            else
            {
                e.transform.position = desde + movimiento;
            }

            e.transform.Rotate(e.giro * dt, Space.Self);

            // Se encogen en el último 30 % de su vida.
            float t = e.edad / e.vida;
            float escala = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            e.transform.localScale = Vector3.one * e.escala * escala;

            esquirlas[i] = e;
        }

        for (int i = flotantes.Count - 1; i >= 0; i--)
        {
            if (!ActualizarFlotante(flotantes[i]))
            {
                if (flotantes[i].texto != null) Destroy(flotantes[i].texto.gameObject);
                flotantes.RemoveAt(i);
            }
        }
    }

    private static Mesh mallaEsquirla;

    // Trocito de roca facetado (un tetraedro irregular con caras planas).
    private static Mesh MallaEsquirla()
    {
        if (mallaEsquirla != null) return mallaEsquirla;

        Vector3[] p =
        {
            new Vector3(0f, 0.9f, 0f),
            new Vector3(-0.8f, -0.4f, 0.55f),
            new Vector3(0.85f, -0.35f, 0.45f),
            new Vector3(0.05f, -0.45f, -0.9f)
        };
        int[][] caras = { new[] { 0, 2, 1 }, new[] { 0, 3, 2 }, new[] { 0, 1, 3 }, new[] { 1, 2, 3 } };

        Vector3[] vertices = new Vector3[12];
        int[] triangulos = new int[12];
        for (int c = 0; c < caras.Length; c++)
        {
            for (int k = 0; k < 3; k++)
            {
                vertices[c * 3 + k] = p[caras[c][k]];
                triangulos[c * 3 + k] = c * 3 + k;
            }
        }

        mallaEsquirla = new Mesh { name = "Esquirla" };
        mallaEsquirla.vertices = vertices;
        mallaEsquirla.triangles = triangulos;
        mallaEsquirla.RecalculateNormals();
        // Flat Kit lee normales suaves del canal UV3 (como las piedras): se le dan las mismas.
        mallaEsquirla.SetUVs(2, new List<Vector3>(mallaEsquirla.normals));
        mallaEsquirla.RecalculateBounds();
        return mallaEsquirla;
    }

    // ---------------------------------------------------------------- Texto de progreso

    private class Flotante
    {
        public TextMeshPro texto;
        public Transform piedra;
        public Vector3 ultimaPosicion;
        public float altura;
        public float inicio;
        public float duracion;
        public Color color;
        public float popExtra;
    }

    private readonly List<Flotante> flotantes = new List<Flotante>();
    private static Material materialTexto;

    private void CrearTexto(Transform piedra, float tamano, int patadas, int necesarias, float desgaste, bool completa)
    {
        // Un solo texto por piedra: la patada nueva sustituye a la anterior.
        for (int i = flotantes.Count - 1; i >= 0; i--)
        {
            if (flotantes[i].piedra != piedra) continue;
            if (flotantes[i].texto != null) Destroy(flotantes[i].texto.gameObject);
            flotantes.RemoveAt(i);
        }

        GameObject go = new GameObject("DesgastePiedra_Texto");
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = 6f;
        t.rectTransform.sizeDelta = new Vector2(12f, 5f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.lineSpacing = -20f;
        t.fontStyle = FontStyles.Bold;

        TemaUINeon tema = TemaUINeon.Actual;
        if (tema != null && tema.fuenteTMP != null) t.font = tema.fuenteTMP;
        Material m = MaterialTexto(t);
        if (m != null) t.fontSharedMaterial = m;

        int porcentaje = Mathf.Clamp(Mathf.FloorToInt(desgaste * 100f + 0.001f), 0, 100);
        Color color;
        if (completa)
        {
            t.text = "<size=50%><cspace=0.12em>ESFERA</cspace></size>\n100%";
            color = ColorEsfera;
        }
        else
        {
            t.text = "<size=50%><cspace=0.1em>" + patadas + "/" + necesarias + "</cspace></size>\n" + porcentaje + "%";
            color = Color.Lerp(ColorProgreso, ColorCasi, Mathf.InverseLerp(0.5f, 0.95f, desgaste));
        }
        t.color = color;

        Flotante f = new Flotante
        {
            texto = t,
            piedra = piedra,
            ultimaPosicion = piedra.position,
            altura = tamano * 1.6f + 0.4f,
            inicio = Time.time,
            duracion = completa ? 1.6f : 0.9f,
            color = color,
            popExtra = completa ? 0.6f : 0.25f
        };
        flotantes.Add(f);
        ActualizarFlotante(f);
    }

    // Devuelve false cuando ya ha terminado.
    private bool ActualizarFlotante(Flotante f)
    {
        if (f.texto == null) return false;
        float t = (Time.time - f.inicio) / f.duracion;
        if (t >= 1f) return false;

        if (f.piedra != null) f.ultimaPosicion = f.piedra.position;

        float subida = 1f - (1f - t) * (1f - t);
        Vector3 pos = f.ultimaPosicion + Vector3.up * (f.altura + 0.6f * subida);
        float pop = t < 0.1f ? Mathf.Lerp(0.4f, 1f + f.popExtra, t / 0.1f) : Mathf.Lerp(1f + f.popExtra, 1f, Mathf.Clamp01((t - 0.1f) / 0.15f));
        float alfa = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;

        Camera cam = Camera.main;
        float escalaDistancia = 1f;
        if (cam != null)
        {
            escalaDistancia = Mathf.Clamp(Vector3.Distance(cam.transform.position, pos) / 10f, 0.5f, 2.5f);
            f.texto.transform.rotation = Quaternion.LookRotation(pos - cam.transform.position, cam.transform.up);
        }

        f.texto.transform.position = pos;
        f.texto.transform.localScale = Vector3.one * pop * escalaDistancia;
        Color c = f.color;
        c.a = alfa;
        f.texto.color = c;
        return true;
    }

    // Copia del material de la fuente con contorno oscuro (igual que FeedbackAgujero).
    private static Material MaterialTexto(TextMeshPro t)
    {
        if (materialTexto != null) return materialTexto;
        Material baseMat = t.font != null ? t.font.material : t.fontSharedMaterial;
        if (baseMat == null) return null;
        materialTexto = new Material(baseMat) { name = "DesgastePiedra (contorno)" };
        materialTexto.EnableKeyword(ShaderUtilities.Keyword_Outline);
        materialTexto.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
        materialTexto.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.04f, 0.02f, 0f, 1f));
        materialTexto.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
        return materialTexto;
    }

    // ---------------------------------------------------------------- Sonido

    private const int Frecuencia = 44100;
    private static AudioClip[] clipsPicar;

    /// <summary>"Crac" de piedra: chasquido de ruido + golpe grave. 'paso' 0..7 lo hace un poco más agudo.</summary>
    private static AudioClip ClipPicar(int paso)
    {
        if (clipsPicar == null) clipsPicar = new AudioClip[8];
        paso = Mathf.Clamp(paso, 0, clipsPicar.Length - 1);
        if (clipsPicar[paso] != null) return clipsPicar[paso];

        float tono = Mathf.Pow(2f, paso * 2f / 12f); // sube un tono por patada
        float duracion = 0.18f;
        float[] d = new float[Mathf.CeilToInt(Frecuencia * duracion)];
        System.Random azar = new System.Random(11 + paso);
        float filtrado = 0f, fase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Frecuencia;
            float ruido = (float)(azar.NextDouble() * 2.0 - 1.0);
            filtrado += 0.35f * (ruido - filtrado);
            float chasquido = (ruido - filtrado) * Mathf.Exp(-t * 60f);              // crujido agudo
            fase += 2f * Mathf.PI * Mathf.Lerp(260f, 120f, Mathf.Clamp01(t / 0.08f)) * tono / Frecuencia;
            float golpe = Mathf.Sin(fase) * Mathf.Exp(-t * 28f);                       // cuerpo de la piedra
            float env = Mathf.Clamp01(t / 0.002f);
            d[i] = Mathf.Clamp((chasquido * 0.9f + golpe * 0.7f) * env, -1f, 1f) * 0.8f;
        }

        AudioClip clip = AudioClip.Create("PiedraPicar" + paso, d.Length, 1, Frecuencia, false);
        clip.SetData(d, 0);
        clipsPicar[paso] = clip;
        return clip;
    }

    private void OnDestroy()
    {
        foreach (Esquirla e in esquirlas) if (e.transform != null) Destroy(e.transform.gameObject);
        esquirlas.Clear();
        foreach (Flotante f in flotantes) if (f.texto != null) Destroy(f.texto.gameObject);
        flotantes.Clear();
        if (instancia == this) instancia = null;
    }
}
