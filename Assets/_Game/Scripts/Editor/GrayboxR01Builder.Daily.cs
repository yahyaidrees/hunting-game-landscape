using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Hunt;
using Game.Tracking;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Editor
{
    /// <summary>
    /// The daily hunt in the Meadow (Phase 2, M4; owner, 2026-12-15: a prowler, nothing taken). Something came sniffing
    /// round one of the farm's five pens in the night and went off to lie up: the player reads the fence, follows its
    /// trail and stops it where it rests. The builder writes what a day is made from: the predators' words, the pens,
    /// the resting spots and the routes between them on the navigation mesh, a trail and a sign of each kind to copy,
    /// and a resting predator of each species. Each day <see cref="DailyHuntLayout"/> lays one out.
    /// Positions are spawn-relative (x right, z forward), like the story trails.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string DailyConfigDir = HuntsDataDir + "/Resources";
        const string DailyConfigPath = DailyConfigDir + "/" + DailyHuntConfig.ResourceName + ".asset";
        const string DailyHuntPath = HuntsDataDir + "/Hunt_R01_Daily.asset";
        const string DailyMentorPath = HuntsDataDir + "/Mentor_R01_Daily.asset";

        /// <summary>The farm's pens a prowler comes round: the place, its animals, where it tried to get in, where its trail leaves.</summary>
        static readonly (string place, string animals, Vector2 fence, Vector2 start)[] DailyPens =
        {
            ("the goat pen", "goats", new Vector2(4.4f, 5f), new Vector2(2f, 4f)),
            ("the paddock's east fence", "sheep", new Vector2(32.1f, -10.2f), new Vector2(34.5f, -12.5f)),
            ("the hen run", "hens", new Vector2(19.6f, 15.8f), new Vector2(21f, 17.9f)),
            ("the paddock's south fence", "sheep", new Vector2(22f, -14.9f), new Vector2(21f, -15.8f)),
            ("the paddock's west gate", "calves", new Vector2(13.1f, -8.2f), new Vector2(12f, -8.5f)),
        };

        /// <summary>
        /// Where a prowler may lie up: open ground all round the Meadow, away from the story hunts' kill sites. Kept
        /// clear of grass and bushes (NearLaterKill) so the animal lying there can be seen. Spots off the navigation
        /// mesh, or with no route of the right length from any pen, are dropped by the builder (it logs them).
        /// </summary>
        static readonly Vector2[] DailyRestSpots =
        {
            new Vector2(63f, 43f), new Vector2(77f, 20f), new Vector2(80f, -7f), new Vector2(71f, -32f),
            new Vector2(53f, -53f), new Vector2(28f, -64f), new Vector2(1f, -64f), new Vector2(-23f, -53f),
            new Vector2(-52f, -22f), new Vector2(-47f, 20f), new Vector2(-33f, 44f), new Vector2(-11f, 60f),
        };

        /// <summary>The way from a pen to a resting spot, along the navigation mesh (m).</summary>
        const float DailyRouteMin = 50f, DailyRouteMax = 115f;

        static bool NearDailyRest(Vector2 rel, float clearance)
        {
            foreach (var p in DailyRestSpots)
                if ((rel - p).magnitude < 3f + clearance) return true;
            return false;
        }

        // ---------- the trail and the signs to copy (called with the other trails) ----------

        static void BuildDailyTrail(Transform root, TrackingAssets a, StringBuilder log)
        {
            var go = new GameObject("Trail_Daily");
            go.transform.SetParent(root, false);
            var trail = go.AddComponent<Trail>();
            trail.species = a.wolf;
            trail.ageHours = 5f;
            trail.printScale = 1.6f;      // hours old, on grass: a little smaller and fainter than the story's
            trail.minPrintOpacity = 0.9f;
            trail.points.Clear();

            // the signs to copy: off, outside the trail (so they never count as its clues)
            var templates = new GameObject("Daily_SignTemplates").transform;
            templates.SetParent(root, false);
            Clue Template(string name, ClueKind kind, float glow)
            {
                var c = AddClue(trail, name, kind, Vector3.zero, 0f, "", a, glow);
                c.transform.SetParent(templates, false);
                return c;
            }
            Template("Sign_Claws", ClueKind.ClawMarks, 1.5f);
            Template("Sign_Print", ClueKind.Footprint, 1.4f);
            var scat = Template("Sign_Scat", ClueKind.Scat, 1.4f);
            Scatter(scat.transform, a.scat);
            var hairs = new[]
            {
                a.fur,
                LitMaterial("GB_FoxHair", new Color(0.62f, 0.32f, 0.14f), log),
                LitMaterial("GB_JackalHair", new Color(0.66f, 0.52f, 0.32f), log),
            };
            string[] names = { "Wolf", "Fox", "Jackal" };
            for (int i = 0; i < hairs.Length; i++)
            {
                var fur = Template("Sign_Fur_" + names[i], ClueKind.FurOrTwig, 1.4f);
                FurAndTwig(fur.transform, hairs[i], a.twig);
            }
            var bed = Template("Sign_Bed", ClueKind.Bed, 2.2f);
            GroundDecal(bed.transform, "Patch", a.killSite, new Vector2(1.8f, 1.3f));
            templates.gameObject.SetActive(false);
            log.AppendLine("daily hunt: trail and 7 signs to copy");
        }

        // ---------- the predators and the routes (called after the navigation mesh is baked) ----------

        static void PlaceDailyPredators(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var c = EnsureDailyConfig(log);

            // the resting spots on the navigation mesh
            var spots = new List<Vector3>();
            var dropped = new List<string>();
            foreach (var rel in DailyRestSpots)
            {
                if (NavMesh.SamplePosition(W(rel), out var hit, 1.5f, NavMesh.AllAreas)) spots.Add(hit.position);
                else dropped.Add($"({rel.x:0}, {rel.y:0}) off the mesh");
            }

            // every pen's routes: the way the navigation mesh finds, of the right length
            var pens = new List<DailyHuntConfig.Pen>();
            var used = new HashSet<int>();
            var path = new NavMeshPath();
            foreach (var p in DailyPens)
            {
                var pen = new DailyHuntConfig.Pen { place = p.place, animals = p.animals, fence = W(p.fence), start = W(p.start) };
                Vector3 from = pen.start;
                if (NavMesh.SamplePosition(from, out var fromHit, 3f, NavMesh.AllAreas)) from = fromHit.position;
                for (int s = 0; s < spots.Count; s++)
                {
                    if (!NavMesh.CalculatePath(from, spots[s], NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float length = 0f;
                    for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                    if (length < DailyRouteMin || length > DailyRouteMax) continue;
                    pen.routes.Add(new DailyHuntConfig.Route { spot = s, points = path.corners.ToArray(), length = length });
                    used.Add(s);
                }
                pens.Add(pen);
                log.AppendLine($"daily hunt: {p.place}: {pen.routes.Count} routes ({string.Join(", ", pen.routes.Select(r => r.length.ToString("0")))} m)");
            }
            for (int s = 0; s < spots.Count; s++)
                if (!used.Contains(s)) dropped.Add($"spot {s} no route {DailyRouteMin:0} to {DailyRouteMax:0} m");
            if (dropped.Count > 0) log.AppendLine("daily hunt: resting spots not used: " + string.Join("; ", dropped));
            c.pens = pens.ToArray();
            c.restSpots = spots.ToArray();
            EditorUtility.SetDirty(c);

            // a resting predator of each species, off until the day's layout picks one (it moves it to the route's end)
            var behaviours = new[]
            {
                EnsureDailyBehaviour("Wolf", a.wolfHunt2 ? a.wolfHunt2 : a.wolf, log),
                a.fox ? EnsureDailyBehaviour("Fox", a.fox, log) : null,
                a.jackal ? EnsureDailyBehaviour("Jackal", a.jackal, log) : null,
            };
            var prefabs = new[] { a.wolfPrefab, a.foxPrefab, a.jackalPrefab };
            string[] names = { "Wolf", "Fox", "Jackal" };
            for (int i = 0; i < prefabs.Length; i++)
            {
                if (!prefabs[i]) { log.AppendLine($"WARNING: daily hunt: no {names[i]} prefab"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], root.gameObject.scene);
                go.name = "Daily_" + names[i];
                go.transform.SetParent(root, true);
                go.transform.position = spots.Count > 0 ? spots[0] : spawn;
                if (behaviours[i])
                    foreach (var comp in new Component[] { go.GetComponent<AnimalBrain>(), go.GetComponent<AnimalSenses>(), go.GetComponent<AnimalHealth>() })
                        if (comp) SetRefs(comp, ("settings", behaviours[i]));
                go.SetActive(false);
            }
            log.AppendLine($"daily hunt: {spots.Count} resting spots, {pens.Sum(p => p.routes.Count)} routes, 3 predators lying up");
        }

        // The prowler is not guarding a kill: when it is startled it runs, then lies up again further on.
        static AnimalBehaviourSettings EnsureDailyBehaviour(string species, AnimalBehaviourSettings from, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>($"{AnimalsDataDir}/Behaviour_{species}_Daily.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(from, t);
            t.name = name;
            t.guardsKill = false;
            t.fleeSettles = true;
            EditorUtility.SetDirty(t);
            return t;
        }

        // ---------- the data and the set-up (called from BuildHuntSession) ----------

        static DailyHuntConfig EnsureDailyConfig(StringBuilder log)
        {
            EnsureFolder(DailyConfigDir);
            return EnsureAsset<DailyHuntConfig>(DailyConfigPath, log);
        }

        static HuntSetup BuildDailyHuntSetup(Transform root, Transform session, MentorScript tutorial, StringBuilder log)
        {
            var c = EnsureDailyConfig(log);
            var h = EnsureAsset<HuntDefinition>(DailyHuntPath, log);
            var m = EnsureAsset<MentorScript>(DailyMentorPath, log);
            ConfigureDailyHunt(h, m, tutorial);
            ConfigureDailyConfig(c, h);
            EditorUtility.SetDirty(h); EditorUtility.SetDirty(m); EditorUtility.SetDirty(c);

            var s = new GameObject("Hunt_R01_Daily").AddComponent<HuntSetup>();
            s.transform.SetParent(session, false);
            var centre = new GameObject("MapCentre").transform;
            centre.SetParent(s.transform, false);
            var trail = root.Find("Trail_Daily") ? root.Find("Trail_Daily").GetComponent<Trail>() : null;
            var predators = new[] { "Daily_Wolf", "Daily_Fox", "Daily_Jackal" }
                .Select(n => root.Find(n) ? root.Find(n).GetComponent<AnimalBrain>() : null).ToArray();
            SpeciesTrackDefinition Tracks(string trailName) => root.Find(trailName) ? root.Find(trailName).GetComponent<Trail>().species : null;
            var templates = root.Find("Daily_SignTemplates");
            Clue Sign(string n) => templates ? templates.Find(n)?.GetComponent<Clue>() : null;

            s.hunt = h;
            s.target = predators[0];
            s.mapCentre = centre;
            s.attackScene = new Clue[0];
            s.parts = new GameObject[] { trail ? trail.gameObject : null }.Concat(predators.Select(p => p ? p.gameObject : null)).Where(p => p).ToArray();
            var layout = s.gameObject.AddComponent<DailyHuntLayout>();
            SetRefs(layout, ("trail", trail), ("footprint", Sign("Sign_Print")), ("scat", Sign("Sign_Scat")), ("claws", Sign("Sign_Claws")), ("bed", Sign("Sign_Bed")));
            var so = new SerializedObject(layout);
            SetArray(so.FindProperty("predators"), predators.Cast<Object>().ToArray());
            SetArray(so.FindProperty("tracks"), new Object[] { Tracks("Trail_Wolf2"), Tracks("Trail_Fox"), Tracks("Trail_Jackal") });
            SetArray(so.FindProperty("fur"), new Object[] { Sign("Sign_Fur_Wolf"), Sign("Sign_Fur_Fox"), Sign("Sign_Fur_Jackal") });
            so.ApplyModifiedPropertiesWithoutUndo();
            if (!trail || predators.Any(p => !p)) log.AppendLine($"WARNING: daily hunt: trail {(bool)trail}, predators {predators.Count(p => p)} of 3");
            log.AppendLine($"daily hunt: {h.huntId}, opens after {c.opensAfterHunt}, {c.pens.Length} pens");
            return s;
        }

        static void ConfigureDailyHunt(HuntDefinition h, MentorScript m, MentorScript tutorial)
        {
            h.huntId = "R01_DAILY";
            h.title = "Prowler at {place}";
            h.targetName = "{the}";
            h.predator = "{Predator}";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Wolf.png");
            h.summary = "{The} came sniffing round {place} in the night. Nothing was taken, but it will be back.";
            h.briefing =
                "Something came round {place} in the night. Nothing was taken this time, but {the} will be back for the {animals}.\n\n" +
                "Read the signs at the fence and follow its trail to where it lies up. Stay low, move slowly and keep the wind in your face.";
            h.guided = false;
            h.pointFirstSign = true;
            h.readSignsOnStep = true;
            h.investigateTitle = "Check {place}";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Track {the}";
            h.trackDetail = "Signs found {found} of {total}";
            h.stalkTitle = "{The} is lying up close";
            h.stalkDetail = "Stay low. Wind in your face.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Find it before it recovers.";
            h.rescueAfterKill = false;
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One clean shot. {The} won't trouble the {animals} again.";
            h.killTitle = "{The} is down";
            h.killText = "{The} is down and the {animals} are safe. A shot just behind the shoulder would have been quicker.";
            h.escapedTitle = "It got away";
            h.escapedText = "{The} got away, and it will be back for the {animals}. Come in slower and from downwind.";
            h.rewardMaterial = Game.Save.Currency.Leather;
            h.stalkDistance = 25f;
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.OneShot), new HuntGoal(GoalKind.NoSense) };   // replaced each day
            h.mentor = m;

            // the ranger's lines: the same for every predator (no names), short, the player knows the way by now
            MentorLine L(string text, MentorSpeaker who = MentorSpeaker.Mentor) => new MentorLine(text, who);
            m.speakerName = "Ranger"; m.farmerName = "Farmer";
            m.mentorPortrait = tutorial.mentorPortrait; m.farmerPortrait = tutorial.farmerPortrait;
            m.opening = L("Something was round the pens last night. Let's find it before it comes back.", MentorSpeaker.Farmer);
            m.investigate = L("Start at the fence. See what it left.");
            m.investigateHint = L("");
            m.track = L("Now its trail. It went off to rest somewhere.");
            m.stalk = L("It's lying up close. Low and slow, wind in your face.");
            m.followBlood = L("It's hit. Follow the blood, and stay ready.");
            m.firstSign = new List<MentorScript.SignLine>
            {
                Sign(ClueKind.Bed, "Its bed, still warm. It's lying up just ahead: get low."),
                Sign(ClueKind.BloodTrail, "Blood. Watch the cover."),
            };
            m.runningPrint = L("See how far apart these are? It was running here.");
            m.livePrint = L("These are fresh. Slow down, and check the wind.");
            m.mapHint = L("");
            m.senseHint = L("Lost the trail? Hunter Sense shows the next sign.");
            m.senseHintAfterSeconds = 45f;
            m.firstScope = L("");
            m.alarmPredator = L("Birds going up over there. Something's moving.");
            m.alarmScold = L("That bird is scolding something on the ground.");
            m.alarmHunter = L("You flushed those birds. Every animal near here heard it.");
            m.miss = L("Missed. Stay calm. Wait for a clear shot.");
            m.wounded = L("");
            m.fled = L("It ran. It won't go far: follow its fresh prints, slower this time.");
            m.rescue = L("");
            m.minGapSeconds = 2f;
        }

        static void ConfigureDailyConfig(DailyHuntConfig c, HuntDefinition h)
        {
            c.hunt = h;
            c.scene = "R01_Meadow_Graybox";
            c.opensAfterHunt = "R01_H02";
            Sprite Icon(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Game/Art/UI/Icons/I_{n}.png");
            c.species = new[]
            {
                new DailyHuntConfig.Species
                {
                    name = "Wolf", icon = Icon("Wolf"), metAfterHunt = "", fenceKind = ClueKind.ClawMarks,
                    fenceSigns = new[]
                    {
                        "Fresh scrapes low on the boards and grey hair caught in a splinter. Something big tried to get in here in the night, and gave up.",
                        "The ground is scuffed all along the fence and the wood is scored by heavy claws. A wolf walked round and round, looking for a way in.",
                    },
                    leavingPrints = new[]
                    {
                        "Big dog-family prints, over 10 cm, going away from the farm at a steady walk. A wolf, and it was in no hurry.",
                        "Wolf prints leaving the fence in a straight line. It gave up here and went off to rest.",
                    },
                    trailPrints = new[]
                    {
                        "A wolf print, four toes and claw tips, its edges softened by the night's damp. Hours old.",
                        "The prints keep a steady line, one foot in front of the other. The wolf was walking, not running.",
                    },
                    scats = new[]
                    {
                        "Wolf droppings on the path, full of hair. It marks the way it uses.",
                        "Old wolf scat, grey and full of bone. It comes this way often.",
                    },
                    furs = new[]
                    {
                        "Long grey guard hairs on a twig at knee height. The wolf pushed through here.",
                        "Grey hair caught low on a branch. The same wolf, still going the same way.",
                    },
                    beds = new[]
                    {
                        "A round hollow pressed into the grass, still warm, with grey hairs in it. It lay here a while. It is very close now: get low.",
                        "The grass is flattened in a circle where it lay up. Fresh: the wolf is resting just ahead. Check the wind.",
                    },
                },
                new DailyHuntConfig.Species
                {
                    name = "Fox", icon = Icon("Fox"), metAfterHunt = "R01_H03", fenceKind = ClueKind.FurOrTwig,
                    fenceSigns = new[]
                    {
                        "Russet hairs on the wire where something small pushed at it. The wire held. A fox, sniffing round {place}.",
                        "A small hole scraped under the wire, not quite deep enough, and red hairs on the bottom strand. A fox tried to get in.",
                    },
                    leavingPrints = new[]
                    {
                        "Small, neat prints in a straight line, the toes tight together: a fox, trotting away.",
                        "Fox prints going away from the fence, each foot set in front of the last.",
                    },
                    trailPrints = new[]
                    {
                        "A small oval print, about 6 cm, the toes close together. The fox went this way.",
                        "Fox prints, light and neat. It was trotting, not hurrying.",
                    },
                    scats = new[]
                    {
                        "Fox droppings left on a tuft, twisted, with a sharp smell. It marks its way.",
                        "A fox's scat with seeds and beetle wings in it, left right on the path.",
                    },
                    furs = new[]
                    {
                        "Red hairs with white tips caught on a thorn. Still the fox.",
                        "A wisp of russet fur on a twig, low down. The fox squeezed through here.",
                    },
                    beds = new[]
                    {
                        "A small flattened circle in the grass with red hairs in it. The fox curled up here. It is resting just ahead: get low.",
                        "A neat hollow in the grass, still warm. The fox is lying up very close.",
                    },
                },
                new DailyHuntConfig.Species
                {
                    name = "Jackal", icon = Icon("Jackal"), metAfterHunt = "R01_H04", fenceKind = ClueKind.ClawMarks,
                    fenceSigns = new[]
                    {
                        "Fresh earth thrown out under the bottom rail: something started digging in the night and gave up. The claw marks are narrow, smaller than a wolf's.",
                        "Scratches at the foot of the post and a shallow hole beside it. A jackal tried to dig its way in.",
                    },
                    leavingPrints = new[]
                    {
                        "Dog-family prints about 7 cm long, the two middle toes well ahead. A jackal, going away.",
                        "Jackal prints going off at a trot: bigger than a fox's, much smaller than a wolf's.",
                    },
                    trailPrints = new[]
                    {
                        "A jackal print, about 7 cm, the middle toes reaching ahead. Still on its line.",
                        "The jackal's prints, hours old, still easy to read in the damp ground.",
                    },
                    scats = new[]
                    {
                        "Jackal droppings with seeds and hair in them. They eat anything.",
                        "Old jackal scat on a stone, right where it would be seen. It marks this way.",
                    },
                    furs = new[]
                    {
                        "Coarse golden hair with black tips on a thorn at knee height.",
                        "Golden hairs on a twig. The jackal brushed past here.",
                    },
                    beds = new[]
                    {
                        "A flattened patch of grass with golden hairs in it: the jackal lay up here. It is close now: get low and check the wind.",
                        "Where it rested the grass is still pressed flat. The jackal can't be far.",
                    },
                },
            };
        }

        /// <summary>The Bed sign's catalog entry, added to a catalog made before it existed.</summary>
        static void EnsureBedInCatalog(ClueCatalog catalog, StringBuilder log)
        {
            if (!catalog || catalog.entries.Any(e => e.kind == ClueKind.Bed)) return;
            catalog.entries.Add(new ClueCatalog.Entry
            {
                kind = ClueKind.Bed, displayName = "Resting place",
                description = "A hollow in the grass where an animal lay up. Still warm and fresh: it is resting close by.",
            });
            EditorUtility.SetDirty(catalog);
            log.AppendLine("clue catalog: added the resting place");
        }
    }
}
