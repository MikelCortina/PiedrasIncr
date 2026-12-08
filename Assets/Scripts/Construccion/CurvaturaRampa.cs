using System.Collections.Generic;
using UnityEngine;

// Forma de una rampa deformada, en espacio de su raíz (unidades locales).
// Hay un extremo fijo (zFijo: el conector enganchado, o la Salida si se colocó suelta) y uno libre (zLibre).
// Con u = (z − zFijo) / (zLibre − zFijo), la línea central de la rampa pasa por:
//   en horizontal, un arco de circunferencia que gira giroGrados en total sin cambiar la longitud de la rampa
//   (N rampas de 360/N grados cierran un círculo); las partidas antiguas usan x = curvatura · u² (parábola)
//   y = doblezAltura·(3u²−2u³) + doblezPendiente·(u³−u²)      (doblez vertical, adaptación al terreno)
// y cada sección se gira para quedar perpendicular a esa línea (no se cizalla): así los extremos quedan
// rectos respecto a la dirección de la rampa y casan sin cuñas con la siguiente.
// En el extremo fijo (u=0) no se mueve ni gira nada; más allá del libre (u>1) sigue recta con la tangente final.
[System.Serializable]
public struct FormaRampa
{
    public float curvatura;
    // Giro total de la curva lateral, en grados (arco de circunferencia).
    public float giroGrados;
    public float minZ;
    public float maxZ;

    public float doblezAltura;
    public float doblezPendiente;
    public float doblezZFijo;
    public float doblezZLibre;

    // Perfil vertical siguiendo el terreno: altura (unidades locales, eje y de la raíz) en u = k/N, k = 1..N.
    // En u = 0 vale 0 con pendiente 0 (la junta no se mueve). Si hay perfil, sustituye a doblezAltura/doblezPendiente
    // (que quedan para las partidas antiguas). Entre muestras se interpola con un spline cúbico sin rebotes.
    public float[] perfil;

    // Escala de la raíz: la deformación se hace en metros para que las secciones giren sin estirarse.
    public Vector3 escala;

    public bool HayPerfil => perfil != null && perfil.Length > 0;
    public bool TieneCurva => Mathf.Abs(curvatura) > 0.0001f || Mathf.Abs(giroGrados) > 0.001f;
    public bool TieneDoblez => HayPerfil ? PerfilNoNulo() : (Mathf.Abs(doblezAltura) > 0.001f || Mathf.Abs(doblezPendiente) > 0.001f);

    bool PerfilNoNulo()
    {
        foreach (float v in perfil) if (Mathf.Abs(v) > 0.001f) return true;
        return false;
    }

    // Valor del perfil en el nudo j (0..N): el nudo 0 es el extremo fijo.
    float Nudo(int j) => j <= 0 ? 0f : perfil[Mathf.Min(j, perfil.Length) - 1];

    // Pendiente (por nudo) en el nudo j: 0 en el fijo, sin rebotes (si sube y luego baja, 0; limitada como Fritsch-Carlson). Junto a un tramo llano no se anula: así el paso de cuesta a llano no se cierra de golpe.
    float TangenteNudo(int j)
    {
        int n = perfil.Length;
        if (j <= 0) return 0f;
        if (j >= n) return Nudo(n) - Nudo(n - 1);
        float d0 = Nudo(j) - Nudo(j - 1), d1 = Nudo(j + 1) - Nudo(j);
        if (d0 * d1 < 0f) return 0f;
        float t = 0.5f * (d0 + d1);
        float lim = 3f * Mathf.Min(Mathf.Abs(d0), Mathf.Abs(d1));
        return Mathf.Sign(t) * Mathf.Min(Mathf.Abs(t), lim);
    }

