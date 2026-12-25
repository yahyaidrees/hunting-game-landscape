using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>The pictures of the legend and its forest as sprites (Tools/Textures/legend_pictures.py makes them).</summary>
    static class LegendArt
    {
        const string Dir = "Assets/_Game/Art/UI/Legend";

        /// <summary>The farmer's drawing of the track: ink, no paper.</summary>
        public static Sprite Track => Load("T_ThreeToes_Track", 512);
        /// <summary>The pine forest, twice as wide as high.</summary>
        public static Sprite Forest => Load("T_PineForest", 1024);
        /// <summary>The same as a round picture, for the map.</summary>
        public static Sprite ForestPin => Load("T_PineForest_Pin", 256);

        static Sprite Load(string name, int size)
        {
            string path = $"{Dir}/{name}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) throw new System.Exception("legend picture missing: " + path);
            if (ti.textureType != TextureImporterType.Sprite || ti.maxTextureSize != size || ti.mipmapEnabled)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = size;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
