using System;
using System.Collections.Generic;
using Game.Core.Analytics;
using Game.Economy;
using Game.Save;
using Game.Weapons;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>What a gun on the rack is to the player.</summary>
    public enum GunState
    {
        /// <summary>The one taken on hunts.</summary>
        InHand,
        Owned,
        ForSale,
        /// <summary>For sale, from a higher hunter level on.</summary>
        LevelLow,
        /// <summary>Not for sale: it comes another way (<see cref="WeaponDefinition.howToGet"/>).</summary>
        Elsewhere,
    }

    /// <summary>
    /// The gun rack's rules (plan section 12, "Armory"): which guns the player has, which one goes along on hunts, and buying
    /// one for coins from the hunter level that opens it. A gun is owned for good (SaveData.owned) and the one in hand is
    /// saved (SaveData.huntWeapon); the hunt scene's <see cref="WeaponLoadout"/> puts it into the hunter's hands.
    /// </summary>
    public static class Guns
    {
        /// <summary>A gun was taken in hand.</summary>
        public static event Action<WeaponDefinition> Taken;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Taken = null;

        /// <summary>A gun is owned when it needs no item (the starting rifle), or the save holds its item.</summary>
        public static bool Owns(SaveData d, WeaponDefinition w) => w && (string.IsNullOrEmpty(w.itemId) || d.Owns(w.itemId));

        /// <summary>The saved choice when it is owned, otherwise the first owned gun.</summary>
        public static WeaponDefinition InHand(SaveData d, IEnumerable<WeaponDefinition> guns)
        {
            WeaponDefinition first = null;
            foreach (var w in guns)
            {
                if (!Owns(d, w)) continue;
                if (!first) first = w;
                if ((w.itemId ?? "") == (d.huntWeapon ?? "")) return w;
            }
            return first;
        }

        /// <summary>The guns the player sees on the rack.</summary>
        public static List<WeaponDefinition> OnRack(SaveData d, IEnumerable<WeaponDefinition> guns)
        {
            var list = new List<WeaponDefinition>();
            foreach (var w in guns) if (w && (!w.ownersOnly || Owns(d, w))) list.Add(w);
            return list;
        }

        public static int Price(WeaponDefinition w) => w.coins <= 0 ? 0 : Mathf.Max(1, RemoteTuning.GetInt("price_" + w.itemId, w.coins));

        /// <summary>The hunter level that opens it (0: any).</summary>
        public static int Level(WeaponDefinition w)
        {
            int level = Progression.LevelFor(w.itemId, out var track);
            return track == UnlockTrack.Hunter ? level : 0;
        }

        public static GunState StateOf(SaveData d, WeaponDefinition w, WeaponDefinition inHand, int hunterLevel) =>
            Owns(d, w) ? (w == inHand ? GunState.InHand : GunState.Owned)
            : w.coins <= 0 ? GunState.Elsewhere
            : hunterLevel < Level(w) ? GunState.LevelLow : GunState.ForSale;

        /// <summary>Pays for a gun and takes it in hand. False when it is not for sale to this player, or the coins are short.</summary>
        public static bool Buy(WeaponDefinition w)
        {
            var d = SaveGame.Data;
            if (!w || StateOf(d, w, null, Progression.HunterLevel) != GunState.ForSale) return false;
            int price = Price(w);
            if (!Wallet.TrySpend(Currency.Coins, price, w.itemId, false)) return false;
            d.Grant(w.itemId);
            AnalyticsEvents.Log("gun_buy", ("weapon", w.itemId), ("price", price), ("hunter_level", Progression.HunterLevel));
            return Take(w);   // and with it one save for all of it
        }

        /// <summary>Takes an owned gun on hunts from now on.</summary>
        public static bool Take(WeaponDefinition w)
        {
            var d = SaveGame.Data;
            if (!Owns(d, w)) return false;
            d.huntWeapon = w.itemId ?? "";
            SaveGame.Save();
            AnalyticsEvents.Log("weapon_choose", ("weapon", string.IsNullOrEmpty(w.itemId) ? "starter" : w.itemId));
#if UNITY_EDITOR
            WeaponLoadout.Trying = "";   // a choice at the rack ends the editor's trial
#endif
            Taken?.Invoke(w);
            return true;
        }

        // ---------- what the player has not seen yet ----------

        static string SeenKey(WeaponDefinition w) => "rack_" + w.itemId;

        /// <summary>A gun can be bought now that could not when the player last looked at the rack.</summary>
        public static bool News(SaveData d, IEnumerable<WeaponDefinition> guns, int hunterLevel, int coins)
        {
            foreach (var w in guns) if (Within(d, w, hunterLevel, coins) && !d.story.TipDone(SeenKey(w))) return true;
            return false;
        }

        /// <summary>The player looks at the rack: what can be bought now is no news any more. Saved with the next save.</summary>
        public static void MarkSeen(SaveData d, IEnumerable<WeaponDefinition> guns, int hunterLevel, int coins)
        {
            bool any = false;
            foreach (var w in guns) if (Within(d, w, hunterLevel, coins)) any |= d.story.MarkTipDone(SeenKey(w));
            if (any && d == SaveGame.Data) SaveGame.MarkDirty();
        }

        static bool Within(SaveData d, WeaponDefinition w, int hunterLevel, int coins) =>
            w && StateOf(d, w, null, hunterLevel) == GunState.ForSale && coins >= Price(w);
    }
}
