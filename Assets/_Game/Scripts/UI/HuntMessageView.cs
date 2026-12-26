using Game.Animals;
using Game.Core.Combat;
using Game.Player;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Short messages for what just happened in the hunt (clean kill, wounded, missed, attacked, escaped), on a dark tag as
    /// wide as the words, and a red edge round the screen when an animal hits the hunter.
    /// </summary>
    public sealed class HuntMessageView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text label;
        [Tooltip("The tag behind the words; it is fitted to them.")]
        [SerializeField] RectTransform backing;
        [SerializeField] float maxWidth = 1240f;
        [SerializeField] Graphic damageFlash;
        [SerializeField] float showSeconds = 4f;

        WeaponController weapon;
        FirstPersonController hunter;
        float hideAt, flash;

        /// <summary>A message is on screen (the coach's tips wait for it: they share the top of the screen).</summary>
        public bool IsShowing => Time.time < hideAt;

        void OnEnable()
        {
            AnimalHealth.AnyHit += OnAnimalHit;
            AnimalBrain.AnyStateChanged += OnAnimalState;
            Game.Hunt.HuntDog.Answered += OnDog;
            Game.Hunt.HuntTools.Used += OnTool;
        }

        void OnDisable()
        {
            AnimalHealth.AnyHit -= OnAnimalHit;
            AnimalBrain.AnyStateChanged -= OnAnimalState;
            Game.Hunt.HuntDog.Answered -= OnDog;
            Game.Hunt.HuntTools.Used -= OnTool;
            if (weapon) weapon.Fired -= OnFired;
            if (weapon) weapon.Empty -= OnEmpty;
            if (hunter) hunter.Attacked -= OnAttacked;
        }

        void Update()
        {
            if (!weapon && (weapon = FindFirstObjectByType<WeaponController>())) { weapon.Fired += OnFired; weapon.Empty += OnEmpty; }
            if (!hunter && (hunter = FindFirstObjectByType<FirstPersonController>())) hunter.Attacked += OnAttacked;
            group.alpha = Mathf.Clamp01((hideAt - Time.time) / 0.5f);
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.2f);
            var c = damageFlash.color;
            damageFlash.color = new Color(c.r, c.g, c.b, flash * 0.85f);
            bool flashing = flash > 0.001f;   // a full-screen layer: not drawn at all while clear
            if (damageFlash.enabled != flashing) damageFlash.enabled = flashing;
        }

        void Show(string text)
        {
            label.text = text;
            Fit(backing, label, maxWidth, 96f);
            hideAt = Time.time + showSeconds;
        }

        /// <summary>A tag as wide as its words, up to a limit (from there the words shrink).</summary>
        internal static void Fit(RectTransform tag, TMP_Text words, float maxWidth, float room)
        {
            float w = words.GetPreferredValues(words.text, 10000f, 0f).x;   // at the largest size it may have
            tag.sizeDelta = new Vector2(Mathf.Min(maxWidth, Mathf.Ceil(w) + room), tag.sizeDelta.y);
        }

        void OnFired(ShotResult r)
        {
            if (!r.hitAnimal) Show(r.hitSomething ? UiStrings.MsgMissedGround.Format(M(r.distance)) : UiStrings.MsgMissed.Text);
        }

        static string M(float metres) => metres.ToString("0", System.Globalization.CultureInfo.CurrentCulture);

        // the dog's answer when sent for a sign (M4)
        void OnDog(Game.Hunt.HuntDog.Outcome o, string name) => Show(o switch
        {
            Game.Hunt.HuntDog.Outcome.Pointing => UiStrings.DogPointing.Format(name),
            Game.Hunt.HuntDog.Outcome.Found => UiStrings.DogFound.Format(name),
            Game.Hunt.HuntDog.Outcome.NothingNear => UiStrings.DogNothing.Format(name),
            Game.Hunt.HuntDog.Outcome.PredatorNear => UiStrings.DogPredatorNear.Format(name),
            _ => UiStrings.DogQuiet.Format(name),
        });

        // the workshop's tools (M4)
        void OnTool(Game.Hunt.HuntTools.Tool t, bool answered) => Show(t == Game.Hunt.HuntTools.Tool.WindChecker
            ? UiStrings.WindChecked.Text : answered ? UiStrings.CallAnswered.Text : UiStrings.CallNothing.Text);

        void OnEmpty() => Show(UiStrings.MsgEmpty.Text);

        // the animal's own name, for the middle of a sentence ("the golden jackal"; it was always "the wolf" until
        // 2026-12-22, whatever ran or was hit)
        static string Name(AnimalBrain animal)
        {
            string n = animal && animal.Settings ? animal.Settings.displayName : null;
            return string.IsNullOrWhiteSpace(n) ? UiStrings.MsgAnimal.Text : n.Trim().ToLowerInvariant();
        }

        static string Name(Component animal) => Name(animal ? animal.GetComponent<AnimalBrain>() : null);

        void OnAnimalHit(AnimalHealth animal, HitInfo hit, HitOutcome outcome)
        {
            string name = Name(animal);
            switch (outcome)
            {
                case HitOutcome.CleanKill: Show(UiStrings.MsgCleanKill.Format(M(hit.distance))); break;
                case HitOutcome.Kill: Show(UiStrings.MsgKill.Format(name, UiStrings.Zone(hit.zone), M(hit.distance))); break;
                case HitOutcome.Wounded: Show(UiStrings.MsgWounded.Format(name)); break;
                case HitOutcome.WoundedLeg: Show(UiStrings.MsgWoundedLeg.Format(name)); break;
            }
        }

        void OnAnimalState(AnimalBrain animal, AnimalState state)
        {
            string name = Name(animal);
            if (state == AnimalState.Charge) Show(UiStrings.MsgCharging.Format(name));
            else if (state == AnimalState.Gone) Show((animal.Recovered ? UiStrings.MsgRecovered : UiStrings.MsgRanOff).Format(name));
        }

        void OnAttacked(Vector3 from)
        {
            flash = 1f;
            // the nearest predator knocked the hunter down (the hunt's own animal, or a pack dog)
            AnimalBrain by = null;
            float best = float.MaxValue;
            foreach (var a in AnimalBrain.All)
            {
                if (!a || !a.isActiveAndEnabled) continue;
                float d = (a.transform.position - from).sqrMagnitude;
                if (d < best) { best = d; by = a; }
            }
            Show(UiStrings.MsgKnockedDown.Format(Name(by)));
        }
    }
}