    // Altura del perfil y su derivada respecto a u.
    void EvaluarPerfil(float u, out float y, out float dyDu)
    {
        int n = perfil.Length;
        if (u >= 1f)
        {
            float tf = TangenteNudo(n) * n;
            y = Nudo(n) + tf * (u - 1f);
            dyDu = tf;
            return;
        }
        float t = u * n;
        int i = Mathf.Clamp(Mathf.FloorToInt(t), 0, n - 1);
        float s = t - i;
        float y0 = Nudo(i), y1 = Nudo(i + 1), m0 = TangenteNudo(i), m1 = TangenteNudo(i + 1);
        float s2 = s * s, s3 = s2 * s;
        y = (2f * s3 - 3f * s2 + 1f) * y0 + (s3 - 2f * s2 + s) * m0 + (-2f * s3 + 3f * s2) * y1 + (s3 - s2) * m1;
        float dyDs = (6f * s2 - 6f * s) * y0 + (3f * s2 - 4f * s + 1f) * m0 + (-6f * s2 + 6f * s) * y1 + (3f * s2 - 2f * s) * m1;
        dyDu = dyDs * n;
    }
    // Mayor |dy/du| del perfil (unidades locales por u), muestreado a lo largo de la rampa.
    public float MaxDerivadaPerfil()
    {
        if (!HayPerfil) return 0f;
        float max = 0f;
        int pasos = perfil.Length * 8;
        for (int i = 0; i <= pasos; i++)
        {
            EvaluarPerfil(Mathf.Min((float)i / pasos, 0.9999f), out _, out float d);
            max = Mathf.Max(max, Mathf.Abs(d));
        }
        return max;
    }

    public bool EsRecta => !TieneCurva && !TieneDoblez;

    // Extremos fijo y libre. Las partidas antiguas no guardan el extremo fijo: la curva quedaba fija en la Salida (maxZ).
    void Extremos(out float zFijo, out float zLibre)
    {
        if (Mathf.Abs(doblezZLibre - doblezZFijo) > 0.0001f) { zFijo = doblezZFijo; zLibre = doblezZLibre; }
        else { zFijo = maxZ; zLibre = minZ; }
    }

    Vector3 Escala()
    {
        Vector3 s = escala;
        return new Vector3(Mathf.Abs(s.x) > 1e-5f ? Mathf.Abs(s.x) : 1f,
                           Mathf.Abs(s.y) > 1e-5f ? Mathf.Abs(s.y) : 1f,
                           Mathf.Abs(s.z) > 1e-5f ? Mathf.Abs(s.z) : 1f);
    }

    // Línea central en metros (marco de rotación de la raíz) y su derivada respecto a u, en una z local.
    // La derivada apunta del extremo fijo al libre. conVertical=false: solo la parte horizontal (para buscar el suelo).
    void CentroMetros(float z, Vector3 s, bool conVertical, out Vector3 c, out Vector3 d)
    {
        Extremos(out float zFijo, out float zLibre);
        float L = zLibre - zFijo;
        if (Mathf.Abs(L) < 0.0001f)
        {
            c = new Vector3(0f, 0f, s.z * z);
            d = new Vector3(0f, 0f, s.z);
            return;
        }

        float Lm = L * s.z;
        float u = (z - zFijo) / L;
        if (u <= 0f)
        {
            c = new Vector3(0f, 0f, s.z * z);
            d = new Vector3(0f, 0f, Lm);
            return;
        }

        float uc = Mathf.Min(u, 1f);
        float signo = Mathf.Sign(Lm), A = Mathf.Abs(Lm);

        // Arco de circunferencia: la longitud de la rampa se conserva y gira giroGrados en total.
        float phi = giroGrados * Mathf.Deg2Rad;
        float theta = phi * uc;
        float senoRel, versoRel; // sin(θ)/φ y (1−cos θ)/φ
        if (Mathf.Abs(phi) < 1e-5f) { senoRel = uc; versoRel = 0.5f * phi * uc * uc; }
        else { senoRel = Mathf.Sin(theta) / phi; versoRel = (1f - Mathf.Cos(theta)) / phi; }

        float x = A * versoRel;
        float zm = zFijo * s.z + signo * A * senoRel;
        float dx = A * Mathf.Sin(theta);
        float dz = signo * A * Mathf.Cos(theta);

        // Curva lateral antigua (parábola, partidas anteriores): x = curvatura·u² en unidades locales.
        x += s.x * curvatura * uc * uc;
        dx += s.x * 2f * curvatura * uc;

        float y = 0f, dy = 0f;
        if (conVertical)
        {
            if (HayPerfil)
            {
                EvaluarPerfil(uc, out y, out dy);
            }
            else
            {
                float a = doblezAltura, m = doblezPendiente;
                float u2 = uc * uc, u3 = u2 * uc;
                y = a * (3f * u2 - 2f * u3) + m * (u3 - u2);
                dy = a * (6f * uc - 6f * u2) + m * (3f * u2 - 2f * uc);
            }
            y *= s.y;
            dy *= s.y;
        }

        c = new Vector3(x, y, zm);
        d = new Vector3(dx, dy, dz);

        // Más allá del extremo libre sigue recta con la dirección final.
        if (u > 1f) c += d * (u - 1f);
    }

