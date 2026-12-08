using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Soportes (pilares) bajo una rampa que va por el aire: del suelo a la parte de abajo de la rampa.
// Los pilares no son hijos de la rampa (su raíz tiene escala no uniforme y deformaría un pilar vertical si la rampa
// está inclinada): se guardan aquí y se destruyen con ella. No se guardan en la partida: al cargarla se vuelven a crear.
public class SoportesRampa : MonoBehaviour
{
    // Separación (metros) entre pilares a lo largo de la rampa; una rampa corta lleva uno en el centro.
    public const float separacion = 2.5f;
    public const float alturaMinimaPorDefecto = 0.25f;

    readonly List<GameObject> pilares = new List<GameObject>();

    // Crea (o rehace) los soportes de una rampa ya colocada y deformada. Con retraso, espera a que termine su montaje.
    public static void Generar(GameObject rampa, float retraso = 0f)
    {
        if (rampa == null) return;
        SoportesRampa s = rampa.GetComponent<SoportesRampa>();
        if (s == null) s = rampa.AddComponent<SoportesRampa>();
        s.StopAllCoroutines();
        s.Quitar();
        if (retraso > 0f && s.isActiveAndEnabled) s.StartCoroutine(s.GenerarTras(retraso));
        else s.Construir();
    }

    IEnumerator GenerarTras(float retraso)
    {
        yield return new WaitForSeconds(retraso);
        Construir();
    }

    void OnDestroy() => Quitar();

    void Quitar()
    {
        foreach (GameObject p in pilares)
            if (p != null) Destroy(p);
        pilares.Clear();
    }

    void Construir()
    {
        Transform raiz = transform;
        SistemaConstruccion sistema = SistemaConstruccion.Instancia;
        LayerMask capaSuelo = sistema != null ? sistema.capaSuelo : (LayerMask)LayerMask.GetMask("Floor");
        float alturaMinima = sistema != null ? sistema.alturaMinimaSoportes : alturaMinimaPorDefecto;

        CurvaturaRampa curva = GetComponent<CurvaturaRampa>();
        FormaRampa forma = curva != null ? curva.forma : default;
        bool deformada = curva != null && !forma.EsRecta;

        CurvaturaRampa.CalcularLimitesZ(gameObject, out float minZ, out float maxZ);
        if (minZ > maxZ) return;

        // Medidas de la rampa (en su raíz, sin deformar): la parte de abajo es la y mínima de sus mallas.
        float yAbajo = float.MaxValue;
        Material material = null;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            Mesh m = mf.sharedMesh;
            if (m == null) continue;
            if (material == null)
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) material = mr.sharedMaterial;
            }
            // En una rampa deformada las mallas ya están dobladas y sus límites no sirven: se toma y = 0 (abajo).
            Bounds b = m.bounds;
            for (int e = 0; e < 8; e++)
            {
                Vector3 esquina = new Vector3((e & 1) == 0 ? b.min.x : b.max.x, (e & 2) == 0 ? b.min.y : b.max.y, (e & 4) == 0 ? b.min.z : b.max.z);
                Vector3 enRaiz = raiz.InverseTransformPoint(mf.transform.TransformPoint(esquina));
                if (!deformada) yAbajo = Mathf.Min(yAbajo, enRaiz.y);
            }
        }
        // Al colocar la rampa suelta, su raíz se apoya en el suelo: la parte de abajo está en y = 0 (o un poco más abajo).
        if (deformada || yAbajo == float.MaxValue) yAbajo = 0f;
        yAbajo = Mathf.Max(yAbajo, 0f);

        Vector3 escala = raiz.lossyScale;
        float largo = Mathf.Abs(maxZ - minZ) * Mathf.Abs(escala.z);
        const float grosor = 0.3f;
        int n = Mathf.Max(1, Mathf.RoundToInt(largo / separacion));

        Physics.SyncTransforms();
        for (int i = 0; i < n; i++)
        {
            float z = Mathf.Lerp(minZ, maxZ, (i + 0.5f) / n);
            Vector3 local = new Vector3(0f, yAbajo, z);
            Vector3 arriba = raiz.TransformPoint(deformada ? forma.Deformar(local) : local);

            if (!Physics.Raycast(arriba + Vector3.up * 0.05f, Vector3.down, out RaycastHit suelo, 200f, capaSuelo, QueryTriggerInteraction.Ignore))
                continue;
            float alto = arriba.y - suelo.point.y;
            if (alto < alturaMinima) continue;

            // El pilar entra un poco en la rampa y en el suelo para que no se vea separado.
            float alto2 = alto + grosor * 0.5f + 0.1f;
            Vector3 dir = deformada ? raiz.rotation * (forma.GiroExtra(z) * Vector3.forward) : raiz.forward;
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            Quaternion giro = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;

            GameObject pilar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pilar.name = "SoporteRampa";
            pilar.layer = gameObject.layer;
            pilar.transform.SetPositionAndRotation(
                new Vector3(arriba.x, suelo.point.y - 0.1f + alto2 * 0.5f, arriba.z), giro);
            pilar.transform.localScale = new Vector3(grosor, alto2, grosor);
            if (material != null) pilar.GetComponent<MeshRenderer>().sharedMaterial = material;
            pilares.Add(pilar);
        }
    }
}
