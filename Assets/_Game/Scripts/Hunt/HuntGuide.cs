using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// What the player should go to next in a guided hunt (the tutorial): the first unread sign at the attack scene,
    /// then the next unread sign along the trail, then the animal while stalking or following its blood. The current
    /// sign glows. A HUD marker (GuideMarkerView) shows the target. Quiet in unguided hunts and in menus.
    /// </summary>
    public sealed class HuntGuide : MonoBehaviour
    {
        [SerializeField] HuntSession session;
        [Tooltip("Height of the marker above an animal's feet (its chest).")]
        [SerializeField] float animalMarkerHeight = 0.6f;

        public static HuntGuide Active { get; private set; }

        /// <summary>True when there is something to point at.</summary>
        public bool HasTarget { get; private set; }
        public Vector3 TargetPosition { get; private set; }
        /// <summary>The target is the animal (not a sign).</summary>
        public bool TargetIsAnimal { get; private set; }
        /// <summary>What the marker names: "Sign", "Wolf", "Goat", "Medicine".</summary>
        public string TargetLabel { get; private set; } = "Sign";

        TrackingSystem tracking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        void Awake()
        {
            if (!session) session = GetComponent<HuntSession>();
            Active = this;
        }

        void OnDestroy() { if (Active == this) Active = null; }

        void Update()
        {
            HasTarget = false;
            if (!session || !session.Hunt) return;
            if (!tracking) tracking = TrackingSystem.Active ? TrackingSystem.Active : FindFirstObjectByType<TrackingSystem>();
            // after the kill every hunt points the way: to the animal, the water or the medicine, and back (owner,
            // 2026-12-11: "a pointer shows where is water")
            // a trap and survey hunt's first visit (hunt 6) points at where the trap and the camera go
            var stage = session.Stage;
            var mode = session.Mode;
            if (mode && mode.Owns(stage))
            {
                var t = mode.TaskTarget;
                if (t && t.gameObject.activeInHierarchy)
                {
                    HasTarget = true;
                    TargetIsAnimal = mode.TaskIsAnimal;
                    TargetLabel = mode.TaskLabel;
                    TargetPosition = t.position + Vector3.up * (TargetIsAnimal ? animalMarkerHeight : 0.4f);
                }
                return;
            }
            if (stage == HuntStage.Rescue || stage == HuntStage.Medicine || stage == HuntStage.Treat
                || stage == HuntStage.SetTrap || stage == HuntStage.SetCamera)
            {
                var task = session.TaskTarget;
                if (task && task.gameObject.activeInHierarchy)
                {
                    HasTarget = true;
                    TargetIsAnimal = false;
                    var h = session.Hunt;
                    TargetLabel = stage switch
                    {
                        HuntStage.Medicine => h.medicineLabel,
                        HuntStage.SetTrap => h.trapLabel,
                        HuntStage.SetCamera => h.cameraLabel,
                        _ => h.rescueLabel,
                    };
                    TargetPosition = task.position + Vector3.up * 0.4f;
                }
                return;
            }
            if (!session.Hunt.guided)
            {
                // an unguided hunt may point at its first sign, until any sign is read; then the player is on their own
                if (session.Hunt.pointFirstSign && session.Stage == HuntStage.Investigate && !AnyRead())
                    PointAt(FirstUnread(session.AttackScene));
                return;
            }

            switch (session.Stage)
            {
                case HuntStage.Investigate:
                    PointAt(FirstUnread(session.AttackScene));
                    break;
                case HuntStage.Track:
                    PointAt(tracking ? NextOnTrail() : null);
                    break;
                case HuntStage.Stalk:
                case HuntStage.FollowBlood:
                    var animal = session.Target;
                    if (animal && animal.gameObject.activeInHierarchy && !(animal.Health && animal.Health.IsDead))
                    {
                        HasTarget = true;
                        TargetIsAnimal = true;
                        // the animal's own name (it said "Wolf" for every animal until 2026-12-22)
                        string named = animal.Settings ? animal.Settings.displayName : null;
                        TargetLabel = string.IsNullOrWhiteSpace(named) ? (session.Hunt ? session.Hunt.predator : "") : named;
                        TargetPosition = animal.transform.position + Vector3.up * animalMarkerHeight;
                    }
                    break;
            }
        }

        void PointAt(Clue clue)
        {
            if (!clue) return;
            HasTarget = true;
            TargetIsAnimal = false;
            TargetLabel = "Sign";
            TargetPosition = clue.Position;
            clue.Highlight(0.25f);   // renewed every frame: the current sign keeps its strong glow
        }

        bool AnyRead()
        {
            if (tracking) foreach (var c in tracking.Clues) if (c && c.Discovered) return true;
            return false;
        }

        static Clue FirstUnread(System.Collections.Generic.IReadOnlyList<Clue> list)
        {
            if (list == null) return null;
            foreach (var c in list) if (c && !c.Discovered) return c;
            return null;
        }

        // the unread sign nearest the start of its trail, leaving out the attack scene's
        Clue NextOnTrail()
        {
            Clue best = null;
            var attack = session.AttackScene;
            foreach (var c in tracking.Clues)
            {
                if (!c || c.Discovered) continue;
                bool atScene = false;
                if (attack != null) foreach (var a in attack) if (a == c) { atScene = true; break; }
                if (atScene) continue;
                if (!best || c.PathDistance < best.PathDistance) best = c;
            }
            return best;
        }
    }
}
