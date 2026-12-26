using System.IO;
using System.Linq;
using System.Text;
using Game.Hunt;
using Game.Weapons;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The gun rack's data (owner, 2026-12-25): which guns there are, in the rack's order, and what stands beside each: a line
    /// about it, its price or how to get it, its picture. The hunt scene's loadout takes its kits from the same list, so
    /// every gun on the rack can also be carried.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        internal const string GunCatalogPath = WeaponsDataDir + "/GunCatalog.asset";
        /// <summary>The pictures of the guns from the side (PhotographGuns). Each stays a texture of its own, outside the picture sheets.</summary>
        internal const string GunPictureDir = "Assets/_Game/Art/UI/Guns";

        /// <summary>What a gun is on the rack.</summary>
        struct RackCard
        {
            /// <summary>Its kit (Kit_...), and its picture (G_...).</summary>
            public string kit;
            public string description, howToGet;
            /// <summary>Its price; the hunter level that opens it is in ProgressionConfig, under its item id.</summary>
            public int coins;
            public bool ownersOnly;
        }

        static readonly RackCard[] rack =
        {
            new RackCard { kit = "HuntingRifle", description = "The rifle you came with: light, honest and good for most hunts. The workshop can fit a stronger scope to it." },
            new RackCard { kit = "VeteranRifle", ownersOnly = true, description = "The hunting rifle in walnut, silver and brass, with a wolf's head on the stock. Thank you for hunting with us from the start." },
            new RackCard { kit = "BoltRifle", howToGet = "It is the daily reward on day 7. Look under Rewards on the farm.", description = "Hits harder and reaches further than the hunting rifle, through a stronger scope. It takes longer to reload." },
            // for sale (GrayboxR01Builder.NewGuns)
            new RackCard { kit = "OakClassic", coins = 1200, description = "Oak and steel. It reaches further than the hunting rifle and lies steadier in the hands. Good at everything." },
            new RackCard { kit = "AmmoStock", coins = 2000, description = "Spare rounds ride on the stock, so it is loaded again in no time. For wolves that come in numbers." },
            new RackCard { kit = "CamoSilencer", coins = 3000, description = "The silencer keeps the shot to yourself: only animals close by hear it. It does not reach as far." },
            new RackCard { kit = "StagHunter", coins = 5000, description = "Made for the long shot: a strong scope, a flat path and a steady hold. It kicks, and it takes its time to load." },
        };

        static WeaponKit GunKit(string name) => AssetDatabase.LoadAssetAtPath<WeaponKit>($"{WeaponsDataDir}/Kit_{name}.asset");

        /// <summary>Every gun that is built, in the rack's order.</summary>
        static WeaponKit[] GunKits() => rack.Select(c => GunKit(c.kit)).Where(k => k && k.definition && k.viewModel).ToArray();

        /// <summary>The catalog the rack is made from, up to date with the guns that are built. What stands beside a gun is
        /// written once and can be tuned in its asset after that; the picture is taken when there is one.</summary>
        internal static GunCatalog EnsureGunCatalog(StringBuilder log)
        {
            foreach (var card in rack)
            {
                var kit = GunKit(card.kit);
                if (!kit || !kit.definition) continue;
                var def = kit.definition;
                bool changed = false;
                if (string.IsNullOrEmpty(def.description))
                {
                    def.description = card.description; def.howToGet = card.howToGet ?? ""; def.coins = card.coins; def.ownersOnly = card.ownersOnly;
                    changed = true;
                }
                var picture = GunPicture(card.kit);
                if (picture && def.picture != picture) { def.picture = picture; changed = true; }
                if (changed) EditorUtility.SetDirty(def);
            }
            var catalog = EnsureAsset<GunCatalog>(GunCatalogPath, log);
            var guns = GunKits().Select(k => k.definition).ToArray();
            if (!catalog.guns.SequenceEqual(guns)) { catalog.guns = guns; EditorUtility.SetDirty(catalog); }
            log.AppendLine($"gun rack: {guns.Length} guns ({string.Join(", ", guns.Select(g => g.displayName))})");
            return catalog;
        }

        /// <summary>
        /// The rack's pictures, from the models themselves: each gun whole and level, from its left (the veteran's medallion
        /// is on that side), muzzle to the left. Afterwards for each, before the next build:
        /// python Tools/ImageGen/finish_render_icon.py SourceAssets/Generated/Images/UI/Guns/BoltRifle_render.png
        /// Assets/_Game/Art/UI/Guns/G_BoltRifle.png 1024
        /// </summary>
        [MenuItem("Game/Graybox/Photograph the Guns")]
        public static void PhotographGuns()
        {
            foreach (var kit in rack.Select(c => GunKit(c.kit)).Where(k => k && k.viewModel))
            {
                string name = kit.name.Substring("Kit_".Length);
                var mesh = WholeGun(kit.viewModel, name, out var mats);
                var gun = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                gun.GetComponent<MeshFilter>().sharedMesh = mesh;
                gun.GetComponent<MeshRenderer>().sharedMaterials = mats;
                UiKit.ModelPicture.Take(gun, $"SourceAssets/Generated/Images/UI/Guns/{name}_render.png", new Vector3(1f, -0.10f, 0.16f), 0f, 2400, 900);
                Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>A gun of the rack with its butt and all, as a plain mesh in its own frame.</summary>
        static Mesh WholeGun(GameObject viewModel, string name, out Material[] materials)
        {
            if (name == "BoltRifle") return WholeBoltRifle(viewModel, out materials);
            return File.Exists(NewGunModel(name)) ? WholeNewGun(viewModel, name, out materials) : WholeRifle(viewModel, name, out materials, out _, int.MaxValue);
        }

        /// <summary>A gun's picture, imported for the screen: shown large and small, so with mip maps.</summary>
        static Sprite GunPicture(string gun)
        {
            string path = $"{GunPictureDir}/G_{gun}.png";
            if (!File.Exists(path)) return null;
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) { AssetDatabase.ImportAsset(path); ti = (TextureImporter)AssetImporter.GetAtPath(path); }
            var android = ti.GetPlatformTextureSettings("Android");
            if (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single || !ti.mipmapEnabled || ti.maxTextureSize != 1024
                || !android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 1024;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
