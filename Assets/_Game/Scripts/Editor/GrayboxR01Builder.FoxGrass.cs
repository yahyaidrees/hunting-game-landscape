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
    /// The Meadow's hunt 9, "The fox in the long grass" (M4; game plan section 16, the Call mode): the hens were let out
    /// to scratch by the run in the morning, and a fox took one in broad daylight. Its trail goes north past the field,
    /// over the road and down into the valley, and is lost in a patch of long grass. The hunter climbs the hill west of
    /// the valley and calls it out: it comes to the grass's edge some 80 m off, in a steady crosswind that pushes the
    /// bullet. After the kill the hen is found alive in the grass and carried home. Positions are spawn-relative.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string NinthHuntPath = HuntsDataDir + "/Hunt_R01_09_FoxGrass.asset";

        /// <summary>The long grass (the dressing plants it): x 43..65, z 72..88 in the north valley.</summary>
        static readonly Vector2 LongGrassCentre = new Vector2(54f, 80f), LongGrassHalf = new Vector2(11f, 8f);
        // from the run's north side, west of the wheat field (x 16.5..29.5, z 22.2..28.8), over the road, into the valley
        static readonly Vector2[] FoxGrassPath =
        {
            new Vector2(16.6f, 17.2f), new Vector2(14.2f, 21.5f), new Vector2(13.6f, 27.5f), new Vector2(15.2f, 33.5f),
            new Vector2(19.5f, 41f), new Vector2(25f, 50f), new Vector2(31f, 59f), new Vector2(37f, 67.5f),
            new Vector2(41.2f, 74.5f), new Vector2(43.1f, 77.4f),   // (the last sign at the grass's edge: at 44.2, 79 it was inside)
        };
        /// <summary>Where it lies with the hen, deep in the grass; where each call brings it: out of the grass onto the open
        /// valley floor, 50 m from the call spot, then 35 m. Until 2026-12-22 (owner: "i didnt see the fox") it stood at
        /// the grass's edge, 86 and 76 m off: a few pixels without the scope, and half behind an oak.</summary>
        static readonly Vector2 FoxGrassBed = new Vector2(55f, 80.5f);
        static readonly Vector2[] FoxGrassStops = { new Vector2(22.5f, 84.5f), new Vector2(7.8f, 85.2f) };
        /// <summary>The high ground west of the valley the hunter calls from, on the brow of the hill (about 13 m above the
        /// valley floor). From 15 m further back, at (-42, 92.5), the hill's own slope hid the ground 45 to 55 m out.</summary>
        static readonly Vector2 FoxGrassCallSpot = new Vector2(-27.1f, 90.7f);   // (at -35, 104 a grove of oaks hid the grass)

        // ---------- the trail and its signs (called with the other trails) ----------

        static void BuildFoxGrassTrails(Transform root, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var feathers = LitMaterial("GB_Feathers", new Color(0.86f, 0.82f, 0.72f), log);
            var redHair = LitMaterial("GB_FoxHair", new Color(0.62f, 0.32f, 0.14f), log);

            var go = new GameObject("Trail_FoxGrass");
            go.transform.SetParent(root, false);
            go.transform.position = W(FoxGrassPath[0]);
            var t = go.AddComponent<Trail>();
            t.species = a.fox;
            t.ageHours = 1.5f;   // this morning's
            t.printScale = 1.7f;
            t.minPrintOpacity = 1f;
            t.points.Clear();
            foreach (var p in FoxGrassPath) t.points.Add(W(p));
            var centre = new GameObject("MapCentre_H09").transform;
            centre.SetParent(go.transform, false);
            centre.position = W(new Vector2(18f, 62f));

            var f0 = AddClue(t, "H9_Clue_0a_Feathers", ClueKind.FurOrTwig, W(new Vector2(16.9f, 17.6f)), 0f,
                "A burst of feathers on the grass outside the run, where the hens were scratching. It took one in broad " +
                "daylight, right by the house.", a, 1.5f);
            FurAndTwig(f0.transform, feathers, feathers);
            AddClue(t, "H9_Clue_0b_Print", ClueKind.Footprint, W(new Vector2(15.4f, 19.6f)), 0f,
                "Small, neat prints in a line, one foot in front of the other: a fox. It went north with the hen, round " +
                "the field.", a, 1.4f);
            var f2 = AddClue(t, "H9_Clue_1_Feathers", ClueKind.FurOrTwig, W(FoxGrassPath[3]), 0f,
                "Feathers by the road where it crossed. It's carrying the hen alive: it keeps shifting its grip.", a, 1.4f);
            FurAndTwig(f2.transform, feathers, a.twig);
            AddClue(t, "H9_Clue_2_Print", ClueKind.Footprint, W(FoxGrassPath[5]), 0f,
                "Its prints, crisp, an hour or two old. Down into the valley.", a, 1.4f);
            var f4 = AddClue(t, "H9_Clue_3_Hair", ClueKind.FurOrTwig, W(FoxGrassPath[7]), 0f,
                "Red hairs on a thistle. Still going down the valley, toward the long grass.", a, 1.4f);
            FurAndTwig(f4.transform, redHair, a.twig);
            AddClue(t, "H9_Clue_4_Lost", ClueKind.Footprint, W(FoxGrassPath[FoxGrassPath.Length - 1]), 0f,
                "Its prints go into the long grass, and there's no reading anything in there. It's lying up somewhere " +
                "inside with the hen. Walk in and it's gone: call it out from the high ground instead.", a, 2.0f);

            // the hen, alive, in its bed in the grass (carried home after the kill)
            Carcass(root, "Hen_H09", "Assets/_Game/Prefabs/Animals/Livestock/Chicken.prefab", 1f, W(FoxGrassBed + new Vector2(-0.45f, 0.1f)), 80f, go.transform, log);
            log.AppendLine($"fox grass trail: {t.points.Count} points ({go.GetComponentsInChildren<Clue>(true).Length} signs)");
        }

        // ---------- the fox, its stops, the call spot (called after the navigation mesh is baked) ----------

        static void PlaceFoxGrass(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            Vector3 Nav(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
            var props = new GameObject("FoxGrassProps").transform;
            props.SetParent(root, false);
            Vector3 call = W(FoxGrassCallSpot);

            Transform Spot(string name, Vector3 at, Vector3 look)
            {
                var s = new GameObject(name).transform;
                s.SetParent(props, false);
                Vector3 d = look - at; d.y = 0f;
                s.SetPositionAndRotation(at, Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward));
                return s;
            }
            Spot("CallSpot", call, W(LongGrassCentre));
            Vector3 bed = Nav(W(FoxGrassBed));
            Spot("Bed", bed, W(FoxGrassBed + new Vector2(-1f, 0f)));
            var stops = new GameObject("Stops").transform;
            stops.SetParent(props, false);
            for (int i = 0; i < FoxGrassStops.Length; i++)
            {
                var s = Spot($"Stop_{i}", Nav(W(FoxGrassStops[i])), call);
                s.SetParent(stops, true);
            }

            // the long grass hides what is in it (the dressing's tufts carry no cover of their own): soft cover over the patch
            var cover = new GameObject("LongGrassCover");
            cover.transform.SetParent(props, false);
            cover.transform.SetPositionAndRotation(W(LongGrassCentre), rot);   // lined up with the patch (the hunt's walking-in test uses it)
            cover.layer = 2;   // as the scatter's soft cover: out of the navigation mesh, still hit by sight rays
            var box = cover.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.45f, 0f);
            box.size = new Vector3(LongGrassHalf.x * 2f - 1.5f, 0.9f, LongGrassHalf.y * 2f - 1.5f);
            cover.AddComponent<Concealment>().visibility = 0.25f;

            if (!a.foxPrefab || !a.fox) { log.AppendLine("WARNING: fox grass: no fox prefab, hunt 9 has no animal"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(a.foxPrefab, root.gameObject.scene);
            go.name = "Fox_H09";
            go.transform.SetParent(root, true);
            Vector3 hen = W(FoxGrassBed + new Vector2(-0.45f, 0.1f));
            Vector3 face = hen - bed; face.y = 0f;
            go.transform.SetPositionAndRotation(bed, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.left));
            var settings = EnsureFoxGrassBehaviour(a.fox, log);
            foreach (var c in new Component[] { go.GetComponent<AnimalBrain>(), go.GetComponent<AnimalSenses>(), go.GetComponent<AnimalHealth>() })
                if (c) SetRefs(c, ("settings", settings));
            log.AppendLine($"fox grass: bed {bed}, stops at {Vector3.Distance(call, W(FoxGrassStops[0])):0} and {Vector3.Distance(call, W(FoxGrassStops[1])):0} m from the call spot");
        }

        // Hunt 9's fox: stays on the hen in its bed (feeding: it does not wander), runs far and for good once scared.
        static AnimalBehaviourSettings EnsureFoxGrassBehaviour(AnimalBehaviourSettings fox, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Fox_H09.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(fox, t);
            t.name = name;
            t.displayName = "Fox";
            t.guardsKill = true; t.feedSeconds = 900f;
            t.answersCalls = false;   // hunt 9's call mode sends it
            t.fleeSettles = false; t.fleeDistance = 110f;
            EditorUtility.SetDirty(t);
            log.AppendLine("fox grass: guards its hen, flees 110 m and does not settle");
            return t;
        }

        // ---------- hunt data and set-up (called from BuildLaterHuntSetups) ----------

        static HuntSetup BuildFoxGrassSetup(Transform root, Transform session, MentorScript tutorial, StringBuilder log)
        {
            Clue Find(string n) => root.GetComponentsInChildren<Clue>(true).FirstOrDefault(c => c.name == n);
            var h = EnsureAsset<HuntDefinition>(NinthHuntPath, log);
            var m = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_R01_H09.asset", log);
            m.speakerName = "Ranger"; m.farmerName = "Farmer";
            m.mentorPortrait = tutorial.mentorPortrait; m.farmerPortrait = tutorial.farmerPortrait;
            h.mentor = m;
            ConfigureFoxGrassHunt(h, m);
            EditorUtility.SetDirty(h); EditorUtility.SetDirty(m);

            var s = new GameObject("Hunt_R01_H09").AddComponent<HuntSetup>();
            s.transform.SetParent(session, false);
            var trail = root.Find("Trail_FoxGrass");
            var props = root.Find("FoxGrassProps");
            var foxT = root.Find("Fox_H09");
            var fox = foxT ? foxT.GetComponent<AnimalBrain>() : null;
            if (!trail || !props) { log.AppendLine("WARNING: fox grass: no trail or props"); return s; }
            var centre = new GameObject("MapCentre").transform;
            centre.SetParent(s.transform, false);
            centre.position = trail.Find("MapCentre_H09").position;
            s.hunt = h; s.target = fox; s.mapCentre = centre; s.timeOfDay = EnvTimeOfDay.Mode.Day;
            s.opening = OpeningKind.FoxGrass;
            s.attackScene = new[] { Find("H9_Clue_0a_Feathers"), Find("H9_Clue_0b_Print") }.Where(x => x).ToArray();
            s.killSite = Find("H9_Clue_4_Lost");
            s.parts = new[] { trail.gameObject, props.gameObject, fox ? fox.gameObject : null }.Where(p => p).ToArray();

            var mode = s.gameObject.AddComponent<CallOut>();
            var so = new SerializedObject(mode);
            so.FindProperty("callSpot").objectReferenceValue = props.Find("CallSpot");
            so.FindProperty("bed").objectReferenceValue = props.Find("Bed");
            so.FindProperty("grass").objectReferenceValue = props.Find("LongGrassCover")?.GetComponent<BoxCollider>();
            SetArray(so.FindProperty("stops"), props.Find("Stops").Cast<Transform>().Cast<Object>().ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!fox || !s.killSite) log.AppendLine($"WARNING: fox grass: fox {(bool)fox}, last sign {(bool)s.killSite}");
            log.AppendLine("hunt 9: the fox in the long grass, called out from the high ground");
            return s;
        }

        /// <summary>The hen carried home to the run after the kill, as hunt 3's (its spots are made there).</summary>
        static void ConfigureFoxGrassRescue(Transform root, HuntSetup[] later, StringBuilder log)
        {
            var s = later.FirstOrDefault(x => x && x.name == "Hunt_R01_H09");
            var fox3 = later.FirstOrDefault(x => x && x.name == "Hunt_R01_H03");
            if (!s || !fox3) return;
            s.rescueKind = RescueKind.Carry;
            s.rescueAnimal = root.Find("Trail_FoxGrass/Hen_H09");
            s.homeSpot = fox3.homeSpot; s.returnSpot = fox3.returnSpot; s.mother = fox3.mother;
            s.medicine = null;
            s.parts = s.parts.Concat(new[] { s.rescueAnimal ? s.rescueAnimal.gameObject : null }).Where(p => p).Distinct().ToArray();
            EditorUtility.SetDirty(s);
            log.AppendLine($"hunt 9 rescue: hen {(s.rescueAnimal && s.homeSpot ? "ok" : "MISSING")}");
        }

        static void ConfigureFoxGrassHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H09";
            h.title = "The fox in the long grass";
            h.targetName = "the fox";
            h.predator = "Fox";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Fox.png");
            h.summary = "A fox took a hen in broad daylight and lay up in the long grass. Call it out from the high ground.";
            h.goals = new[] { new HuntGoal(GoalKind.LongShot, 45f), new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.FewCalls, 2f) };
            h.pointFirstSign = true;
            h.guided = false; h.readSignsOnStep = true; h.rescueAfterKill = true;
            h.surveyWaitHours = 0f;
            h.stalkDistance = 0f;
            h.windDriftAt100m = 1.1f;   // a steady crosswind: about 12 cm at the 50 m stop, so aim a little into it (0.35 when it stood at 86 m)
            h.briefing =
                "The hens were out scratching by the run this morning, and a fox took one in broad daylight, right by the " +
                "house. It carried her off alive.\n\n" +
                "Follow its trail. If it goes to ground in cover, don't walk in after it: get up high and call it out with " +
                "the predator call. The shot will be long, and the wind is across it: hold a little into the wind.";
            h.investigateTitle = "Check the hen run";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Track the fox";
            h.trackDetail = "Signs found {found} of {total}";
            h.callTitle = "Get up high and call";
            h.callDetail = "From the hill west of the valley, blow the predator call.";
            h.callLabel = "High ground";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Find it before it reaches cover.";
            h.rescueTitle = "Save the hen";   // (the default said "goat"; owner, 2026-12-22)
            h.rescueDetail = "Walk to her to carry her home.";
            h.rescueLabel = "Hen";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "A long shot across the wind, clean. You called it out where you could see it. Now the hen.";
            h.stalkTitle = "The fox is close";   // (the default said "wolf")
            h.killTitle = "The fox is down";
            h.killText = "The fox is down. A shot just behind the shoulder would have been quicker. Now find the hen.";
            h.escapedTitle = "It got away";
            h.escapedText = "The fox slipped away through the grass. Stay out of its cover, and call it from far off.";

            // the opening cutscene ends on the farmer at the run: the hunt starts on the trail
            m.opening = Say("Find where it took her. Quick, before it's gone too far.", MentorSpeaker.Farmer);
            m.investigate = Say("Look by the run first. Where were the hens?");
            m.investigateHint = Say("The feathers, just outside the run's north side.");
            m.track = Say("Its trail. North, round the field.");
            m.call = Say("Don't go in after it. Get up on that hill, west of the valley, and give it the call.");
            m.followBlood = Say("Hit. Follow the blood, carefully.");
            m.rescue = Say("The hen! She's alive, there in the grass. Carry her home to the run.");
            m.events = new List<MentorScript.EventLine>
            {
                Event("answer_1", "Watch the grass. It'll come out toward us..."),
                Event("answer_2", "Again. It's coming out further this time."),
                Event("answer_wary", "It's heard that too often. It's wary now."),
                Event("looking", "There! Out in the open, looking for the rabbit. Hold into the wind.", repeat: true),
                Event("back", "Gone back in. Give it a moment, then call again.", repeat: true),
                Event("missed", "Missed. It's back in the grass. Wait, then call.", repeat: true),
                Event("flushed", "You walked onto it! It's gone."),
                Event("wary", "It's off. It won't answer that call again today."),
            };
            m.firstSign = new List<MentorScript.SignLine>
            {
                Sign(ClueKind.FurOrTwig, "Feathers. A fox, by day: a bold one."),
                Sign(ClueKind.Footprint, "One foot in front of the other. A fox's line."),
                Sign(ClueKind.BloodTrail, "Blood. It won't go far."),
            };
            m.runningPrint = Say("Wide apart. It ran here.");
            m.livePrint = Say("");
            m.mapHint = Say("");
            m.senseHint = Say("Lost the trail? Hunter Sense shows the next sign.");
            m.senseHintAfterSeconds = 50f;
            m.firstScope = Say("Long way. Hold a touch into the wind, and squeeze.");
            m.alarmPredator = Say(""); m.alarmScold = Say("");
            m.alarmHunter = Say("You flushed those birds. Easy.");
            m.miss = Say("");
            m.wounded = Say("");
            m.fled = Say("");
            m.medicine = Say(""); m.treat = Say(""); m.predatorFirst = Say(""); m.wrongTrail = Say("");
            m.minGapSeconds = 2f;
        }
    }
}
