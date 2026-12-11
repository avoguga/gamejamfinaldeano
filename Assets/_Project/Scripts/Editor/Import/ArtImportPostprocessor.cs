using UnityEditor;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Import settings for the assets produced by the unity-assets pipeline (Docs/IMPORT_ASSETS.md):
    /// - Art/Textures/PSX: hand-painted PSX textures, nearest, no mipmaps, uncompressed, repeat (REV_ARTE b9).
    /// - Art/Textures/Env: greyscale pattern tiles (linear, point, repeat, no mips).
    /// - Art/Textures/LUT: LUT_/PAL_ = data textures (linear, point, clamp); CLUT_ = URP Color Lookup strip (linear, clamp).
    /// The .glb models are imported by glTFast (samplers NEAREST come from the file).
    /// Only applies on first import or reimport; settings changed by hand in the Inspector afterwards are kept until a reimport.
    /// </summary>
    public sealed class ArtImportPostprocessor : AssetPostprocessor
    {
        const string PSX = "Assets/_Project/Art/Textures/PSX/";
        const string LUT = "Assets/_Project/Art/Textures/LUT/";
        const string ENVT = "Assets/_Project/Art/Textures/Env/";

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            string p = assetPath.Replace('\\', '/');
            if (p.StartsWith(PSX))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaSource = TextureImporterAlphaSource.None;
            }
            else if (p.StartsWith(ENVT))
            {
                // greyscale ground/facade pattern tiles: luminance multiplied by the palette colour -> linear data
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            else if (p.StartsWith(LUT))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;            // index LUT / palette / colour lookup: exact bytes
                ti.mipmapEnabled = false;
                ti.filterMode = System.IO.Path.GetFileName(p).StartsWith("CLUT_") ? FilterMode.Bilinear : FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaSource = System.IO.Path.GetFileName(p).StartsWith("CLUT_") ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.isReadable = System.IO.Path.GetFileName(p).StartsWith("PAL_"); // the palette is also read on the CPU (PaletteDef tools)
            }
        }
    }
}