    public FormaRampa Copia()
    {
        FormaRampa c = this;
        if (perfil != null) c.perfil = (float[])perfil.Clone();
        return c;
    }

    // Tangente (hacia +z de la raíz cuando la rampa es recta) y "arriba" de la sección, en el marco de rotación de la raíz.
    void Marco(float z, Vector3 s, bool conVertical, out Vector3 centroMetros, out Vector3 tangente, out Vector3 derecha, out Vector3 arriba)
    {
        CentroMetros(z, s, conVertical, out centroMetros, out Vector3 d);
        Extremos(out float zFijo, out float zLibre);
        float signo = zLibre - zFijo < 0f ? -1f : 1f;
        tangente = d * signo;
        if (tangente.sqrMagnitude < 1e-10f) tangente = Vector3.forward;
        tangente.Normalize();
        derecha = Vector3.Cross(Vector3.up, tangente);
        if (derecha.sqrMagnitude < 1e-8f) derecha = Vector3.right;
        derecha.Normalize();
        arriba = Vector3.Cross(tangente, derecha);
    }

    public Vector3 Deformar(Vector3 pRoot)
    {
        if (EsRecta) return pRoot;
        Vector3 s = Escala();
        Marco(pRoot.z, s, true, out Vector3 centro, out _, out Vector3 derecha, out Vector3 arriba);
        Vector3 q = centro + derecha * (pRoot.x * s.x) + arriba * (pRoot.y * s.y);
        return new Vector3(q.x / s.x, q.y / s.y, q.z / s.z);
    }

    // Solo la curva lateral (sin doblez vertical): dónde queda un punto con la rampa curvada en horizontal, para buscar el suelo.
    public Vector3 CurvarLateral(Vector3 pRoot)
    {
        if (!TieneCurva) return pRoot;
        Vector3 s = Escala();
        Marco(pRoot.z, s, false, out Vector3 centro, out _, out Vector3 derecha, out _);
        Vector3 q = centro + derecha * (pRoot.x * s.x) + Vector3.up * (pRoot.y * s.y);
        return new Vector3(q.x / s.x, q.y / s.y, q.z / s.z);
    }

    // Giro extra (en el marco de rotación de la raíz) de lo que hay en una z: sigue la tangente de la rampa.
    public Quaternion GiroExtra(float z)
    {
        if (EsRecta) return Quaternion.identity;
        Marco(z, Escala(), true, out _, out Vector3 tangente, out _, out Vector3 arriba);
        return Quaternion.LookRotation(tangente, arriba);
    }
}

