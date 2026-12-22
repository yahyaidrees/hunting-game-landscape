using Game.Animals;
using Game.Core.Combat;
using Game.Player;
using Game.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Short messages for what just happened in the hunt (clean kill, wounded, missed, attacked, escaped) and a red
    /// flash when an animal hits the hunter. The full result screen comes with the hunt flow.
    /// </summary>
    public sealed class HuntMessageView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] Text label;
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
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.5f);
            var c = damageFlash.color;
            damageFlash.color = new Color(c.r, c.g, c.b, flash * 0.45f);
            bool flashing = flash > 0.001f;   // a full-screen layer: not drawn at all while clear
            if (damageFlash.enabled != flashing) damageFlash.enabled = flashing;
        }

        void Show(string text)
        {
            label.text = text;
            hideAt = Time.time + showSeconds;
        }

        void OnFired(ShotResult r)
        {
            if (!r.hitAnimal) Show(r.hitSomething ? $"Missed. The shot hit the ground at {r.distance:0} m." : "Missed.");
        }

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

        void OnEmpty() => Show("Empty. Reload.");

        // the animal's own name, for the middle of a sentence ("the golden jackal"; it was always "the wolf" until
        // 2026-12-22, whatever ran or was hit)
        static string Name(AnimalBrain animal)
        {
            string n = animal && animal.Settings ? animal.Settings.displayName : null;
            return string.IsNullOrWhiteSpace(n) ? "animal" : n.Trim().ToLowerInvariant();
        }

        static string Name(Component animal) => Name(animal ? animal.GetComponent<AnimalBrain>() : null);

        void OnAnimalHit(AnimalHealth animal, HitInfo hit, HitOutcome outcome)
        {
            string name = Name(animal);
            switch (outcome)
            {
                case HitOutcome.CleanKill: Show($"Clean kill: a heart and lung shot at {hit.distance:0} m. The farm is safe tonight."); break;
                case HitOutcome.Kill: Show($"The {name} is down ({hit.zone.ToString().ToLowerInvariant()} hit, {hit.distance:0} m)."); break;
                case HitOutcome.Wounded: Show($"Hit, but not a vital shot. The {name} is wounded: follow the blood trail."); break;
                case HitOutcome.WoundedLeg: Show($"Leg hit. The {name} is limping away: follow the blood trail."); break;
            }
        }

        void OnAnimalState(AnimalBrain animal, AnimalState state)
        {
            string name = Name(animal);
            if (state == AnimalState.Charge) Show($"The wounded {name} is charging!");
            else if (state == AnimalState.Gone) Show(animal.Recovered ? $"The {name} recovered from its wound and escaped." : $"The {name} ran off.");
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
            Show($"The {Name(by)} knocked you down. It is running again.");
        }
    }
}
