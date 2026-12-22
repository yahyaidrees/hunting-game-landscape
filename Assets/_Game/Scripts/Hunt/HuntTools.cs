using System;
using Game.Animals;
using Game.Core.Audio;
using Game.Core.Wind;
using Game.Economy;
using Game.Tracking;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Hunt
{
    /// <summary>
    /// The workshop's tools on a hunt (Phase 2 plan, M4; owner, 2026-12-16):
    /// - **Predator call** (daily hunts): a hurt rabbit's cry. A calm fox or jackal within range comes out toward
    ///   it, stops short in the open and looks, then goes back. Called too often it stops answering
    ///   (<see cref="AnimalBrain.HearCall"/>).
    /// - **Wind checker** (any hunt): a puff of powder drifts off downwind, and for a while a faint cone on the ground
    ///   shows where the hunter's scent carries and how far: the predator's own smell range and cone, so a predator
    ///   inside it will smell him.
    /// </summary>
    public sealed class HuntTools : MonoBehaviour
    {
        public enum Tool { Call, WindChecker }

        [Header("Predator call")]
        [SerializeField] SoundCue callCue;

        [Header("Wind checker")]
        [SerializeField] SoundCue puffCue;
        [Tooltip("Powder drifting off downwind (optional).")]
        [SerializeField] ParticleSystem puff;
        [Tooltip("The scent cone on the ground: a decal whose texture is a fan from the bottom middle to the top corners.")]
        [SerializeField] DecalProjector scentCone;
        [SerializeField] float coneSeconds = 20f;
        [Tooltip("Faded in and out over this many seconds.")]
        [SerializeField] float coneFade = 1.2f;
        [Tooltip("Used when there is no predator to take the smell from.")]
        [SerializeField] float defaultSmellRange = 40f;
        [SerializeField] float defaultHalfAngle = 25f;

        public static HuntTools Active { get; private set; }
        /// <summary>A tool was used; for the call, whether anything answered (the message line says so).</summary>
        public static event Action<Tool, bool> Used;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = null; Used = null; }

        HuntSession session;
        float coneUntil = -1f, coneStart;
        float coneOpacity;

        public int Calls => Workshop.Stock(WorkshopConfig.PredatorCall);
        public int Puffs => Workshop.Stock(WorkshopConfig.WindChecker);

        bool Out => session && (session.Stage == HuntStage.Investigate || session.Stage == HuntStage.Track
                                || session.Stage == HuntStage.Stalk || session.Stage == HuntStage.FollowBlood
                                || session.Stage == HuntStage.Hide || session.Stage == HuntStage.Wait
                                || session.Stage == HuntStage.Call || session.Stage == HuntStage.Herd);

        /// <summary>The call is for the daily hunt's prowler and hunt 9's call stage, until it is shot.</summary>
        public bool CallShown => Out && (session.IsDaily || session.Stage == HuntStage.Call) && session.Stage != HuntStage.FollowBlood && Calls > 0;
        public bool PuffShown => Out && Puffs > 0;
        public bool ConeShowing => Time.time < coneUntil;
        public float ConeFraction => ConeShowing ? (coneUntil - Time.time) / coneSeconds : 0f;

        void OnEnable() => Active = this;
        void OnDisable() { if (Active == this) Active = null; }

        void Start()
        {
            session = HuntSession.Active;
            if (scentCone) { coneOpacity = scentCone.fadeFactor; scentCone.fadeFactor = 0f; scentCone.enabled = false; }
        }

        Transform Hunter
        {
            get
            {
                var t = TrackingSystem.Active;
                return t ? t.Player : null;
            }
        }

        /// <summary>Blows the call. True when a predator answered.</summary>
        public bool Call()
        {
            var hunter = Hunter;
            if (!CallShown || !hunter || !Workshop.Use(WorkshopConfig.PredatorCall, Where)) return false;
            if (callCue) AudioService.Play(callCue, hunter.position + Vector3.up * 1.5f);
            bool answered = false;
            foreach (var b in AnimalBrain.All.ToArray())
                if (b && b.HearCall(hunter.position)) answered = true;
            if (session)
            {
                session.Report.calls++;   // the FewCalls goal (hunt 9)
                if (session.Mode && session.Mode.OnCall(hunter.position)) answered = true;
            }
            Game.Core.Analytics.AnalyticsEvents.Log("predator_call", ("hunt", HuntId), ("answered", answered), ("left", Calls));
            Used?.Invoke(Tool.Call, answered);
            return answered;
        }

        /// <summary>Squeezes the wind checker: a puff, and the scent cone for a while.</summary>
        public bool Puff()
        {
            var hunter = Hunter;
            if (!PuffShown || !hunter || ConeShowing || !Workshop.Use(WorkshopConfig.WindChecker, Where)) return false;
            if (puffCue) AudioService.Play(puffCue, hunter.position + Vector3.up * 1.2f);
            if (puff)
            {
                puff.transform.position = hunter.position + Vector3.up * 1.1f + hunter.forward * 0.5f;
                var wind = WindSystem.Active;
                var vel = puff.velocityOverLifetime;
                Vector3 drift = wind ? wind.Direction * Mathf.Lerp(0.8f, 2.5f, wind.Strength) : Vector3.zero;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = drift.x; vel.y = 0.15f; vel.z = drift.z;
                puff.Play(true);
            }
            coneStart = Time.time;
            coneUntil = Time.time + coneSeconds;
            if (scentCone) scentCone.enabled = true;
            Game.Core.Analytics.AnalyticsEvents.Log("wind_checker", ("hunt", HuntId), ("left", Puffs));
            Used?.Invoke(Tool.WindChecker, true);
            return true;
        }

        string Where => HuntId;
        string HuntId => session && session.Hunt ? session.Hunt.huntId : "";

        void LateUpdate()
        {
            if (!scentCone || !scentCone.enabled) return;
            var hunter = Hunter;
            var wind = WindSystem.Active;
            if (!hunter || !wind || Time.time > coneUntil) { scentCone.enabled = false; return; }

            // the predator's own nose: how far and how wide the scent is smelt (AnimalSenses.SmellGain)
            float range = defaultSmellRange, half = defaultHalfAngle;
            var target = session ? session.Target : null;
            if (target && target.Settings)
            {
                range = target.Settings.smellRange;
                half = target.Settings.scentHalfAngle;
            }
            range *= Mathf.Lerp(0.5f, 1.2f, wind.Strength);

            Vector3 dir = wind.Direction; dir.y = 0f; dir.Normalize();
            float width = 2f * range * Mathf.Tan(half * Mathf.Deg2Rad);
            Vector3 feet = hunter.position;
            scentCone.size = new Vector3(width, range, 8f);
            scentCone.pivot = Vector3.zero;
            scentCone.transform.SetPositionAndRotation(feet + dir * (range * 0.5f) + Vector3.up * 3f,
                                                       Quaternion.LookRotation(Vector3.down, dir));
            float t = Time.time;
            float fade = Mathf.Min(Mathf.Clamp01((t - coneStart) / coneFade), Mathf.Clamp01((coneUntil - t) / coneFade));
            scentCone.fadeFactor = coneOpacity * fade;
        }
    }
}
