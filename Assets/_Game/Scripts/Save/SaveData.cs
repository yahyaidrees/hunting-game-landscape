using System;
using System.Collections.Generic;

namespace Game.Save
{
    /// <summary>The game's currencies (plan section 9). Hunter marks come with events.</summary>
    public enum Currency { Coins, Gems, Wood, Iron, Leather }

    /// <summary>
    /// Everything the player has earned, in one versioned object written to one file (Phase 2 plan, M1). New
    /// fields are added with a default and need no migration; renames and meaning changes get a step in
    /// <see cref="SaveMigrations"/>. Once a version with the cloud save (M6) is out, every version that adds a field bumps
    /// <see cref="CurrentVersion"/> too, also without a step: a player's other phone with the older game would drop the
    /// field when it stores the farm, and the number keeps its hands off. Device settings (sound, graphics, controls) stay
    /// in PlayerPrefs: they belong to the phone, not to the player.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        /// <summary>Unix seconds (UTC).</summary>
        public long createdUtc, savedUtc;
        public int saveCount;
        /// <summary>The app version that last wrote the file.</summary>
        public string appVersion = "";

        public WalletData wallet = new WalletData();
        public StoryData story = new StoryData();
        /// <summary>Hunts finished with a kill (HuntDefinition.huntId).</summary>
        public List<string> huntsDone = new List<string>();
        /// <summary>Items owned for good: skins, weapons, gear (ids).</summary>
        public List<string> owned = new List<string>();
        public EntitlementData entitlements = new EntitlementData();
        public VeteranData veteran = new VeteranData();
        public FarmData farm = new FarmData();
        /// <summary>The optional goals met in each hunt, over all its plays (M3: one star per goal).</summary>
        public List<HuntStarsData> huntStars = new List<HuntStarsData>();
        /// <summary>Hunter XP from hunts (M3); the hunter level is worked out from it (Game.Economy.Progression).</summary>
        public int hunterXp;
        /// <summary>Today's three missions and the free daily chest (M4).</summary>
        public DailyData daily = new DailyData();
        /// <summary>The 7-day login ladder (M4).</summary>
        public LoginData login = new LoginData();
        /// <summary>The daily hunt's wins and its weekly streak (M4).</summary>
        public DailyHuntData dailyHunt = new DailyHuntData();
        public TrailCamData trailCam = new TrailCamData();
        /// <summary>The hunting dog (M4, decision 3): when it came, its name, the signs it has found.</summary>
        public DogData dog = new DogData();
        /// <summary>The workshop (M4): when it was built, the craft on its bench, the tools in stock.</summary>
        public WorkshopData workshop = new WorkshopData();
        /// <summary>The gun taken on hunts (WeaponDefinition.itemId; empty: the starting rifle).</summary>
        public string huntWeapon = "";
        /// <summary>Trap and survey hunts (M4, hunt 6): when their trap and camera were set, by hunt id.</summary>
        public List<HuntSurveyData> surveys = new List<HuntSurveyData>();
        /// <summary>Phone notifications (M4): the farm card's asks and what was sent. The on/off switch is a device
        /// setting (GameSettings.Notifications), like the phone's own permission.</summary>
        public NotifyData notify = new NotifyData();
        /// <summary>The store (M5): the starter pack's offer and the purchases already paid out.</summary>
        public StoreData store = new StoreData();
        /// <summary>Ads (M5): the visits and play time that decide when they may show, and the day's counts.</summary>
        public AdsData ads = new AdsData();
        /// <summary>The hunter pass (M5): the player's season, its points and what was taken.</summary>
        public PassData pass = new PassData();
        /// <summary>The cloud save (M6): whose farm this is and which stored games it grew from.</summary>
        public CloudData cloud = new CloudData();

        public bool IsHuntDone(string huntId) => !string.IsNullOrEmpty(huntId) && huntsDone.Contains(huntId);

        /// <summary>The goals met so far in a hunt, as a bit mask (bit i: goal i).</summary>
        public int StarsMask(string huntId)
        {
            foreach (var s in huntStars) if (s.id == huntId) return s.mask;
            return 0;
        }

