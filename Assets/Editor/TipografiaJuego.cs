using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Tipografía del juego: una sola fuente para todo, definida en el TemaUINeon (Resources/TemaUINeon).
///  - tema.fuenteIMGUI = el .ttf original (lo usan los HUD de OnGUI).
///  - tema.fuenteTMP   = la fuente TMP (SDF) que se GENERA desde ese .ttf. No se edita ni se duplica a mano.
///
/// Tools > PiedrasIncr > Tipografía > Regenerar fuente del juego
///   Rehace la fuente TMP desde el .ttf del tema, en el mismo asset (mismo GUID y material),
///   así las escenas y prefabs que la usan no se rompen. Si no existe, la crea junto al .ttf.
///   Para cambiar la tipografía del juego: pon otro .ttf en 'fuenteIMGUI' y regenera.
///
/// Además, cada vez que se importa la fuente TMP o el .ttf (p. ej. tras un pull) se comprueba que la
/// fuente TMP salga de ese .ttf; si alguien la ha sobrescrito con otra, avisa con un error en la consola.
/// </summary>
public static class TipografiaJuego
{
    private const string Menu = "Tools/PiedrasIncr/Tipografía/";
    private const int TamanoMuestreo = 90;
    private const int Relleno = 9;
    private const int TamanoAtlas = 1024;

    // Lo que se mete en el atlas desde el principio (el resto se añade solo al usarse).
    private const string CaracteresIniciales =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

