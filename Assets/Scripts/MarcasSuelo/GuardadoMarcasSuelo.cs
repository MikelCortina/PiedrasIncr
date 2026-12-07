using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Guarda el MapaMarcasSuelo como PNG junto a la partida (slot_N_marcas_suelo.png) y lo
/// recupera al cargarla. Se engancha a los eventos de GuardadoPartidaJuego, así que el
/// sistema de guardado no sabe nada de marcas. El PNG se borra con la ranura (SaveStorage.DeleteSlot).
/// </summary>
[RequireComponent(typeof(MapaMarcasSuelo))]
public class GuardadoMarcasSuelo : MonoBehaviour
{
    private const string NombreArchivo = "marcas_suelo.png";

    private MapaMarcasSuelo mapa;

    void Awake()
    {
        mapa = GetComponent<MapaMarcasSuelo>();
    }

    void OnEnable()
    {
        GuardadoPartidaJuego.PartidaGuardada += Guardar;
        GuardadoPartidaJuego.PartidaCargada += Cargar;
    }

    void OnDisable()
    {
        GuardadoPartidaJuego.PartidaGuardada -= Guardar;
        GuardadoPartidaJuego.PartidaCargada -= Cargar;
    }

    private void Guardar(int ranura)
    {
        if (mapa == null || !mapa.Listo)
            return;

        string ruta = new SaveStorage().GetAttachmentPath(ranura, NombreArchivo);
        string temporal = ruta + ".tmp";
        Texture2D lectura = mapa.LeerComoTextura8Bits();

        try
        {
            byte[] png = lectura.EncodeToPNG();
            Directory.CreateDirectory(Path.GetDirectoryName(ruta));

            // Primero al temporal: si algo falla no se pierde el PNG anterior.
            File.WriteAllBytes(temporal, png);
            File.Copy(temporal, ruta, true);
            File.Delete(temporal);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MARCAS SUELO] No se han podido guardar las marcas del suelo: " + ex.Message);
        }
        finally
        {
            Destroy(lectura);
        }
    }

    private void Cargar(int ranura)
    {
        if (mapa == null || !mapa.Listo)
            return;

        string ruta = new SaveStorage().GetAttachmentPath(ranura, NombreArchivo);

        // Partida guardada antes de existir las marcas: suelo limpio.
        if (!File.Exists(ruta))
        {
            mapa.Borrar();
            return;
        }

        var imagen = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
        try
        {
            if (imagen.LoadImage(File.ReadAllBytes(ruta), false))
                mapa.CopiarDesde(imagen);
            else
                Debug.LogWarning("[MARCAS SUELO] El PNG de marcas está dañado; se empieza con el suelo limpio.");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MARCAS SUELO] No se han podido cargar las marcas del suelo: " + ex.Message);
        }
        finally
        {
            Destroy(imagen);
        }
    }
}
