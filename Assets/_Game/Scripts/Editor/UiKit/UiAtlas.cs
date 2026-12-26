using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;

namespace Game.Editor.UiKit
{
    /// <summary>
    /// Packs the pictures of the screens into two sheets, so that a screen full of buttons is drawn in a few calls instead of
    /// one or more for each picture (the hunt screen took 50): one sheet with the kit's pieces and the hunt's icons, one with
    /// the farm's icons. What is shown alone and large (the scope's quarter, the red edge, a gun from the side) stays by itself.
    /// </summary>
    public static class UiAtlas
    {
        public const string Dir = "Assets/_Game/Art/UI/Atlases";
        public const string HuntPath = Dir + "/A_UiHunt.spriteatlasv2", FarmPath = Dir + "/A_UiFarm.spriteatlasv2";
        const int MostSize = 2048;

        static readonly HashSet<string> alone = new HashSet<string> { "S_ScopeQuarter", "S_Vignette" };

        /// <summary>The icons the hunt screen and its cards show; every other icon belongs to the farm's screens.</summary>
        static readonly string[] huntIcons =
        {
            "Sense", "Map", "Inspect", "Reload", "Crouch", "Stand", "Breath", "Fire", "Bird", "Hand", "Scope", "Dog", "PredatorCall", "WindChecker",
            "Sound", "Picture", "Controls", "Track", "Settings", "Watch", "Coin", "Wood", "Iron", "Leather", "CageTrap", "TrailCam",
            "Wolf", "Fox", "Jackal", "WildDog",
        };

        [MenuItem("Game/UI/Pack UI Pictures")]
        static void Menu()
        {
            var log = new StringBuilder("[ui atlas]\n");
            Build(log);
            Debug.Log(log);
        }

        public static void Build(StringBuilder log)
        {
            if (EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2) EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            Directory.CreateDirectory(Dir);
            var pieces = Pictures(UiKitSprites.SpriteDir).Where(p => !alone.Contains(Path.GetFileNameWithoutExtension(p)));
            var hunt = huntIcons.Select(n => $"{UiKitSprites.IconDir}/I_{n}.png").ToArray();
            var farm = UiKitSprites.Icons.Except(huntIcons).Append("Guns").Select(n => $"{UiKitSprites.IconDir}/I_{n}.png");
            Pack(HuntPath, pieces.Concat(hunt), log);
            Pack(FarmPath, farm, log);
        }

        static IEnumerable<string> Pictures(string dir) =>
            Directory.GetFiles(dir, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p, System.StringComparer.Ordinal);

        /// <summary>The sheet is compressed; a picture that comes to it compressed would lose twice. (The game never loads the
        /// picture itself.) All in one go: Unity packs the sheet again after every single import.</summary>
        static void CompressOnceOnly(string[] pictures)
        {
            var twice = pictures.Select(AssetImporter.GetAtPath).OfType<TextureImporter>().Where(t => t.textureCompression != TextureImporterCompression.Uncompressed).ToArray();
            if (twice.Length == 0) return;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var t in twice) { t.textureCompression = TextureImporterCompression.Uncompressed; t.SaveAndReimport(); }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        static void Pack(string path, IEnumerable<string> pictures, StringBuilder log)
        {
            var list = new List<Object>();
            var all = pictures.ToArray();
            CompressOnceOnly(all);
            foreach (var p in all)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (texture) list.Add(texture);
                else log.AppendLine("MISSING " + p);
            }
            var atlas = new SpriteAtlasAsset();
            atlas.Add(list.ToArray());
            SpriteAtlasAsset.Save(atlas, path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(path);
            importer.includeInBuild = true;
            // whole rectangles, never turned: sliced, tiled and filled images need them so
            importer.packingSettings = new SpriteAtlasPackingSettings
                { blockOffset = 1, padding = 4, enableRotation = false, enableTightPacking = false, enableAlphaDilation = false };
            importer.textureSettings = new SpriteAtlasTextureSettings
                { filterMode = FilterMode.Bilinear, generateMipMaps = false, readable = false, sRGB = true, anisoLevel = 1 };
            var format = importer.GetPlatformSettings("DefaultTexturePlatform");
            format.maxTextureSize = MostSize;
            format.format = TextureImporterFormat.Automatic;
            format.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformSettings(format);
            importer.SaveAndReimport();
            log.AppendLine($"packed {list.Count} pictures into {path}");
        }
    }
}
