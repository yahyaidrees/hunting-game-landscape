using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Save
{
    /// <summary>
    /// Joins the save on this phone with the one stored in the cloud (Phase 2 plan, M6), so that a player with two phones
    /// never has to choose between two farms:
    /// - what was done stays done: hunts, stars, buildings, items, purchases, tips. The most of both;
    /// - what goes up and down (coins, gems, materials, tools, points): what each phone earned and spent since the last
    ///   stored game they have in common (<see cref="CloudMark"/>), each counted once. With nothing in common, the higher;
    ///   a phone that has not been played on yet brings nothing, so a new install never adds its start money;
    /// - things there is only one of (the bench, the camera, the day's missions, the season): from the save that is further;
    /// - what belongs to this phone (photo files, planned notifications) stays this phone's.
    /// It works on copies, with no clock and no files, so the tests can play two phones against each other.
    /// </summary>
    public static class SaveJoin
    {
        /// <summary>How far back a save remembers: the ids it grew from (one for each run of the game that stored something),
        /// and what the ones had counted that two phones may meet at.</summary>
        public const int MaxIds = 150, MaxMarks = 60;

        /// <param name="countOn">Counts a farm's income up to now (the game passes the farm's own rule), so that both farms
        /// are compared at the same moment.</param>
        public static SaveData Join(SaveData phone, SaveData cloud, Action<FarmData> countOn = null)
        {
            SaveData p = Copy(phone), c = Copy(cloud);
            if (countOn != null) { if (p.farm.started) countOn(p.farm); if (c.farm.started) countOn(c.farm); }
            var j = Copy(p);
            var m = Common(p, c);
            var only = Fresh(p) ? c : Fresh(c) ? p : null;

            j.version = SaveData.CurrentVersion;
            j.createdUtc = Earliest(p.createdUtc, c.createdUtc);
            j.savedUtc = Math.Max(p.savedUtc, c.savedUtc);
            j.saveCount = Math.Max(p.saveCount, c.saveCount);

            j.wallet.startGiven |= c.wallet.startGiven;
            j.wallet.coins = Count(p.wallet.coins, c.wallet.coins, m?.coins);
            j.wallet.gems = Count(p.wallet.gems, c.wallet.gems, m?.gems);
            j.wallet.wood = Count(p.wallet.wood, c.wallet.wood, m?.wood);
            j.wallet.iron = Count(p.wallet.iron, c.wallet.iron, m?.iron);
            j.wallet.leather = Count(p.wallet.leather, c.wallet.leather, m?.leather);
            if (only != null) j.wallet = Copy(only).wallet;
            j.hunterXp = Grown(p.hunterXp, c.hunterXp, m?.hunterXp);

            j.story.introSeen |= c.story.introSeen;
            j.story.raidSeen |= c.story.raidSeen;
            Union(j.story.openingsSeen, c.story.openingsSeen);
            Union(j.story.tipsDone, c.story.tipsDone);
            Union(j.story.legendClues, c.story.legendClues);
            Union(j.story.legendRead, c.story.legendRead);
            Union(j.huntsDone, c.huntsDone);
            foreach (var s in c.huntStars) j.AddStars(s.id, s.mask);
            Union(j.owned, c.owned);
            j.entitlements.noAds |= c.entitlements.noAds;
            j.entitlements.unlockAll |= c.entitlements.unlockAll;
            j.veteran.oldSaveChecked |= c.veteran.oldSaveChecked;
            j.veteran.isVeteran |= c.veteran.isVeteran;
            // the reward went with the money: a veteran's new install left behind gets it again on the farm that stays
            j.veteran.rewardGiven = only != null ? only.veteran.rewardGiven : p.veteran.rewardGiven | c.veteran.rewardGiven;
            j.veteran.welcomeSeen |= c.veteran.welcomeSeen;
            j.veteran.oldCoins = Math.Max(p.veteran.oldCoins, c.veteran.oldCoins);

            JoinFarm(j, c);
            JoinDaily(j, c);
            j.login.startDay = Earliest(p.login.startDay, c.login.startDay);
            j.login.claimed = Math.Max(p.login.claimed, c.login.claimed);   // a step up for each day: the ladder goes on from the higher one
            j.login.lastDay = Math.Max(p.login.lastDay, c.login.lastDay);
            j.dailyHunt.wins = Math.Max(p.dailyHunt.wins, c.dailyHunt.wins);
            j.dailyHunt.lastWonDay = Math.Max(p.dailyHunt.lastWonDay, c.dailyHunt.lastWonDay);
            JoinCamera(j.trailCam, c.trailCam);
            JoinDog(j.dog, c.dog, m);
            JoinWorkshop(j, p, c, m);
            JoinSurveys(j.surveys, c.surveys);
            j.huntWeapon = Last(p.huntWeapon, c.huntWeapon, m?.huntWeapon);
            if (j.huntWeapon != "" && !j.owned.Contains(j.huntWeapon)) j.huntWeapon = "";

            j.notify.asks = Math.Max(p.notify.asks, c.notify.asks);
            j.notify.lastAskUtc = Math.Max(p.notify.lastAskUtc, c.notify.lastAskUtc);
            j.store.starterFromUtc = Earliest(p.store.starterFromUtc, c.store.starterFromUtc);
            j.store.starterSeen |= c.store.starterSeen;
            Union(j.store.bought, c.store.bought);
            Union(j.store.orders, c.store.orders);   // an order given on one phone is not given again on the other
            j.store.purchases = Math.Max(p.store.purchases, c.store.purchases);
            JoinAds(j.ads, c.ads);
            j.pass = JoinPass(p.pass, c.pass, m);

            j.cloud = JoinCloud(p.cloud, c.cloud);
            return j;
        }

        /// <summary>Nothing has been played on it: it holds only what every new save starts with.</summary>
        public static bool Fresh(SaveData d) =>
            d.huntsDone.Count == 0 && !d.farm.started && d.hunterXp == 0 && d.store.purchases == 0 && d.cloud.marks.Count == 0;

        // ---------- the rules for one value ----------

        /// <summary>Something that goes up and down: both phones' changes since <paramref name="common"/>, each once.</summary>
        static int Count(int a, int b, int? common) =>
            common == null ? Math.Max(a, b) : (int)Math.Clamp((long)a + b - common.Value, 0L, int.MaxValue);

        /// <summary>Something that only goes up.</summary>
        static int Grown(int a, int b, int? common) => Math.Max(Math.Max(a, b), Count(a, b, common));

        /// <summary>Something the player chose: the choice that changed since the common game. The cloud's when both did, or
        /// when there is nothing in common and it has one.</summary>
        static string Last(string phone, string cloud, string common) =>
            common != null ? (cloud == common ? phone : cloud) : string.IsNullOrEmpty(cloud) ? phone : cloud;

        static long Earliest(long a, long b) => a <= 0 ? b : b <= 0 ? a : Math.Min(a, b);
        static int Earliest(int a, int b) => (int)Earliest((long)a, b);

        static void Union(List<string> into, List<string> more)
        {
            foreach (var s in more) if (!string.IsNullOrEmpty(s) && !into.Contains(s)) into.Add(s);
        }

        // ---------- the parts (j holds the phone's values and becomes the joined one) ----------

        static void JoinFarm(SaveData save, SaveData cloud)
        {
            FarmData j = save.farm, c = cloud.farm;
            if (!c.started) return;
            if (!j.started) { save.farm = c; return; }
            j.startedUtc = Earliest(j.startedUtc, c.startedUtc);
            foreach (var b in c.buildings)
            {
                var mine = j.Find(b.id);
                if (mine == null) j.buildings.Add(b);
                else if (Further(b, mine)) { mine.level = b.level; mine.upgradeEndsUtc = b.upgradeEndsUtc; mine.upgradeStartedUtc = b.upgradeStartedUtc; }
            }
            // The same animals earn on both phones, so what waits in the two storages is the same money. Counted to the same
            // moment, the smaller one is from the phone that collected last.
            if (c.countedToUtc > j.countedToUtc || (c.countedToUtc == j.countedToUtc && c.stored < j.stored)) { j.stored = c.stored; j.countedToUtc = c.countedToUtc; }
            j.trapUntilUtc = Math.Max(j.trapUntilUtc, c.trapUntilUtc);
            j.woodFromUtc = Math.Max(j.woodFromUtc, c.woodFromUtc);
            j.lastHuntWonUtc = Math.Max(j.lastHuntWonUtc, c.lastHuntWonUtc);
            j.raidLoggedUtc = Math.Max(j.raidLoggedUtc, c.raidLoggedUtc);
            j.upgradesStarted = Math.Max(j.upgradesStarted, c.upgradesStarted);
            j.upgradesDone = Math.Max(j.upgradesDone, c.upgradesDone);
        }

        /// <summary>A higher level, or at the same one an upgrade that is running, or done sooner.</summary>
        static bool Further(BuildingData a, BuildingData than)
        {
            if (a.level != than.level) return a.level > than.level;
            if (a.Upgrading != than.Upgrading) return a.Upgrading;
            return a.Upgrading && a.upgradeEndsUtc < than.upgradeEndsUtc;
        }

        static void JoinDaily(SaveData save, SaveData cloud)
        {
            DailyData j = save.daily, c = cloud.daily;
            int chest = Math.Max(j.chestDay, c.chestDay), days = Math.Max(j.daysWithMissions, c.daysWithMissions);
            int claimed = Math.Max(j.missionsClaimed, c.missionsClaimed), chests = Math.Max(j.chestsOpened, c.chestsOpened);
            if (c.day > j.day || (c.day == j.day && !SameMissions(j, c) && Claimed(c) >= Claimed(j))) save.daily = j = c;
            else if (c.day == j.day)
            {
                j.bonusClaimed |= c.bonusClaimed;
                foreach (var m in j.missions)
                {
                    var other = c.missions.Find(x => x.id == m.id);
                    if (other == null) continue;
                    m.progress = Math.Max(m.progress, other.progress);
                    m.claimed |= other.claimed;
                }
            }
            j.chestDay = chest; j.daysWithMissions = days; j.missionsClaimed = claimed; j.chestsOpened = chests;
        }

        static bool SameMissions(DailyData a, DailyData b) =>
            a.missions.Count == b.missions.Count && a.missions.TrueForAll(m => b.missions.Exists(x => x.id == m.id));

        static int Claimed(DailyData d) => d.missions.FindAll(m => m.claimed).Count;

        /// <summary>The camera of the save that has placed it more often, or has already collected it. The album stays this
        /// phone's: the pictures are files on the phone that took them.</summary>
        static void JoinCamera(TrailCamData j, TrailCamData c)
        {
            if (j.placed && c.placed && j.placedUtc == c.placedUtc) j.readyUtc = Math.Min(j.readyUtc, c.readyUtc);
            else if (c.rolls > j.rolls || (c.rolls == j.rolls && j.placed && !c.placed))
            {
                j.placed = c.placed; j.placedUtc = c.placedUtc; j.readyUtc = c.readyUtc;
                j.place = c.place; j.huntId = c.huntId; j.roll = c.roll;
            }
            j.rolls = Math.Max(j.rolls, c.rolls);
        }

        static void JoinDog(DogData j, DogData c, CloudMark m)
        {
            if (c.arrived) j.name = j.arrived ? Last(j.name, c.name, m?.dogName) : c.name;
            j.arrived |= c.arrived;
            j.firstDay = Earliest(j.firstDay, c.firstDay);
            j.arrivedUtc = Earliest(j.arrivedUtc, c.arrivedUtc);
            j.signsFound = Math.Max(j.signsFound, c.signsFound);
        }

        static void JoinWorkshop(SaveData save, SaveData phone, SaveData cloud, CloudMark m)
        {
            WorkshopData j = save.workshop, p = phone.workshop, c = cloud.workshop;
            j.firstDay = Earliest(p.firstDay, c.firstDay);
            j.buildDay = Earliest(p.buildDay, c.buildDay);
            j.freeGiven |= c.freeGiven;
            j.crafted = Math.Max(p.crafted, c.crafted);
            if (p.crafting == c.crafting && p.craftStartUtc == c.craftStartUtc) j.craftEndsUtc = Math.Min(p.craftEndsUtc, c.craftEndsUtc);
            else
            {
                // a craft is paid for: it leaves the bench only when the other phone has already collected it
                bool phoneHas = p.crafting != "" && !Collected(p, cloud), cloudHas = c.crafting != "" && !Collected(c, phone);
                var from = phoneHas && cloudHas ? (c.craftStartUtc > p.craftStartUtc ? c : p) : cloudHas ? c : p;
                bool any = phoneHas || cloudHas;
                j.crafting = any ? from.crafting : "";
                j.craftStartUtc = any ? from.craftStartUtc : 0;
                j.craftEndsUtc = any ? from.craftEndsUtc : 0;
            }
            j.stock = new List<StockData>();
            foreach (var list in new[] { p.stock, c.stock })
                foreach (var s in list)
                    if (!j.stock.Exists(x => x.id == s.id))
                        j.stock.Add(new StockData { id = s.id, count = Count(Stock(p.stock, s.id), Stock(c.stock, s.id), m == null ? (int?)null : Stock(m.stock, s.id)) });
        }

        /// <summary>The other save has what is on this bench: it owns the thing, or has made more and holds that tool.</summary>
        static bool Collected(WorkshopData bench, SaveData other) =>
            other.owned.Contains(bench.crafting) || (other.workshop.crafted > bench.crafted && other.workshop.stock.Exists(s => s.id == bench.crafting));

        static int Stock(List<StockData> stock, string id)
        {
            foreach (var s in stock) if (s.id == id) return s.count;
            return 0;
        }

        static void JoinSurveys(List<HuntSurveyData> j, List<HuntSurveyData> c)
        {
            foreach (var s in c)
            {
                var mine = j.Find(x => x.huntId == s.huntId);
                if (mine == null) j.Add(s);
                else mine.setUtc = Earliest(mine.setUtc, s.setUtc);
            }
        }

        static void JoinAds(AdsData j, AdsData c)
        {
            j.sessions = Math.Max(j.sessions, c.sessions);
            j.lastSeenUtc = Math.Max(j.lastSeenUtc, c.lastSeenUtc);
            j.playSeconds = Math.Max(j.playSeconds, c.playSeconds);
            j.lastRewardedUtc = Math.Max(j.lastRewardedUtc, c.lastRewardedUtc);
            j.lastBetweenUtc = Math.Max(j.lastBetweenUtc, c.lastBetweenUtc);
            j.watchedTotal = Math.Max(j.watchedTotal, c.watchedTotal);
            j.betweenTotal = Math.Max(j.betweenTotal, c.betweenTotal);
            if (c.day < j.day) return;
            if (c.day > j.day) { j.day = c.day; j.watched = c.watched; j.betweenToday = c.betweenToday; return; }
            j.betweenToday = Math.Max(j.betweenToday, c.betweenToday);
            foreach (var w in c.watched)
            {
                var mine = j.watched.Find(x => x.key == w.key);
                if (mine == null) j.watched.Add(w); else mine.count = Math.Max(mine.count, w.count);
            }
        }

        // ---------- the hunter pass ----------

        static bool Same(PassSeasonData a, PassSeasonData b) => a.number > 0 && a.number == b.number && a.firstDay == b.firstDay;

        static PassData JoinPass(PassData p, PassData c, CloudMark m)
        {
            var j = new PassData { premiumWaiting = Count(p.premiumWaiting, c.premiumWaiting, m?.premiumWaiting) };
            if (Same(p.season, c.season))
            {
                var s = j.season = p.season;
                int? common = m == null ? (int?)null : m.passNumber == s.number && m.passFirstDay == s.firstDay ? m.passPoints : 0;
                s.points = Grown(p.season.points, c.season.points, common);
                s.premium |= c.season.premium;
                s.freeTaken |= c.season.freeTaken;
                s.premiumTaken |= c.season.premiumTaken;
                s.lastDay = Math.Max(s.lastDay, c.season.lastDay);
                j.before = c.before.number > p.before.number ? c.before : p.before;
                return j;
            }
            bool phoneFurther = Further(p, c);
            PassData from = phoneFurther ? p : c;
            var other = (phoneFurther ? c : p).season;
            j.season = from.season;
            j.before = from.before;
            // Premium is paid for. If the season left behind has it, and the other phone never knew, it goes to the season
            // that runs, or waits for the next.
            bool known = m != null && m.passPremium && m.passNumber == other.number && m.passFirstDay == other.firstDay;
            if (other.premium && !known && !Same(other, j.before))
            {
                if (j.season.number > 0 && !j.season.premium) j.season.premium = true;
                else j.premiumWaiting++;
            }
            return j;
        }

        /// <summary>The later season; a season that is over is further than the same one still running. Between two that began
        /// on different days, the one with premium, then the one with more points.</summary>
        static bool Further(PassData a, PassData than)
        {
            int x = Place(a), y = Place(than);
            if (x != y) return x > y;
            if (a.season.premium != than.season.premium) return a.season.premium;
            return a.season.points > than.season.points;
        }

        static int Place(PassData d) => d.season.number > 0 ? 2 * d.season.number : 2 * d.before.number + 1;

        // ---------- which stored games a save grew from ----------

        // An id is "run.number": the run of the game that stored it, and a number that counts up in that run. A run stores
        // one game after the other from the same save, so its last one stands for all before it.
        static (string run, int number) Parts(string id)
        {
            int dot = id.LastIndexOf('.');
            return dot > 0 && int.TryParse(id.Substring(dot + 1), out int n) ? (id.Substring(0, dot), n) : (id, 0);
        }

        static int FindRun(List<string> ids, string run) => ids.FindIndex(x => Parts(x).run == run);

        static bool Holds(List<string> ids, string id)
        {
            var (run, number) = Parts(id);
            int i = FindRun(ids, run);
            return i >= 0 && Parts(ids[i]).number >= number;
        }

        static void Remember(List<string> ids, string id, bool first = false)
        {
            var (run, number) = Parts(id);
            int i = FindRun(ids, run);
            if (i >= 0)
            {
                if (Parts(ids[i]).number > number) id = ids[i];
                if (!first) { ids[i] = id; return; }
                ids.RemoveAt(i);
            }
            if (first) ids.Insert(0, id); else ids.Add(id);
        }

        /// <summary>The save grew from this stored game, or is it: the cloud has nothing new.</summary>
        public static bool Knows(SaveData save, string id) => Holds(save.cloud.grewFrom, id);

        /// <summary>The newest stored game both saves grew from, with what it had counted (null: none is remembered).
        /// <paramref name="cloud"/> is the stored one: it grew from everything that arrived in its row before it, also from
        /// games so old that their ids are gone from its list.</summary>
        public static CloudMark Common(SaveData phone, SaveData cloud)
        {
            CloudData p = phone.cloud, c = cloud.cloud;
            CloudMark best = null;
            int last = Newest(c);
            bool sameRow = p.row != "" && p.row == c.row;
            foreach (var m in p.marks)
                if ((best == null || m.number > best.number) && (Holds(c.grewFrom, m.id) || (sameRow && m.arrived && m.number <= last))) best = m;
            foreach (var m in c.marks)
                if ((best == null || m.number > best.number) && Holds(p.grewFrom, m.id)) best = m;
            return best;
        }

        static int Newest(CloudData c)
        {
            int number = 0;
            foreach (var m in c.marks) number = Math.Max(number, m.number);
            return number;
        }

        /// <summary>
        /// Notes in the save that it is about to be stored under this id. It has to be on the phone's disk before it leaves:
        /// a phone that dies in between must know its own game again when it finds it in the cloud. An id that never arrived
        /// does no harm, because no stored game grew from it.
        /// </summary>
        public static void Stamp(SaveData save, string id)
        {
            int number = Newest(save.cloud);
            if (save.cloud.row == "") save.cloud.row = id;
            Remember(save.cloud.grewFrom, id, true);
            save.cloud.marks.Insert(0, new CloudMark
            {
                id = id, number = number + 1,
                coins = save.wallet.coins, gems = save.wallet.gems, wood = save.wallet.wood, iron = save.wallet.iron, leather = save.wallet.leather,
                hunterXp = save.hunterXp,
                stock = save.workshop.stock.ConvertAll(s => new StockData { id = s.id, count = s.count }),
                passNumber = save.pass.season.number, passFirstDay = save.pass.season.firstDay, passPoints = save.pass.season.points,
                passPremium = save.pass.season.premium, premiumWaiting = save.pass.premiumWaiting,
                dogName = save.dog.name, huntWeapon = save.huntWeapon,
            });
            Trim(save.cloud);
        }

        /// <summary>These stored games are known to be in the cloud: <paramref name="found"/>, read from there, grew from them.</summary>
        public static void Arrived(SaveData save, SaveData found)
        {
            foreach (var m in save.cloud.marks) m.arrived |= Holds(found.cloud.grewFrom, m.id);
            Trim(save.cloud);
        }

        /// <summary>The stored game with this id has reached the cloud.</summary>
        public static void Arrived(SaveData save, string id)
        {
            foreach (var m in save.cloud.marks) m.arrived |= m.id == id;
            Trim(save.cloud);
        }

        /// <summary>The farm goes to another account. What it stored in the one before is not in this one's row.</summary>
        public static void MoveTo(SaveData save, string owner)
        {
            save.cloud.owner = owner;
            save.cloud.row = "";
            foreach (var m in save.cloud.marks) m.arrived = false;
        }

        static CloudData JoinCloud(CloudData p, CloudData c)
        {
            var j = new CloudData { owner = c.owner != "" ? c.owner : p.owner, row = c.row != "" ? c.row : p.row };
            j.marks.AddRange(c.marks);
            foreach (var m in p.marks)
            {
                var same = j.marks.Find(x => x.id == m.id);
                if (p.row != j.row) m.arrived = false;   // it arrived in another row: the player deleted the stored game in between
                if (same == null) j.marks.Add(m); else same.arrived |= m.arrived;
            }
            j.marks.Sort((a, b) => b.number.CompareTo(a.number));
            foreach (var m in j.marks) Remember(j.grewFrom, m.id);   // first the newest of both, so a long list does not push them out
            foreach (var id in c.grewFrom) Remember(j.grewFrom, id);
            foreach (var id in p.grewFrom) Remember(j.grewFrom, id);
            Trim(j);
            return j;
        }

        /// <summary>
        /// Phones meet again at the last game this one has in common with the cloud's. That is the newest one known to have
        /// arrived, or one after it that arrived without this phone hearing of it: those are kept, the older ones are not
        /// needed. Should they ever become too many (days without a connection), the ones in the middle go: the first after
        /// the known one, when there still was a connection, and the latest are the likeliest to be met at.
        /// </summary>
        static void Trim(CloudData c)
        {
            if (c.grewFrom.Count > MaxIds) c.grewFrom.RemoveRange(MaxIds, c.grewFrom.Count - MaxIds);
            int known = c.marks.FindIndex(m => m.arrived);
            if (known >= 0 && c.marks.Count > known + 1) c.marks.RemoveRange(known + 1, c.marks.Count - known - 1);
            while (c.marks.Count > MaxMarks) c.marks.RemoveAt(MaxMarks / 2);
        }

        /// <summary>
        /// The same for two saves that hold the same progress. Left out is what changes by itself (the income that waits, the
        /// time played, the count of visits) and what belongs to a phone (its pictures, its planned alerts): neither is worth
        /// storing a game for, or showing the player a new farm.
        /// </summary>
        public static string Print(SaveData d)
        {
            var c = Copy(d);
            c.version = 0; c.savedUtc = 0; c.saveCount = 0; c.appVersion = "";
            c.cloud = new CloudData();
            c.notify = new NotifyData();
            c.farm.stored = 0; c.farm.countedToUtc = 0; c.farm.raidLoggedUtc = 0;
            c.trailCam.album.Clear();
            c.ads.sessions = 0; c.ads.playSeconds = 0; c.ads.lastSeenUtc = 0;
            foreach (var list in new[] { c.huntsDone, c.owned, c.story.openingsSeen, c.story.tipsDone, c.story.legendClues, c.story.legendRead, c.store.bought, c.store.orders }) list.Sort(string.CompareOrdinal);
            c.huntStars.Sort((x, y) => string.CompareOrdinal(x.id, y.id));
            c.farm.buildings.Sort((x, y) => string.CompareOrdinal(x.id, y.id));
            c.daily.missions.Sort((x, y) => string.CompareOrdinal(x.id, y.id));
            c.workshop.stock.RemoveAll(s => s.count <= 0);
            c.workshop.stock.Sort((x, y) => string.CompareOrdinal(x.id, y.id));
            c.surveys.Sort((x, y) => string.CompareOrdinal(x.huntId, y.huntId));
            c.ads.watched.Sort((x, y) => string.CompareOrdinal(x.key, y.key));
            return SaveFile.Checksum(JsonUtility.ToJson(c));
        }

        public static SaveData Copy(SaveData d)
        {
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));
            copy.FillNulls();
            return copy;
        }
    }
}
