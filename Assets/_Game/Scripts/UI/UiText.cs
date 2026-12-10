using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Game.UI
{
    /// <summary>One line of screen text: its key in the "UI" string table and the English it starts as.</summary>
    public readonly struct Str
    {
        public readonly string key, english;
        public Str(string key, string english) { this.key = key; this.english = english; }

        /// <summary>The text in the player's language (English until the table has a translation).</summary>
        public string Text => UiText.Get(this);
        /// <summary>The text with {0}, {1}... filled in.</summary>
        public string Format(params object[] args) => string.Format(CultureInfo.CurrentCulture, Text, args);
    }

    /// <summary>
    /// Screen text through the Localization package's "UI" string table (Phase 2 plan, M1: text in string tables
    /// from here on). Every line is declared once in <see cref="UiStrings"/> with its English; the editor's
    /// "Game/Localization/Sync UI String Table" writes those into the table, where translations are added later.
    /// If the table is not loaded yet, or has no entry, the English from the code is shown, never a blank.
    /// </summary>
    public static class UiText
    {
        public const string Table = "UI";

        static StringTable table;

        public static string Get(Str s)
        {
            var t = Loaded();
            var entry = t ? t.GetEntry(s.key) : null;
            var value = entry?.Value;
            return string.IsNullOrEmpty(value) ? s.english : value;
        }

        /// <summary>Starts loading the table (Boot calls it; screens shown before it is ready use the English).</summary>
        public static void Preload()
        {
            try { LocalizationSettings.StringDatabase.GetTableAsync(Table); }
            catch (Exception) { /* no Localization settings: English from the code */ }
        }

        static StringTable Loaded()
        {
            if (table) return table;
            try
            {
                if (!LocalizationSettings.HasSettings || !LocalizationSettings.InitializationOperation.IsDone) return null;
                var op = LocalizationSettings.StringDatabase.GetTableAsync(Table);
                if (op.IsDone) table = op.Result;
            }
            catch (Exception) { }
            return table;
        }
    }

    /// <summary>
    /// The new screens' text (Boot, the farm, the result card's buttons). The hunt HUD built in Phase 1 still
    /// has its English in the scene and moves here screen by screen.
    /// </summary>
    public static class UiStrings
    {
        public static readonly Str Loading = new Str("boot.loading", "Loading...");

        public static readonly Str ResultHuntAgain = new Str("result.hunt_again", "Hunt again");
        public static readonly Str ResultToFarm = new Str("result.to_farm", "Back to the farm");
        public static readonly Str ResultNoReward = new Str("result.no_reward", "No reward");
        public static readonly Str ResultCoins = new Str("result.coins", "+{0} coins");
        public static readonly Str ResultCoinsAndMaterial = new Str("result.coins_material", "+{0} coins   +{1} {2}");

        public static readonly Str Coins = new Str("currency.coins", "coins");
        public static readonly Str Gems = new Str("currency.gems", "gems");
        public static readonly Str Wood = new Str("currency.wood", "wood");
        public static readonly Str Iron = new Str("currency.iron", "iron");
        public static readonly Str Leather = new Str("currency.leather", "leather");

        public static readonly Str FarmTitle = new Str("farm.title", "Your farm");
        public static readonly Str FarmComingSoon = new Str("farm.coming_soon", "The farm, its animals and buildings arrive in the next update.");
        public static readonly Str FarmNextHunt = new Str("farm.next_hunt", "Next hunt");
        public static readonly Str FarmReplayHunt = new Str("farm.replay_hunt", "Hunt again");
        public static readonly Str FarmGoHunting = new Str("farm.go_hunting", "Go hunting");
        public static readonly Str FarmAllDone = new Str("farm.all_done", "You have finished every hunt in the Meadow. New hunts are coming.");

        public static readonly Str WelcomeTitle = new Str("welcome.title", "Welcome back, hunter");
        public static readonly Str WelcomeBody = new Str("welcome.body",
            "Thank you for playing our hunting game. It has been rebuilt from the ground up: real tracking, a farm to protect, and more hunts to come.\n\n" +
            "As a thank-you: {0} gems and a veteran rifle skin.");
        public static readonly Str WelcomeAdsKept = new Str("welcome.ads_kept", "Your ad-free purchase is kept.");
        public static readonly Str WelcomeOk = new Str("welcome.ok", "Thanks!");

        public static Str Currency(Game.Save.Currency c) => c switch
        {
            Game.Save.Currency.Coins => Coins,
            Game.Save.Currency.Gems => Gems,
            Game.Save.Currency.Wood => Wood,
            Game.Save.Currency.Iron => Iron,
            Game.Save.Currency.Leather => Leather,
            _ => new Str("currency." + c.ToString().ToLowerInvariant(), c.ToString().ToLowerInvariant()),
        };

        /// <summary>Every line above (the editor writes them into the string table).</summary>
        public static IEnumerable<Str> All()
        {
            foreach (var f in typeof(UiStrings).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (f.FieldType == typeof(Str)) yield return (Str)f.GetValue(null);
        }
    }
}
