using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Core.Cover;
using Game.Hunt;
using Game.Tracking;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Editor
{
    /// <summary>
    /// The Meadow's hunt 8, "The jackal's cache" (M4; game plan section 16, the Stakeout mode): a jackal dug under the
    /// hen run's north side last night and carried a hen off whole. Its trail goes west to the big standing rock north of
    /// the farm, where it buried the hen at the rock's east foot to eat later. Three brush hides stand round the cache;
    /// the wind is held steady toward the south-south-west, so only the one south-west of the cache keeps the hunter's
    /// scent off it. At dusk the jackal comes back from the west-north-west, stops short to listen, and digs in to eat.
    /// Positions are spawn-relative (x right, z forward).
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string EighthHuntPath = HuntsDataDir + "/Hunt_R01_08_JackalCache.asset";

        // the hen run's north side (z 16.4) to the rock (RockA_4, about x -13.8..-10.4, z 23.2..28.6). The dig was under
        // the west wire until 2026-12-22, beside the hen house (x 15..16.8, z 14..15.2) with the goat shelter just south:
        // every close shot of it showed the coop. The north side is open grass up to the stone wall
        static readonly Vector2[] CachePath =
        {
            new Vector2(16.6f, 17.3f), new Vector2(11.5f, 18.2f), new Vector2(6.5f, 20f), new Vector2(1f, 22.4f),
            new Vector2(-4.5f, 24.2f), new Vector2(-8.2f, 25.2f),
        };
        /// <summary>Where it dug in: under the run's north wire, between the hen house and the fox's old scrape.</summary>
        static readonly Vector2 CacheDig = new Vector2(17.0f, 16.45f);
        /// <summary>The buried hen, in the rock's lee; the jackal eats standing just east of it, facing west.</summary>
        static readonly Vector2 CacheMound = new Vector2(-9.6f, 25.2f);
        static readonly Vector2 CacheFeed = new Vector2(-8.75f, 25.2f);
        /// <summary>The wind for the hunt (toward, degrees from north) and the hides' bearings from the cache.</summary>
        const float CacheWindToward = 200f, CacheHideRange = 21.5f;
        // the right hide is downwind (the wind blows from the cache to it); the other two are upwind, 10 degrees
        // either side of the line the wind takes to the cache, well inside the jackal's scent cone even as it wanders
        static readonly float[] CacheHideBearings = { CacheWindToward, CacheWindToward - 180f - 10f, CacheWindToward - 180f + 10f };
        /// <summary>Where the jackal comes from at dusk: west-north-west, out of sight behind the rise.</summary>
        const float CacheComesBearing = 285f, CacheComesRange = 36f;

        static Vector2 FromCache(float bearing, float range) =>
            CacheMound + new Vector2(Mathf.Sin(bearing * Mathf.Deg2Rad), Mathf.Cos(bearing * Mathf.Deg2Rad)) * range;

        // ---------- the trail and its signs (called with the other trails) ----------

        static void BuildCacheTrails(Transform root, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var feathers = LitMaterial("GB_Feathers", new Color(0.86f, 0.82f, 0.72f), log);

            var go = new GameObject("Trail_Cache");
            go.transform.SetParent(root, false);
            go.transform.position = W(CachePath[0]);
            var t = go.AddComponent<Trail>();
            t.species = a.jackal;
            t.ageHours = 14f;   // last night's, read at dusk
            t.printScale = 1.7f;
            t.minPrintOpacity = 0.8f;
            t.points.Clear();
            foreach (var p in CachePath) t.points.Add(W(p));
            var centre = new GameObject("MapCentre_H08").transform;
            centre.SetParent(go.transform, false);
            centre.position = W(new Vector2(2f, 21f));

            var dig = AddClue(t, "H8_Clue_0a_Dig", ClueKind.ClawMarks, W(CacheDig), 0f,
                "Earth scraped out under the wire on the run's north side, narrow claw marks in it. The jackal again: it dug " +
                "in last night and took a hen.", a, 1.5f);
            // the hollow under the wire and the earth thrown out behind it, north (the way it came and went). Owner's
            // review, 2026-12-22: two smooth brown discs, and the farmer kneeling at them seemed to be looking at the hen
            // house. Now a scrape the size of a jackal's dig, as the fox's in hunt 3: soft-edged dug earth across the wire
            // line, darkest at the mouth under the wire, the spoil heaped out north where its hind legs threw it
            {
                Vector3 mouth = dig.transform.position, outW = W(CacheDig + new Vector2(0f, 1.5f)) - mouth;
                outW.y = 0f; outW.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, outW);
                float yaw = Quaternion.LookRotation(outW).eulerAngles.y;
                var scrape = new GameObject("Scrape").transform;
                scrape.SetParent(dig.transform, true);
                Vector3 at = GroundPoint(mouth + outW * 0.3f);
                scrape.SetPositionAndRotation(at, SlopeRotation(at, yaw, 0.4f));
                DugEarth(scrape, new Vector3(0f, 0.006f, 0f), new Vector2(0.85f, 1.3f), log);
                DugEarth(scrape, new Vector3(0f, 0.009f, -0.28f), new Vector2(0.5f, 0.5f), log).name = "Mouth";   // dug deepest under the wire
                SoilHeap(dig.transform, GroundPoint(mouth + outW * 1.0f + side * 0.12f), yaw + 15f, new Vector3(0.44f, 0.15f, 0.3f), log).name = "Spoil";
                SoilHeap(dig.transform, GroundPoint(mouth + outW * 0.8f - side * 0.38f), yaw - 30f, new Vector3(0.22f, 0.1f, 0.18f), log).name = "SpoilSide";
            }
            var f0 = AddClue(t, "H8_Clue_0b_Feathers", ClueKind.FurOrTwig, W(new Vector2(14.4f, 17.75f)), 0f,
                "Hen feathers outside the run, but no blood and no wings torn off. It carried the hen away whole.", a, 1.4f);
            FurAndTwig(f0.transform, feathers, feathers);
            AddClue(t, "H8_Clue_1_Print", ClueKind.Footprint, W(CachePath[2]), 0f,
                "Jackal prints, pressed deeper at the front: it was carrying something heavy. West, toward the big rock.", a, 1.4f);
            var f2 = AddClue(t, "H8_Clue_2_Feathers", ClueKind.FurOrTwig, W(CachePath[4]), 0f,
                "A few more feathers where it shifted its grip. Still not eating: it is taking the hen somewhere.", a, 1.4f);
            FurAndTwig(f2.transform, feathers, a.twig);
            var k = AddClue(t, "H8_Clue_3_Cache", ClueKind.KillSite, W(CacheMound), 0f,
                "Fresh-turned earth at the rock's foot, a wing poking out of it. It buried the hen to eat later: jackals come " +
                "back to a cache at dusk. Don't wait on top of it. Pick a hide where the wind can't carry your scent here.", a, 2.4f);
            // the mound itself: a low heap of fresh-turned earth on a patch of dug ground, a wing and a few feathers sticking
            // out (until 2026-12-22 two smooth spheres over a flat disc, which read as a brown plate in the opening's close shot)
            {
                var patch = new GameObject("Patch").transform;
                patch.SetParent(k.transform, false);
                Vector3 at = k.transform.position;
                patch.SetPositionAndRotation(at, SlopeRotation(at, 20f, 0.5f));
                DugEarth(patch, new Vector3(0f, 0.006f, 0f), new Vector2(1.3f, 1.6f), log);
                SoilHeap(k.transform, GroundPoint(at), 20f, new Vector3(0.36f, 0.1f, 0.28f), log).name = "Mound";
                SoilHeap(k.transform, GroundPoint(k.transform.TransformPoint(new Vector3(0.25f, 0f, 0.15f))), -30f, new Vector3(0.2f, 0.07f, 0.16f), log).name = "Mound2";
            }
            Primitive(PrimitiveType.Cube, k.transform, "Wing", new Vector3(0.14f, 0.1f, -0.1f), Quaternion.Euler(-6f, 35f, 18f), new Vector3(0.16f, 0.008f, 0.07f), feathers);   // lying out of the heap's side (stood up, it read as a card)
            Primitive(PrimitiveType.Cube, k.transform, "Feather", new Vector3(-0.22f, 0.07f, 0.15f), Quaternion.Euler(-30f, 70f, 40f), new Vector3(0.08f, 0.005f, 0.025f), feathers);
            Primitive(PrimitiveType.Cube, k.transform, "Feather2", new Vector3(0.38f, 0.04f, -0.2f), Quaternion.Euler(10f, -40f, 15f), new Vector3(0.07f, 0.005f, 0.02f), feathers);

            log.AppendLine($"cache trail: {t.points.Count} points ({go.GetComponentsInChildren<Clue>(true).Length} signs)");
        }

        // ---------- the hides and the jackal (called after the navigation mesh is baked) ----------

        static void PlaceCache(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var props = new GameObject("CacheProps").transform;
            props.SetParent(root, false);
            Vector3 mound = W(CacheMound);

            // the feeding spot: just east of the mound, facing it
            var feed = new GameObject("CacheFeed").transform;
            feed.SetParent(props, false);
            Vector3 feedAt = W(CacheFeed);
            if (NavMesh.SamplePosition(feedAt, out var fh, 1.5f, NavMesh.AllAreas)) feedAt = fh.position;
            Vector3 toMound = mound - feedAt; toMound.y = 0f;
            feed.SetPositionAndRotation(feedAt, Quaternion.LookRotation(toMound.sqrMagnitude > 0.01f ? toMound.normalized : Vector3.left));

            // the three hides, each a brush screen bulging toward the cache, the hunter's place on its hollow side
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.BrushHidePrefab);
            if (!prefab) prefab = MeshyPropBuilder.BrushHide();
            var hides = new GameObject("Hides").transform;
            hides.SetParent(props, false);
            for (int i = 0; i < CacheHideBearings.Length; i++)
            {
                Vector3 seat = W(FromCache(CacheHideBearings[i], CacheHideRange));
                Vector3 look = mound - seat; look.y = 0f;
                var facing = Quaternion.LookRotation(look.normalized);
                var spot = new GameObject($"Hide_{i}").transform;
                spot.SetParent(hides, false);
                spot.SetPositionAndRotation(seat, facing);
                if (!prefab) { log.AppendLine("WARNING: cache: no brush hide prefab (Game/Props: build it from SourceAssets/Downloads/Meshy/BrushHide)"); continue; }
                var screen = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
                screen.name = "BrushHide";
                screen.transform.SetParent(spot, true);
                // the screen stands in front of the seat, toward the cache
                var s = screen.transform.Find("Seat");
                float back = s ? -s.localPosition.z : 0.9f;
                Vector3 at = seat + look.normalized * back;
                screen.transform.SetPositionAndRotation(GroundPoint(at), facing);
                // soft cover: seen through it, a crouched hunter is hard to make out
                var box = screen.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, 0.5f, -0.1f);
                box.size = new Vector3(2.2f, 1.0f, 0.9f);   // a little above the stakes: leaves and the hunter's own stillness
                screen.AddComponent<Concealment>().visibility = 0.3f;
            }

            // where it comes from at dusk
            var comes = new GameObject("CacheComesFrom").transform;
            comes.SetParent(props, false);
            Vector3 from = W(FromCache(CacheComesBearing, CacheComesRange));
            if (NavMesh.SamplePosition(from, out var ch, 4f, NavMesh.AllAreas)) from = ch.position;
            Vector3 toward = mound - from; toward.y = 0f;
            comes.SetPositionAndRotation(from, Quaternion.LookRotation(toward.normalized));

            if (!a.jackalPrefab || !a.jackal) { log.AppendLine("WARNING: cache: no jackal prefab, hunt 8 has no animal"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(a.jackalPrefab, root.gameObject.scene);
            go.name = "Jackal_H08";
            go.transform.SetParent(root, true);
            go.transform.SetPositionAndRotation(from, comes.rotation);
            var settings = EnsureCacheJackal(a.jackal, log);
            foreach (var c in new Component[] { go.GetComponent<AnimalBrain>(), go.GetComponent<AnimalSenses>(), go.GetComponent<AnimalHealth>() })
                if (c) SetRefs(c, ("settings", settings));
            log.AppendLine($"cache: 3 hides at {CacheHideRange} m (right one at {CacheWindToward} deg), jackal comes from {from}");
        }

        // Hunt 8's jackal: comes back to its cache and stays on it to eat; a sharp nose, and once scared it does not stop
        // (a flight from the cache ends the hunt: it leaves the hen for good).
        static AnimalBehaviourSettings EnsureCacheJackal(AnimalBehaviourSettings jackal, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Jackal_H08.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(jackal, t);
            t.name = name;
            t.guardsKill = true;
            t.feedSeconds = 900f;
            t.fleeSettles = false; t.fleeDistance = 90f;
            t.smellRange = 42f; t.smellRate = 2.6f; t.scentHalfAngle = 28f;
            t.walkSpeed = 1.5f;
            t.stillVisibility = 0.08f; t.crouchVisibility = 0.4f;
            t.woundedLeaves = false;
            EditorUtility.SetDirty(t);
            log.AppendLine("cache jackal: guards its cache, smell 42 m (cone 28 deg), flees 90 m and does not settle");
            return t;
        }

        // ---------- hunt data and set-up (called from BuildLaterHuntSetups) ----------

        static HuntSetup BuildCacheSetup(Transform root, Transform session, MentorScript tutorial, StringBuilder log)
        {
            Clue Find(string n) => root.GetComponentsInChildren<Clue>(true).FirstOrDefault(c => c.name == n);
            var h = EnsureAsset<HuntDefinition>(EighthHuntPath, log);
            var m = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_R01_H08.asset", log);
            m.speakerName = "Ranger"; m.farmerName = "Farmer";
            m.mentorPortrait = tutorial.mentorPortrait; m.farmerPortrait = tutorial.farmerPortrait;
            h.mentor = m;
            ConfigureCacheHunt(h, m);
            EditorUtility.SetDirty(h); EditorUtility.SetDirty(m);

            var s = new GameObject("Hunt_R01_H08").AddComponent<HuntSetup>();
            s.transform.SetParent(session, false);
            var trail = root.Find("Trail_Cache");
            var props = root.Find("CacheProps");
            var jackalT = root.Find("Jackal_H08");
            var jackal = jackalT ? jackalT.GetComponent<AnimalBrain>() : null;
            if (!trail || !props) { log.AppendLine("WARNING: cache: no trail or props (BuildCacheTrails / PlaceCache did not run)"); return s; }
            var centre = new GameObject("MapCentre").transform;
            centre.SetParent(s.transform, false);
            centre.position = trail.Find("MapCentre_H08").position;
            s.hunt = h; s.target = jackal; s.mapCentre = centre; s.timeOfDay = EnvTimeOfDay.Mode.Dawn;   // dusk: the warm low light
            s.opening = OpeningKind.JackalCache;
            s.attackScene = new[] { Find("H8_Clue_0a_Dig"), Find("H8_Clue_0b_Feathers") }.Where(x => x).ToArray();
            s.killSite = Find("H8_Clue_3_Cache");
            s.parts = new[] { trail.gameObject, props.gameObject, jackal ? jackal.gameObject : null }.Where(p => p).ToArray();

            var mode = s.gameObject.AddComponent<Stakeout>();
            var so = new SerializedObject(mode);
            so.FindProperty("cache").objectReferenceValue = props.Find("CacheFeed");
            SetArray(so.FindProperty("hides"), props.Find("Hides").Cast<Transform>().Cast<Object>().ToArray());
            so.FindProperty("comesFrom").objectReferenceValue = props.Find("CacheComesFrom");
            so.FindProperty("windToward").floatValue = CacheWindToward;
            so.FindProperty("waitSeconds").floatValue = 6f;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!jackal || !s.killSite) log.AppendLine($"WARNING: cache: jackal {(bool)jackal}, cache sign {(bool)s.killSite}");
            log.AppendLine("hunt 8: the jackal's cache, a stakeout from one of three hides");
            return s;
        }

        static void ConfigureCacheHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H08";
            h.title = "The jackal's cache";
            h.targetName = "the jackal";
            h.predator = "Jackal";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Jackal.png");
            h.summary = "A jackal took a hen and buried it to eat later. Find its cache and wait for it in the right hide.";
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.Unseen), new HuntGoal(GoalKind.OneShot) };
            h.pointFirstSign = true;
            h.guided = false; h.readSignsOnStep = true; h.rescueAfterKill = false;
            h.surveyWaitHours = 0f;
            h.stalkDistance = 0f;
            h.windDriftAt100m = 0f;
            h.briefing =
                "A jackal dug under the hen run last night and carried a hen off whole. It didn't eat it: jackals bury what " +
                "they can't finish, and come back for it at dusk.\n\n" +
                "Follow its trail to the cache. Three hides stand round it. Puff the wind checker: the wind must blow from " +
                "the cache to you, or it will smell you before it is in sight. Then keep still, and wait.";
            h.investigateTitle = "Check the hen run";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Find the cache";
            h.trackDetail = "Signs found {found} of {total}";
            h.hideTitle = "Choose a hide";
            h.hideDetail = "The wind must blow from the cache to you.";
            h.hideLabel = "Hide";
            h.waitTitle = "Wait for the jackal";
            h.waitDetail = "Keep still. Shoot when it starts to eat.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Find it before dark.";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One clean shot as it dug in. You let it come to you, and the wind was on your side.";
            h.stalkTitle = "The jackal is close";   // (the default said "wolf")
            h.killTitle = "The jackal is down";
            h.killText = "The jackal is down and the hens are safe. A shot just behind the shoulder would have been quicker.";
            h.escapedTitle = "It smelt you";
            h.escapedText = "The jackal winded you and is gone, and it won't come back to this cache. Check the wind before you choose a hide.";

            // the opening cutscene ends on the farmer's find at the run: the hunt starts on the trail
            m.opening = Say("Its trail goes west. Find where it buried that hen.", MentorSpeaker.Farmer);
            m.investigate = Say("Start at the run. See how it got in.");
            m.investigateHint = Say("The north side of the hen run, under the wire.");
            m.track = Say("It went west with the hen. Follow it, and see where it put it.");
            m.hide = Say("Don't sit on the cache. Puff the wind checker, and pick the hide the wind blows toward.");
            m.wait = Say("Down, and still. It'll come when the light goes.");
            m.followBlood = Say("Hit. Give it a moment, then follow the blood.");
            m.events = new List<MentorScript.EventLine>
            {
                Event("coming", "There. Coming in from the west. Don't move."),
                Event("listening", "It's stopped. It's listening... Wait."),
                Event("feeding", "It's digging. Now: just behind the shoulder."),
                Event("scented", "It's smelt you. The wind took your scent right to it."),
                Event("second_chance", "It's smelt you. It'll circle back once it's calmed down. Puff the checker and pick a better hide."),
                Event("alert", "It's looking. Stay still.", repeat: true),
            };
            m.firstSign = new List<MentorScript.SignLine>
            {
                Sign(ClueKind.ClawMarks, "Dug under, narrow claws. A jackal."),
                Sign(ClueKind.FurOrTwig, "No blood, no plucking. It carried the hen whole."),
                Sign(ClueKind.Footprint, "Deeper at the front: it was carrying. West, to the rock."),
                Sign(ClueKind.KillSite, "Buried. It'll be back for that."),
                Sign(ClueKind.BloodTrail, "Blood. It won't go far."),
            };
            m.runningPrint = Say("Wide apart. It ran here.");
            m.livePrint = Say("");
            m.mapHint = Say("");
            m.senseHint = Say("Lost it? Hunter Sense shows the next sign.");
            m.senseHintAfterSeconds = 50f;
            m.firstScope = Say("Small target. Wait till it's side-on and busy.");
            m.alarmPredator = Say(""); m.alarmScold = Say("");
            m.alarmHunter = Say("You flushed those birds. Easy.");
            m.miss = Say("Missed. It's gone.");
            m.wounded = Say("");
            m.fled = Say("");
            m.rescue = Say(""); m.medicine = Say(""); m.treat = Say(""); m.predatorFirst = Say(""); m.wrongTrail = Say("");
            m.minGapSeconds = 2f;
        }
    }
}
