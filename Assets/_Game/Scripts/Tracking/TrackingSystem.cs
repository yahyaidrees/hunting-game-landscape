using System;
using System.Collections.Generic;
using Game.Core.Analytics;
using Game.Core.Surfaces;
using UnityEngine;

namespace Game.Tracking
{
    /// <summary>
    /// Runs tracking in a hunt scene: builds every trail's footprints at start, keeps the list of clues, makes nearby
    /// clues glow (the stage 1 assist), runs Hunter Sense and counts what the hunter has found. Also keeps every print
    /// on the ground readable: the trail's prints and the live ones animals leave as they move.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class TrackingSystem : MonoBehaviour
    {
        [SerializeField] TrackingSettings settings;
        [SerializeField] ClueCatalog catalog;
        [Tooltip("The hunter. Found automatically when empty.")]
        [SerializeField] Transform player;

        readonly List<Trail> trails = new List<Trail>();
        readonly List<Clue> clues = new List<Clue>();
        FootprintPool pool, livePool;
        readonly RaycastHit[] hits = new RaycastHit[16];
        float senseReadyAt, senseWait;
        // Hunter Sense's glowing marks along the trail ahead (a fixed set, reused)
        UnityEngine.Rendering.Universal.DecalProjector[] senseMarks;
        float senseShownAt = -99f;
        int senseMarksUsed;

        public static TrackingSystem Active { get; private set; }
        public TrackingSettings Settings => settings;
        public ClueCatalog Catalog => catalog;
        public Transform Player => player;
        public IReadOnlyList<Trail> Trails => trails;
        public IReadOnlyList<Clue> Clues => clues;
        public FootprintPool Pool => pool;
        public int CluesFound { get; private set; }
        public float SenseCooldownRemaining => Mathf.Max(0f, senseReadyAt - Time.time);
        public float SenseCooldownFraction => senseWait > 0f ? Mathf.Clamp01(SenseCooldownRemaining / senseWait) : 0f;
        /// <summary>Hunter Sense has no long wait for the rest of this hunt.</summary>
        public bool SenseRefilled { get; private set; }

        public event Action<Clue> ClueDiscovered;
        /// <summary>Raised when Hunter Sense is used: the clue it found, or null if none was in range.</summary>
        public event Action<Clue> SenseUsed;
        /// <summary>Raised when the hunter reads a print (any print, not only clue prints).</summary>
        public event Action<Footprint> PrintRead;
        public int PrintsRead { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        void OnEnable() => Active = this;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        void Start()
        {
            if (!player)
            {
                var controller = FindFirstObjectByType<Game.Player.FirstPersonController>();
                if (controller) player = controller.transform;
            }
            pool = new GameObject("FootprintPool").AddComponent<FootprintPool>();
            pool.transform.SetParent(transform, false);
            pool.Init(settings.footprintPoolSize, settings.footprintDrawDistance);
            livePool = new GameObject("LivePrintPool").AddComponent<FootprintPool>();
            livePool.transform.SetParent(transform, false);
            livePool.Init(Mathf.Max(16, settings.livePrintPoolSize), settings.footprintDrawDistance);

            trails.Clear();
            trails.AddRange(FindObjectsByType<Trail>(FindObjectsSortMode.None));
            clues.Clear();
            foreach (var t in trails)
            {
                t.Build(pool, settings);
                clues.AddRange(t.Clues);
            }

            int marks = Mathf.CeilToInt(settings.senseTrailMetres / Mathf.Max(0.5f, settings.senseTrailSpacing)) + 1;
            senseMarks = new UnityEngine.Rendering.Universal.DecalProjector[marks];
            var holder = new GameObject("SenseTrail").transform;
            holder.SetParent(transform, false);
            for (int i = 0; i < marks; i++)
            {
                var go = new GameObject("Mark");
                go.transform.SetParent(holder, false);
                go.SetActive(false);   // hidden until used (the Low tier's ground meshes pick them up)
                var d = go.AddComponent<UnityEngine.Rendering.Universal.DecalProjector>();
                d.material = settings.glowMaterial;
                d.size = new Vector3(0.75f, 0.75f, 1.2f);   // readable from 20 m
                d.pivot = new Vector3(0f, 0f, 0.6f);
                d.drawDistance = 60f;
                d.startAngleFade = 50f; d.endAngleFade = 75f;
                senseMarks[i] = d;
            }
        }

        void Update()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            Vector3 p = player ? player.position : transform.position;
            float glowR2 = settings.glowRadius * settings.glowRadius;
            foreach (var c in clues)
            {
                float g = 0f;
                if (!c.Discovered)
                {
                    if (c.IsHighlighted) g = 0.65f + 0.35f * pulse;
                    else if (settings.glowNearbyClues && (c.Position - p).sqrMagnitude < glowR2) g = 0.25f + 0.15f * pulse;
                }
                c.SetGlow(g);
            }
            UpdateSenseTrail();
        }

        // Hunter Sense: glowing marks along the nearest trail, from where the hunter is toward where the animal went.
        // They light up one after another (a wave running down the trail), hold, then fade. The first playtest's
        // testers could not see prints on grass; this shows the way without a permanent marker.
        void ShowSenseTrail(Vector3 from)
        {
            senseMarksUsed = 0;
            if (senseMarks == null || !settings.glowMaterial) return;
            Trail nearest = null;
            float nearestD = float.MaxValue, along = 0f;
            foreach (var t in trails)
            {
                if (!t || t.Length <= 0f) continue;
                float d = t.ProjectDistance(from);
                t.Sample(d, out Vector3 at, out _);
                float off = new Vector2(at.x - from.x, at.z - from.z).sqrMagnitude;
                if (off < nearestD) { nearestD = off; nearest = t; along = d; }
            }
            if (!nearest || nearestD > settings.senseRadius * settings.senseRadius) return;
            for (int i = 0; i < senseMarks.Length; i++)
            {
                float d = along + 1f + i * settings.senseTrailSpacing;
                if (d > nearest.Length) break;
                nearest.Sample(d, out Vector3 at, out Vector3 dir);
                Vector3 ground = TrackGround.Find(at, hits, out RaycastHit hit) ? hit.point : at;
                var m = senseMarks[i];
                m.transform.SetPositionAndRotation(ground + Vector3.up * 0.3f, Quaternion.LookRotation(Vector3.down, dir.sqrMagnitude > 0f ? dir : Vector3.forward));
                m.fadeFactor = 0f;
                m.gameObject.SetActive(true);
                senseMarksUsed++;
            }
            for (int i = senseMarksUsed; i < senseMarks.Length; i++) senseMarks[i].gameObject.SetActive(false);
            senseShownAt = Time.time;
        }

        void UpdateSenseTrail()
        {
            if (senseMarks == null || senseMarksUsed == 0) return;
            float t = Time.time - senseShownAt, hold = settings.senseDurationSeconds;
            if (t > hold + 0.1f)
            {
                for (int i = 0; i < senseMarksUsed; i++) senseMarks[i].gameObject.SetActive(false);
                senseMarksUsed = 0;
                return;
            }
            for (int i = 0; i < senseMarksUsed; i++)
            {
                float rise = Mathf.Clamp01((t - i * 0.09f) / 0.25f);          // one after another down the trail
                float fall = Mathf.Clamp01((hold - t) / 1.2f);                // all fade over the last second
                senseMarks[i].fadeFactor = rise * fall * (0.75f + 0.2f * Mathf.Sin(Time.time * 5f + i * 0.6f));
            }
        }

        public void Discover(Clue clue)
        {
            if (!clue || clue.Discovered) return;
            clue.MarkDiscovered();
            CluesFound++;
            ClueDiscovered?.Invoke(clue);
        }

        /// <summary>A sign's name, the same each time the scene is loaded: its trail, and its turn along it.</summary>
        static string IdOf(Trail t, int turn)
        {
            string path = t.name;
            for (var p = t.transform.parent; p; p = p.parent) path = p.name + "/" + path;
            return path + "#" + turn;
        }

        /// <summary>The signs found so far, for <see cref="RestoreFound"/> in the same hunt loaded again.</summary>
        public List<string> FoundSigns()
        {
            var found = new List<string>();
            foreach (var t in trails)
                for (int i = 0; i < t.Clues.Count; i++)
                    if (t.Clues[i].Discovered) found.Add(IdOf(t, i));
            return found;
        }

        /// <summary>Marks signs as already found (on the map too), without telling anyone: no card, no word from the mentor.</summary>
        public void RestoreFound(ICollection<string> signs)
        {
            foreach (var t in trails)
                for (int i = 0; i < t.Clues.Count; i++)
                {
                    if (t.Clues[i].Discovered || !signs.Contains(IdOf(t, i))) continue;
                    t.Clues[i].MarkDiscovered();
                    CluesFound++;
                }
        }

        /// <summary>Hunter Sense is ready now, and again as soon as each use has faded, until this hunt ends (the player
        /// watched an ad for it).</summary>
        public void RefillSense()
        {
            SenseRefilled = true;
            senseReadyAt = senseWait = 0f;
        }

        /// <summary>Highlights the nearest clue not yet found. Returns false while cooling down.</summary>
        public bool ActivateSense()
        {
            if (SenseCooldownRemaining > 0f) return false;
            Vector3 p = player ? player.position : transform.position;
            Clue best = null;
            float bestD = settings.senseRadius * settings.senseRadius;
            foreach (var c in clues)
            {
                if (c.Discovered) continue;
                float d = (c.Position - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            if (best) best.Highlight(settings.senseDurationSeconds);
            ShowSenseTrail(p);
            senseWait = SenseRefilled ? settings.senseDurationSeconds : settings.senseCooldownSeconds;
            senseReadyAt = Time.time + senseWait;
            SenseUsed?.Invoke(best);
            return true;
        }

        // ---------- prints ----------

        /// <summary>
        /// An animal's foot came down here just now (TrackMaker). Lays a fresh print if the ground holds one.
        /// </summary>
        public void AddLivePrint(SpeciesTrackDefinition species, Vector3 position, Vector3 direction, float step, bool running)
        {
            if (!livePool || !species || !species.freshPrintMaterial) return;
            if (!TrackGround.Find(position, hits, out RaycastHit hit)) return;
            var surface = SurfaceQuery.Resolve(hit.collider, hit.point);
            float clarity = surface ? surface.trackClarity : 0.5f;
            if (clarity < settings.minTrackClarity) return;
            direction.y = 0f;
            var record = new Footprint
            {
                position = hit.point, direction = direction.normalized, species = species,
                step = step, running = running, madeAt = Time.time,
            };
            livePool.Place(hit.point, hit.normal, direction, species.printSize, species.freshPrintMaterial, Mathf.Sqrt(clarity), record);
        }

        IEnumerable<Footprint> AllPrints()
        {
            foreach (var p in new[] { pool, livePool })
            {
                if (!p || p.Records == null) continue;
                foreach (var r in p.Records) if (r != null) yield return r;
            }
        }

        /// <summary>The unread print nearest the view centre, within the print range and aim angle, or null.</summary>
        public Footprint FindAimedPrint(Vector3 body, Vector3 eye, Vector3 forward)
        {
            Footprint best = null;
            float bestAngle = settings.printAimAngle, r2 = settings.printRange * settings.printRange;
            foreach (var f in AllPrints())
            {
                if (f.read || (f.position - body).sqrMagnitude > r2) continue;
                float angle = Vector3.Angle(forward, f.position - eye);
                if (angle < bestAngle) { bestAngle = angle; best = f; }
            }
            return best;
        }

        /// <summary>The print nearest a tap on screen, within the tap radius and print range, or null.</summary>
        public Footprint FindTappedPrint(Camera cam, Vector2 screenPosition, Vector3 body, float radiusPixels)
        {
            Footprint best = null;
            float bestPx = radiusPixels * radiusPixels, r2 = settings.printRange * settings.printRange;
            foreach (var f in AllPrints())
            {
                if ((f.position - body).sqrMagnitude > r2) continue;
                Vector3 sp = cam.WorldToScreenPoint(f.position);
                if (sp.z <= 0f) continue;
                float d = ((Vector2)sp - screenPosition).sqrMagnitude;
                if (d < bestPx) { bestPx = d; best = f; }
            }
            return best;
        }

        /// <summary>The hunter read a print: on a trail it draws the trail on the map up to it, like a clue.</summary>
        public void ReadPrint(Footprint print)
        {
            if (print == null) return;
            bool first = !print.read;
            print.read = true;
            if (print.trail) print.trail.Reveal(print.pathDistance);
            if (first)
            {
                PrintsRead++;
                AnalyticsEvents.Log("print_read", ("live", print.IsLive), ("running", print.running), ("count", PrintsRead));
            }
            PrintRead?.Invoke(print);
        }

        /// <summary>Card text for a print: title, freshness and what it tells (direction, pace, the species).</summary>
        public void DescribePrint(Footprint print, out string title, out string freshness, out string body)
        {
            var species = print.species;
            title = species ? $"{species.displayName} footprint" : "Footprint";
            freshness = print.IsLive ? "Very fresh: made minutes ago. It was here just now."
                                     : FreshnessUtil.Label(FreshnessUtil.Of(print.AgeHours, settings));
            int stepCm = Mathf.RoundToInt(print.step * 20f) * 5;   // to the nearest 5 cm
            string heading = $"Heading {Compass(print.direction)}";
            body = print.running
                ? $"{heading} at a run: prints about {stepCm} cm apart, far more than a walking step. Something made it run."
                : $"{heading} at a walk: steps about {stepCm} cm apart. A running animal leaves them two or three times farther apart.";
            if (species && !string.IsNullOrEmpty(species.printHint)) body += "\n" + species.printHint;
        }

        // ---------- clues ----------

        /// <summary>Clue card text: title ("Wolf footprint"), freshness line and the explanation.</summary>
        public void Describe(Clue clue, out string title, out string freshness, out string body)
        {
            var entry = catalog ? catalog.Get(clue.kind) : null;
            var species = clue.Trail ? clue.Trail.species : null;
            string kindName = entry != null ? entry.displayName : clue.kind.ToString();
            title = species ? $"{species.displayName} {kindName.ToLowerInvariant()}" : kindName;
            freshness = FreshnessUtil.Label(FreshnessUtil.Of(clue.AgeHours, settings));
            if (!string.IsNullOrEmpty(clue.hintOverride)) body = clue.hintOverride;
            else if (clue.kind == ClueKind.Footprint && species && !string.IsNullOrEmpty(species.printHint)) body = species.printHint;
            else body = entry != null ? entry.description : "";
            string reading = Reading(clue);
            if (reading.Length > 0) body = reading + "\n" + body;
        }

        /// <summary>
        /// Which way the animal was going at this sign, and for prints at what pace (plan stage 1: read direction).
        /// Empty for signs that do not travel: where it stopped to feed, or the marks it left at the attack.
        /// </summary>
        public string Reading(Clue clue)
        {
            if (!clue.Trail || clue.kind == ClueKind.KillSite || clue.kind == ClueKind.ClawMarks || clue.kind == ClueKind.Bed) return "";
            clue.Trail.Sample(clue.PathDistance, out _, out Vector3 dir);
            string heading = $"Heading {Compass(dir)}";
            if (clue.kind != ClueKind.Footprint || !clue.Trail.species) return heading + ".";
            int stepCm = Mathf.RoundToInt(clue.Trail.species.walkStep * 100f);
            return $"{heading} at a walk: steps about {stepCm} cm apart. A running animal leaves them two or three times farther apart.";
        }

        static readonly string[] CompassNames = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

        /// <summary>The compass word for a horizontal direction (north is the map's up, world +Z).</summary>
        public static string Compass(Vector3 direction)
        {
            float deg = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            int sector = Mathf.RoundToInt(Mathf.Repeat(deg, 360f) / 45f) % 8;
            return CompassNames[sector];
        }
    }
}