        /// <summary>Adds the goals met in a play; returns the bits that are new.</summary>
        public int AddStars(string huntId, int mask)
        {
            if (string.IsNullOrEmpty(huntId) || mask == 0) return 0;
            foreach (var s in huntStars)
            {
                if (s.id != huntId) continue;
                int fresh = mask & ~s.mask;
                s.mask |= mask;
                return fresh;
            }
            huntStars.Add(new HuntStarsData { id = huntId, mask = mask });
            return mask;
        }

        /// <summary>Stars earned in all hunts.</summary>
        public int TotalStars
        {
            get
            {
                int n = 0;
                foreach (var s in huntStars)
                    for (int m = s.mask; m != 0; m &= m - 1) n++;
                return n;
            }
        }

        /// <summary>True when it was newly marked.</summary>
        public bool MarkHuntDone(string huntId)
        {
            if (string.IsNullOrEmpty(huntId) || huntsDone.Contains(huntId)) return false;
            huntsDone.Add(huntId);
            return true;
        }

        public bool Owns(string itemId) => !string.IsNullOrEmpty(itemId) && owned.Contains(itemId);

        /// <summary>True when it was newly added.</summary>
        public bool Grant(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || owned.Contains(itemId)) return false;
            owned.Add(itemId);
            return true;
        }

        /// <summary>Lists can come back null from an old or hand-edited file.</summary>
        internal void FillNulls()
        {
            wallet ??= new WalletData();
            story ??= new StoryData();
            huntsDone ??= new List<string>();
            owned ??= new List<string>();
            entitlements ??= new EntitlementData();
            veteran ??= new VeteranData();
            farm ??= new FarmData();
            farm.buildings ??= new List<BuildingData>();
            huntStars ??= new List<HuntStarsData>();
            huntStars.RemoveAll(s => s == null);
            daily ??= new DailyData();
            daily.missions ??= new List<MissionData>();
            daily.missions.RemoveAll(m => m == null);
            login ??= new LoginData();
            huntWeapon ??= "";
            dailyHunt ??= new DailyHuntData();
            trailCam ??= new TrailCamData();
            trailCam.roll ??= new List<TrailPhoto>();
            trailCam.album ??= new List<TrailPhoto>();
            dog ??= new DogData();
            dog.name ??= "";
            workshop ??= new WorkshopData();
            workshop.crafting ??= "";
            workshop.stock ??= new List<StockData>();
            workshop.stock.RemoveAll(x => x == null || string.IsNullOrEmpty(x.id));
            surveys ??= new List<HuntSurveyData>();
            surveys.RemoveAll(x => x == null || string.IsNullOrEmpty(x.huntId));
            foreach (var s in surveys) s.photo ??= "";
            notify ??= new NotifyData();
            notify.sentUtc ??= new List<long>();
            notify.plannedUtc ??= new List<long>();
            store ??= new StoreData();
            store.bought ??= new List<string>();
            store.orders ??= new List<string>();
            ads ??= new AdsData();
            ads.watched ??= new List<AdCountData>();
            ads.watched.RemoveAll(x => x == null || string.IsNullOrEmpty(x.key));
            pass ??= new PassData();
            pass.season ??= new PassSeasonData();
            pass.before ??= new PassSeasonData();
            story.openingsSeen ??= new List<string>();
            story.tipsDone ??= new List<string>();
            story.legendClues ??= new List<string>();
            story.legendRead ??= new List<string>();
            cloud ??= new CloudData();
            cloud.owner ??= "";
            cloud.row ??= "";
            cloud.grewFrom ??= new List<string>();
            cloud.marks ??= new List<CloudMark>();
            cloud.marks.RemoveAll(m => m == null || string.IsNullOrEmpty(m.id));
            foreach (var m in cloud.marks) { m.stock ??= new List<StockData>(); m.dogName ??= ""; m.huntWeapon ??= ""; }
            appVersion ??= "";
        }
    }

    [Serializable]
    public sealed class WalletData
    {
        public int coins, gems, wood, iron, leather;
        /// <summary>The new-player balance was given (once per save).</summary>
        public bool startGiven;

        public int Get(Currency c) => c switch
        {
            Currency.Coins => coins,
            Currency.Gems => gems,
            Currency.Wood => wood,
            Currency.Iron => iron,
            Currency.Leather => leather,
            _ => 0,
        };

        public void Set(Currency c, int value)
        {
            value = Math.Max(0, value);
            switch (c)
            {
                case Currency.Coins: coins = value; break;
                case Currency.Gems: gems = value; break;
                case Currency.Wood: wood = value; break;
                case Currency.Iron: iron = value; break;
                case Currency.Leather: leather = value; break;
            }
        }
    }

    /// <summary>The optional goals met in one hunt (bit i: goal i of its HuntDefinition).</summary>
    [Serializable]
    public sealed class HuntStarsData
    {
        public string id;
        public int mask;
    }

    /// <summary>
    /// A trap and survey hunt's first part (hunt 6, the vixen): when the trap and the trail camera were set (Unix
    /// seconds, UTC; 0 = not yet), and the camera's photo (a file beside the save, in the trail camera's folder).
    /// </summary>
    [Serializable]
    public sealed class HuntSurveyData
    {
        public string huntId;
        public long setUtc;
        public string photo = "";
    }

    [Serializable]
    public sealed class StoryData
    {
        /// <summary>The night intro (the goat raid) was watched or skipped.</summary>
        public bool introSeen;
        /// <summary>The day raid before hunt 2 (the lamb) was watched or skipped.</summary>
        public bool raidSeen;
        /// <summary>Hunts whose opening (the attack, owner 2026-12-11: hunts 3 to 5) was watched or skipped, by hunt id.</summary>
        public System.Collections.Generic.List<string> openingsSeen = new System.Collections.Generic.List<string>();

        /// <summary>One-time tips that are done, by key (2026-12-22: "wind_checker" in hunt 8, "predator_call" in hunt 9):
        /// the player has used that tool where the tip asked, so the coach does not show it again.</summary>
        public System.Collections.Generic.List<string> tipsDone = new System.Collections.Generic.List<string>();

        /// <summary>The signs of a legend that were found (Gate C; ids from Game.Economy.LegendClues), and those whose page in
        /// the farmer's journal was read.</summary>
        public System.Collections.Generic.List<string> legendClues = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<string> legendRead = new System.Collections.Generic.List<string>();

        public bool TipDone(string key) => tipsDone != null && tipsDone.Contains(key);

        /// <summary>True when it was newly marked.</summary>
        public bool MarkTipDone(string key)
        {
            tipsDone ??= new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(key) || tipsDone.Contains(key)) return false;
            tipsDone.Add(key);
            return true;
        }

        public bool OpeningSeen(string huntId) => openingsSeen != null && openingsSeen.Contains(huntId);
        public void MarkOpeningSeen(string huntId)
        {
            openingsSeen ??= new System.Collections.Generic.List<string>();
            if (!openingsSeen.Contains(huntId)) openingsSeen.Add(huntId);
        }
    }

    /// <summary>What the player paid for. Purchases restore these; the old game's flags seed them once.</summary>
    [Serializable]
    public sealed class EntitlementData
    {
        /// <summary>No interstitial ads (the old "removeads", the new no-interstitial pack).</summary>
        public bool noAds;
        /// <summary>The old "unlockall" purchase.</summary>
        public bool unlockAll;
    }

    /// <summary>
    /// The farm (Phase 2 plan, M2): building levels and running upgrades, the livestock income waiting to be
    /// collected, and the last won hunt (a day without one brings a raid). Times are Unix seconds (UTC).
    /// </summary>
    [Serializable]
    public sealed class FarmData
    {
        /// <summary>The farm was set up (on the first farm visit).</summary>
        public bool started;
        public long startedUtc;
        public List<BuildingData> buildings = new List<BuildingData>();
        /// <summary>Coins earned by the livestock and not yet collected (fractions kept between visits).</summary>
        public double stored;
        /// <summary>Income has been counted up to this moment.</summary>
        public long countedToUtc;
        /// <summary>The cage trap guards the paddock until this moment (0: never set).</summary>
        public long trapUntilUtc;
        /// <summary>The woodpile's wood is counted from this moment (0: not started; it starts with one ready).</summary>
        public long woodFromUtc;
        /// <summary>The last hunt that ended with the predator killed (0: none yet; the farm's start counts).</summary>
        public long lastHuntWonUtc;
        /// <summary>Upgrades started so far (the first ones are free, plan section 9).</summary>
        public int upgradesStarted;
        /// <summary>Upgrades finished so far.</summary>
        public int upgradesDone;
        /// <summary>The raid that started at this moment was already announced (analytics once per raid).</summary>
        public long raidLoggedUtc;

        public BuildingData Find(string id)
        {
            foreach (var b in buildings) if (b.id == id) return b;
            return null;
        }
    }

    [Serializable]
    public sealed class BuildingData
    {
        public string id = "";
        public int level = 1;
        /// <summary>When the running upgrade finishes (0: no upgrade running).</summary>
        public long upgradeEndsUtc;
        /// <summary>When the running upgrade started (for its progress bar).</summary>
        public long upgradeStartedUtc;

        public bool Upgrading => upgradeEndsUtc > 0;
    }

    /// <summary>
    /// The daily loop (Phase 2 plan, M4): three missions a day and a free chest. Days are the phone's local
    /// calendar days, written as yyyymmdd (20261215). A clock moved back never gives a new set or a second chest.
    /// A new field with a day or a time, here or in any other part, also goes into <see cref="SaveClock"/>.
    /// </summary>
    [Serializable]
    public sealed class DailyData
    {
        /// <summary>The day the missions below belong to (0: none yet).</summary>
        public int day;
        public List<MissionData> missions = new List<MissionData>();
        /// <summary>The all-three-done bonus of <see cref="day"/> was taken.</summary>
        public bool bonusClaimed;
        /// <summary>The day the free chest was last opened (0: never).</summary>
        public int chestDay;
        /// <summary>Totals, for analytics and later achievements.</summary>
        public int daysWithMissions, missionsClaimed, chestsOpened;
    }

    /// <summary>One of the day's missions: its id in the mission list, how far along it is, and whether it was paid.</summary>
    [Serializable]
    public sealed class MissionData
    {
        public string id = "";
        public int progress;
        public bool claimed;
    }

    /// <summary>
    /// The trail camera (M4; owner, 2026-12-15): left at a kill site after a won hunt, its night photos are ready a
    /// few hours later on the farm. The photos themselves are image files beside the save (TrailCam/), named here.
    /// </summary>
    [Serializable]
    public sealed class TrailCamData
    {
        /// <summary>The camera is out (placed, photos not collected yet).</summary>
        public bool placed;
        public long placedUtc, readyUtc;
        /// <summary>Where it was left (the hunt's title) and the hunt.</summary>
        public string place = "", huntId = "";
        /// <summary>The photos it is taking (shown once ready).</summary>
        public List<TrailPhoto> roll = new List<TrailPhoto>();
        /// <summary>Collected photos, newest first.</summary>
        public List<TrailPhoto> album = new List<TrailPhoto>();
        /// <summary>Times it was placed, over all time.</summary>
        public int rolls;
    }

    /// <summary>One trail camera photo: its file, who is in it and the time stamp (minutes after midnight).</summary>
    [Serializable]
    public sealed class TrailPhoto
    {
        public string file = "";
        public string species = "";
        public int minute;
    }

    /// <summary>
    /// The hunting dog (M4; Phase 2 decision 3): it arrives the day after the first farm visit, the player names it,
    /// it lives at the kennel and comes on hunts, where it finds the nearest sign. Days are yyyymmdd, as in
    /// <see cref="DailyData"/>.
    /// </summary>
    [Serializable]
    public sealed class DogData
    {
        /// <summary>The day of the first farm visit with the dog's rules in the game (0: not yet); it arrives a later day.</summary>
        public int firstDay;
        /// <summary>It has come and been named.</summary>
        public bool arrived;
        /// <summary>Unix seconds (UTC) of its arrival.</summary>
        public long arrivedUtc;
        public string name = "";
        /// <summary>Signs it has led the hunter to, over all hunts.</summary>
        public int signsFound;
    }

    /// <summary>The daily hunt (M4): one generated hunt a day, paid once, with a weekly streak.</summary>
    [Serializable]
    public sealed class DailyHuntData
    {
        /// <summary>Daily hunts won, over all days (the streak's day is wins % 7 + 1: a missed day pauses it).</summary>
        public int wins;
        /// <summary>The day (yyyymmdd) of the last win: one paid win a day.</summary>
        public int lastWonDay;
    }

    /// <summary>
    /// The login ladder (M4): one reward per local calendar day, taken by tap, starting the day after the first
    /// farm visit. A missed day pauses the ladder; it never goes back. Days are yyyymmdd, as in <see cref="DailyData"/>.
    /// </summary>
    [Serializable]
    public sealed class LoginData
    {
        /// <summary>The first day the ladder was seen (0: not yet); its first reward comes the day after.</summary>
        public int startDay;
        /// <summary>Rewards taken so far, over all weeks (the next one is step claimed % 7 of week claimed / 7).</summary>
        public int claimed;
        /// <summary>The day the last reward was taken (0: never).</summary>
        public int lastDay;
    }

    /// <summary>A player of the old game (same app id, its PlayerPrefs survive the update).</summary>
    [Serializable]
    public sealed class VeteranData
    {
        /// <summary>The old game's keys were read (once, when the save was created).</summary>
        public bool oldSaveChecked;
        public bool isVeteran;
        /// <summary>Coins the old game showed, kept for analytics and support only.</summary>
        public int oldCoins;
        public bool rewardGiven;
        /// <summary>The "what's new" welcome was shown.</summary>
        public bool welcomeSeen;
    }

    /// <summary>The workshop (M4): built the day after the first farm visit, then crafts one thing at a time.</summary>
    [Serializable]
    public sealed class WorkshopData
    {
        /// <summary>The first farm visit (a day key, yyyymmdd); 0 before it.</summary>
        public int firstDay;
        /// <summary>The day it began building (0: not yet); it is ready from the next day.</summary>
        public int buildDay;
        /// <summary>The free tools given when it opened (the first wind checker puffs).</summary>
        public bool freeGiven;
        /// <summary>The recipe on the bench (empty: none).</summary>
        public string crafting = "";
        public long craftStartUtc;
        public long craftEndsUtc;
        /// <summary>Crafts collected so far.</summary>
        public int crafted;
        /// <summary>Tools used up as they go (predator call uses, wind checker puffs).</summary>
        public List<StockData> stock = new List<StockData>();
    }

    [Serializable]
    public sealed class StockData
    {
        public string id;
        public int count;
    }

    /// <summary>
    /// The store (M5). What was bought is also in the wallet, <see cref="SaveData.owned"/> and
    /// <see cref="EntitlementData"/>; this keeps the offer's clock and makes sure an order pays out once.
    /// </summary>
    [Serializable]
    public sealed class StoreData
    {
        /// <summary>When the starter pack went on offer (Unix seconds, UTC; 0: not yet).</summary>
        public long starterFromUtc;
        /// <summary>The player has seen it in the store.</summary>
        public bool starterSeen;
        /// <summary>One-time products bought, by product id.</summary>
        public List<string> bought = new List<string>();
        /// <summary>Order ids already paid out, oldest first.</summary>
        public List<string> orders = new List<string>();
        /// <summary>Purchases paid out.</summary>
        public int purchases;
    }

    /// <summary>
    /// Ads (M5): what decides when one may show. Days are yyyymmdd, as in <see cref="DailyData"/>; times are Unix
    /// seconds (UTC).
    /// </summary>
    [Serializable]
    public sealed class AdsData
    {
        /// <summary>Visits so far: coming back after a while away begins a new one.</summary>
        public int sessions;
        /// <summary>The game was last on screen.</summary>
        public long lastSeenUtc;
        /// <summary>Time played, over all visits.</summary>
        public double playSeconds;
        /// <summary>The day the counts below belong to (0: none yet).</summary>
        public int day;
        /// <summary>Ads watched to the end for a reward that day, by placement.</summary>
        public List<AdCountData> watched = new List<AdCountData>();
        /// <summary>Ads shown between hunts that day.</summary>
        public int betweenToday;
        /// <summary>When an ad for a reward, and one between hunts, last ended (0: never).</summary>
        public long lastRewardedUtc, lastBetweenUtc;
        /// <summary>Totals, for analytics.</summary>
        public int watchedTotal, betweenTotal;
    }

    [Serializable]
    public sealed class AdCountData
    {
        public string key;
        public int count;
    }

    /// <summary>The hunter pass (M5). Every player has seasons of their own, one after the other.</summary>
    [Serializable]
    public sealed class PassData
    {
        /// <summary>The season that runs (number 0: none yet).</summary>
        public PassSeasonData season = new PassSeasonData();
        /// <summary>The one before it (number 0: none), which goes on if a wrong date on the phone cut it short.</summary>
        public PassSeasonData before = new PassSeasonData();
        /// <summary>Premium paid for while no season could use it: the next ones begin with it.</summary>
        public int premiumWaiting;
    }

    /// <summary>A season of the hunter pass. Days are yyyymmdd, as in <see cref="DailyData"/>.</summary>
    [Serializable]
    public sealed class PassSeasonData
    {
        /// <summary>1 for the player's first season.</summary>
        public int number;
        public int firstDay, lastDay;
        /// <summary>Points from one step to the next, fixed when the season began.</summary>
        public int stepPoints;
        public int points;
        /// <summary>Premium was bought for it.</summary>
        public bool premium;
        /// <summary>The rewards taken (bit i: the step i + 1).</summary>
        public int freeTaken, premiumTaken;
    }

    /// <summary>
    /// The cloud save (M6). Each game stored in the cloud has an id. A save remembers the ids it grew from, so two phones
    /// can tell what they have in common, and what it had counted at the last of them, so <see cref="SaveJoin"/> can add up
    /// what each phone earned and spent since then without counting anything twice.
    /// </summary>
    [Serializable]
    public sealed class CloudData
    {
        /// <summary>The account whose farm this is, as a short code made from its id (empty: never stored).</summary>
        public string owner = "";
        /// <summary>The row of stored games this save belongs to: each grew from the one before. Named after its first.</summary>
        public string row = "";
        /// <summary>The stored games this one grew from, newest first: for each run of the game its last one (ids as
        /// "run.number").</summary>
        public List<string> grewFrom = new List<string>();
        /// <summary>What the last of them had counted, newest first, back to the last one known to have arrived.</summary>
        public List<CloudMark> marks = new List<CloudMark>();
    }

    /// <summary>What a stored game had counted: everything that goes up and down, and what the player last chose.</summary>
    [Serializable]
    public sealed class CloudMark
    {
        public string id = "";
        /// <summary>Its place in the row of stored games: later ones have higher numbers.</summary>
        public int number;
        /// <summary>It is known to have reached the cloud (a phone without a connection keeps it for later), so every
        /// later game of the row grew from it.</summary>
        public bool arrived;
        public int coins, gems, wood, iron, leather, hunterXp;
        public List<StockData> stock = new List<StockData>();
        public int passNumber, passFirstDay, passPoints, premiumWaiting;
        public bool passPremium;
        public string dogName = "", huntWeapon = "";
    }

    /// <summary>Phone notifications (M4; owner, 2026-12-16): the farm card asking for them, and when they were sent.</summary>
    [Serializable]
    public sealed class NotifyData
    {
        /// <summary>Times the farm card asked (it asks at most twice).</summary>
        public int asks;
        /// <summary>When it last asked (Unix seconds, UTC).</summary>
        public long lastAskUtc;
        /// <summary>When notifications already sent were due: they count toward the day's cap.</summary>
        public List<long> sentUtc = new List<long>();
        /// <summary>When the notifications scheduled on leaving the game are due (on return, the past ones were sent).</summary>
        public List<long> plannedUtc = new List<long>();
    }
}
