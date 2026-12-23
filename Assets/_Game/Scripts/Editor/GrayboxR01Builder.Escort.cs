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
    /// The Meadow's hunt 10, "The pack leader" (M4; game plan section 16, Region 1's finale, the Herd escort mode;
    /// designed 2026-12-22 on the owner's word to make the recommended choices): at midday the scarred leader from hunt
    /// 7 and two of his dogs rush the goat pen, and the three goats break out through its torn west side and bolt into the
    /// woods south-east of the farm (planted for this hunt by the dressing). The dog finds them one by one; each follows the hunter home
    /// while the pack's dogs shadow the line from the trees and rush it. With the goats penned, the leader's tracks lead
    /// back through the woods to his den in a ring of rocks, and the hunt ends as a stalk (he charges when wounded).
    /// The plan's "stream crossing" became the den: the Meadow has no stream yet (DecisionsLog).
    /// Positions are spawn-relative (x right, z forward), like the trails.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string TenthHuntPath = HuntsDataDir + "/Hunt_R01_10_PackLeader.asset";

        /// <summary>The woods (the dressing plants them): an ellipse about x 42..90, z -78..-42, rising gently to the south-east.</summary>
        static readonly Vector2 HerdWoodsCentre = new Vector2(66f, -60f), HerdWoodsHalf = new Vector2(24f, 18f);
        /// <summary>Where each goat stops, in a small clearing: near the edge, mid-wood, deep in.</summary>
        static readonly Vector2[] HerdLostAt = { new Vector2(50f, -50f), new Vector2(72f, -53f), new Vector2(61f, -72f) };
        const float HerdClearing = 3.5f;
        /// <summary>The den: a horseshoe of rocks at the wood's far side, its mouth toward the farm.</summary>
        static readonly Vector2 HerdDen = new Vector2(80f, -72f);
        const float HerdDenFacing = -42f, HerdDenClear = 6.5f;
        // the leader's line, from the pen's torn side round it, between the pond and the paddock, and away south-east
        // into the woods (as the opening shows it: nobody goes over a rail)
        static readonly Vector2[] LeaderPath =
        {
            new Vector2(4.1f, 3.1f), new Vector2(8.7f, -2.4f), new Vector2(11f, -9f), new Vector2(13f, -17f),
            new Vector2(21f, -25f), new Vector2(32f, -34f), new Vector2(43f, -43f), new Vector2(53f, -55f),
            new Vector2(62f, -62f), new Vector2(69.5f, -64.5f), new Vector2(74f, -65.8f),
        };   // (it ends some 9 m out from the den's mouth: the den sign, and the leader lying just beyond)
        const int HerdShadows = 3;
        // the goats' ways home through the pen's torn side: between its south-west post and the low end of the hanging
        // rail, 0.8 m, straight through the middle of it; coming from the south and east, and from the north
        static readonly Vector2[] PenWaySouth = { new Vector2(3.5f, 2.9f), new Vector2(3.72f, 3.45f), new Vector2(4.92f, 4.45f), new Vector2(6f, 5.12f) };
        static readonly Vector2[] PenWayNorth = { new Vector2(3.2f, 4.5f), new Vector2(3.45f, 3.6f), new Vector2(4.92f, 4.45f), new Vector2(6f, 5.12f) };

        static Vector2 RotateRel(Vector2 v, float degrees)
        {
            Vector3 r = Quaternion.Euler(0f, degrees, 0f) * new Vector3(v.x, 0f, v.y);
            return new Vector2(r.x, r.z);
        }

        // ---------- the leader's trail (called with the other trails) ----------

        static void BuildEscortTrails(Transform root, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var greyHair = LitMaterial("GB_LeaderHair", new Color(0.52f, 0.46f, 0.42f), log);

            var go = new GameObject("Trail_Leader");
            go.transform.SetParent(root, false);
            go.transform.position = W(LeaderPath[0]);
            var t = go.AddComponent<Trail>();
            t.species = a.wildDog ? a.wildDog : a.jackal;
            t.ageHours = 1f;        // this noon's
            t.printScale = 1.4f;
            t.minPrintOpacity = 1f;
            t.points.Clear();
            foreach (var p in LeaderPath) t.points.Add(W(p));
            var centre = new GameObject("MapCentre_H10").transform;
            centre.SetParent(go.transform, false);
            centre.position = W(new Vector2(40f, -30f));

            var h0 = AddClue(t, "H10_Clue_0_Hair", ClueKind.FurOrTwig, W(new Vector2(4.75f, 3.75f)), 0f,
                "Coarse grey-red hair on the post by the torn rail, where he went by after them. Grey at the tips: the " +
                "old one, the scarred leader from the paddock.", a, 1.5f);
            FurAndTwig(h0.transform, greyHair, a.twig);
            AddClue(t, "H10_Clue_1_Print", ClueKind.Footprint, W(LeaderPath[3]), 0f,
                "Big prints, far apart, over the goats' little hooves: he ran them, south-east, past the paddock.", a, 1.5f);
            AddClue(t, "H10_Clue_2_Print", ClueKind.Footprint, W(LeaderPath[5]), 0f,
                "His prints, walking now, one line. He's going home: toward the woods.", a, 1.5f);
            var h3 = AddClue(t, "H10_Clue_3_Hair", ClueKind.FurOrTwig, W(LeaderPath[7]), 0f,
                "The same grey hair, on a bramble at the edge of the trees.", a, 1.5f);
            FurAndTwig(h3.transform, greyHair, a.twig);
            AddClue(t, "H10_Clue_4_Print", ClueKind.Footprint, W(LeaderPath[8]), 0f,
                "Deep in the woods, his prints, an hour old. Toward the rocks at the far side.", a, 1.5f);
            var den = AddClue(t, "H10_Clue_5_Den", ClueKind.Bed, W(LeaderPath[LeaderPath.Length - 1]), 0f,
                "Bones, and the ground worn bare: the pack's den is just there, in the rocks. He's lying up in its mouth. " +
                "Get the wind in your face and go slowly.", a, 2.2f);
            log.AppendLine($"leader trail: {t.points.Count} points ({go.GetComponentsInChildren<Clue>(true).Length} signs), den at {den.transform.position}");
        }

        // ---------- the goats' spots, the pen, the pack and the leader (called after the navigation mesh is baked) ----------

        static void PlaceEscort(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            Vector3 OnNav(Vector3 p, float r, string what)
            {
                if (NavMesh.SamplePosition(p, out var hit, r, NavMesh.AllAreas)) return hit.position;
                log.AppendLine($"WARNING: escort: {what} {p} is off the navigation mesh");
                return p;
            }
            var old = root.Find("EscortProps");
            if (old) Object.DestroyImmediate(old.gameObject);
            var props = new GameObject("EscortProps").transform;
            props.SetParent(root, false);
            Transform Mark(Transform parent, string name, Vector3 at, Vector3 face)
            {
                var m = new GameObject(name).transform;
                m.SetParent(parent, false);
                face.y = 0f;
                m.SetPositionAndRotation(at, face.sqrMagnitude > 0.001f ? Quaternion.LookRotation(face) : rot);
                return m;
            }

            Vector3 pen = W(PenCentre);
            var penT = Mark(props, "Pen", pen, Vector3.zero);
            penT.rotation = rot;
            var ways = new GameObject("PenWays").transform;
            ways.SetParent(props, false);
            foreach (var (name, points) in new[] { ("South", PenWaySouth), ("North", PenWayNorth) })
            {
                var way = new GameObject(name).transform;
                way.SetParent(ways, false);
                for (int i = 0; i < points.Length; i++)
                    Mark(way, "Point_" + i, i == 0 ? OnNav(W(points[i]), 0.5f, "pen way") : W(points[i]), W(points[Mathf.Min(i + 1, points.Length - 1)]) - W(points[i]));
            }
            var lost = new GameObject("LostAt").transform;
            lost.SetParent(props, false);
            for (int i = 0; i < HerdLostAt.Length; i++)
            {
                Vector3 at = W(HerdLostAt[i]);
                // each stands looking back the way it came, toward the farm
                Mark(lost, "Goat_" + i, at, pen - at);
            }
            Vector3 denAt = OnNav(W(HerdDen + RotateRel(new Vector2(0f, 0.6f), HerdDenFacing)), 3f, "den");
            Mark(props, "Den", denAt, W(HerdDen + RotateRel(new Vector2(0f, 6f), HerdDenFacing)) - denAt);
            Mark(props, "WoodsCentre", W(HerdWoodsCentre), Vector3.zero);

            if (!a.wildDogPrefab || !a.wildDog) { log.AppendLine("WARNING: escort: no wild dog prefab, hunt 10 has no pack"); return; }
            Vector3 park = OnNav(W(HerdWoodsCentre), 8f, "dog park");
            for (int i = 0; i < HerdShadows; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(a.wildDogPrefab, root.gameObject.scene);
                go.name = $"WildDog_H10_{i}";
                go.transform.SetParent(root, true);
                go.transform.position = park + new Vector3(i * 1.3f, 0f, 0f);
                go.transform.localScale = Vector3.one * (0.97f + 0.03f * i);
                SetSettings(go, a.wildDog);
                go.SetActive(false);
            }
            var leader = (GameObject)PrefabUtility.InstantiatePrefab(a.wildDogPrefab, root.gameObject.scene);
            leader.name = "WildDog_Leader_H10";
            leader.transform.SetParent(root, true);
            leader.transform.SetPositionAndRotation(denAt, props.Find("Den").rotation);
            leader.transform.localScale = Vector3.one * 1.12f;
            SetSettings(leader, EnsurePackLeaderBehaviour(a.wildDog, "Behaviour_WildDog_Leader_H10", charges: true, log));
            ScarLeader(leader, log);
            leader.SetActive(false);
            log.AppendLine($"escort: pen {pen}, goats lost {string.Join(", ", HerdLostAt.Select(p => Vector3.Distance(pen, W(p)).ToString("0")))} m out, " +
                           $"den {denAt} ({Vector3.Distance(pen, denAt):0} m), {HerdShadows} shadowing dogs and the leader");
        }

        // ---------- the hunt's data and set-up (called from BuildLaterHuntSetups) ----------

        static HuntSetup BuildEscortSetup(Transform root, Transform session, MentorScript tutorial, StringBuilder log)
        {
            Clue Find(string n) => root.GetComponentsInChildren<Clue>(true).FirstOrDefault(c => c.name == n);
            var h = EnsureAsset<HuntDefinition>(TenthHuntPath, log);
            var m = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_R01_H10.asset", log);
            m.speakerName = "Ranger"; m.farmerName = "Farmer";
            m.mentorPortrait = tutorial.mentorPortrait; m.farmerPortrait = tutorial.farmerPortrait;
            h.mentor = m;
            ConfigureEscortHunt(h, m);
            EditorUtility.SetDirty(h); EditorUtility.SetDirty(m);

            var s = new GameObject("Hunt_R01_H10").AddComponent<HuntSetup>();
            s.transform.SetParent(session, false);
            var trail = root.Find("Trail_Leader");
            var props = root.Find("EscortProps");
            if (!trail || !props) { log.AppendLine("WARNING: escort: no trail or props"); return s; }
            var dogs = Enumerable.Range(0, HerdShadows).Select(i => root.Find($"WildDog_H10_{i}")).Where(x => x).Select(x => x.GetComponent<AnimalBrain>()).ToArray();
            var leaderT = root.Find("WildDog_Leader_H10");
            var leader = leaderT ? leaderT.GetComponent<AnimalBrain>() : null;
            var centre = new GameObject("MapCentre").transform;
            centre.SetParent(s.transform, false);
            centre.position = trail.Find("MapCentre_H10").position;
            s.hunt = h; s.target = leader; s.mapCentre = centre; s.timeOfDay = EnvTimeOfDay.Mode.Day;
            s.opening = OpeningKind.GoatRaid;   // the pack at the pen at noon, the goats into the woods
            s.attackScene = new Clue[0];
            s.killSite = Find("H10_Clue_5_Den");
            s.parts = new[] { trail.gameObject, props.gameObject }.Concat(dogs.Select(d => d.gameObject))
                      .Concat(leader ? new[] { leader.gameObject } : new GameObject[0]).ToArray();

            // the goats: the pen's own three (farm animals: never a part, the other hunts keep them)
            var goats = root.GetComponentsInChildren<Livestock>(true).Where(l => l.name.StartsWith("Goat")).Take(HerdLostAt.Length).ToArray();
            var mode = s.gameObject.AddComponent<Escort>();
            var so = new SerializedObject(mode);
            SetArray(so.FindProperty("goats"), goats.Cast<Object>().ToArray());
            SetArray(so.FindProperty("lostAt"), props.Find("LostAt").Cast<Transform>().Cast<Object>().ToArray());
            so.FindProperty("pen").objectReferenceValue = props.Find("Pen");
            so.FindProperty("penHalf").vector2Value = GoatPenHalf;
            SetArray(so.FindProperty("penWays"), props.Find("PenWays").Cast<Transform>().Cast<Object>().ToArray());
            so.FindProperty("bleat").objectReferenceValue = EnsureGoatBleatCue(log);
            SetArray(so.FindProperty("shadows"), dogs.Cast<Object>().ToArray());
            so.FindProperty("snarl").objectReferenceValue = audioAssets?.wildDogSnarl;
            so.FindProperty("packCall").objectReferenceValue = audioAssets?.wildDogCall;
            so.FindProperty("den").objectReferenceValue = props.Find("Den");
            so.ApplyModifiedPropertiesWithoutUndo();

            if (goats.Length < HerdLostAt.Length || dogs.Length < HerdShadows || !leader || !s.killSite)
                log.AppendLine($"WARNING: hunt 10: goats {goats.Length}, dogs {dogs.Length}, leader {(bool)leader}, den sign {(bool)s.killSite}");
            log.AppendLine($"hunt 10: the pack leader, {goats.Length} goats to bring home, {dogs.Length} dogs shadowing");
            return s;
        }

        static Game.Core.Audio.SoundCue EnsureGoatBleatCue(StringBuilder log)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/Livestock/SFX_GoatBleat.mp3");
            if (!clip) { log.AppendLine("WARNING: no goat bleat clip"); return null; }
            var mixer = audioAssets != null ? audioAssets.mixer : null;
            return Cue("Cue_Goat_Bleat", c =>
            {
                c.clips = new[] { clip };
                c.output = mixer ? mixer.FindMatchingGroups("Animals").FirstOrDefault() : null;
                c.volume = 0.85f; c.minDistance = 6f; c.maxDistance = 90f; c.priority = 30;
                c.pitch = new Vector2(0.9f, 1.12f); c.placeholderFor = "";
            }, log);
        }

        static void ConfigureEscortHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H10";
            h.title = "The pack leader";
            h.targetName = "the scarred leader";
            h.predator = "WildDog";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_WildDog.png");
            h.summary = "The scarred leader ran the goats into the woods. Find them with the dog, bring them home past the pack, then end it.";
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.GoatsSafe), new HuntGoal(GoalKind.UnderTime, 900f) };
            h.pointFirstSign = false;
            h.guided = false; h.readSignsOnStep = true; h.rescueAfterKill = false;
            h.surveyWaitHours = 0f;
            h.stalkDistance = 30f;
            h.windDriftAt100m = 0f;
            h.briefing =
                "The scarred one came back, in broad daylight this time, with two of his dogs. They rushed the pen, and the " +
                "goats broke out through its torn side and ran for the woods, south-east, past the paddock.\n\n" +
                "Take the dog: send it and it'll find them, one at a time. Walk up to a goat and it will follow you home. " +
                "His dogs will be about in the trees: if one comes for the goats, a shot will drive it off. When all three " +
                "are back in the pen, go after him. And watch yourself: wounded, that one will turn on you.";
            h.herdTitle = "Bring the goats home";
            h.herdDetail = "Goats home {found} of {total}";
            h.herdLabel = "Goat";
            h.penLabel = "Pen";
            h.trackTitle = "Track the leader";
            h.trackDetail = "Signs found {found} of {total}";
            h.stalkTitle = "The leader is close";
            h.stalkDetail = "Wind in your face. Stay low and go slowly.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Carefully: a wounded leader turns.";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One shot, at his den. The scarred leader is down, and the pack is finished on this farm. The meadow is quiet.";
            h.killTitle = "The leader is down";
            h.killText = "The scarred leader is down and the goats are home. A shot to the heart and lungs would have been quicker.";
            h.escapedTitle = "He got away";
            h.escapedText = "The scarred leader slipped away through the woods. He'll be back. Keep the wind in your face, and go slower near the den.";

            m.opening = Say("Take the dog. Bring them home, all three.", MentorSpeaker.Farmer);
            m.herd = Say("Send the dog. It'll find them for you.");
            m.track = Say("All three home. Now him: his tracks go back into the woods.");
            m.stalk = Say("The den's close. Slowly now. Keep the wind in your face.");
            m.followBlood = Say("He's hit. Careful. A wounded leader turns on you.");
            m.events = new List<MentorScript.EventLine>
            {
                Event("goat_1", "There's one. Walk her home: she'll follow you."),
                Event("goat_2", "Another one. They'll follow in a line."),
                Event("goat_last", "That's the last one. Home now."),
                Event("home_1", "One home. Two to find."),
                Event("home_2", "Two home. One left out there."),
                Event("home_some", "Keep going: the others are behind you.", repeat: true),
                Event("shadow_1", "Look, in the trees. One of his dogs, keeping pace with us."),
                Event("shadow", "Another dog. Off to the side, watch it.", repeat: true),
                Event("rush", "Here it comes, at the goats!", repeat: true),
                Event("bitten", "It got to her! She's all right, but keep it off them.", repeat: true),
                Event("driven_off", "That turned it. Keep them moving.", repeat: true),
                Event("dog_down", "One less in his pack.", repeat: true),
                Event("all_home", "All three, safe in the pen."),
            };
            m.firstSign = new List<MentorScript.SignLine>
            {
                Sign(ClueKind.FurOrTwig, "Grey at the tips. That's him."),
                Sign(ClueKind.Footprint, "His prints. Bigger than the others'."),
                Sign(ClueKind.Bed, "Their den. He's in there."),
                Sign(ClueKind.BloodTrail, "Blood. Go slow: he'll be waiting."),
            };
            m.investigate = Say(""); m.investigateHint = Say("");
            m.runningPrint = Say("Wide apart. Running.");
            m.livePrint = Say("");
            m.mapHint = Say("");
            m.senseHint = Say("Lost his tracks? Hunter Sense shows the next sign.");
            m.senseHintAfterSeconds = 60f;
            m.firstScope = Say("Easy. Breathe out, then squeeze.");
            m.alarmPredator = Say(""); m.alarmScold = Say("");
            m.alarmHunter = Say("You flushed those birds. He'll have heard.");
            m.miss = Say(""); m.wounded = Say(""); m.fled = Say("");
            m.rescue = Say(""); m.medicine = Say(""); m.treat = Say(""); m.predatorFirst = Say(""); m.wrongTrail = Say("");
            m.minGapSeconds = 1.5f;
        }
    }
}
