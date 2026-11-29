using UnityEditor;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Enforces ultra-sharp 4K/2K High-Quality Trilinear + 16x Anisotropic import settings
    /// across all Kenyan PBR architectural, tarmac, concrete, and terrain textures.
    /// </summary>
    public class KenyaUltra4KTextureImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string norm = assetPath.Replace('\\', '/');
            if (!norm.Contains("Assets/KenyaStreetSim/Textures/Ultra4K/") &&
                !norm.Contains("Assets/KenyaStreetSim/Textures/CC0_PBR/"))
                return;

            var imp = (TextureImporter)assetImporter;
            bool isNormal = norm.IndexOf("_Normal", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isShadow = norm.IndexOf("ContactShadow", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isHdrSky = norm.EndsWith(".hdr", System.StringComparison.OrdinalIgnoreCase);

            if (isHdrSky)
            {
                imp.maxTextureSize = 4096;
                imp.anisoLevel = 4;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }

            if (isNormal)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.sRGBTexture = false;
            }
            else if (isShadow)
            {
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 512;
                imp.anisoLevel = 8;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            else
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
            }

            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 16;
            imp.mipmapEnabled = true;
            imp.mipMapBias = -0.35f; // Crisp 4K texture sharpness at oblique road & building angles!
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
