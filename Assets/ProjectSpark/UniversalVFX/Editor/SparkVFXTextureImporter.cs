using UnityEditor;
using UnityEngine;
namespace ProjectSpark.UniversalVFX.Editor {
    public sealed class SparkVFXTextureImporter : AssetPostprocessor {
        void OnPreprocessTexture(){if(!assetPath.StartsWith(SparkVFXStudio.Root+"/Textures/"))return;var t=(TextureImporter)assetImporter;if(assetPath.Contains("/Textures/Flipbooks/")){t.textureType=TextureImporterType.Default;t.sRGBTexture=true;t.alphaIsTransparency=true;t.mipmapEnabled=false;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;t.maxTextureSize=512;t.textureCompression=TextureImporterCompression.Compressed;return;}if(assetPath.Contains("/Textures/PBR/")){bool normal=assetPath.EndsWith("_Normal.png",System.StringComparison.OrdinalIgnoreCase);t.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;t.sRGBTexture=!normal;t.alphaIsTransparency=false;t.mipmapEnabled=true;t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;t.maxTextureSize=512;t.textureCompression=TextureImporterCompression.Compressed;return;}t.textureType=TextureImporterType.Default;t.sRGBTexture=false;t.alphaIsTransparency=true;t.mipmapEnabled=false;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;t.maxTextureSize=256;t.textureCompression=TextureImporterCompression.Compressed;}
    }
}