    [MenuItem(Menu + "Regenerar fuente del juego")]
    private static void Regenerar()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Tipografía", "Sal del modo Play y vuelve a intentarlo.", "OK");
            return;
        }

        TemaUINeon tema = Resources.Load<TemaUINeon>(TemaUINeon.RutaResources);
        if (tema == null || tema.fuenteIMGUI == null)
        {
            EditorUtility.DisplayDialog("Tipografía",
                "Falta el TemaUINeon en Resources o su 'Fuente IMGUI' (el .ttf del juego).", "OK");
            return;
        }

        Font ttf = tema.fuenteIMGUI;
        PrepararImportadorTTF(ttf);

        TMP_FontAsset fuente = tema.fuenteTMP;
        string informe;
        if (fuente == null)
        {
            fuente = Crear(ttf);
            if (fuente == null) return;
            Undo.RecordObject(tema, "Fuente del juego");
            tema.fuenteTMP = fuente;
            EditorUtility.SetDirty(tema);
            informe = "Creada " + AssetDatabase.GetAssetPath(fuente) + " y puesta en el tema.";
        }
        else
        {
            if (!RehacerDesde(fuente, ttf)) return;
            informe = "Regenerada " + AssetDatabase.GetAssetPath(fuente) + " desde " + ttf.name + ".";
        }

        fuente.TryAddCharacters(CaracteresIniciales, out string faltan);
        if (tema.quitarTildes) SinTildes.PrepararFuente(fuente);

        EditorUtility.SetDirty(fuente);
        AssetDatabase.SaveAssets();

        Debug.Log("[Tipografía] " + informe + (string.IsNullOrEmpty(faltan) ? "" : " El .ttf no tiene: " + faltan));
        EditorUtility.DisplayDialog("Tipografía", informe + "\n\nToda la UI toma la fuente del tema al cargar la escena.", "OK");
    }

    [MenuItem(Menu + "Comprobar fuente del juego")]
    private static void ComprobarDesdeMenu()
    {
        if (Comprobar(out string motivo))
            EditorUtility.DisplayDialog("Tipografía", "La fuente TMP del tema sale de su .ttf. Todo bien.", "OK");
        else
            EditorUtility.DisplayDialog("Tipografía", motivo, "OK");
    }

    /// <summary>True si la fuente TMP del tema está generada desde el .ttf del tema.</summary>
    public static bool Comprobar(out string motivo)
    {
        motivo = null;
        TemaUINeon tema = Resources.Load<TemaUINeon>(TemaUINeon.RutaResources);
        if (tema == null || tema.fuenteTMP == null || tema.fuenteIMGUI == null) return true; // Nada que comprobar.

        TMP_FontAsset fuente = tema.fuenteTMP;
        Font ttf = tema.fuenteIMGUI;

        if (fuente.sourceFontFile != ttf)
        {
            motivo = $"La fuente TMP '{fuente.name}' no sale de '{ttf.name}' (sale de " +
                     $"'{(fuente.sourceFontFile != null ? fuente.sourceFontFile.name : "ninguna")}').";
        }
        else if (FontEngine.LoadFontFace(ttf, TamanoMuestreo) == FontEngineError.Success &&
                 FontEngine.GetFaceInfo().familyName != fuente.faceInfo.familyName)
        {
            motivo = $"La fuente TMP '{fuente.name}' tiene las medidas de '{fuente.faceInfo.familyName}', " +
                     $"no de '{FontEngine.GetFaceInfo().familyName}': alguien la ha sobrescrito con otra fuente.";
        }

        if (motivo == null) return true;
        motivo += "\nArréglalo con Tools > PiedrasIncr > Tipografía > Regenerar fuente del juego (no la edites a mano).";
        return false;
    }

    // Misma ruta, mismo GUID y mismo material: solo cambia el contenido.
    private static bool RehacerDesde(TMP_FontAsset fuente, Font ttf)
    {
        if (FontEngine.LoadFontFace(ttf, TamanoMuestreo) != FontEngineError.Success)
        {
            EditorUtility.DisplayDialog("Tipografía", "TextMeshPro no puede leer " + ttf.name + ".", "OK");
            return false;
        }
        FaceInfo cara = FontEngine.GetFaceInfo();

        SerializedObject so = new SerializedObject(fuente);
        so.FindProperty("m_SourceFontFile").objectReferenceValue = ttf;
        so.FindProperty("m_SourceFontFileGUID").stringValue =
            AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(ttf));
        so.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Dynamic;
        so.ApplyModifiedPropertiesWithoutUndo();

        fuente.faceInfo = cara;
        fuente.ClearFontAssetData(false); // Vacía glifos y atlas; se rellenan con el .ttf nuevo.
        return true;
    }

    private static TMP_FontAsset Crear(Font ttf)
    {
        string rutaTTF = AssetDatabase.GetAssetPath(ttf);
        string ruta = Path.Combine(Path.GetDirectoryName(rutaTTF), Path.GetFileNameWithoutExtension(rutaTTF) + " SDF.asset")
                          .Replace('\\', '/');
        if (AssetDatabase.LoadAssetAtPath<Object>(ruta) != null)
        {
            EditorUtility.DisplayDialog("Tipografía",
                "Ya existe " + ruta + " pero el tema no la usa. Ponla en 'Fuente TMP' del TemaUINeon y regenera.", "OK");
            return null;
        }

        TMP_FontAsset fuente = TMP_FontAsset.CreateFontAsset(ttf, TamanoMuestreo, Relleno, GlyphRenderMode.SDFAA,
                                                             TamanoAtlas, TamanoAtlas, AtlasPopulationMode.Dynamic, false);
        if (fuente == null)
        {
            EditorUtility.DisplayDialog("Tipografía", "TextMeshPro no ha podido crear la fuente.", "OK");
            return null;
        }

        fuente.name = Path.GetFileNameWithoutExtension(ruta);
        AssetDatabase.CreateAsset(fuente, ruta);

        // El atlas y el material van dentro del asset, como en las fuentes que crea TMP.
        if (fuente.atlasTextures != null && fuente.atlasTextures.Length > 0 && fuente.atlasTextures[0] != null)
        {
            fuente.atlasTextures[0].name = fuente.name + " Atlas";
            AssetDatabase.AddObjectToAsset(fuente.atlasTextures[0], fuente);
        }
        if (fuente.material != null)
        {
            fuente.material.name = fuente.name + " Material";
            AssetDatabase.AddObjectToAsset(fuente.material, fuente);
        }
        return fuente;
    }

    // Los HUD de OnGUI usan el .ttf directamente: tiene que ser dinámico e incluir los datos de la fuente.
    private static void PrepararImportadorTTF(Font ttf)
    {
        if (!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(ttf)) is TrueTypeFontImporter importador)) return;
        if (importador.fontTextureCase == FontTextureCase.Dynamic && importador.includeFontData) return;

        importador.fontTextureCase = FontTextureCase.Dynamic;
        importador.includeFontData = true;
        importador.SaveAndReimport();
    }

    // Vigila la fuente: al abrir el proyecto y cada vez que se importa la fuente TMP o el .ttf del tema.
    private class Vigilante : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importados, string[] borrados, string[] movidos, string[] origenes,
                                                   bool recargaDominio)
        {
            TemaUINeon tema = Resources.Load<TemaUINeon>(TemaUINeon.RutaResources);
            if (tema == null || tema.fuenteTMP == null || tema.fuenteIMGUI == null) return;

            string rutaFuente = AssetDatabase.GetAssetPath(tema.fuenteTMP);
            string rutaTTF = AssetDatabase.GetAssetPath(tema.fuenteIMGUI);
            bool tocaFuente = recargaDominio;
            foreach (string ruta in importados)
                if (ruta == rutaFuente || ruta == rutaTTF || ruta.EndsWith("/TemaUINeon.asset")) { tocaFuente = true; break; }
            if (!tocaFuente) return;

            if (!Comprobar(out string motivo))
                Debug.LogError("[Tipografía] " + motivo, tema.fuenteTMP);
        }
    }
}
