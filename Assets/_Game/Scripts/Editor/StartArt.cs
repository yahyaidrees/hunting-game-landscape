using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>The start screen's painted picture and the style of the title on it.</summary>
    static class StartArt
    {
        const string PicturePath = "Assets/_Game/Art/UI/Start/T_StartPicture.png";
        const string TitlePath = UiKit.Kit.FontDir + "/ZillaSlab-Bold SDF - StartTitle.mat";

        /// <summary>The farmer and the dog above the farm, 3 to 2; its upper third is sky, for the title.</summary>
        public static Sprite Picture
        {
            get
            {
                if (AssetImporter.GetAtPath(PicturePath) is not TextureImporter ti) throw new System.Exception("start picture missing: " + PicturePath);
                var android = ti.GetPlatformTextureSettings("Android");
                if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled || !android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.mipmapEnabled = false;
                    ti.alphaSource = TextureImporterAlphaSource.None;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.maxTextureSize = 2048;
                    ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                        { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 100 });
                    ti.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Sprite>(PicturePath);
            }
        }

        /// <summary>The kit's outlined style with a closer shadow: at the title's size the kit's own reaches into the
        /// neighbouring letters of the font's picture and draws small dashes above the words.</summary>
        public static Material TitleStyle
        {
            get
            {
                var from = UiKit.Kit.OutlinedMaterial(UiKit.Kit.Font.Title);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(TitlePath);
                if (!mat) { mat = new Material(from) { name = "ZillaSlab-Bold SDF - StartTitle" }; AssetDatabase.CreateAsset(mat, TitlePath); }
                mat.shader = from.shader;
                mat.CopyPropertiesFromMaterial(from);
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
                mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.6f));
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.15f);
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.3f);
                mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.1f);
                mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.2f);
                EditorUtility.SetDirty(mat);
                return mat;
            }
        }
    }
}
