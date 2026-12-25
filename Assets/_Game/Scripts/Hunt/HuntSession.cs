using System;
using System.Linq;
using Game.Animals;
using Game.Core.Analytics;
using Game.Core.Flow;
using Game.Economy;
using Game.Save;
using Game.Tracking;
using Game.Weapons;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>The steps of a hunt (plan section 6, "The hunt chain").</summary>
    /// <remarks>Rescue, Medicine and Treat follow the kill in the tutorial (owner, 2026-12-04): carry the wounded goat home,
    /// fetch the medicine, treat it.</remarks>
    /// <remarks>SetTrap and SetCamera are a trap and survey hunt's first visit (hunt 6): set the cage trap at her gap,
    /// then strap the trail camera on her path. They come last only to keep the stored numbers of the others.</remarks>
    /// <remarks>Defend, Hide, Wait, Call and Herd belong to the mission types of hunts 7 to 10 (a <see cref="HuntMode"/>
    /// runs them): the watch post's waves, the stakeout's choice of hide and its wait, the walk to the calling point,
    /// the herd escort.</remarks>
    public enum HuntStage { Briefing, Investigate, Track, Stalk, FollowBlood, Rescue, Medicine, Treat, Result, SetTrap, SetCamera,
                            Defend, Hide, Wait, Call, Herd }

    /// <remarks>Set: a trap and survey hunt's first visit ended with the trap and the camera out (no kill, no pay).</remarks>
    /// <remarks>Held and Overrun end a watch post (hunt 7): the paddock held through every wave (a win), or the pack broke in.</remarks>
    public enum HuntOutcome { None, CleanKill, Kill, Escaped, Set, Held, Overrun }

    /// <summary>What happened in one hunt: shown on the result screen and sent to analytics.</summary>
    public sealed class HuntReport
    {
        public HuntOutcome outcome;
        public float seconds;
        public int cluesFound, cluesTotal, shots, hits, senseUses, stars, coins;
        /// <summary>The optional goals met in this play (bit i: goal i), and those met for the first time.</summary>
        public int goalsMet, goalsNew;
        /// <summary>The animal ran from the hunter before it was hit.</summary>
        public bool fled;
        /// <summary>A sign on the old trail was read (hunt 6: the fresh-trail goal is lost).</summary>
        public bool wrongTrail;
        /// <summary>The material paid besides the coins, and how much of it.</summary>
        public Currency material;
        public int materials;
        public float shotDistance;
        /// <summary>Hunter XP paid, and the hunter level before and after it (M3).</summary>
        public int xp, levelBefore, levelAfter;
        /// <summary>Daily missions this hunt finished (M4), for the result card.</summary>
        public System.Collections.Generic.List<MissionDef> dailyDone = new System.Collections.Generic.List<MissionDef>();
        /// <summary>Hunts 7 to 10: raiders that reached the flock, the pack leader hit, calls blown, goats reached by the pack,
        /// raiders shot.</summary>
        public int breaches, calls, goatsHurt, raidersDown;
        public bool leaderHit;
        /// <summary>The daily hunt (M4): whether this was it, whether this win was the day's paid one, and its streak.</summary>
        public bool daily, dailyPaid;
        public int dailyGems, streakDay, streakPercent;
        /// <summary>This story hunt was won for the first time.</summary>
        public bool firstWin;
        /// <summary>The coins and materials were paid once more (M5: an ad watched for it).</summary>
        public bool doubled;
        /// <summary>Points for the hunter pass (M5).</summary>
        public int passPoints;
        /// <summary>A sign of the pine forest's legend was found after this hunt (Gate C).</summary>
        public bool legendClue;
    }

    /// <summary>
    /// Runs one hunt from the briefing to the result: investigate the attack scene, follow the trail, close in,
    /// take the shot (or follow the blood), then the result with stars and coins. Steps move on from what the
    /// player does (clues read, distance to the animal, hits), never from a timer. The hunt's text and rewards
    /// come from its HuntDefinition; this component ties them to the scene's clues and animal.
    /// </summary>
    [DefaultExecutionOrder(-100)]   // picks the hunt before the trails, animals and intro wake up
    public sealed class HuntSession : MonoBehaviour
    {
        [Tooltip("The hunts laid out in this scene, in story order. The first not yet finished with a kill is played, " +
                 "unless the player chose one (Hunt again, Next hunt). Empty: the fields below are the hunt.")]
        [SerializeField] HuntSetup[] hunts;
        [SerializeField] HuntDefinition hunt;
        [SerializeField] AnimalBrain target;
        [Tooltip("Signs at the attack scene, read in the Investigate step.")]
        [SerializeField] Clue[] attackScene;
        [Tooltip("Finding it means the animal is near: the Stalk step.")]
        [SerializeField] Clue killSite;
        [Tooltip("Hunter scripts paused while the briefing or the result is on screen.")]
        [SerializeField] Behaviour[] pauseInMenus;

        AnimalHealth health;
        WeaponController weapon;
        TrackingSystem tracking;
        float startTime, endAt = -1f;
        bool finished, storyPlaying;
        HuntSetup setup;
        HuntDefinition surveyHunt;
        DailyHuntLayout daily;
        HuntMode mode;
        /// <summary>The place a lost hunt goes on from in the next scene.</summary>
        static HuntCheckpoint handedOver;
        HuntCheckpoint kept, resumed;
        bool disturbed;

        /// <summary>This hunt's mission type (hunts 7 to 10), or null for track and hunt.</summary>
        public HuntMode Mode => mode;

        /// <summary>Today's daily hunt is being played (its layout laid out).</summary>
        public bool IsDaily => daily && daily.Laid;
        public DailyHuntPlan DailyPlan => daily ? daily.Plan : default;

        /// <summary>What the hunter is asked to reach in the steps after the kill (the goat, the medicine), or null.</summary>
        public Transform TaskTarget => mode && mode.Owns(Stage) ? mode.TaskTarget : Stage switch
        {
            HuntStage.Rescue or HuntStage.Treat => setup ? setup.rescueAnimal : null,
            HuntStage.Medicine => setup ? setup.medicine : null,
            HuntStage.SetTrap => setup ? setup.trapSpot : null,
            HuntStage.SetCamera => setup ? setup.cameraSpot : null,
            _ => null,
        };

        /// <summary>A trap and survey hunt's first visit is being played (set the trap and the camera).</summary>
        public bool IsSurveyPart => setup && setup.trapSpot;
        /// <summary>The hunt a first visit sets up (its board entry and save key), or this hunt.</summary>
        public HuntDefinition SurveyHunt => surveyHunt ? surveyHunt : hunt;
        /// <summary>Part two's briefing: the camera's photo file (empty: none).</summary>
        public string BriefingPhoto => !IsSurveyPart && HuntSurveys.IsSurvey(hunt) ? HuntSurveys.Photo(hunt) : "";
        /// <summary>The farm spots used by the rescue story (the cutscenes read them).</summary>
        public HuntSetup Setup => setup;

        public static HuntSession Active { get; private set; }
        public HuntDefinition Hunt => hunt;
        /// <summary>The animal this hunt is after.</summary>
        public AnimalBrain Target => target;
        /// <summary>Signs at the attack scene (the Investigate step).</summary>
        public System.Collections.Generic.IReadOnlyList<Clue> AttackScene => attackScene;
        public HuntStage Stage { get; private set; }
        public HuntReport Report { get; } = new HuntReport();
        public event Action<HuntStage> StageChanged;

        /// <summary>The hunt after this one in the scene, or null.</summary>
        public HuntDefinition NextHunt { get; private set; }
        /// <summary>The light this hunt is played in (the intro hands over to it at its end).</summary>
        public EnvTimeOfDay.Mode TimeOfDay { get; private set; } = EnvTimeOfDay.Mode.Day;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = null; handedOver = null; }

        void Awake()
        {
            Active = this;
            var from = handedOver;
            handedOver = null;
            Game.Core.Wind.WindSystem.BaseDirectionOverride = float.NaN;   // a daily hunt sets its own
            Game.Core.Wind.WindSystem.WanderScale = 1f;                    // (and the stakeout its own steadiness)
            if (hunts == null || hunts.Length == 0) return;
            int chosen = Choose();
            // a trap and survey hunt (hunt 6) plays its first visit until the trap and the camera are out
            var use = hunts[chosen];
            if (use.partOne && use.hunt && HuntSurveys.IsSurvey(use.hunt) && !HuntSurveys.IsSet(use.hunt))
            {
                surveyHunt = use.hunt;
                use = use.partOne;
            }
            // the others' parts off, then this hunt's on (a part two hunts share, like the medicine box, stays on)
            for (int i = 0; i < hunts.Length; i++)
            {
                if (hunts[i] != use) foreach (var part in hunts[i].parts) if (part) part.SetActive(false);
                if (hunts[i].partOne && hunts[i].partOne != use) foreach (var part in hunts[i].partOne.parts) if (part) part.SetActive(false);
            }
            foreach (var part in use.parts) if (part) part.SetActive(true);
            if (use.trapSet) use.trapSet.SetActive(false);       // shown once set
            if (use.cameraSet) use.cameraSet.SetActive(false);
            setup = use;
            mode = setup.GetComponent<HuntMode>();
            hunt = setup.hunt;
            target = setup.target;
            attackScene = setup.attackScene;
            killSite = setup.killSite;
            NextHunt = null;
            if (!IsDaily)
                for (int i = chosen + 1; i < hunts.Length && !NextHunt; i++)
                    if (!IsDailySetup(hunts[i])) NextHunt = hunts[i].hunt;
            // the hunt's light, from the first frame (the environment reads NextMode when it wakes)
            TimeOfDay = setup.timeOfDay;
            AlarmBirds.Roosting = TimeOfDay == EnvTimeOfDay.Mode.Night;   // no birds to flush in the dark
            EnvTimeOfDay.NextMode = TimeOfDay;
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(TimeOfDay);
            var map = FindFirstObjectByType<TrackingSystem>();
            if (map && setup.mapCentre) map.transform.position = setup.mapCentre.position;
            Game.Weapons.WeaponController.WindDriftAt100m = hunt.windDriftAt100m;
            if (mode) mode.Bind(this, setup);
            if (from != null && from.huntId == hunt.huntId && from.day == Day) resumed = from;
        }

        int Choose()
        {
            var requested = SceneFlow.RequestedHunt;
            if (requested != null)
            {
                int asked = System.Array.FindIndex(hunts, h => h.hunt && h.hunt.huntId == requested);
                SceneFlow.RequestedHunt = null;
                // the daily hunt is laid out for today first; without a plan the story goes on
                if (asked >= 0 && !IsDailySetup(hunts[asked])) return asked;
                if (asked >= 0)
                {
                    var layout = hunts[asked].GetComponent<DailyHuntLayout>();
                    if (layout.Apply(hunts[asked])) { daily = layout; return asked; }
                }
            }
            // the daily hunt is played only when asked for
            var save = SaveGame.Data;
            for (int i = 0; i < hunts.Length; i++)
                if (hunts[i].hunt && !IsDailySetup(hunts[i]) && !save.IsHuntDone(hunts[i].hunt.huntId)) return i;
            for (int i = hunts.Length - 1; i >= 0; i--)
                if (!IsDailySetup(hunts[i])) return i;   // all done: the latest hunt again
            return hunts.Length - 1;
        }

        static bool IsDailySetup(HuntSetup s) => s && s.GetComponent<DailyHuntLayout>();

        /// <summary>The predator of the first story hunt in this scene not won yet ("Fox"), or null when all are won.</summary>
        public string NextStoryPredator()
        {
            if (hunts == null) return null;
            foreach (var h in hunts)
                if (h && h.hunt && !IsDailySetup(h) && !SaveGame.Data.IsHuntDone(h.hunt.huntId)) return h.hunt.predator;
            return null;
        }

        /// <summary>The hunt ended with the predator down.</summary>
        public bool Won => Stage == HuntStage.Result && IsWin(Report.outcome);

        static bool IsWin(HuntOutcome o) => o == HuntOutcome.CleanKill || o == HuntOutcome.Kill || o == HuntOutcome.Held;

        void Start()
        {
            health = target ? target.Health : null;
            weapon = FindFirstObjectByType<WeaponController>();
            tracking = TrackingSystem.Active ? TrackingSystem.Active : FindFirstObjectByType<TrackingSystem>();
            if (tracking) { tracking.ClueDiscovered += OnClue; tracking.SenseUsed += OnSense; }
            if (target) target.StateChanged += OnTargetState;
            if (health) health.Hit += OnTargetHit;
            if (weapon) weapon.Fired += OnFired;
            var interactor = FindFirstObjectByType<ClueInteractor>();
            if (interactor) interactor.ReadOnStep = hunt.readSignsOnStep;
            // the night intro comes first (first launch only); the briefing follows at first light
            var intro = FindFirstObjectByType<IntroCutscene>();
            if (intro && intro.Pending) intro.Finished += () => Enter(HuntStage.Briefing);
            else Enter(HuntStage.Briefing);
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (tracking) { tracking.ClueDiscovered -= OnClue; tracking.SenseUsed -= OnSense; }
            if (target) target.StateChanged -= OnTargetState;
            if (health) health.Hit -= OnTargetHit;
            if (weapon) weapon.Fired -= OnFired;
            if (Stage != HuntStage.Briefing && Stage != HuntStage.Result)
                AnalyticsEvents.Log("hunt_abandon", ("hunt", hunt.huntId), ("stage", Stage), ("seconds", Mathf.RoundToInt(Elapsed)));
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            Game.Core.Settings.QualityTiers.MeasurementAllowed = false;
        }

        float Elapsed => Time.time - startTime;

        /// <summary>The briefing's start button.</summary>
        public void BeginHunt()
        {
            if (Stage != HuntStage.Briefing) return;
            startTime = Time.time - (resumed != null ? resumed.seconds : 0f);
            AnalyticsEvents.Log("hunt_start", ("hunt", hunt.huntId), ("resumed", resumed != null));
            if (resumed != null) { Resume(); return; }
            var first = attackScene != null && attackScene.Length > 0 ? HuntStage.Investigate : HuntStage.Track;
            Enter(mode ? mode.FirstStage(first) : first);
        }

        // ---------- a lost hunt taken up again (M5) ----------

        int Day => IsDaily ? DailyPlan.day : 0;

        /// <summary>This play goes on from where the last one was still good (null: from the start).</summary>
        public HuntCheckpoint Resumed => resumed;

        /// <summary>Remembers this moment: were the hunt lost, it could be taken up from here. Called after each sign read
        /// while the animal knows nothing of the hunter, and by the mission types at theirs.</summary>
        public void Keep()
        {
            if (finished || endAt >= 0f || !tracking || hunt.guided) return;
            var cp = new HuntCheckpoint { huntId = hunt.huntId, day = Day, stage = Stage, seconds = Elapsed, signs = tracking.FoundSigns() };
            cp.position = PlayerPosition;
            cp.yaw = tracking.Player ? tracking.Player.eulerAngles.y : 0f;
            cp.Read(Report);
            if (mode) mode.Keep(cp);
            kept = cp;
        }

        /// <summary>The place this lost hunt can be taken up from, or null: it was won, there is nothing kept, this play was
        /// the extra attempt already, or the daily hunt's day is over.</summary>
        public HuntCheckpoint RetryFrom =>
            Stage == HuntStage.Result && resumed == null && (Report.outcome == HuntOutcome.Escaped || Report.outcome == HuntOutcome.Overrun)
            && kept != null && (kept.day == 0 || kept.day == Daily.Today) ? kept : null;

        /// <summary>The same hunt again, on from the kept place.</summary>
        public void Retry()
        {
            var from = RetryFrom;
            if (from == null) return;
            AnalyticsEvents.Log("hunt_retry", ("hunt", hunt.huntId), ("outcome", Report.outcome), ("stage", from.stage), ("clues", from.cluesFound));
            from.senseRefilled = tracking && tracking.SenseRefilled;
            handedOver = from;
            Reload(hunt.huntId);
        }

        void Resume()
        {
            resumed.Write(Report);
            if (tracking)
            {
                tracking.RestoreFound(resumed.signs);
                if (resumed.senseRefilled) tracking.RefillSense();
            }
            var hunter = FindFirstObjectByType<Game.Player.FirstPersonController>();
            if (hunter) hunter.Teleport(resumed.position, resumed.yaw);
            if (mode) mode.Resume(resumed);
            Enter(resumed.stage);
        }

        // ---------- a mission type's stages (hunts 7 to 10) ----------

        /// <summary>A hunt mode moves the hunt to one of its stages (or back to the usual ones).</summary>
        public void ModeEnter(HuntStage next)
        {
            if (finished || endAt >= 0f) return;
            Enter(next);
        }

        /// <summary>A hunt mode ends the hunt with no kill of its own (the watch post held, or overrun).</summary>
        public void ModeFinish(HuntOutcome outcome)
        {
            if (finished || endAt >= 0f) return;
            Report.outcome = outcome;
            endAt = Time.time + hunt.resultDelay;
        }

        /// <summary>The result screen's "hunt again".</summary>
        public void Restart()
        {
            AnalyticsEvents.Log("hunt_restart", ("hunt", hunt.huntId), ("outcome", Report.outcome));
            Reload(hunt.huntId);
        }

        /// <summary>The result screen's "back to the farm" (the home screen, Phase 2).</summary>
        public void ToFarm()
        {
            AnalyticsEvents.Log("hunt_to_farm", ("hunt", hunt.huntId), ("outcome", Report.outcome));
            if (SceneFlow.CanLoad(SceneFlow.FarmScene)) SceneFlow.ToFarm();
            else Reload(null);   // a test scene without the farm in the build: the region's next hunt
        }

        void Reload(string huntId) => SceneFlow.ToHunt(gameObject.scene.name, huntId);

        void Update()
        {
            if (finished || Stage == HuntStage.Briefing) return;

            // the end waits for the kill camera and a moment to watch the animal fall
            if (endAt >= 0f)
            {
                bool cinematic = weapon && weapon.KillCamera && weapon.KillCamera.IsPlaying;
                if (cinematic || Time.time < endAt) return;
                endAt = -1f;
                bool killed = IsWin(Report.outcome);
                // the hunt goes on: the animal it took is alive (the goat, the lambs, the hen, the calf): save it
                if (killed && hunt.rescueAfterKill && setup && setup.rescueAnimal) Enter(HuntStage.Rescue);
                else Finish();
                return;
            }
            if (Stage == HuntStage.Rescue || Stage == HuntStage.Medicine || Stage == HuntStage.Treat)
            {
                UpdateRescue();
                return;
            }
            if (Stage == HuntStage.SetTrap || Stage == HuntStage.SetCamera)
            {
                UpdateSetting();
                return;
            }
            if (mode && mode.Owns(Stage))
            {
                mode.Tick();
                return;
            }
            // (an animal still away, as hunt 8's jackal until dusk, has not set its health up yet)
            if (!target || !health || !target.gameObject.activeInHierarchy) return;
            if (health.IsWounded && Stage != HuntStage.FollowBlood) Enter(HuntStage.FollowBlood);
            else if (Stage == HuntStage.Track && Vector3.Distance(target.transform.position, PlayerPosition) < hunt.stalkDistance)
                Enter(HuntStage.Stalk);
        }

        Vector3 PlayerPosition => tracking && tracking.Player ? tracking.Player.position
                                : weapon ? weapon.transform.position : transform.position;

        /// <summary>Where the hunter is now.</summary>
        public Vector3 HunterPosition => PlayerPosition;

        /// <summary>The attack shown before this hunt's briefing the first time it is played (hunts 3 to 5).</summary>
        public OpeningKind Opening => setup ? setup.opening : OpeningKind.None;

        // ---------- after the kill: save the animal it took (the tutorial's goat; hunts 2 to 5, owner 2026-12-11) ----------

        void UpdateRescue()
        {
            var task = TaskTarget;
            if (storyPlaying || !task) return;
            Vector3 d = task.position - PlayerPosition;
            if (new Vector2(d.x, d.z).magnitude > hunt.reachDistance) return;
            var story = FindFirstObjectByType<IntroCutscene>();
            var kind = setup.rescueKind;
            switch (Stage)
            {
                case HuntStage.Rescue:
                    AnalyticsEvents.Log("goat_rescued", ("hunt", hunt.huntId), ("seconds", Mathf.RoundToInt(Elapsed)));
                    // the lamb is too weak to move: the farmer says it needs water, and the pond is marked
                    if (kind == RescueKind.Water) { Enter(HuntStage.Medicine); break; }
                    storyPlaying = true;
                    // the calf is led home on its rope and collapses on the way; the others are carried home
                    if (!story) AfterRescue(false);
                    else if (kind == RescueKind.Lead) story.PlayLead(() => AfterRescue(true));
                    else story.PlayRescue(() => AfterRescue(true));
                    break;
                case HuntStage.Medicine:
                    if (kind == RescueKind.Water)
                    {
                        // the farmer fills the bucket at the pond
                        storyPlaying = true;
                        AnalyticsEvents.Log("water_fetched", ("hunt", hunt.huntId), ("seconds", Mathf.RoundToInt(Elapsed)));
                        if (story) story.PlayFetchWater(AfterWater); else AfterWater();
                        break;
                    }
                    task.gameObject.SetActive(false);   // picked up
                    AnalyticsEvents.Log("medicine_taken", ("hunt", hunt.huntId), ("seconds", Mathf.RoundToInt(Elapsed)));
                    Enter(HuntStage.Treat);
                    break;
                case HuntStage.Treat:
                    // the goat's injection on the table, the lamb's water, the calf's vaccine
                    storyPlaying = true;
                    if (!story) AfterTreat();
                    else if (kind == RescueKind.Water) story.PlayGiveWater(AfterTreat);
                    else if (kind == RescueKind.Lead) story.PlayVaccinate(AfterTreat);
                    else story.PlayTreat(AfterTreat);
                    break;
            }
        }

        void AfterRescue(bool played)
        {
            storyPlaying = false;
            // without a cutscene, the animal and the hunter are simply where it ends; a cutscene leaves it where it
            // belongs (the goat on its side on the table, the lamb and the hen by their own kind, the calf where it
            // fell). Owner, 2026-12-14: put back on the table's spot here, the goat stood up in the air over it.
            bool place = !played;
            if (setup.homeSpot && place)
                setup.rescueAnimal.SetPositionAndRotation(setup.homeSpot.position, setup.homeSpot.rotation);
            MoveHunter(setup.returnSpot);
            // the goat and the calf are treated next; the lamb and the hen are home, and that ends the hunt
            if (setup.medicine) Enter(HuntStage.Medicine);
            else Finish();
        }

        void AfterWater()
        {
            storyPlaying = false;
            if (setup.medicine) setup.medicine.gameObject.SetActive(false);   // the bucket goes with him
            MoveHunter(setup.returnSpot);   // at the pond, turned back toward the lamb
            Enter(HuntStage.Treat);
        }

        void AfterTreat()
        {
            storyPlaying = false;
            AnalyticsEvents.Log("goat_treated", ("hunt", hunt.huntId), ("seconds", Mathf.RoundToInt(Elapsed)));
            Finish();
        }

        // ---------- a trap and survey hunt's first visit (hunt 6): set the trap, strap on the camera ----------

        void UpdateSetting()
        {
            var spot = TaskTarget;
            if (storyPlaying || !spot) return;
            Vector3 d = spot.position - PlayerPosition;
            if (new Vector2(d.x, d.z).magnitude > hunt.reachDistance) return;
            var story = FindFirstObjectByType<IntroCutscene>();
            if (Stage == HuntStage.SetTrap)
            {
                AnalyticsEvents.Log("survey_trap", ("hunt", SurveyHunt.huntId), ("seconds", Mathf.RoundToInt(Elapsed)));
                // the farmer carries the trap to her gap and sets it (owner, 2026-12-21); without the story, it is there
                if (story) { storyPlaying = true; story.PlaySetTrap(() => { storyPlaying = false; TrapSet(spot, false); }); }
                else TrapSet(spot, true);
                return;
            }
            // the photo is rendered first: the story ends on it, frozen out of her night walk past the camera
            string photo = SurveyPhoto();
            if (story)
            {
                storyPlaying = true;
                var tex = string.IsNullOrEmpty(photo) ? null : Game.Economy.TrailCam.LoadPhoto(photo);
                story.PlaySetCamera(tex, SurveyHunt.photoCaption, () =>
                {
                    storyPlaying = false;
                    if (tex) Destroy(tex, 2f);   // the screen lets go of it as it fades
                    if (setup.cameraSet) setup.cameraSet.SetActive(true);
                    FinishSurvey(photo);
                });
                return;
            }
            if (setup.cameraSet) setup.cameraSet.SetActive(true);
            if (setup.cameraSound) Game.Core.Audio.AudioService.Play(setup.cameraSound, spot.position);
            FinishSurvey(photo);
        }

        void TrapSet(Transform spot, bool sound)
        {
            if (setup.trapSet) setup.trapSet.SetActive(true);
            if (sound && setup.trapSound) Game.Core.Audio.AudioService.Play(setup.trapSound, spot.position);
            // her line to the camera tree, unless its sign is already read
            Enter(killSite && killSite.Discovered ? HuntStage.SetCamera : HuntStage.Track);
        }

        // The camera's night photo of her: rendered as it is strapped on (what it will see is known). Empty: none.
        string SurveyPhoto()
        {
            var shooter = TrailCamShooter.Active;
            if (!shooter || !setup.cameraSet || !setup.cameraLook) return "";
            return shooter.SurveyPhoto(this, setup.cameraSet.transform.position, setup.cameraLook.position, SurveyHunt.predator,
                                       SurveyHunt.huntId, setup.cameraLook.forward);
        }

        // The camera is on: the wait starts, and the card says when to come back. No stars, no pay: those come with the
        // hunt itself.
        void FinishSurvey(string photo)
        {
            finished = true;
            var r = Report;
            r.outcome = HuntOutcome.Set;
            r.seconds = Elapsed;
            r.cluesTotal = tracking ? tracking.Clues.Count : r.cluesFound;
            HuntSurveys.Set(SurveyHunt, photo, r.seconds);
            AnalyticsEvents.Log("hunt_end", ("hunt", hunt.huntId), ("outcome", r.outcome), ("seconds", Mathf.RoundToInt(r.seconds)),
                                ("clues", r.cluesFound), ("clues_total", r.cluesTotal), ("sense", r.senseUses));
            r.dailyDone.AddRange(Daily.Count(MissionKind.ReadSigns, r.cluesFound));
            SaveGame.Save();
            Enter(HuntStage.Result);
        }

        /// <summary>Puts the hunter at a spot, facing its forward (after a cutscene that moved the farmer).</summary>
        public void MoveHunter(Transform spot)
        {
            if (!spot) return;
            var hunter = FindFirstObjectByType<Game.Player.FirstPersonController>();
            if (hunter) hunter.Teleport(spot.position, spot.eulerAngles.y);
        }

        void Enter(HuntStage next)
        {
            Stage = next;
            if (mode) mode.OnStage(next);
            bool menu = next == HuntStage.Briefing || next == HuntStage.Result;
            Game.Core.Settings.QualityTiers.MeasurementAllowed = !menu;   // Auto measures the phone during real hunting only
            foreach (var b in pauseInMenus) if (b) b.enabled = !menu;
            Time.timeScale = next == HuntStage.Briefing ? 0f : 1f;   // the world waits while the player reads
            if (!menu) AnalyticsEvents.Log("hunt_stage", ("hunt", hunt.huntId), ("stage", next), ("seconds", Mathf.RoundToInt(Elapsed)));
            StageChanged?.Invoke(next);
        }

        // ---------- what the player does ----------

        void OnClue(Clue clue)
        {
            ReadSign(clue);
            if (!disturbed) Keep();
        }

        void ReadSign(Clue clue)
        {
            Report.cluesFound++;
            bool atScene = attackScene != null && attackScene.Contains(clue);
            if (OnWrongTrail(clue)) Report.wrongTrail = true;
            AnalyticsEvents.Log("clue_found", ("hunt", hunt.huntId), ("kind", clue.kind), ("scene", atScene), ("seconds", Mathf.RoundToInt(Elapsed)));
            if (mode && mode.OnClue(clue)) return;
            // a first visit sets the trap once the gap is read, and goes to the camera at the tree's sign
            if (Stage == HuntStage.Investigate && (!atScene || attackScene.All(c => !c || c.Discovered)))
                Enter(IsSurveyPart ? HuntStage.SetTrap : HuntStage.Track);
            if (clue == killSite && (Stage == HuntStage.Investigate || Stage == HuntStage.Track))
                Enter(IsSurveyPart ? HuntStage.SetCamera : HuntStage.Stalk);
        }

        /// <summary>A sign on the old trail beside the fresh one (hunt 6).</summary>
        public bool OnWrongTrail(Clue clue) => clue && setup && setup.wrongTrail && clue.Trail == setup.wrongTrail;

        void OnSense(Clue nearest)
        {
            Report.senseUses++;
            AnalyticsEvents.Log("sense_used", ("hunt", hunt.huntId), ("stage", Stage));
        }

        void OnFired(ShotResult shot)
        {
            if (Stage == HuntStage.Briefing || Stage == HuntStage.Result) return;
            Report.shots++;
            if (shot.hitAnimal) Report.hits++;
            AnalyticsEvents.Log("shot", ("hunt", hunt.huntId), ("hit", shot.hitAnimal), ("zone", shot.hitAnimal ? shot.zone.ToString() : "none"),
                                ("distance", Mathf.RoundToInt(shot.distance)));
        }

        void OnTargetHit(HitOutcome outcome)
        {
            disturbed = true;
            if (!health.IsDead || endAt >= 0f) return;
            Report.outcome = outcome == HitOutcome.CleanKill ? HuntOutcome.CleanKill : HuntOutcome.Kill;
            Report.shotDistance = health.LastHit.distance;
            endAt = Time.time + hunt.resultDelay;
        }

        void OnTargetState(AnimalState state)
        {
            // the Unseen goal: it ran from the hunter before any hit (not LieUp: a bedded animal starts in it, and one
            // that settles after running has already fled)
            if (Report.hits == 0 && (state == AnimalState.Flee || state == AnimalState.Charge)) Report.fled = true;
            if (state == AnimalState.Flee || state == AnimalState.Charge || state == AnimalState.Gone) disturbed = true;
            if (state != AnimalState.Gone || endAt >= 0f || health && health.IsDead) return;
            if (mode && mode.IgnoresTargetEscape) return;
            Report.outcome = HuntOutcome.Escaped;
            endAt = Time.time + hunt.resultDelay * 0.6f;
        }

        void Finish()
        {
            finished = true;
            var r = Report;
            r.seconds = Elapsed;
            r.cluesTotal = tracking ? tracking.Clues.Count : r.cluesFound;
            bool killed = IsWin(r.outcome);
            // a star for each optional goal met (M3); goals count only with the predator down (or the paddock held)
            var facts = new HuntFacts
            {
                killed = killed, cleanKill = r.outcome == HuntOutcome.CleanKill, fled = r.fled, wrongTrail = r.wrongTrail,
                shots = r.shots, hits = r.hits, senseUses = r.senseUses,
                signsRead = r.cluesFound, signsTotal = r.cluesTotal, seconds = r.seconds, shotDistance = r.shotDistance,
                breaches = r.breaches, leaderHit = r.leaderHit, calls = r.calls, goatsHurt = r.goatsHurt,
            };
            r.goalsMet = HuntGoals.Evaluate(hunt.goals, facts);
            r.stars = HuntGoals.Count(r.goalsMet);
            (r.coins, r.materials) = EconomyValues.HuntReward(killed, r.stars);
            r.material = hunt.rewardMaterial;
            r.xp = Progression.HuntXp(killed, r.stars);
            // the daily hunt (M4): its stars are not the story's, and only the day's first win is paid, with the
            // streak's coins and gems on top; once won, playing it again that day pays nothing
            r.daily = IsDaily;
            if (r.daily)
            {
                if (killed)
                {
                    var bonus = DailyHunt.Win(daily.Plan);
                    r.dailyPaid = bonus.paid;
                    r.streakDay = bonus.streakDay;
                    r.streakPercent = bonus.percent;
                    r.dailyGems = bonus.gems;
                    if (bonus.paid) r.coins = DailyHuntRules.WithStreak(r.coins, bonus.percent);
                }
                if (!r.dailyPaid && DailyHuntRules.WonOn(SaveGame.Data.dailyHunt, daily.Plan.day)) { r.coins = 0; r.materials = 0; r.xp = 0; r.dailyGems = 0; }
            }
            // paid and saved before the card shows: closing the app on the result card keeps it all
            r.goalsNew = r.daily ? 0 : SaveGame.Data.AddStars(hunt.huntId, r.goalsMet);
            AnalyticsEvents.Log("hunt_end", ("hunt", hunt.huntId), ("outcome", r.outcome), ("seconds", Mathf.RoundToInt(r.seconds)),
                                ("clues", r.cluesFound), ("clues_total", r.cluesTotal), ("shots", r.shots), ("hits", r.hits),
                                ("sense", r.senseUses), ("distance", Mathf.RoundToInt(r.shotDistance)), ("coins", r.coins), ("stars", r.stars),
                                ("goals", r.goalsMet), ("new_stars", HuntGoals.Count(r.goalsNew)), ("total_stars", SaveGame.Data.TotalStars));
            string source = "hunt_" + hunt.huntId;
            if (killed)
            {
                if (!r.daily) r.firstWin = SaveGame.Data.MarkHuntDone(hunt.huntId);   // the game opens on the next hunt from now on
                SaveGame.Data.farm.lastHuntWonUtc = SaveGame.Now;  // any won hunt ends a raid on the farm, the daily one too; the next comes a day later
            }
            if (r.daily) source = "daily_hunt";
            Wallet.Add(Currency.Coins, r.coins, source, false);
            Wallet.Add(r.material, r.materials, source, false);
            if (r.dailyGems > 0) Wallet.Add(Currency.Gems, r.dailyGems, source, false);
            (r.levelBefore, r.levelAfter) = Progression.AddHunterXp(r.xp, source);
            // the hunter pass (M5): every won hunt counts, a daily hunt once
            if (killed && (!r.daily || r.dailyPaid)) r.passPoints = HunterPass.Add(HunterPass.HuntPoints(r.stars, r.daily), source);
            // the daily missions (M4): a hunt that reaches its end with the predator down and a rescue in it has
            // saved its animal (the rescue steps come before Finish)
            r.dailyDone.AddRange(Daily.Count(MissionKind.ReadSigns, r.cluesFound));
            if (killed)
            {
                r.dailyDone.AddRange(Daily.Count(MissionKind.WinHunts, 1));
                r.dailyDone.AddRange(Daily.Count(MissionKind.EarnStars, r.stars));
                if (r.outcome == HuntOutcome.CleanKill) r.dailyDone.AddRange(Daily.Count(MissionKind.CleanKills, 1));
                if (hunt.rescueAfterKill && setup && setup.rescueAnimal) r.dailyDone.AddRange(Daily.Count(MissionKind.RescueAnimals, 1));
                r.legendClue = LegendClues.AfterWin(hunt.huntId);
            }
            SaveGame.Save();
            Enter(HuntStage.Result);
        }

        /// <summary>The coins and materials of a won hunt can be paid once more (M5). Not after the tutorial's own win:
        /// nothing interrupts a new player's first way home.</summary>
        public bool CanPayAgain => Won && !Report.doubled && Report.coins + Report.materials > 0 && !(hunt.guided && Report.firstWin);

        /// <summary>Pays them once more (the player watched an ad for it). The daily hunt's gems are not part of it.</summary>
        public bool PayAgain()
        {
            if (!CanPayAgain) return false;
            var r = Report;
            r.doubled = true;
            Wallet.Add(Currency.Coins, r.coins, "ad_double_hunt", false);
            Wallet.Add(r.material, r.materials, "ad_double_hunt", false);
            AnalyticsEvents.Log("hunt_doubled", ("hunt", hunt.huntId), ("coins", r.coins), ("materials", r.materials));
            SaveGame.Save();
            return true;
        }

        // ---------- what the HUD shows ----------

        public string ObjectiveTitle => mode && mode.Owns(Stage) ? mode.Title : Stage switch
        {
            HuntStage.Investigate => hunt.investigateTitle,
            HuntStage.Track => hunt.trackTitle,
            HuntStage.Stalk => hunt.stalkTitle,
            HuntStage.FollowBlood => hunt.followBloodTitle,
            HuntStage.Rescue => hunt.rescueTitle,
            HuntStage.Medicine => hunt.medicineTitle,
            HuntStage.Treat => hunt.treatTitle,
            HuntStage.SetTrap => hunt.setTrapTitle,
            HuntStage.SetCamera => hunt.setCameraTitle,
            HuntStage.Result => hunt.title,
            _ => hunt.title,
        };

        public string ObjectiveDetail
        {
            get
            {
                if (mode && mode.Owns(Stage)) return mode.Detail;
                switch (Stage)
                {
                    case HuntStage.Investigate:
                        int seen = attackScene.Count(c => c && c.Discovered);
                        return Fill(hunt.investigateDetail, seen, attackScene.Length);
                    case HuntStage.Track:
                        // the old trail beside the fresh one is not hers to count (hunt 6)
                        int trailTotal = tracking ? tracking.Clues.Count(c => !attackScene.Contains(c) && !OnWrongTrail(c)) : 0;
                        int trailFound = tracking ? tracking.Clues.Count(c => c.Discovered && !attackScene.Contains(c) && !OnWrongTrail(c)) : 0;
                        return Fill(hunt.trackDetail, trailFound, trailTotal);
                    case HuntStage.Stalk: return hunt.stalkDetail;
                    case HuntStage.FollowBlood: return hunt.followBloodDetail;
                    case HuntStage.Rescue: return hunt.rescueDetail;
                    case HuntStage.Medicine: return hunt.medicineDetail;
                    case HuntStage.Treat: return hunt.treatDetail;
                    case HuntStage.SetTrap: return hunt.setTrapDetail;
                    case HuntStage.SetCamera: return hunt.setCameraDetail;
                    default: return "";
                }
            }
        }

        static string Fill(string s, int found, int total) => s.Replace("{found}", found.ToString()).Replace("{total}", total.ToString());

        public string ResultTitle => Report.outcome switch
        {
            HuntOutcome.CleanKill => hunt.cleanKillTitle,
            HuntOutcome.Kill => hunt.killTitle,
            HuntOutcome.Set => hunt.setResultTitle,
            HuntOutcome.Held => hunt.heldTitle,
            HuntOutcome.Overrun => hunt.overrunTitle,
            _ => hunt.escapedTitle,
        };

        public string ResultText => Report.outcome switch
        {
            HuntOutcome.CleanKill => hunt.cleanKillText,
            HuntOutcome.Kill => hunt.killText,
            HuntOutcome.Set => string.Format(hunt.setResultText, Mathf.RoundToInt(HuntSurveys.WaitHours(SurveyHunt))),
            HuntOutcome.Held => hunt.heldText,
            HuntOutcome.Overrun => hunt.overrunText,
            _ => hunt.escapedText,
        };
    }
}