// Datos de la forma con la que se construyó una rampa (curvada o doblada).
// Permite saber hacia dónde va la rampa en cada punto (la cinta empuja siguiendo la curva) y dónde estaban
// sus conectores antes de deformarla (las paredes de los raíles se colocan ahí y se deforman igual).
public class CurvaturaRampa : MonoBehaviour
{
    public FormaRampa forma;

    [System.Serializable]
    public struct PoseConector
    {
        public Transform conector;
        public Vector3 posicionRaiz;
        public Quaternion rotacionRaiz;
    }

    [HideInInspector] public List<PoseConector> posesOriginales = new List<PoseConector>();

    // Gira una dirección (en mundo) con la tangente de la rampa en el punto indicado.
    public Vector3 CurvarDireccion(Vector3 direccionMundo, Vector3 puntoMundo)
    {
        if (forma.EsRecta) return direccionMundo;
        float z = transform.InverseTransformPoint(puntoMundo).z;
        Quaternion giro = transform.rotation * forma.GiroExtra(z) * Quaternion.Inverse(transform.rotation);
        return giro * direccionMundo;
    }

    // Posición y rotación (en mundo) que tendría un conector con la rampa recta.
    public bool PoseRecta(Transform conector, out Vector3 posicion, out Quaternion rotacion)
    {
        foreach (PoseConector p in posesOriginales)
        {
            if (p.conector != conector) continue;
            posicion = transform.TransformPoint(p.posicionRaiz);
            rotacion = transform.rotation * p.rotacionRaiz;
            return true;
        }
        posicion = conector.position;
        rotacion = conector.rotation;
        return false;
    }

    public static bool EsConector(Transform t)
    {
        return t.CompareTag("ConectorSalida") || t.CompareTag("ConectorEntrada") ||
               t.CompareTag("RailRampa") || t.CompareTag("ConectorParedSalida") ||
               t.CompareTag("ConectorParedEntrada") || t.name.Contains("PuntoConexion");
    }

    // Extremos de la rampa en z (espacio de la raíz): Entrada y Salida, o los conectores más alejados.
    // Mismo cálculo que hace SistemaConstruccion con el holograma, para que una rampa cargada quede igual.
    public static void CalcularLimitesZ(GameObject estructura, out float minZ, out float maxZ)
    {
        Transform raiz = estructura.transform;
        Transform entrada = null, salida = null;
        minZ = float.MaxValue;
        maxZ = float.MinValue;

        foreach (Transform t in estructura.GetComponentsInChildren<Transform>(true))
        {
            if (t.CompareTag("ConectorEntrada")) entrada = t;
            if (t.CompareTag("ConectorSalida")) salida = t;
            if (!EsConector(t)) continue;

            float z = raiz.InverseTransformPoint(t.position).z;
            if (z < minZ) minZ = z;
            if (z > maxZ) maxZ = z;
        }

        if (entrada != null && salida != null)
        {
            minZ = raiz.InverseTransformPoint(entrada.position).z;
            maxZ = raiz.InverseTransformPoint(salida.position).z;
        }
    }

    // Deforma todas las mallas de "objeto" con la forma de una rampa cuyo espacio es "raizRampa"
    // (la propia rampa, o una pared colocada en su raíl). Las cajas de colisión pasan a MeshCollider deformado.
    // Con "subdividir", la malla se corta antes en tramos de pasoSubdivision metros a lo largo de la rampa: una pared
    // es casi una caja con vértices solo en los extremos, y sin cortarla se doblaba en tramos rectos que no casaban.
    public const float pasoSubdivision = 0.2f;

