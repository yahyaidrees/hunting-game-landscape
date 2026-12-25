using System.Collections.Generic;
using Game.Animals;
using Game.Tracking;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Hunt
{
    /// <summary>
    /// The daily hunt laid out in the region scene (M4): one trail, a resting predator of each species (all off), and
    /// a hidden sign of each kind to copy. When the daily hunt is chosen, the HuntSession asks it to lay out today's
    /// plan before anything wakes: the trail along the day's route with gentle bends, two signs at the pen, the trail's
    /// signs, the bed close to the end, and the day's predator lying up at the end, side-on to the trail.
    /// </summary>
    public sealed class DailyHuntLayout : MonoBehaviour
    {
        [SerializeField] Trail trail;
        [Tooltip("One per species, in the config's order; each starts off.")]
        [SerializeField] AnimalBrain[] predators;
        [Tooltip("Each species' prints, in the config's order.")]
        [SerializeField] SpeciesTrackDefinition[] tracks;
        [Header("Signs to copy (off)")]
        [SerializeField] Clue footprint;
        [SerializeField] Clue scat;
        [SerializeField] Clue claws;
        [SerializeField] Clue bed;
        [Tooltip("Fur caught on a twig or wire, one per species.")]
        [SerializeField] Clue[] fur;

        [Header("Shape")]
        [Tooltip("How far the trail strays from the route's straight legs (m).")]
        [SerializeField] float bend = 3.5f;
        [Tooltip("The bed is this far before the end of the trail (m).")]
        [SerializeField] float bedBeforeEnd = 14f;
        [Tooltip("The last trail sign is at least this far before the bed (m).")]
        [SerializeField] float signGapBeforeBed = 12f;

        public DailyHuntPlan Plan { get; private set; }
        public bool Laid { get; private set; }

        /// <summary>Lays out today's hunt and fills the setup; false when there is no plan (the session plays a story hunt).</summary>
        public bool Apply(HuntSetup setup)
        {
            if (!DailyHunt.Today(out var plan)) return false;
            var c = DailyHunt.Config;
            var sp = c.species[plan.species];
            var pen = c.pens[plan.pen];
            var route = pen.routes[plan.route];
            if (!trail || plan.species >= predators.Length || !predators[plan.species] || route.points.Length < 2) return false;
            Plan = plan;
            var rng = new DailyHuntRules.Rng(plan.seed);
            string Words(string[] lines) => DailyHunt.Fill(DailyHuntRules.Pick(lines, rng.NextULong()), plan);

            // the trail: the route with bends, on the navigation mesh
            var points = Bend(route.points, rng);
            trail.species = plan.species < tracks.Length ? tracks[plan.species] : trail.species;
            trail.ageHours = plan.trailAgeHours;
            trail.points.Clear();
            trail.points.AddRange(points);
            float length = 0f;
            for (int i = 1; i < points.Count; i++) length += Vector3.Distance(points[i - 1], points[i]);

            // at the pen: where it tried to get in, and its prints going away
            var fenceTemplate = sp.fenceKind == ClueKind.FurOrTwig && plan.species < fur.Length ? fur[plan.species] : claws;
            var atFence = Place(fenceTemplate, "Daily_0a_Fence", sp.fenceKind, Ground(pen.fence), Words(sp.fenceSigns), rng);
            var leaving = Place(footprint, "Daily_0b_Leaving", ClueKind.Footprint, At(points, Mathf.Min(5f, length * 0.08f)), Words(sp.leavingPrints), rng);

            // along the way, evenly spread from a quarter of the trail to well short of the bed (the bed is its own find)
            float bedAt = Mathf.Max(length * 0.85f, length - bedBeforeEnd);
            float first = length * 0.25f, last = Mathf.Max(first, Mathf.Min(length * 0.8f, bedAt - signGapBeforeBed));
            int n = plan.trailSigns.Length;
            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Lerp(first, last, n == 1 ? 0.5f : i / (float)(n - 1));
                var kind = plan.trailSigns[i];
                var (template, lines) = kind switch
                {
                    ClueKind.Scat => (scat, sp.scats),
                    ClueKind.FurOrTwig => (plan.species < fur.Length ? fur[plan.species] : footprint, sp.furs),
                    _ => (footprint, sp.trailPrints),
                };
                Place(template, $"Daily_{i + 1}_{kind}", kind, At(points, d), Words(lines), rng);
            }
            var bedClue = Place(bed, "Daily_Bed", ClueKind.Bed, At(points, bedAt), Words(sp.beds), rng);

            // the predator lying up at the end, side-on to the hunter coming up the trail
            var animal = predators[plan.species];
            foreach (var p in predators) if (p && p != animal) p.gameObject.SetActive(false);
            Vector3 end = points[points.Count - 1];
            Vector3 approach = end - points[points.Count - 2]; approach.y = 0f;
            if (approach.sqrMagnitude < 0.01f) approach = Vector3.forward;
            if (NavMesh.SamplePosition(end, out var hit, 2f, NavMesh.AllAreas)) end = hit.position;
            animal.transform.SetPositionAndRotation(end, Quaternion.LookRotation(Vector3.Cross(Vector3.up, approach.normalized)));
            animal.StartBedded();

            setup.hunt = DailyHunt.MakeHunt(plan);
            setup.target = animal;
            setup.attackScene = new[] { atFence, leaving };
            setup.killSite = bedClue;
            setup.parts = new[] { trail.gameObject, animal.gameObject };
            setup.timeOfDay = plan.dawn ? EnvTimeOfDay.Mode.Dawn : EnvTimeOfDay.Mode.Day;
            if (setup.mapCentre)
            {
                Vector3 min = points[0], max = points[0];
                foreach (var p in points) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
                setup.mapCentre.position = (min + max) * 0.5f;
            }
            Game.Core.Wind.WindSystem.BaseDirectionOverride = plan.windDegrees;
            Laid = true;
            return true;
        }

        // Every 10 m along the route a point moved sideways by up to `bend` metres (smooth noise), kept only where the
        // way to it stays on the navigation mesh: the animal wandered, but never through a wall.
        List<Vector3> Bend(Vector3[] route, DailyHuntRules.Rng rng)
        {
            var result = new List<Vector3> { route[0] };
            float phase = rng.Range(0f, 100f);
            float walked = 0f;
            for (int i = 1; i < route.Length; i++)
            {
                Vector3 a = route[i - 1], b = route[i];
                Vector3 leg = b - a; leg.y = 0f;
                float legLength = leg.magnitude;
                if (legLength < 0.01f) continue;
                Vector3 side = Vector3.Cross(Vector3.up, leg / legLength);
                int steps = Mathf.Max(1, Mathf.CeilToInt(legLength / 10f));
                for (int k = 1; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    bool last = i == route.Length - 1 && k == steps;
                    if (!last)
                    {
                        float offset = (Mathf.PerlinNoise(phase + (walked + legLength * t) * 0.05f, 0.5f) * 2f - 1f) * bend;
                        Vector3 moved = p + side * offset;
                        if (NavMesh.SamplePosition(moved, out var h, 1.5f, NavMesh.AllAreas) &&
                            !NavMesh.Raycast(result[result.Count - 1], h.position, out _, NavMesh.AllAreas))
                            p = h.position;
                    }
                    result.Add(p);
                }
                walked += legLength;
            }
            return result;
        }

        static Vector3 At(List<Vector3> points, float distance)
        {
            for (int i = 1; i < points.Count; i++)
            {
                float leg = Vector3.Distance(points[i - 1], points[i]);
                if (distance <= leg) return Ground(Vector3.Lerp(points[i - 1], points[i], leg > 0f ? distance / leg : 0f));
                distance -= leg;
            }
            return Ground(points[points.Count - 1]);
        }

        // the lowest solid hit under the point: the ground, not a trunk or a rock's top
        static Vector3 Ground(Vector3 p) => Ground(p, out _);

        static Vector3 Ground(Vector3 p, out Vector3 up)
        {
            up = Vector3.up;
            var found = Physics.RaycastAll(p + Vector3.up * 40f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
            if (found.Length == 0) return p;
            var lowest = found[0];
            foreach (var h in found) if (h.point.y < lowest.point.y) lowest = h;
            if (lowest.normal.y > 0.6f) up = lowest.normal;
            return lowest.point;
        }

        Clue Place(Clue template, string name, ClueKind kind, Vector3 at, string words, DailyHuntRules.Rng rng)
        {
            var clue = Instantiate(template, trail.transform);
            clue.name = name;
            clue.kind = kind;
            clue.hintOverride = words;
            Ground(at, out var up);   // the sign lies along the slope
            clue.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, rng.Range(0f, 360f), 0f));
            clue.gameObject.SetActive(true);
            return clue;
        }
    }
}
