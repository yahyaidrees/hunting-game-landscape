using System.Linq;
using Game.Hunt;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Tries any gun of the rack in a hunt, owned or not (<see cref="WeaponLoadout.Trying"/>): in a running hunt it is in the
    /// hands at once. The save is not touched, and nothing here is in a build.
    /// </summary>
    public static class GunMenu
    {
        const string Try = "Game/Guns/Try/";
        const string Own = Try + "The Save's Own Gun", Bolt = Try + "Bolt-Action Rifle", Oak = Try + "Oak Classic", Ammo = Try + "Ammo Stock",
                     Camo = Try + "Camo Silencer", Stag = Try + "Stag Hunter", Veteran = Try + "Veteran's Rifle";

        [MenuItem(Own, false, 0)] static void TryOwn() => Take("");
        [MenuItem(Bolt, false, 20)] static void TryBolt() => Take("weapon_bolt_rifle");
        [MenuItem(Oak, false, 21)] static void TryOak() => Take("weapon_oak_classic");
        [MenuItem(Ammo, false, 22)] static void TryAmmo() => Take("weapon_ammo_stock");
        [MenuItem(Camo, false, 23)] static void TryCamo() => Take("weapon_camo_silencer");
        [MenuItem(Stag, false, 24)] static void TryStag() => Take("weapon_stag_hunter");
        [MenuItem(Veteran, false, 25)] static void TryVeteran() => Take("skin_rifle_veteran");

        [MenuItem(Own, true)] static bool OwnMark() => Mark(Own, "");
        [MenuItem(Bolt, true)] static bool BoltMark() => Mark(Bolt, "weapon_bolt_rifle");
        [MenuItem(Oak, true)] static bool OakMark() => Mark(Oak, "weapon_oak_classic");
        [MenuItem(Ammo, true)] static bool AmmoMark() => Mark(Ammo, "weapon_ammo_stock");
        [MenuItem(Camo, true)] static bool CamoMark() => Mark(Camo, "weapon_camo_silencer");
        [MenuItem(Stag, true)] static bool StagMark() => Mark(Stag, "weapon_stag_hunter");
        [MenuItem(Veteran, true)] static bool VeteranMark() => Mark(Veteran, "skin_rifle_veteran");

        static bool Mark(string entry, string item) { Menu.SetChecked(entry, WeaponLoadout.Trying == item); return true; }

        static void Take(string item)
        {
            WeaponLoadout.Trying = item;
            var hands = WeaponLoadout.Active ? WeaponLoadout.Active.Current : null;
            string gun = item == "" ? "the save's own gun" : "the " + Name(item);
            Debug.Log(hands ? $"[guns] in the hands now: {hands.definition.displayName}" : $"[guns] the next hunts start with {gun}, until Unity closes. The save is not touched.");
        }

        static string Name(string item)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GunCatalog>(GrayboxR01Builder.GunCatalogPath);
            var gun = catalog ? catalog.guns.FirstOrDefault(g => g && g.itemId == item) : null;
            return gun ? gun.displayName : item;
        }
    }
}