    public static void DeformarMallas(GameObject objeto, Transform raizRampa, FormaRampa forma, bool subdividir = false)
    {
        foreach (MeshFilter mf in objeto.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;

            Transform mfTransform = mf.transform;
            Mesh clon = subdividir
                ? Subdividir(mf.sharedMesh, mfTransform, raizRampa.forward, pasoSubdivision)
                : Instantiate(mf.sharedMesh);
            Vector3[] verts = clon.vertices;

            for (int j = 0; j < verts.Length; j++)
            {
                Vector3 vRoot = raizRampa.InverseTransformPoint(mfTransform.TransformPoint(verts[j]));
                verts[j] = mfTransform.InverseTransformPoint(raizRampa.TransformPoint(forma.Deformar(vRoot)));
            }
            clon.vertices = verts;
            clon.RecalculateNormals();
            clon.RecalculateBounds();
            mf.mesh = clon;

            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc != null)
            {
                mc.sharedMesh = clon;
            }
            else
            {
                // Una caja no se puede curvar: se quedaba recta sobresaliendo de la curva y atrapaba las piedras.
                // Se sustituye por un MeshCollider con la malla ya curvada.
                BoxCollider caja = mf.GetComponent<BoxCollider>();
                if (caja != null && !caja.isTrigger)
                {
                    MeshCollider curvado = mf.gameObject.AddComponent<MeshCollider>();
                    curvado.sharedMesh = clon;
                    curvado.sharedMaterial = caja.sharedMaterial;
                    caja.enabled = false;
                    Destroy(caja);
                }
            }
        }
    }

    // Deforma una rampa real (mallas, colisiones y conectores) y le añade estos datos para la cinta y las paredes.
    // Se llama una sola vez, con la rampa recta recién creada y ya en su posición, rotación y escala.
    public static CurvaturaRampa Aplicar(GameObject estructura, FormaRampa forma)
    {
        Transform raiz = estructura.transform;
        forma.escala = raiz.lossyScale;

        CurvaturaRampa datos = estructura.GetComponent<CurvaturaRampa>();
        if (datos == null) datos = estructura.AddComponent<CurvaturaRampa>();
        datos.forma = forma.Copia();
        datos.posesOriginales.Clear();

        DeformarMallas(estructura, raiz, forma, true);

        foreach (Transform t in estructura.GetComponentsInChildren<Transform>(true))
        {
            if (!EsConector(t)) continue;

            Vector3 origPosRoot = raiz.InverseTransformPoint(t.position);
            Quaternion originalRootRot = Quaternion.Inverse(raiz.rotation) * t.rotation;
            datos.posesOriginales.Add(new PoseConector { conector = t, posicionRaiz = origPosRoot, rotacionRaiz = originalRootRot });

            t.position = raiz.TransformPoint(forma.Deformar(origPosRoot));
            t.rotation = raiz.rotation * (forma.GiroExtra(origPosRoot.z) * originalRootRot);
        }

        return datos;
    }

    // Pared colocada en un raíl de esta rampa (ya en la pose que tendría con la rampa recta): se deforma igual que la rampa.
    public static bool AdaptarPared(GameObject pared, Transform conectorRail)
    {
        if (pared == null || conectorRail == null) return false;
        CurvaturaRampa rampa = conectorRail.GetComponentInParent<CurvaturaRampa>();
        if (rampa == null || rampa.forma.EsRecta) return false;
        if (pared.GetComponent<ParedAdaptadaARampa>() != null) return false;

        DeformarMallas(pared, rampa.transform, rampa.forma, true);
        pared.AddComponent<ParedAdaptadaARampa>();
        return true;
    }

    // Copia de "origen" con los triángulos partidos hasta que ninguna arista mida más de "paso" metros
    // (medida a lo largo de direccionMundo, o su longitud total si direccionMundo es cero).
    // Se parte siempre la arista más larga por su punto medio, compartido entre triángulos vecinos: no quedan grietas.
    public static Mesh Subdividir(Mesh origen, Transform t, Vector3 direccionMundo, float paso, int maxVertices = 60000)
    {
        Mesh clon = Instantiate(origen);
        clon.name = origen.name + " (subdividida)";
        for (int s = 0; s < origen.subMeshCount; s++)
            if (origen.GetTopology(s) != MeshTopology.Triangles) return clon;

        var pos = new List<Vector3>(); origen.GetVertices(pos);
        int n = pos.Count;
        var nor = new List<Vector3>(); origen.GetNormals(nor);
        var tan = new List<Vector4>(); origen.GetTangents(tan);
        var col = new List<Color>(); origen.GetColors(col);
        bool hayNor = nor.Count == n, hayTan = tan.Count == n, hayCol = col.Count == n;
        var uvs = new List<Vector4>[4];
        for (int c = 0; c < 4; c++)
        {
            var l = new List<Vector4>();
            origen.GetUVs(c, l);
            uvs[c] = l.Count == n ? l : null;
        }

        bool usarDir = direccionMundo.sqrMagnitude > 1e-8f;
        Vector3 dir = usarDir ? direccionMundo.normalized : Vector3.zero;
        var medios = new Dictionary<long, int>();

        float Medida(int i, int j)
        {
            Vector3 d = t.TransformVector(pos[j] - pos[i]);
            return usarDir ? Mathf.Abs(Vector3.Dot(d, dir)) : d.magnitude;
        }

        int Medio(int i, int j)
        {
            long clave = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
            if (medios.TryGetValue(clave, out int m)) return m;
            m = pos.Count;
            pos.Add((pos[i] + pos[j]) * 0.5f);
            if (hayNor) nor.Add((nor[i] + nor[j]).normalized);
            if (hayTan)
            {
                Vector3 tt = ((Vector3)tan[i] + (Vector3)tan[j]).normalized;
                tan.Add(new Vector4(tt.x, tt.y, tt.z, tan[i].w));
            }
            if (hayCol) col.Add(Color.Lerp(col[i], col[j], 0.5f));
            for (int c = 0; c < 4; c++)
                if (uvs[c] != null) uvs[c].Add((uvs[c][i] + uvs[c][j]) * 0.5f);
            medios[clave] = m;
            return m;
        }

        void Partir(int a, int b, int c, int profundidad, List<int> salida)
        {
            float ab = Medida(a, b), bc = Medida(b, c), ca = Medida(c, a);
            float mayor = Mathf.Max(ab, Mathf.Max(bc, ca));
            if (mayor <= paso || profundidad > 14 || pos.Count >= maxVertices)
            {
                salida.Add(a); salida.Add(b); salida.Add(c);
                return;
            }
            // Se rota el triángulo para que la arista más larga sea (a,b), conservando el sentido de giro.
            if (bc >= ab && bc >= ca) { int x = a; a = b; b = c; c = x; }
            else if (ca >= ab && ca >= bc) { int x = c; c = b; b = a; a = x; }
            int m = Medio(a, b);
            Partir(a, m, c, profundidad + 1, salida);
            Partir(m, b, c, profundidad + 1, salida);
        }

        var triangulos = new List<int>[origen.subMeshCount];
        for (int s = 0; s < origen.subMeshCount; s++)
        {
            int[] tri = origen.GetTriangles(s);
            var salida = new List<int>(tri.Length * 4);
            for (int k = 0; k + 2 < tri.Length; k += 3) Partir(tri[k], tri[k + 1], tri[k + 2], 0, salida);
            triangulos[s] = salida;
        }

        if (pos.Count == n) return clon;

        clon.Clear();
        clon.indexFormat = pos.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        clon.SetVertices(pos);
        if (hayNor) clon.SetNormals(nor);
        if (hayTan) clon.SetTangents(tan);
        if (hayCol) clon.SetColors(col);
        for (int c = 0; c < 4; c++)
            if (uvs[c] != null) clon.SetUVs(c, uvs[c]);
        clon.subMeshCount = triangulos.Length;
        for (int s = 0; s < triangulos.Length; s++) clon.SetTriangles(triangulos[s], s);
        clon.RecalculateBounds();
        return clon;
    }
}

