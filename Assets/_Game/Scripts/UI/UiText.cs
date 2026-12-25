using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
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
        public static readonly Str ResultXp = new Str("result.xp", "+{0} hunter XP");
        public static readonly Str ResultPass = new Str("result.pass", "+{0} pass points");
        public static readonly Str HunterLevel = new Str("level.hunter", "Hunter level {0}");
        public static readonly Str HunterLevelUp = new Str("level.hunter_up", "Hunter level {0}!");
        public static readonly Str FarmLevelUp = new Str("level.farm_up", "Farm level {0}!");
        public static readonly Str LevelUnlocked = new Str("level.unlocked", "New: {0}");
        public static readonly Str LevelNext = new Str("level.next", "Next: {0} at hunter level {1}");

        // the legend of the pine forest (Gate C): the tab on the result card and the journal's page
        public static readonly Str LegendResult = new Str("legend.result", "A strange track in the mud. It is in your journal now.");
        public static readonly Str LegendJournal = new Str("legend.journal", "Field journal");
        public static readonly Str LegendTrackTitle = new Str("legend.track_title", "A track with three toes");
        public static readonly Str LegendTrackNote = new Str("legend.track_note",
            "In the mud, a few steps from the last hunt. Wider than my hand. No claw marks, so it is a cat. A cat shows four toes. This one shows three.\n\n" +
            "No cat that size lives in the meadow. The trail goes up the hill, toward the snow and the pine forest.\n\n" +
            "My father told of a cat like that. He called it Three-Toes.");
        public static readonly Str LegendThreeToes = new Str("legend.three_toes", "Three-Toes");
        public static readonly Str LegendCount = new Str("legend.count", "{0}: sign {1} of {2}");
        public static readonly Str LegendPin = new Str("legend.pin", "Pin it to the hunt board");
        public static readonly Str LegendBack = new Str("legend.back", "Back to the hunt board");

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

        public static readonly Str FarmName = new Str("farm.name", "Hill Farm");
        public static readonly Str FarmHunt = new Str("farm.hunt", "Hunt");
        public static readonly Str FarmCollect = new Str("farm.collect", "Collect");
        public static readonly Str FarmPerHour = new Str("farm.per_hour", "{0}/h");
        public static readonly Str FarmStorageFull = new Str("farm.storage_full", "Storage full");
        public static readonly Str FarmIncomeTitle = new Str("farm.income_title", "Livestock income");
        public static readonly Str FarmRaidAlert = new Str("farm.raid_alert", "Wolves near the paddock!");
        public static readonly Str FarmRaidLoss = new Str("farm.raid_loss", "Income -{0}% until you hunt");
        public static readonly Str FarmCollected = new Str("farm.collected", "+{0} coins collected");
        public static readonly Str FarmUpgradeDone = new Str("farm.upgrade_done", "{0} reached level {1}!");
        public static readonly Str FarmUpgradeStarted = new Str("farm.upgrade_started", "Upgrade started: ready in {0}");
        public static readonly Str FarmNotEnough = new Str("farm.not_enough", "Not enough {0}. Hunt to earn more.");
        public static readonly Str FarmBuilderBusy = new Str("farm.builder_busy", "Your builder is busy. One upgrade at a time.");
        public static readonly Str FarmNotEnoughGems = new Str("farm.not_enough_gems", "Not enough gems.");

        public static readonly Str BuildingLevel = new Str("building.level", "Level {0}");
        public static readonly Str BuildingLevelNext = new Str("building.level_next", "Level {0}  ›  {1}");
        public static readonly Str BuildingIncome = new Str("building.income", "Income");
        public static readonly Str BuildingRaidLoss = new Str("building.raid_loss", "Raid loss");
        public static readonly Str BuildingBuildTime = new Str("building.build_time", "Build time");
        public static readonly Str BuildingCost = new Str("building.cost", "Cost");
        public static readonly Str BuildingUpgrade = new Str("building.upgrade", "Upgrade");
        public static readonly Str BuildingUpgradeFree = new Str("building.upgrade_free", "Upgrade free");
        public static readonly Str BuildingFreeNote = new Str("building.free_note", "Your first upgrade is on the house.");
        public static readonly Str BuildingUpgrading = new Str("building.upgrading", "Upgrading to level {0}");
        public static readonly Str BuildingTimeLeft = new Str("building.time_left", "{0} left");
        public static readonly Str BuildingFinishNow = new Str("building.finish_now", "Finish");
        public static readonly Str BuildingMaxLevel = new Str("building.max_level", "Highest level reached");
        public static readonly Str BuildingBusy = new Str("building.busy", "Wait for the other upgrade to finish.");
        public static readonly Str BuildingDone = new Str("building.done", "Done!");

        public static readonly Str TimeSeconds = new Str("time.seconds", "{0} s");
        public static readonly Str TimeMinutes = new Str("time.minutes", "{0} min");
        public static readonly Str TimeMinutesSeconds = new Str("time.minutes_seconds", "{0} min {1} s");
        public static readonly Str TimeHours = new Str("time.hours", "{0} h");
        public static readonly Str TimeHoursMinutes = new Str("time.hours_minutes", "{0} h {1} min");
        public static readonly Str TimeDays = new Str("time.days", "{0} days");

        /// <summary>A duration the short way: 45 s, 4 min 30 s, 5 min, 2 h, 7 h 59 min.</summary>
        public static string Duration(long seconds)
        {
            seconds = Math.Max(0, seconds);
            if (seconds < 60) return TimeSeconds.Format(seconds);
            long h = seconds / 3600, m = seconds % 3600 / 60, s = seconds % 60;
            if (h == 0) return s == 0 || m >= 10 ? TimeMinutes.Format(m + (m >= 10 && s >= 30 ? 1 : 0)) : TimeMinutesSeconds.Format(m, s);
            return m == 0 ? TimeHours.Format(h) : TimeHoursMinutes.Format(h, m);
        }

        /// <summary>The same for something that runs for weeks: whole days down to the last two, then hours and minutes.</summary>
        public static string LongDuration(long seconds) => seconds >= 2 * 86400 ? TimeDays.Format(seconds / 86400) : Duration(seconds);

        // ---------- optional goals (M3: a star each) ----------
        public static readonly Str GoalCleanKill = new Str("goal.clean_kill", "Clean kill: heart and lungs");
        public static readonly Str GoalOneShot = new Str("goal.one_shot", "Use only one shot");
        public static readonly Str GoalUnderTime = new Str("goal.under_time", "Finish in under {0}");
        public static readonly Str GoalNoSense = new Str("goal.no_sense", "Don't use Hunter Sense");
        public static readonly Str GoalAllSigns = new Str("goal.all_signs", "Read every sign");
        public static readonly Str GoalLongShot = new Str("goal.long_shot", "Kill shot from {0} m or more");
        public static readonly Str GoalUnseen = new Str("goal.unseen", "Don't let it see you");
        public static readonly Str GoalNoMiss = new Str("goal.no_miss", "Don't miss a shot");
        public static readonly Str GoalFreshTrail = new Str("goal.fresh_trail", "Take the fresh trail first time");
        public static readonly Str GoalNoBreach = new Str("goal.no_breach", "No dog reaches the flock");
        public static readonly Str GoalLeaderHit = new Str("goal.leader_hit", "Hit the pack leader");
        public static readonly Str GoalFewMisses = new Str("goal.few_misses", "No more than {0} misses");
        public static readonly Str GoalFewCalls = new Str("goal.few_calls", "Call no more than {0} times");
        public static readonly Str GoalGoatsSafe = new Str("goal.goats_safe", "No goat reached by the pack");

        public static string Goal(Game.Hunt.HuntGoal g) => g.kind switch
        {
            Game.Hunt.GoalKind.CleanKill => GoalCleanKill.Text,
            Game.Hunt.GoalKind.OneShot => GoalOneShot.Text,
            Game.Hunt.GoalKind.UnderTime => GoalUnderTime.Format(Duration((long)g.value)),
            Game.Hunt.GoalKind.NoSense => GoalNoSense.Text,
            Game.Hunt.GoalKind.AllSigns => GoalAllSigns.Text,
            Game.Hunt.GoalKind.LongShot => GoalLongShot.Format(Mathf.RoundToInt(g.value)),
            Game.Hunt.GoalKind.Unseen => GoalUnseen.Text,
            Game.Hunt.GoalKind.NoMiss => GoalNoMiss.Text,
            Game.Hunt.GoalKind.FreshTrail => GoalFreshTrail.Text,
            Game.Hunt.GoalKind.NoBreach => GoalNoBreach.Text,
            Game.Hunt.GoalKind.LeaderHit => GoalLeaderHit.Text,
            Game.Hunt.GoalKind.FewMisses => GoalFewMisses.Format(Mathf.RoundToInt(g.value)),
            Game.Hunt.GoalKind.FewCalls => GoalFewCalls.Format(Mathf.RoundToInt(g.value)),
            Game.Hunt.GoalKind.GoatsSafe => GoalGoatsSafe.Text,
            _ => g.kind.ToString(),
        };

        // ---------- hunt board (M3) ----------
        public static readonly Str BoardTitle = new Str("board.title", "Hunt board");
        public static readonly Str BoardRegionMeadow = new Str("board.region_meadow", "The Meadow");
        public static readonly Str BoardSuspect = new Str("board.suspect", "Suspect: {0}");
        public static readonly Str SpeciesWolf = new Str("species.wolf", "Wolf");
        public static readonly Str SpeciesFox = new Str("species.fox", "Fox");
        public static readonly Str SpeciesJackal = new Str("species.jackal", "Jackal");
        public static readonly Str SpeciesWildDog = new Str("species.wild_dog", "Wild dog");
        /// <summary>A predator as the player reads it, from the name hunts and photos keep ("WildDog").</summary>
        public static string Species(string id) => id switch
        {
            "Wolf" => SpeciesWolf.Text,
            "Fox" => SpeciesFox.Text,
            "Jackal" => SpeciesJackal.Text,
            "WildDog" => SpeciesWildDog.Text,
            _ => id,
        };
        public static readonly Str BoardReward = new Str("board.reward", "Up to {0} coins");
        public static readonly Str BoardGoals = new Str("board.goals", "Goals");
        public static readonly Str BoardHunt = new Str("board.hunt", "Hunt");
        public static readonly Str BoardHuntAgain = new Str("board.hunt_again", "Hunt again");
        public static readonly Str BoardLocked = new Str("board.locked", "Finish \"{0}\" first");
        public static readonly Str BoardStars = new Str("board.stars", "{0} of {1} stars");
        public static readonly Str BoardDone = new Str("board.done", "Done");
        public static readonly Str BoardNew = new Str("board.new", "New");
        public static readonly Str BoardFarm = new Str("board.farm", "Your farm");
        // the region that comes next (Gate C)
        public static readonly Str BoardForest = new Str("board.forest", "Pine forest");
        public static readonly Str BoardForestSoon = new Str("board.forest_soon", "Coming next");
        public static readonly Str BoardForestTitle = new Str("board.forest_title", "The pine forest");
        public static readonly Str BoardForestText = new Str("board.forest_text", "Higher up the mountain the snow never quite melts. Wolves hunt there in packs, and the wind carries your scent a long way.");
        public static readonly Str BoardForestClue = new Str("board.forest_clue", "Three-Toes went up there.\nSign {0} of {1}");
        public static readonly Str BoardForestNoClue = new Str("board.forest_no_clue", "They say something old lives up there. Watch the ground after your hunts.");
        public static readonly Str BoardForestRead = new Str("board.forest_read", "Read");
        // a trap and survey hunt (M4, hunt 6): the wait between setting the trap and the hunt
        public static readonly Str SurveyBack = new Str("survey.back", "The hunt opens in {0}");
        public static readonly Str SurveyWaiting = new Str("survey.waiting", "The trap and the camera are out. Back in {0}.");
        public static readonly Str SurveyRush = new Str("survey.rush", "Go now: {0} gems");
        public static readonly Str SurveyShort = new Str("survey.short", "Not enough gems. Back in {0}.");

        // phone notifications (M4; owner, 2026-12-16: raids and full storage)
        public static readonly Str NotifyRaid = new Str("notify.raid", "Your livestock income is down {0}% until you go hunting.");
        public static readonly Str NotifyRaidNoLoss = new Str("notify.raid_no_loss", "Go hunting to drive them off.");
        public static readonly Str NotifyFullTitle = new Str("notify.full_title", "Your farm's storage is full");
        public static readonly Str NotifyFull = new Str("notify.full", "{0} coins are waiting. Nothing more comes in until you collect.");
        public static readonly Str NotifyChannel = new Str("notify.channel", "Farm alerts");
        public static readonly Str NotifyChannelInfo = new Str("notify.channel_info", "Raids on your livestock, and your farm's storage filling up");
        public static readonly Str NotifyAskTitle = new Str("notify.ask_title", "Farm alerts");
        public static readonly Str NotifyAskBody = new Str("notify.ask_body",
            "Want to know when wolves come for your livestock, and when your farm's storage is full?\n\nWe'll tell you at most twice a day, and never at night.");
        public static readonly Str NotifyAskYes = new Str("notify.ask_yes", "Yes, tell me");
        public static readonly Str NotifyAskNo = new Str("notify.ask_no", "Not now");
        public static readonly Str NotifyOnToast = new Str("notify.on", "Farm alerts are on.");
        public static readonly Str NotifyLaterToast = new Str("notify.later", "You can turn farm alerts on later, in Settings.");
        public static readonly Str NotifyDeniedToast = new Str("notify.denied", "Farm alerts are off. You can turn them on in Settings.");

        // ---------- daily hunt (M4) ----------
        public static readonly Str DailyPin = new Str("daily_hunt.pin", "Daily");
        public static readonly Str DailyReward = new Str("daily_hunt.reward", "Up to {0} coins + {1} gems");
        public static readonly Str DailyLocked = new Str("daily_hunt.locked", "A new prowler every day, once you finish \"{0}\"");
        public static readonly Str DailyDone = new Str("daily_hunt.done", "Done for today. A new prowler in {0}");
        public static readonly Str DailyStreakStart = new Str("daily_hunt.streak_start", "Daily streak: day 1 of 7. Each win adds coins");
        public static readonly Str DailyStreak = new Str("daily_hunt.streak", "Daily streak: day {0} of 7, +{1}% coins");
        public static readonly Str DailyStreakWeek = new Str("daily_hunt.streak_week", "Daily streak: day 7 of 7, +{0}% coins and {1} extra gems");
        public static readonly Str DailyResult = new Str("daily_hunt.result", "Daily hunt won: +{0} gems, streak day {1} of 7");
        public static readonly Str DailyResultPaid = new Str("daily_hunt.result_paid", "Today's daily hunt is already won: come back tomorrow for a new one.");

        // ---------- trail camera (M4) ----------
        public static readonly Str CamLeave = new Str("trail_cam.leave", "Leave trail camera");
        public static readonly Str CamLeft = new Str("trail_cam.left", "Camera set: photos in {0} h");
        public static readonly Str CamFailed = new Str("trail_cam.failed", "The camera would not take here");
        public static readonly Str CamButton = new Str("trail_cam.button", "Camera");
        public static readonly Str CamTitle = new Str("trail_cam.title", "Trail camera");
        public static readonly Str CamWaiting = new Str("trail_cam.waiting", "Your camera is out at \"{0}\". Its photos are ready in {1}.");
        public static readonly Str CamReady = new Str("trail_cam.ready", "The camera at \"{0}\" caught something last night.");
        public static readonly Str CamNone = new Str("trail_cam.none", "No camera out. Win a hunt and leave the camera at the kill site to see what comes by at night.");
        public static readonly Str CamCollect = new Str("trail_cam.collect", "Collect  +{0} coins  +{1} XP");
        public static readonly Str CamCollected = new Str("trail_cam.collected", "Photos added to the album: +{0} coins, +{1} XP");
        public static readonly Str CamAlbum = new Str("trail_cam.album", "Album");
        public static readonly Str CamAlbumEmpty = new Str("trail_cam.album_empty", "No photos yet.");
        public static readonly Str CamAlbumPage = new Str("trail_cam.album_page", "{0} of {1}");
        /// <summary>A photo another phone took (M6), or whose file is gone.</summary>
        public static readonly Str CamNotHere = new Str("trail_cam.not_here", "Not on this phone");
        public static readonly Str CamBack = new Str("trail_cam.back", "Back");

        // ---------- briefing (M3) ----------
        public static readonly Str BriefSuspect = new Str("brief.suspect", "Suspected: {0}");
        public static readonly Str BriefWind = new Str("brief.wind", "Wind: {0}, {1}");
        public static readonly Str BriefGoals = new Str("brief.goals", "Optional goals, a star each:");
        public static readonly Str BriefGun = new Str("brief.gun", "Gun: {0}");
        public static readonly Str WindCalm = new Str("wind.calm", "calm");
        public static readonly Str WindLight = new Str("wind.light", "light");
        public static readonly Str WindSteady = new Str("wind.steady", "steady");
        public static readonly Str WindStrong = new Str("wind.strong", "strong");
        public static readonly Str WindFromN = new Str("wind.from_n", "from the north");
        public static readonly Str WindFromNE = new Str("wind.from_ne", "from the north-east");
        public static readonly Str WindFromE = new Str("wind.from_e", "from the east");
        public static readonly Str WindFromSE = new Str("wind.from_se", "from the south-east");
        public static readonly Str WindFromS = new Str("wind.from_s", "from the south");
        public static readonly Str WindFromSW = new Str("wind.from_sw", "from the south-west");
        public static readonly Str WindFromW = new Str("wind.from_w", "from the west");
        public static readonly Str WindFromNW = new Str("wind.from_nw", "from the north-west");

        /// <summary>The wind in words: <paramref name="towardDegrees"/> is where it blows to (clockwise from north).</summary>
        public static string Wind(float towardDegrees, float strength)
        {
            float from = Mathf.Repeat(towardDegrees + 180f, 360f);
            var dirs = new[] { WindFromN, WindFromNE, WindFromE, WindFromSE, WindFromS, WindFromSW, WindFromW, WindFromNW };
            var dir = dirs[Mathf.RoundToInt(from / 45f) % 8];
            var power = strength < 0.15f ? WindCalm : strength < 0.45f ? WindLight : strength < 0.75f ? WindSteady : WindStrong;
            return BriefWind.Format(power.Text, dir.Text);
        }

        // ---------- daily missions and chest (M4) ----------
        public static readonly Str DailyButton = new Str("daily.button", "Daily");
        public static readonly Str DailyTitle = new Str("daily.title", "Daily missions");
        public static readonly Str DailyChestTitle = new Str("daily.chest_title", "Daily chest");
        public static readonly Str DailyChestReady = new Str("daily.chest_ready", "A free chest, every day.");
        public static readonly Str DailyChestOpen = new Str("daily.chest_open", "Open");
        public static readonly Str DailyChestNext = new Str("daily.chest_next", "Next chest in {0}");
        public static readonly Str DailyClaim = new Str("daily.claim", "Claim");
        public static readonly Str DailyClaimed = new Str("daily.claimed", "Done");
        public static readonly Str DailyNewIn = new Str("daily.new_in", "New missions in {0}");
        public static readonly Str DailyBonus = new Str("daily.bonus", "Finish all three: +{0} gems");
        public static readonly Str DailyBonusTake = new Str("daily.bonus_take", "Take");
        public static readonly Str DailyBonusTaken = new Str("daily.bonus_taken", "All three done today. Well hunted!");
        public static readonly Str DailyGot = new Str("daily.got", "You got {0}");
        public static readonly Str DailyMissionDone = new Str("daily.mission_done", "Daily mission done: {0}");
        public static readonly Str DailyMissionsDone = new Str("daily.missions_done", "{0} daily missions done. Claim them on the farm.");

        // ---- the login ladder (M4) ----
        public static readonly Str LoginButton = new Str("login.button", "Rewards");
        public static readonly Str LoginTitle = new Str("login.title", "Daily reward");
        public static readonly Str LoginIntro = new Str("login.intro", "A gift for every day you visit. Miss a day, and it waits for you.");
        public static readonly Str LoginDay = new Str("login.day", "Day {0}");
        public static readonly Str LoginBigReward = new Str("login.big", "Big reward");
        public static readonly Str LoginTake = new Str("login.take", "Take");
        public static readonly Str LoginNext = new Str("login.next", "Next reward in {0}");
        public static readonly Str DailyAmountCoins = new Str("daily.amount_coins", "{0} coins");
        public static readonly Str DailyAmountGems = new Str("daily.amount_gems", "{0} gems");
        public static readonly Str DailyAmountMaterial = new Str("daily.amount_material", "{0} {1}");

        public static readonly Str MissionWinOne = new Str("mission.win_one", "Win a hunt");
        public static readonly Str MissionWin = new Str("mission.win", "Win {0} hunts");
        public static readonly Str MissionStars = new Str("mission.stars", "Earn {0} stars in hunts");
        public static readonly Str MissionSigns = new Str("mission.signs", "Read {0} signs");
        public static readonly Str MissionCleanOne = new Str("mission.clean_one", "Make a clean kill");
        public static readonly Str MissionClean = new Str("mission.clean", "Make {0} clean kills");
        public static readonly Str MissionRescueOne = new Str("mission.rescue_one", "Save an animal after a hunt");
        public static readonly Str MissionRescue = new Str("mission.rescue", "Save {0} animals after hunts");
        public static readonly Str MissionCollect = new Str("mission.collect", "Collect {0} coins of livestock income");

        /// <summary>A mission in words: "Win 3 hunts", "Make a clean kill".</summary>
        public static string Mission(Game.Economy.MissionDef m) => m.kind switch
        {
            Game.Economy.MissionKind.WinHunts => m.target == 1 ? MissionWinOne.Text : MissionWin.Format(m.target),
            Game.Economy.MissionKind.EarnStars => MissionStars.Format(m.target),
            Game.Economy.MissionKind.ReadSigns => MissionSigns.Format(m.target),
            Game.Economy.MissionKind.CleanKills => m.target == 1 ? MissionCleanOne.Text : MissionClean.Format(m.target),
            Game.Economy.MissionKind.RescueAnimals => m.target == 1 ? MissionRescueOne.Text : MissionRescue.Format(m.target),
            Game.Economy.MissionKind.CollectIncome => MissionCollect.Format(m.target),
            _ => m.id,
        };

        /// <summary>What a chest or bonus paid, in words: "75 coins, 2 wood, 2 gems".</summary>
        public static string Reward(Game.Economy.DailyReward r)
        {
            var parts = new List<string>();
            if (r.coins > 0) parts.Add(DailyAmountCoins.Format(r.coins));
            if (r.materials > 0) parts.Add(DailyAmountMaterial.Format(r.materials, Currency(r.material).Text));
            if (r.gems > 0) parts.Add(DailyAmountGems.Format(r.gems));
            return string.Join(", ", parts);
        }

        // ---- the ranger on the first farm visit (Gate C, day 0) ----
        public static readonly Str GuideRanger = new Str("guide.ranger", "Ranger");
        public static readonly Str GuideUpgrade = new Str("guide.upgrade", "The goats are safe, thanks to you. Now build up their pen. The first upgrade is on the house.");
        public static readonly Str GuideDog = new Str("guide.dog", "Word from the valley: a farm dog is on its way up to you. It will be here tomorrow, and it needs a name.");

        // ---- the hunting dog (M4, decision 3) ----
        public static readonly Str DogArrivalTitle = new Str("dog.arrival_title", "A dog for the farm");
        public static readonly Str DogArrivalBody = new Str("dog.arrival_body",
            "A farm dog came up the valley path this morning and will not leave the goats' side. It can stay: there is a kennel by the house.\n\n" +
            "It will come with you on hunts and find the signs you walk past. What will you call it?");
        public static readonly Str DogNameHint = new Str("dog.name_hint", "Dog's name");
        public static readonly Str DogAnotherName = new Str("dog.another_name", "Another name");
        public static readonly Str DogWelcome = new Str("dog.welcome", "Welcome {0}");
        public static readonly Str DogArrived = new Str("dog.arrived", "{0} has a home at the kennel.");
        public static readonly Str DogInfo = new Str("dog.info",
            "{0} lives at the kennel and comes with you on every hunt.\n\n" +
            "On a hunt, tap {0}'s button: {0} runs to the nearest sign you have not read and points at it. When the predator is close, {0} stays quiet at your side.");
        public static readonly Str DogSignsFound = new Str("dog.signs_found", "Signs found: {0}");
        public static readonly Str DogRename = new Str("dog.rename", "Rename");
        public static readonly Str DogSave = new Str("dog.save", "Save");
        public static readonly Str DogClose = new Str("dog.close", "Close");
        public static readonly Str DogComing = new Str("dog.coming", "The kennel is ready. A dog is coming up the valley path: come back tomorrow to meet it.");
        public static readonly Str DogPointing = new Str("dog.pointing", "{0} has picked up something. Follow!");
        public static readonly Str DogFound = new Str("dog.found", "Good dog, {0}!");
        public static readonly Str DogNothing = new Str("dog.nothing", "{0} sniffs about: no unread sign nearby.");
        public static readonly Str DogPredatorNear = new Str("dog.predator_near", "{0} growls and will not go: the predator is close.");
        public static readonly Str DogQuiet = new Str("dog.quiet", "{0} stays at your side, silent: the predator is close.");

        // ---- the workshop and its tools (M4) ----
        public static readonly Str WorkshopTitle = new Str("workshop.title", "Workshop");
        public static readonly Str WorkshopBody = new Str("workshop.body", "Make gear from coins and materials, one thing at a time on the bench.");
        public static readonly Str WorkshopBuilding = new Str("workshop.building", "The workshop is going up by the house. It will be ready tomorrow.");
        public static readonly Str WorkshopOpened = new Str("workshop.opened", "The workshop is ready! Make your first gear. Three wind checker puffs are on the bench to start.");
        public static readonly Str WorkshopMake = new Str("workshop.make", "Make");
        public static readonly Str WorkshopCollect = new Str("workshop.collect", "Collect");
        public static readonly Str WorkshopFinishNow = new Str("workshop.finish_now", "Finish now");
        public static readonly Str WorkshopOnBench = new Str("workshop.on_bench", "On the bench: {0}");
        public static readonly Str WorkshopReady = new Str("workshop.ready", "{0} is ready");
        public static readonly Str WorkshopMade = new Str("workshop.made", "Made");
        public static readonly Str WorkshopBusy = new Str("workshop.busy", "Bench busy");
        public static readonly Str WorkshopNeedLevel = new Str("workshop.need_level", "Hunter level {0}");
        public static readonly Str WorkshopInStock = new Str("workshop.in_stock", "You have {0}");
        public static readonly Str WorkshopCraftDone = new Str("workshop.craft_done", "{0} is ready in the workshop.");
        public static readonly Str WorkshopCollected = new Str("workshop.collected", "{0} made.");
        public static readonly Str WorkshopScopeFitted = new Str("workshop.scope_fitted", "The 6x scope is fitted to your hunting rifle.");
        public static readonly Str WorkshopTrapMade = new Str("workshop.trap_made", "The cage trap is by the paddock. Tap it to set it.");
        public static readonly Str TrapSet = new Str("trap.set", "Cage trap set by the paddock: for {0} hours a raid takes half.");
        public static readonly Str TrapLeft = new Str("trap.left", "Trap set: {0}");
        public static readonly Str TrapSprung = new Str("trap.sprung", "Trap sprung: tap to set");
        public static readonly Str TrapReady = new Str("trap.ready", "Cage trap: tap to set");
        public static readonly Str WoodpileReady = new Str("woodpile.ready", "Firewood: {0} wood");
        public static readonly Str WoodpileNext = new Str("woodpile.next", "Wood in {0}");
        public static readonly Str WoodpileCollected = new Str("woodpile.collected", "+{0} wood from the woodpile");
        public static readonly Str WoodpileWait = new Str("woodpile.wait", "The woodpile gives a wood every {0} hours. The next is ready in {1}.");
        public static readonly Str RaidTrapHint = new Str("farm.raid_trap_hint", "Set the cage trap: halve this loss");
        public static readonly Str FarmRaidLossTrap = new Str("farm.raid_loss_trap", "Income -{0}% until you hunt (trap set)");
        public static readonly Str TrapStillSet = new Str("trap.still_set", "The cage trap is set. {0} left.");
        public static readonly Str CallAnswered = new Str("tool.call_answered", "Something heard the call. Keep still and watch.");
        public static readonly Str CallNothing = new Str("tool.call_nothing", "No answer. Nothing near heard it, or it has heard that call too often.");
        public static readonly Str WindChecked = new Str("tool.wind_checked", "The powder drifts downwind. Inside the shaded cone, the predator can smell you.");

        // ---- the store (M5) ----
        public static readonly Str StoreTitle = new Str("store.title", "Store");
        public static readonly Str StoreTabOffers = new Str("store.tab_offers", "Offers");
        public static readonly Str StoreTabGems = new Str("store.tab_gems", "Gems");
        public static readonly Str StoreTabCoins = new Str("store.tab_coins", "Coins");
        public static readonly Str StoreTabGear = new Str("store.tab_gear", "Gear");
        public static readonly Str StoreTabFarm = new Str("store.tab_farm", "Farm");
        public static readonly Str StoreTabPass = new Str("store.tab_pass", "Pass");
        public static readonly Str StoreBestValueExtra = new Str("store.best_value", "Best value  +{0}%");
        public static readonly Str StoreExtra = new Str("store.extra", "+{0}% extra");
        public static readonly Str StoreOnce = new Str("store.once", "One time only");
        public static readonly Str StoreEnds = new Str("store.ends", "Ends in {0}");
        public static readonly Str StoreOwned = new Str("store.owned", "Yours");
        public static readonly Str StoreNoPrice = new Str("store.no_price", "Not available");
        public static readonly Str StoreBuying = new Str("store.buying", "One moment...");
        public static readonly Str StoreConfirm = new Str("store.confirm", "Buy for {0}?");
        public static readonly Str StoreUses = new Str("store.uses", "{0} uses");
        public static readonly Str StoreOnBench = new Str("store.on_bench", "On your workbench");
        public static readonly Str StoreNeedWorkshop = new Str("store.need_workshop", "Opens with your workshop");
        public static readonly Str StoreNoAdsBody = new Str("store.no_ads_body", "Come back from every hunt without an ad, for good. Ads you choose to watch for a reward stay.");
        public static readonly Str StoreNoAdsLine = new Str("store.no_ads_line", "No ads between hunts");
        public static readonly Str StoreGemsShort = new Str("store.gems_short", "You need {0} more gems for that.");
        public static readonly Str StoreConnecting = new Str("store.connecting", "Asking Google Play for the prices...");
        public static readonly Str StoreLost = new Str("store.lost", "Google Play is not answering. Check your connection.");
        public static readonly Str StoreNotHere = new Str("store.not_here", "Buying with money is not open in this version. What costs gems works.");
        public static readonly Str StoreTestShop = new Str("store.test_shop", "Test shop: no real money.");
        public static readonly Str StoreTryAgain = new Str("store.try_again", "Try again");
        public static readonly Str StoreRestore = new Str("store.restore", "Restore purchases");
        public static readonly Str StoreRestoring = new Str("store.restoring", "Asking Google Play what you bought...");
        public static readonly Str StoreRestored = new Str("store.restored", "Everything you bought is in place.");
        public static readonly Str StoreRestoredNone = new Str("store.restored_none", "No earlier purchases on this Google account.");
        public static readonly Str StorePending = new Str("store.pending", "Your payment is on its way. You get your purchase as soon as it goes through.");
        public static readonly Str StoreWaiting = new Str("store.waiting", "Payment on its way");
        public static readonly Str StoreFailed = new Str("store.failed", "The payment did not go through. Nothing was bought.");
        public static readonly Str StoreUnavailable = new Str("store.unavailable", "Google Play could not be reached. Nothing was bought.");
        public static readonly Str StoreRestoreFailed = new Str("store.restore_failed", "Google Play could not be reached. Try again in a while.");
        public static readonly Str StoreThanksTitle = new Str("store.thanks_title", "Thank you!");
        public static readonly Str StoreThanksBody = new Str("store.thanks_body", "This is yours now:");
        public static readonly Str StoreBackTitle = new Str("store.back_title", "Your purchase is back");
        public static readonly Str StoreBackBody = new Str("store.back_body", "Bought before on this Google account:");
        public static readonly Str StoreThanksOk = new Str("store.thanks_ok", "Great!");
        public static readonly Str StoreStarterToast = new Str("store.starter_toast", "New in the store: a starter pack, for {0} hours.");

        public static string StoreTabName(Game.Store.StoreTab t) => t switch
        {
            Game.Store.StoreTab.Offers => StoreTabOffers.Text,
            Game.Store.StoreTab.Gems => StoreTabGems.Text,
            Game.Store.StoreTab.Coins => StoreTabCoins.Text,
            Game.Store.StoreTab.Gear => StoreTabGear.Text,
            Game.Store.StoreTab.Pass => StoreTabPass.Text,
            _ => StoreTabFarm.Text,
        };

        // ---- the hunter pass (M5) ----
        public static readonly Str PassTitle = new Str("pass.title", "Hunter pass");
        public static readonly Str PassTitleSeason = new Str("pass.title_season", "Hunter pass, season {0}");
        public static readonly Str PassStep = new Str("pass.step", "Step {0} of {1}");
        public static readonly Str PassToNext = new Str("pass.to_next", "{0} of {1} points to the next step");
        public static readonly Str PassAllReached = new Str("pass.all_reached", "You reached every step. Well hunted!");
        public static readonly Str PassHow = new Str("pass.how", "Points: {0} for a won hunt and {1} for each star, {2} to {3} for a daily mission, {4} more for the daily hunt.");
        public static readonly Str PassPoints = new Str("pass.points", "{0} pass points");
        public static readonly Str PassPointsTo = new Str("pass.points_to", "{0} more points to this step.");
        public static readonly Str PassFree = new Str("pass.free", "For everyone");
        public static readonly Str PassPremium = new Str("pass.premium", "Premium");
        public static readonly Str PassNeedsPremium = new Str("pass.needs_premium", "This one comes with premium.");
        public static readonly Str PassTakeAll = new Str("pass.take_all", "Take all ({0})");
        public static readonly Str PassNothing = new Str("pass.nothing", "Win hunts and finish daily missions to reach the next step.");
        public static readonly Str PassAllTaken = new Str("pass.all_taken", "Everything here is yours. The next season starts when this one ends.");
        public static readonly Str PassOffer = new Str("pass.offer", "Premium: a second reward at every step");
        public static readonly Str PassOfferNote = new Str("pass.offer_note", "Also for the steps you have already reached. One payment for this season, it does not renew by itself.");
        public static readonly Str PassHavePremium = new Str("pass.have_premium", "Premium is yours this season");
        public static readonly Str PassHavePremiumNote = new Str("pass.have_premium_note", "Both rewards are yours at every step you reach.");
        public static readonly Str PassPremiumLine = new Str("pass.premium_line", "Premium for this season");
        public static readonly Str PassPremiumNextLine = new Str("pass.premium_next_line", "Premium, kept for your next season");
        public static readonly Str PassWaiting = new Str("pass.waiting", "Rewards waiting on the pass: {0}");
        public static readonly Str PassStoreEnds = new Str("pass.store_ends", "Ends in {0}. All {1} steps give:");
        public static readonly Str PassStoreBody = new Str("pass.store_body", "Hunts and daily missions bring points. Every step has a reward for everyone, and premium adds a second one.");
        public static readonly Str PassSeeRewards = new Str("pass.see_rewards", "See the steps");
        public static readonly Str PassNew = new Str("pass.new", "New: the hunter pass. Your hunts now bring rewards step by step.");
        public static readonly Str PassNextSeason = new Str("pass.next_season", "Season {0} of the hunter pass begins today.");
        public static readonly Str PassOver = new Str("pass.over", "Season {0} of the hunter pass is over. You reached step {1}.");
        public static readonly Str PassOverTitle = new Str("pass.over_title", "Season {0} is over");
        public static readonly Str PassOverBody = new Str("pass.over_body", "You reached step {0}. You also get:");

        // ---------- settings, and what may be known about the player (M5) ----------

        public static readonly Str SettingsTitle = new Str("settings.title", "Settings");
        public static readonly Str SettingsTabSound = new Str("settings.tab_sound", "Sound");
        public static readonly Str SettingsTabGraphics = new Str("settings.tab_graphics", "Graphics");
        public static readonly Str SettingsTabControls = new Str("settings.tab_controls", "Controls");
        public static readonly Str SettingsTabPrivacy = new Str("settings.tab_privacy", "Privacy");
        public static readonly Str SettingsTabAccount = new Str("settings.tab_account", "Account");
        public static readonly Str SettingOn = new Str("settings.on", "On");
        public static readonly Str SettingOff = new Str("settings.off", "Off");
        public static readonly Str SettingAuto = new Str("settings.auto", "Auto");
        public static readonly Str SettingLow = new Str("settings.low", "Low");
        public static readonly Str SettingMedium = new Str("settings.medium", "Medium");
        public static readonly Str SettingHigh = new Str("settings.high", "High");
        public static readonly Str SettingMusic = new Str("settings.music", "Music");
        public static readonly Str SettingSound = new Str("settings.sound", "Sound");
        public static readonly Str SettingVoice = new Str("settings.voice", "Voices");
        public static readonly Str SettingAlerts = new Str("settings.alerts", "Farm alerts");
        public static readonly Str SettingAlertsNote = new Str("settings.alerts_note", "Your phone tells you about raids and a full storage, never at night.");
        public static readonly Str SettingQuality = new Str("settings.quality", "Quality");
        public static readonly Str SettingQualityNote = new Str("settings.quality_note", "Lower runs smoother and keeps the phone cooler.");
        public static readonly Str SettingFrameRate = new Str("settings.frame_rate", "Frames a second");
        public static readonly Str SettingFrameRateNote = new Str("settings.frame_rate_note", "More looks smoother and uses more battery.");
        public static readonly Str SettingBlood = new Str("settings.blood", "Blood");
        public static readonly Str SettingBloodNote = new Str("settings.blood_note", "Off: plain marks instead. The trail stays the same.");
        public static readonly Str SettingLook = new Str("settings.look", "Look speed");
        public static readonly Str SettingScope = new Str("settings.scope", "Look speed in the scope");
        public static readonly Str SettingButtons = new Str("settings.buttons", "Button size");
        public static readonly Str SettingInvert = new Str("settings.invert", "Invert look");
        public static readonly Str SettingInvertNote = new Str("settings.invert_note", "Drag up to look down.");
        public static readonly Str SettingLeftHanded = new Str("settings.left_handed", "Left-handed");
        public static readonly Str SettingLeftHandedNote = new Str("settings.left_handed_note", "Walk with the right thumb, shoot with the left.");
        public static readonly Str SettingsResetControls = new Str("settings.reset_controls", "Reset controls");
        public static readonly Str SettingsInUse = new Str("settings.in_use", "In use: {0}, up to {1} frames a second, now {2}.");
        public static readonly Str SettingsAutoMeasured = new Str("settings.auto_measured", "Auto picks {0} for this phone (measured).");
        public static readonly Str SettingsAutoGuess = new Str("settings.auto_guess", "Auto starts on {0} and measures this phone in the first hunt.");

        public static readonly Str PrivacyIntro = new Str("privacy.intro", "Your farm is saved on your phone, not with us. The game has no accounts and never asks for your name.");
        public static readonly Str PrivacyIntroCloud = new Str("privacy.intro_cloud", "Your farm is saved on your phone and, while you are connected, in your Google Play Games account. We do not get it: the game has no accounts of its own and never asks for your name.");
        public static readonly Str PrivacyStatistics = new Str("privacy.statistics", "Statistics and crash reports");
        public static readonly Str PrivacyStatisticsOn = new Str("privacy.statistics_on", "Which hunts are played and where the game breaks, so that we can make it better.");
        public static readonly Str PrivacyStatisticsOff = new Str("privacy.statistics_off", "Off. Nothing about how you play is sent to us.");
        public static readonly Str PrivacyPersonalAds = new Str("privacy.personal_ads", "Personal ads");
        public static readonly Str PrivacyPersonalAdsOn = new Str("privacy.personal_ads_on", "Ad networks may pick ads that fit you.");
        public static readonly Str PrivacyPersonalAdsOff = new Str("privacy.personal_ads_off", "Off. You see as many ads, but they are not picked for you.");
        public static readonly Str PrivacyAdChoices = new Str("privacy.ad_choices", "Your choices about ads");
        public static readonly Str PrivacyAdChoicesNote = new Str("privacy.ad_choices_note", "See or change what you answered in the consent form.");
        public static readonly Str PrivacyAdChoicesOpen = new Str("privacy.ad_choices_open", "Change");
        public static readonly Str PrivacyPolicy = new Str("privacy.policy", "Privacy policy");
        public static readonly Str PrivacyPolicyNote = new Str("privacy.policy_note", "What is kept, what for and how long. Opens in your browser.");
        public static readonly Str PrivacyPolicyOpen = new Str("privacy.policy_open", "Read");
        public static readonly Str PrivacySupportId = new Str("privacy.support_id", "Support number");
        public static readonly Str PrivacySupportIdNote = new Str("privacy.support_id_note", "{0}\nSend it along when you ask us about your data.");
        public static readonly Str PrivacyCopy = new Str("privacy.copy", "Copy");
        public static readonly Str PrivacyCopied = new Str("privacy.copied", "Copied");

        public static string SettingsTabName(Game.UI.Farm.SettingsTab t) => t switch
        {
            Game.UI.Farm.SettingsTab.Sound => SettingsTabSound.Text,
            Game.UI.Farm.SettingsTab.Graphics => SettingsTabGraphics.Text,
            Game.UI.Farm.SettingsTab.Controls => SettingsTabControls.Text,
            Game.UI.Farm.SettingsTab.Account => SettingsTabAccount.Text,
            _ => SettingsTabPrivacy.Text,
        };

        /// <summary>An option's name on its row.</summary>
        public static string SettingName(SettingKey k) => k switch
        {
            SettingKey.LookSensitivity => SettingLook.Text,
            SettingKey.ScopeSensitivity => SettingScope.Text,
            SettingKey.ButtonScale => SettingButtons.Text,
            SettingKey.MusicVolume => SettingMusic.Text,
            SettingKey.SoundVolume => SettingSound.Text,
            SettingKey.VoiceVolume => SettingVoice.Text,
            SettingKey.InvertLook => SettingInvert.Text,
            SettingKey.LeftHanded => SettingLeftHanded.Text,
            SettingKey.Blood => SettingBlood.Text,
            SettingKey.QualityTier => SettingQuality.Text,
            SettingKey.FrameRate => SettingFrameRate.Text,
            SettingKey.Notifications => SettingAlerts.Text,
            SettingKey.Statistics => PrivacyStatistics.Text,
            _ => PrivacyPersonalAds.Text,
        };

        /// <summary>The small line under an option's name ("" when the name says it all).</summary>
        public static string SettingNote(SettingKey k) => k switch
        {
            SettingKey.InvertLook => SettingInvertNote.Text,
            SettingKey.LeftHanded => SettingLeftHandedNote.Text,
            SettingKey.Blood => SettingBloodNote.Text,
            SettingKey.QualityTier => SettingQualityNote.Text,
            SettingKey.FrameRate => SettingFrameRateNote.Text,
            SettingKey.Notifications => SettingAlertsNote.Text,
            SettingKey.Statistics => (Game.Core.Consent.Privacy.Statistics ? PrivacyStatisticsOn : PrivacyStatisticsOff).Text,
            SettingKey.PersonalAds => (Game.Core.Consent.Privacy.PersonalAds ? PrivacyPersonalAdsOn : PrivacyPersonalAdsOff).Text,
            _ => "",
        };

        /// <summary>One of an option's buttons.</summary>
        public static string SettingOption(SettingKey k, int value) => k != SettingKey.QualityTier
            ? value == 0 ? SettingAuto.Text : value.ToString(CultureInfo.CurrentCulture)
            : value switch { 0 => SettingLow.Text, 1 => SettingMedium.Text, 2 => SettingHigh.Text, _ => SettingAuto.Text };

        // ---------- the farm in the player's Google Play Games account (M6) ----------
        // ("save", never "store": that is the shop's name)

        public static readonly Str CloudLooking = new Str("cloud.looking", "Looking for a saved farm...");
        public static readonly Str CloudIntro = new Str("cloud.intro", "Your farm can be saved in your Google Play Games account too. A new phone then gets it back, and two phones play the same farm.");
        public static readonly Str CloudTitle = new Str("cloud.title", "Google Play Games");
        public static readonly Str CloudOff = new Str("cloud.off", "Not connected. Your farm is only on this phone.");
        public static readonly Str CloudFailed = new Str("cloud.failed", "Google Play Games did not answer. Check your connection and try again.");
        public static readonly Str CloudConnect = new Str("cloud.connect", "Connect");
        public static readonly Str CloudMoment = new Str("cloud.moment", "One moment...");
        public static readonly Str CloudAs = new Str("cloud.as", "Connected as {0}.");
        public static readonly Str CloudAsNobody = new Str("cloud.as_nobody", "Connected.");
        public static readonly Str CloudSavedNow = new Str("cloud.saved_now", "Your farm was saved there just now.");
        public static readonly Str CloudSavedAgo = new Str("cloud.saved_ago", "Your farm was last saved there {0} ago.");
        public static readonly Str CloudSaved = new Str("cloud.saved", "Your farm is saved there.");
        public static readonly Str CloudWaiting = new Str("cloud.waiting", "Your farm is on its way there. Until it arrives, it is safe on this phone.");
        public static readonly Str CloudSaveNow = new Str("cloud.save_now", "Save now");
        public static readonly Str CloudOther = new Str("cloud.other", "{0} is signed in on this phone, but this farm belongs to another account. It is only saved on this phone for now.");
        public static readonly Str CloudOtherSure = new Str("cloud.other_sure", "This farm moves to {0}. If there is a farm already, the two become one.");
        public static readonly Str CloudMove = new Str("cloud.move", "Move it here");
        public static readonly Str CloudMoveSure = new Str("cloud.move_sure", "Yes, move it");
        public static readonly Str CloudNewer = new Str("cloud.newer", "Your farm was saved by a newer version of the game. Update the game to go on with it.");
        public static readonly Str CloudUpdate = new Str("cloud.update", "Update");
        public static readonly Str CloudOffTitle = new Str("cloud.off_title", "Stop saving there");
        public static readonly Str CloudOffNote = new Str("cloud.off_note", "What is saved stays in your account until you delete it in Google Play Games.");
        public static readonly Str CloudTurnOff = new Str("cloud.turn_off", "Turn off");
        public static readonly Str CloudAskTitle = new Str("cloud.ask_title", "Keep your farm safe");
        public static readonly Str CloudAskBody = new Str("cloud.ask_body",
            "Save your farm in your Google Play Games account too? If this phone breaks or you get a new one, your farm comes back. And you can play it on two phones.");
        public static readonly Str CloudAskYes = new Str("cloud.ask_yes", "Yes, connect");
        public static readonly Str CloudAskNo = new Str("cloud.ask_no", "Not now");
        public static readonly Str CloudOnToast = new Str("cloud.on_toast", "Connected. Your farm is saved in your account too.");
        public static readonly Str CloudLaterToast = new Str("cloud.later_toast", "You can connect it later, in Settings.");
        public static readonly Str CloudFailedToast = new Str("cloud.failed_toast", "Google Play Games did not answer. You can try again in Settings.");
        public static readonly Str CloudOtherToast = new Str("cloud.other_toast", "This farm belongs to another account. Settings has more about it.");
        public static readonly Str CloudTold = new Str("cloud.told", "Your farm is now saved in your Google Play Games account too.");
        public static readonly Str CloudRestored = new Str("cloud.restored", "Welcome back! Your farm is here again.");
        public static readonly Str CloudJoined = new Str("cloud.joined", "What you did on your other phone is here now.");
        /// <summary>The farm in Google's own list of saved games.</summary>
        public static readonly Str CloudPage = new Str("cloud.page", "Farm level {0}, hunter level {1}");

        // ---------- ads watched for a reward (M5) ----------
        public static readonly Str AdDoubleHunt = new Str("ad.double_hunt", "Double it");
        public static readonly Str AdRetry = new Str("ad.retry", "Retry, trail kept");
        public static readonly Str AdRetryWave = new Str("ad.retry_wave", "Retry this wave");
        public static readonly Str AdDoubleIncome = new Str("ad.double_income", "×2");
        public static readonly Str AdCutTimer = new Str("ad.cut_timer", "{0} faster");
        public static readonly Str AdFinishTimer = new Str("ad.finish_timer", "Finish now");
        public static readonly Str AdSecondChest = new Str("ad.second_chest", "One more");
        public static readonly Str AdPhotosNow = new Str("ad.photos_now", "See the photos now");
        public static readonly Str AdSenseTitle = new Str("ad.sense_title", "Hunter Sense without the wait?");
        public static readonly Str AdSenseBody = new Str("ad.sense_body", "Watch an ad, and for the rest of this hunt Sense is ready again as soon as it fades.");
        public static readonly Str AdWatch = new Str("ad.watch", "Watch");
        public static readonly Str AdNotNow = new Str("ad.not_now", "Not now");
        public static readonly Str AdClosedEarly = new Str("ad.closed_early", "Closed early, no reward");
        public static readonly Str AdNone = new Str("ad.none", "No ad right now");
        public static readonly Str AdIncomeDoubled = new Str("ad.income_doubled", "Doubled: {0} coins collected");
        public static readonly Str AdTimerCut = new Str("ad.timer_cut", "{0} taken off");
        /// <summary>What an ad does for a running timer: takes its share off, or finishes it.</summary>
        public static string CutTimer(long secondsLeft, int cut) => secondsLeft <= cut ? AdFinishTimer.Text : AdCutTimer.Format(Duration(cut));
        public static readonly Str ResultDoubled = new Str("result.doubled", "Doubled: {0}");
        public static readonly Str BriefResumed = new Str("brief.resumed", "You still have the trail. The signs you read are on your map, and you go on from the last one.");
        public static readonly Str BriefResumedWave = new Str("brief.resumed_wave", "The watch is yours again. You take it up at wave {0} of {1}.");

        public static readonly Str WelcomeTitle = new Str("welcome.title", "Welcome back, hunter");
        public static readonly Str WelcomeBody = new Str("welcome.body",
            "Thank you for playing our hunting game. It has been rebuilt from the ground up: real tracking, a farm to protect, and more hunts to come.\n\n" +
            "As a thank-you: {0} gems and the veteran's rifle. You carry it from your first hunt.");
        public static readonly Str WelcomeAdsKept = new Str("welcome.ads_kept", "Your ad-free purchase is kept.");
        public static readonly Str WelcomeUnlockKept = new Str("welcome.unlock_kept", "For your \"unlock all\": the bolt-action rifle, the 6x scope and no ads between hunts.");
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
