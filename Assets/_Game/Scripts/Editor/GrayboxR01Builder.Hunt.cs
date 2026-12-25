using System.Linq;
using System.Text;
using Game.Animals;
using Game.Hunt;
using Game.Player;
using Game.Tracking;
using Game.UI;
using Game.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The first hunt as data (plan section 6, "The hunt chain"): its HuntDefinition, the attack scene at the goat
    /// pen (the Investigate step), the HuntSession that runs the chain, and the briefing and result cards.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string HuntsDataDir = Data + "/Hunts";
        const string FirstHuntPath = HuntsDataDir + "/Hunt_R01_01_GoatPen.asset";
        const string SecondHuntPath = HuntsDataDir + "/Hunt_R01_02_SheepThief.asset";

        // The goat pen, east of the camp (spawn-relative x right, z forward); its broken side faces the trail start.
        static readonly Vector2 PenCentre = new Vector2(7f, 6f);
        const float PenHalf = 2f;

        // ---------- attack scene (built with the trail, so its signs are on the wolf's trail) ----------

        static void BuildAttackScene(Transform root, Trail trail, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var pen = new GameObject("GoatPen").transform;
            pen.SetParent(root, false);
            pen.SetPositionAndRotation(W(PenCentre), rot);
            farmMats = EnsureFarmMaterials(log);
            BuildGoatPenTimber(pen, farmMats, log);   // natural timber (owner, 2026-11-27: the grey-box boards looked plain)
            float h = PenHalf;

            // the signs: marks on the broken board, then the drag marks out of the gap toward the trail
            Vector3 board = pen.TransformPoint(new Vector3(-h - 0.5f, 0f, -1f));
            AddClue(trail, "Clue_0a_PenMarks", ClueKind.ClawMarks, GroundPoint(board), 0f,
                "Fresh bite and claw marks on the torn board. The tooth holes are about 4 cm apart, too wide for a fox " +
                "or a jackal: a wolf. It forced the boards and took a young goat.", a, 1.4f);

            Vector3 gap = pen.TransformPoint(new Vector3(-h - 0.8f, 0f, -0.8f));
            Vector3 start = trail.points[0];
            Vector3 mid = Vector3.Lerp(gap, start, 0.5f);
            var drag = AddClue(trail, "Clue_0b_DragMarks", ClueKind.DragMarks, GroundPoint(mid), 0f,
                "A wide scuffed line with goat hair in it, leading away from the pen to the south-west. " +
                "The wolf dragged the goat this way: its prints start where the line ends.", a, 1.4f);
            Vector3 dir = start - gap; dir.y = 0f;
            drag.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir : Vector3.forward);
            GroundDecal(drag.transform, "Streak", a.drag, new Vector2(0.9f, dir.magnitude + 1.5f));
            log.AppendLine("attack scene: goat pen with 2 signs");
        }

        // A wide scuff with a few long streaks, dark earth with goat hair tones.
        static byte[] MakeDragMarks()
        {
            const int w = 64, hgt = 256;
            var rng = new System.Random(5);
            var streaks = Enumerable.Range(0, 6).Select(_ => (x: 0.25f + (float)rng.NextDouble() * 0.5f, width: 0.03f + (float)rng.NextDouble() * 0.06f, strength: 0.4f + (float)rng.NextDouble() * 0.5f)).ToArray();
            var px = new Color[w * hgt];
            for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / hgt;
                float ends = SmoothEdge(0f, 0.12f, v) * SmoothEdge(1f, 0.85f, v);
                float a = 0.42f * (1f - SmoothEdge(0.25f, 0.5f, Mathf.Abs(u - 0.5f)));   // the wide scuff (0.25: lost on grass)
                foreach (var s in streaks)
                {
                    float wobble = Mathf.Sin(v * 9f + s.x * 20f) * 0.02f;
                    a = Mathf.Max(a, s.strength * (1f - SmoothEdge(0f, s.width, Mathf.Abs(u - s.x - wobble))));
                }
                px[y * w + x] = new Color(0.16f, 0.12f, 0.08f, Mathf.Clamp01(a * ends));
            }
            return PngRect(px, w, hgt);
        }

        // ---------- hunt session in the scene ----------

        static void BuildHuntSession(Transform root, GameObject player, StringBuilder log)
        {
            EnsureFolder(HuntsDataDir);
            var hunt = EnsureAsset<HuntDefinition>(FirstHuntPath, log);
            var wolf = root.GetComponentsInChildren<AnimalBrain>(true).FirstOrDefault(b => b.name == "Wolf");
            var wolf2 = root.GetComponentsInChildren<AnimalBrain>(true).FirstOrDefault(b => b.name == "Wolf_H02");
            Clue Find(string n) => root.GetComponentsInChildren<Clue>(true).FirstOrDefault(c => c.name == n);
            // the mentor talks the player through the first hunts (tracking stage 1)
            var mentor = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_FirstHunts.asset", log);
            if (!hunt.mentor) { hunt.mentor = mentor; EditorUtility.SetDirty(hunt); }
            ConfigureTutorialHunt(hunt, mentor, log);

            var go = new GameObject("HuntSession");
            go.transform.SetParent(root, false);
            var session = go.AddComponent<HuntSession>();
            var voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            if (audioAssets != null && audioAssets.mixer) voice.outputAudioMixerGroup = audioAssets.mixer.FindMatchingGroups("Voice").FirstOrDefault();
            SetRefs(go.AddComponent<MentorDirector>(), ("session", session), ("voice", voice));
            SetRefs(go.AddComponent<HuntGuide>(), ("session", session));
            SetRefs(session, ("hunt", hunt), ("target", wolf), ("killSite", Find("Clue_5_KillSite")));
            var so = new SerializedObject(session);
            SetArray(so.FindProperty("attackScene"), new Object[] { Find("Clue_0a_PenMarks"), Find("Clue_0b_DragMarks") });
            SetArray(so.FindProperty("pauseInMenus"), new Object[] { player.GetComponent<FirstPersonController>(), player.GetComponent<WeaponController>() });

            // the region's hunts, in story order: the tutorial at the goat pen, then the sheep thief
            var hunt2 = EnsureAsset<HuntDefinition>(SecondHuntPath, log);
            var mentor2 = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_R01_Hunts.asset", log);
            if (hunt2.mentor != mentor2) { hunt2.mentor = mentor2; EditorUtility.SetDirty(hunt2); }
            ConfigureSecondHunt(hunt2, mentor2, mentor, log);
            var trail1 = root.Find("Trail_Wolf"); var trail2 = root.Find("Trail_Wolf2");
            HuntSetup Setup(string name, HuntDefinition h, AnimalBrain target, Clue[] scene, Clue kill, Vector3 mapCentre, params GameObject[] parts)
            {
                var s = new GameObject(name).AddComponent<HuntSetup>();
                s.transform.SetParent(go.transform, false);
                var centre = new GameObject("MapCentre").transform;
                centre.SetParent(s.transform, false);
                centre.position = mapCentre;
                s.hunt = h; s.target = target; s.attackScene = scene; s.killSite = kill; s.mapCentre = centre;
                s.parts = parts.Where(p => p).ToArray();
                return s;
            }
            var tracking = root.GetComponentInChildren<TrackingSystem>(true);
            var setup1 = Setup("Hunt_R01_H01", hunt, wolf, new[] { Find("Clue_0a_PenMarks"), Find("Clue_0b_DragMarks") }, Find("Clue_5_KillSite"),
                tracking ? tracking.transform.position : Vector3.zero, trail1 ? trail1.gameObject : null, wolf ? wolf.gameObject : null);
            var centre2 = trail2 ? trail2.Find("MapCentre_H02") : null;
            var setup2 = Setup("Hunt_R01_H02", hunt2, wolf2, new[] { Find("H2_Clue_0a_FenceMarks"), Find("H2_Clue_0b_Tuft") }, Find("H2_Clue_4_KillSite"),
                centre2 ? centre2.position : Vector3.zero, trail2 ? trail2.gameObject : null, wolf2 ? wolf2.gameObject : null);
            EnsureDawnPreset(log);
            setup1.timeOfDay = EnvTimeOfDay.Mode.Night;   // owner 2026-12-04: the tutorial is played in the intro's own time, at night
            // after the kill: the wounded goat, its bed in the shelter, the medicine on the porch
            var kill1 = Find("Clue_5_KillSite");
            var player0 = player.transform;
            var rescue = BuildRescueProps(root, player0.position - Vector3.up * 0.05f, Quaternion.Euler(0f, player0.eulerAngles.y, 0f),
                                          kill1 ? kill1.transform.position : Vector3.zero, log);
            setup1.rescueAnimal = rescue.kid; setup1.homeSpot = rescue.home; setup1.returnSpot = rescue.ret; setup1.medicine = rescue.medicine;
            setup1.parts = setup1.parts.Concat(new[] { rescue.kid.gameObject, rescue.medicine.gameObject }).ToArray();
            setup2.timeOfDay = EnvTimeOfDay.Mode.Day;
            // after the kill: the lamb from the day raid, alive; carried home to its mother in the paddock (no treatment)
            var kill2 = Find("H2_Clue_4_KillSite");
            var lamb = BuildLambProps(root, player0.position - Vector3.up * 0.05f, Quaternion.Euler(0f, player0.eulerAngles.y, 0f),
                                      kill2 ? kill2.transform.position : Vector3.zero, log);
            setup2.rescueAnimal = lamb.lamb; setup2.homeSpot = lamb.home; setup2.returnSpot = lamb.ret; setup2.mother = lamb.mother;
            setup2.parts = setup2.parts.Concat(new[] { lamb.lamb.gameObject }).ToArray();
            var later = BuildLaterHuntSetups(root, go.transform, mentor, log);   // hunts 3 to 5 (M3)
            // their rescues (owner, 2026-12-11): the hen home to the run, water for the lamb, the calf led home and vaccinated
            ConfigureLaterRescues(root, player0.position - Vector3.up * 0.05f, Quaternion.Euler(0f, player0.eulerAngles.y, 0f),
                                  later.ElementAtOrDefault(0), later.ElementAtOrDefault(1), later.ElementAtOrDefault(2), rescue.medicine, log);
            ConfigureFoxGrassRescue(root, later, log);   // hunt 9's hen, home as hunt 3's
            var daily = BuildDailyHuntSetup(root, go.transform, mentor, log);   // the daily hunt (M4), played only when asked for
            SetArray(so.FindProperty("hunts"), new Object[] { setup1, setup2 }.Concat(later).Concat(new Object[] { daily }).ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            // the trail camera (M4): left at the kill site after a won hunt; it photographs the predators the scene has
            var shooter = go.AddComponent<TrailCamShooter>();
            string[] camSpecies = { "Wolf", "Fox", "Jackal", "WildDog" };
            string[] camAnimals = { "Daily_Wolf", "Daily_Fox", "Daily_Jackal", "WildDog_H07_0" };
            var camPrefabs = camAnimals.Select(n => root.Find(n)).Select(t => t ? PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) : null).ToArray();
            for (int i = 0; i < camPrefabs.Length; i++) if (!camPrefabs[i]) log.AppendLine($"WARNING: trail camera: no {camSpecies[i]} prefab");
            var camSo = new SerializedObject(shooter);
            var camNames = camSo.FindProperty("species");
            camNames.arraySize = camSpecies.Length;
            for (int i = 0; i < camSpecies.Length; i++) camNames.GetArrayElementAtIndex(i).stringValue = camSpecies[i];
            SetArray(camSo.FindProperty("prefabs"), camPrefabs.Cast<Object>().ToArray());
            camSo.FindProperty("placedSound").objectReferenceValue = audioAssets?.trailCamPlaced;
            camSo.ApplyModifiedPropertiesWithoutUndo();

            // "Hunt again" reloads the scene, which needs it in the build list
            GameScenes.ApplyToBuildSettings();
            log.AppendLine($"hunt session: {hunt.huntId} \"{hunt.title}\", target {(wolf ? wolf.name : "MISSING")}");
        }

        // The goat pen is the tutorial (plan section 10, first session; owner decision 2026-12-02 after the first
        // playtest, where 4 of 6 testers did not know what to do and called the text "information bombardment"):
        // guided, short lines, one action each, the farmer's own voice at the start. Written on every build so the
        // assets always match this text.
        static void ConfigureTutorialHunt(HuntDefinition hunt, MentorScript m, StringBuilder log)
        {
            hunt.guided = true;
            // M3: the board and briefing; three easy goals for the tutorial (the guide shows the way, the shot is the skill)
            hunt.predator = "Wolf";
            hunt.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Wolf.png");
            hunt.summary = "A wolf broke into the goat pen at night and carried off a young goat.";
            hunt.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.AllSigns), new HuntGoal(GoalKind.OneShot) };
            hunt.readSignsOnStep = true;   // owner 2026-12-03: walk into the ring, the card opens
            // owner 2026-12-04: after the kill, carry the wounded goat home, fetch the medicine, treat it
            hunt.rescueAfterKill = true;
            hunt.rescueTitle = "Rescue the goat";
            hunt.rescueDetail = "Walk to it to carry it home.";
            hunt.medicineTitle = "Fetch the medicine";
            hunt.medicineDetail = "The box on the farmhouse porch.";
            hunt.treatTitle = "Treat the goat";
            hunt.treatDetail = "Take the medicine to the shelter.";
            hunt.cleanKillText = "One clean shot, and the young goat is back on its feet. The farm is safe.";
            hunt.killText = "The wolf is down and the young goat is back on its feet. A shot behind the shoulder would have been quicker.";
            hunt.briefing =
                "A wolf has just broken into the goat pen and carried off a young goat. It may still be alive.\n\n" +
                "Read the signs at the pen, follow the wolf's tracks, and stop it with one clean shot. The ranger will show you how.";
            hunt.investigateTitle = "Read the broken pen";
            hunt.investigateDetail = "Signs read {found} of {total}";
            hunt.trackTitle = "Follow the wolf's tracks";
            hunt.trackDetail = "Signs found {found} of {total}";
            hunt.stalkTitle = "The wolf is close";
            hunt.stalkDetail = "Crouch, move slowly, wind in your face.";
            hunt.followBloodTitle = "Follow the blood";
            hunt.followBloodDetail = "It is hurt and slowing down.";   // (objective lines fit about 40 characters)
            EditorUtility.SetDirty(hunt);

            MentorLine L(string text, MentorSpeaker who = MentorSpeaker.Mentor) => new MentorLine(text, who);
            m.speakerName = "Ranger";
            m.opening = L("It took one of the young goats. It can't have gone far.", MentorSpeaker.Farmer);
            // after the night intro (or without it, when it was skipped or seen before): the morning after
            m.opening = L("It took one of the young goats last night. I'm going after it.", MentorSpeaker.Farmer);
            // the coach banner says what to press; the ranger says why
            m.investigate = L("Easy now. Before we chase anything, let's see what it left at the pen.");
            m.investigateHint = L("See the glowing ring by the broken boards? Walk into it.");
            m.track = L("It went this way. Follow the line of prints. The marker shows the next sign.");
            m.stalk = L("The wolf is near. Crouch, move slowly, and keep the wind in your face.");
            m.followBlood = L("It's hit! Follow the blood drops. It won't get far.");
            m.firstSign = new System.Collections.Generic.List<MentorScript.SignLine>
            {
                new MentorScript.SignLine { kind = ClueKind.ClawMarks, line = L("Tooth marks, too wide for a fox. A wolf did this.") },
                new MentorScript.SignLine { kind = ClueKind.DragMarks, line = L("It dragged the goat out this way. Its prints start where the marks end.") },
                new MentorScript.SignLine { kind = ClueKind.Footprint, line = L("A wolf print. The toes point the way it went.") },
                new MentorScript.SignLine { kind = ClueKind.KillSite, line = L("The goat! It's alive. The wolf is right here: get low.") },
                new MentorScript.SignLine { kind = ClueKind.BloodTrail, line = L("Fresh blood. It's close. Watch the bushes.") },
            };
            m.runningPrint = L("");       // the tutorial teaches one thing at a time: print speed and age come later
            m.livePrint = L("");
            m.mapHint = L("Every sign you read draws more of the trail on your map.");
            m.senseHint = L("Lost the trail? Tap Sense. It lights up the trail ahead and the nearest sign.");
            m.senseHintAfterSeconds = 25f;
            m.firstScope = L("Aim just behind the shoulder. Hold your breath, then fire.");
            m.alarmPredator = L("");
            m.alarmScold = L("");
            m.alarmHunter = L("Careful. Birds flying up warn the wolf. Crouch near bushes.");
            m.miss = L("Missed. Stay calm, breathe, and aim again.");
            m.wounded = L("");            // the Follow the blood step says it
            m.fled = L("It ran, but not far. Follow the marker, slowly, and stay low.");
            m.rescue = L("Well done. And look: the goat is alive! It's hurt. Carry it home.");
            m.medicine = L("There's medicine in the box on the farmhouse porch. Fetch it.");
            m.treat = L("Good. Now give the goat its injection. It's in the shelter.");
            m.minGapSeconds = 1.5f;
            // the painted portraits (plan IMG-15), when the owner has saved them into the portrait folder
            m.farmerPortrait = PortraitSprite("P_Farmer.png", log) ?? m.farmerPortrait;
            m.mentorPortrait = PortraitSprite("P_Ranger.png", log) ?? m.mentorPortrait;
            EditorUtility.SetDirty(m);
            log.AppendLine("tutorial hunt: guided, short lines, farmer opening line");
        }

        // The second hunt (owner, 2026-12-03: "Hunt again" only replayed the tutorial, and Gate B asks whether players
        // want another). The real game: no marker, no coach, a sharper wolf. Signs still read when walked into. The ranger
        // speaks less: he names what a sign means, not which button to press. It follows the day raid straight on, so
        // its signs are minutes old, and the lamb the wolf took is alive at the kill site (owner, 2026-12-08): after the
        // kill it is carried home to its mother. Written on every build.
        static void ConfigureSecondHunt(HuntDefinition h, MentorScript m, MentorScript tutorial, StringBuilder log)
        {
            h.huntId = "R01_H02";
            h.title = "The sheep thief";
            h.targetName = "the wolf";
            h.guided = false;
            // M3: the board and briefing; the goals ask for the skills this hunt teaches (time: tune from playtest data)
            h.predator = "Wolf";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Wolf.png");
            h.summary = "In broad daylight, a wolf jumped the sheep paddock and took a lamb.";
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.UnderTime, 480f), new HuntGoal(GoalKind.NoMiss) };
            h.pointFirstSign = true;   // owner, 2026-12-10: only the first sign is pointed at
            h.readSignsOnStep = true;
            h.briefing =
                "Two days later, in broad daylight, another wolf jumped the sheep paddock and carried off a lamb. It may still be alive.\n\n" +
                "No marker this time. Read the signs at the fence, follow the tracks, and use Hunter Sense or the map when " +
                "you lose them. This wolf is warier: stay low, move slowly, keep the wind in your face.";
            h.investigateTitle = "Check the sheep paddock";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Track the wolf";
            h.trackDetail = "Signs found {found} of {total}";
            h.stalkTitle = "The wolf is near";
            h.stalkDetail = "Stay low. Wind in your face.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Careful: a hurt wolf may charge.";
            h.rescueAfterKill = true;
            h.rescueTitle = "Save the lamb";
            h.rescueLabel = "Lamb";
            h.rescueDetail = "Walk to it to carry it home.";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One clean shot, and the lamb is back with its mother. You tracked the wolf on your own.";
            h.killTitle = "The wolf is down";
            h.killText = "The wolf is down and the lamb is back with its mother. A shot just behind the shoulder would have been quicker.";
            h.escapedTitle = "It got away";
            h.escapedText = "The wolf got away, and the lamb is still out there. Come in slower and from downwind, and wait for a clear shot.";
            h.stalkDistance = 30f;
            EditorUtility.SetDirty(h);

            MentorLine L(string text, MentorSpeaker who = MentorSpeaker.Mentor) => new MentorLine(text, who);
            m.speakerName = "Ranger";
            m.farmerName = "Farmer";
            m.mentorPortrait = tutorial.mentorPortrait;
            m.farmerPortrait = tutorial.farmerPortrait;
            m.opening = L("It's got the lamb. If I'm quiet, I can still get it back.", MentorSpeaker.Farmer);
            m.investigate = L("Start at the fence. See what it left you.");
            m.investigateHint = L("Walk along the paddock's east fence. That's where it got out.");
            m.track = L("Now its tracks. No marker this time, so look closely.");
            m.stalk = L("It's close. Low and slow, wind in your face.");
            m.followBlood = L("It's hit. Follow the blood, and stay ready: a hurt wolf can turn on you.");
            m.firstSign = new System.Collections.Generic.List<MentorScript.SignLine>
            {
                new MentorScript.SignLine { kind = ClueKind.ClawMarks, line = L("Wool on the rail, scrapes below. It jumped out here with the lamb.") },
                new MentorScript.SignLine { kind = ClueKind.FurOrTwig, line = L("Grey hair with the wool. Same wolf, going south-east.") },
                new MentorScript.SignLine { kind = ClueKind.Scat, line = L("Its droppings, still wet. It's only minutes ahead of us.") },
                new MentorScript.SignLine { kind = ClueKind.Footprint, line = L("A fresh print, the edges still sharp. The toes point the way.") },
                new MentorScript.SignLine { kind = ClueKind.KillSite, line = L("The lamb! It's alive. The wolf is right by it: get low.") },
                new MentorScript.SignLine { kind = ClueKind.BloodTrail, line = L("Blood. Watch the bushes.") },
            };
            m.runningPrint = L("See how far apart these are? It was running here.");
            m.livePrint = L("These are fresh, minutes old. Slow down, and check the wind.");
            m.mapHint = L("");
            m.senseHint = L("Lost the tracks? Hunter Sense lights up the trail ahead.");
            m.senseHintAfterSeconds = 40f;
            m.firstScope = L("Breathe out, hold it, then squeeze.");
            m.alarmPredator = L("Birds going up over there. Something's moving.");
            m.alarmScold = L("That bird is scolding something on the ground. Could be our wolf.");
            m.alarmHunter = L("You flushed those birds. Every animal near here heard it.");
            m.miss = L("Missed. Stay calm. Wait for a clear shot.");
            m.wounded = L("");
            m.fled = L("It ran. Its fresh prints will lead you to it. Go slower this time.");
            m.rescue = L("Good shot. And the lamb is alive! Carry it home to its mother.");
            m.minGapSeconds = 2f;
            EditorUtility.SetDirty(m);
            log.AppendLine("second hunt: R01_H02 \"The sheep thief\", unguided, sharper wolf");
        }

        const string PortraitDir = "Assets/_Game/Art/UI/Portraits";

        // A portrait image saved in Art/UI/Portraits, imported as a UI sprite (512 px is plenty for the 108 px frame).
        static Sprite PortraitSprite(string file, StringBuilder log)
        {
            string path = PortraitDir + "/" + file;
            if (!System.IO.File.Exists(path)) return null;
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti && (ti.textureType != TextureImporterType.Sprite || ti.maxTextureSize != 512))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 512;
                ti.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite) log.AppendLine("portrait " + file);
            return sprite;
        }

        static void SetArray(SerializedProperty p, Object[] values)
        {
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        // ---------- guidance (the tutorial hunt) ----------

        // The guide marker (a diamond with the distance, an arrow at the screen edge) and the step-by-step HUD: each
        // control shows from the step that teaches it. Both only act in guided hunts (HuntDefinition.guided).
        static void AddGuidanceHud(RectTransform root, RectTransform safe, Font font)
        {
            var area = NewRect("GuideMarker", safe);
            Stretch(area);
            var group = area.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;
            var marker = NewRect("Marker", area);
            Anchor(marker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            var diamondRect = NewRect("Diamond", marker);
            Anchor(diamondRect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            diamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var diamond = diamondRect.gameObject.AddComponent<Image>();
            diamond.raycastTarget = false;
            var outline = diamondRect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f); outline.effectDistance = new Vector2(2f, -2f);
            var arrowPivot = NewRect("ArrowPivot", marker);
            Anchor(arrowPivot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            var arrowRect = NewRect("Arrow", arrowPivot);
            Anchor(arrowRect, new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(34f, 34f));
            var arrow = arrowRect.gameObject.AddComponent<ArrowGraphic>();
            arrow.color = new Color(0.95f, 0.72f, 0.25f); arrow.raycastTarget = false;
            var label = NewText("Label", marker, font, "", 30, Color.white, TextAnchor.UpperCenter);
            label.fontStyle = FontStyle.Bold;
            var lr = label.rectTransform;
            Anchor(lr, new Vector2(0.5f, 0.5f), new Vector2(0f, -42f), new Vector2(260f, 40f));
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f); shadow.effectDistance = new Vector2(2f, -2f);
            SetRefs(area.gameObject.AddComponent<GuideMarkerView>(),
                ("group", group), ("marker", marker), ("diamond", diamond), ("arrow", arrowPivot), ("label", label));

            // each control from the step that teaches it (move, look, the objective, Inspect and the mentor always)
            GameObject Safe(string n) { var t = safe.Find(n); return t ? t.gameObject : null; }
            var entries = new (string name, HuntStage from)[]
            {
                ("HunterSense", HuntStage.Track), ("MapButton", HuntStage.Track),
                ("CrouchButton", HuntStage.Stalk), ("NoiseMeter", HuntStage.Stalk), ("Wind", HuntStage.Stalk),
                ("AlarmIndicator", HuntStage.Stalk), ("FireButton", HuntStage.Stalk), ("ScopeButton", HuntStage.Stalk),
                ("ReloadButton", HuntStage.Stalk), ("BreathButton", HuntStage.Stalk), ("Ammo", HuntStage.Stalk),
            };
            var view = root.gameObject.AddComponent<GuidedHudView>();
            var so = new SerializedObject(view);
            var list = so.FindProperty("entries");
            int count = 0;
            list.arraySize = entries.Length;
            foreach (var (n, from) in entries)
            {
                var go = Safe(n);
                if (!go) continue;
                var el = list.GetArrayElementAtIndex(count++);
                el.FindPropertyRelative("target").objectReferenceValue = go;
                el.FindPropertyRelative("from").enumValueIndex = (int)from;
            }
            list.arraySize = count;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // The tutorial coach: one instruction at a time across the top (under the wind panel and the alarm compass),
        // an arrow at the control it is about, a sliding arrow for "swipe to look", and "Skip tips".
        static void AddCoachHud(RectTransform root, RectTransform safe, Font font)
        {
            Color amber = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
            Color parchment = new Color32(0xEF, 0xE4, 0xCC, 0xFF);
            var coach = NewRect("Coach", safe);
            Stretch(coach);

            var bannerRect = NewRect("Banner", coach);
            Anchor(bannerRect, new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(1120f, 66f));   // under the alarm compass, over the ranger's subtitle
            var bg = bannerRect.gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.05f, 0.78f); bg.raycastTarget = false;
            var group = bannerRect.gameObject.AddComponent<CanvasGroup>();
            var text = NewText("Text", bannerRect, font, "", 34, Color.white, TextAnchor.MiddleCenter);
            text.fontStyle = FontStyle.Bold;
            Fill(text.rectTransform, new Vector2(20f, 0f), new Vector2(-170f, 0f));
            var skipRect = NewRect("Skip", bannerRect);
            skipRect.anchorMin = new Vector2(1f, 0f); skipRect.anchorMax = Vector2.one; skipRect.pivot = new Vector2(1f, 0.5f);
            skipRect.anchoredPosition = new Vector2(-8f, 0f); skipRect.sizeDelta = new Vector2(150f, -12f);
            var skipImg = skipRect.gameObject.AddComponent<Image>();
            skipImg.color = new Color(1f, 1f, 1f, 0.12f);
            var skip = skipRect.gameObject.AddComponent<Button>(); skip.targetGraphic = skipImg;
            var skipLabel = NewText("Label", skipRect, font, "Skip tips", 24, parchment, TextAnchor.MiddleCenter);
            Stretch(skipLabel.rectTransform);

            RectTransform Arrow(string name, Vector2 size)
            {
                var r = NewRect(name, coach);
                Anchor(r, new Vector2(0.5f, 0.5f), Vector2.zero, size);
                r.gameObject.AddComponent<CanvasRenderer>();
                var a = r.gameObject.AddComponent<ArrowGraphic>();
                a.color = amber; a.raycastTarget = false;
                var sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.6f); sh.effectDistance = new Vector2(3f, -3f);
                return r;
            }
            var pointer = Arrow("Pointer", new Vector2(92f, 116f));
            var swipe = Arrow("Swipe", new Vector2(104f, 130f));

            RectTransform Ctl(string n) => (RectTransform)safe.Find(n);
            var view = coach.gameObject.AddComponent<TutorialCoachView>();
            SetRefs(view, ("banner", group), ("bannerText", text), ("skipButton", skip), ("area", safe), ("pointer", pointer), ("swipe", swipe),
                ("moveStick", Ctl("MoveStick")), ("lookArea", Ctl("LookArea")), ("mapButton", Ctl("MapButton")),
                ("crouchButton", Ctl("CrouchButton")), ("scopeButton", Ctl("ScopeButton")), ("fireButton", Ctl("FireButton")),
                ("map", safe.GetComponentInChildren<MapPanelView>(true)),
                ("windCheckerButton", Ctl("WindChecker/Button")), ("callButton", Ctl("PredatorCall/Button")));
        }

        // ---------- briefing and result cards ----------

        static void AddHuntFlowHud(RectTransform root, Font font, Color parchment, Color forest)
        {
            Color ink = new Color32(0x24, 0x2A, 0x22, 0xFF);
            Color amber = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
            // the mentor's subtitle, under the hunt message and clear of the clue card
            var safe = (RectTransform)root.Find("SafeArea");
            var sub = NewRect("Mentor", safe);
            Anchor(sub, new Vector2(0.5f, 1f), new Vector2(0f, -285f), new Vector2(1180f, 132f));
            var subBg = sub.gameObject.AddComponent<Image>();
            subBg.color = new Color(0.08f, 0.1f, 0.07f, 0.72f); subBg.raycastTarget = false;
            var subGroup = sub.gameObject.AddComponent<CanvasGroup>();
            subGroup.blocksRaycasts = false; subGroup.interactable = false;
            var who = NewText("Speaker", sub, font, "Ranger", 26, amber, TextAnchor.UpperLeft);
            who.fontStyle = FontStyle.Bold;
            Fill(who.rectTransform, new Vector2(24f, 92f), new Vector2(-24f, -8f));
            var said = NewText("Line", sub, font, "", 32, parchment, TextAnchor.UpperLeft);
            said.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fill(said.rectTransform, new Vector2(24f, 8f), new Vector2(-24f, -42f));
            // the speaker's portrait at the left (shown when the speaker has one; the text moves right of it)
            var frame = NewRect("Portrait", sub);
            frame.anchorMin = frame.anchorMax = new Vector2(0f, 0.5f);
            frame.pivot = new Vector2(0f, 0.5f);
            frame.anchoredPosition = new Vector2(12f, 0f);
            frame.sizeDelta = new Vector2(108f, 108f);
            var frameImage = frame.gameObject.AddComponent<Image>();
            frameImage.color = amber; frameImage.raycastTarget = false;
            var pic = NewRect("Picture", frame);
            Fill(pic, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            var picImage = pic.gameObject.AddComponent<Image>();
            picImage.preserveAspect = true; picImage.raycastTarget = false;
            frame.gameObject.SetActive(false);
            var mentorView = sub.gameObject.AddComponent<MentorView>();
            SetRefs(mentorView, ("group", subGroup), ("speaker", who), ("line", said), ("portrait", picImage), ("portraitFrame", frame.gameObject));
            var mso = new SerializedObject(mentorView);
            SetArray(mso.FindProperty("textBlocks"), new Object[] { who.rectTransform, said.rectTransform });
            mso.ApplyModifiedPropertiesWithoutUndo();

            var others = root.Cast<Transform>().Select(t => t.gameObject).ToArray();   // the hunt HUD, hidden under a card

            var flow = NewRect("HuntFlow", root);
            Stretch(flow);

            RectTransform Card(string name, Vector2 size)
            {
                var screen = NewRect(name, flow);
                Stretch(screen);
                var dim = screen.gameObject.AddComponent<Image>();
                dim.color = new Color(0f, 0f, 0f, 0.75f);   // linear colour: 75% reads as a clear dim; catches touches
                var card = NewRect("Card", screen);
                Anchor(card, new Vector2(0.5f, 0.5f), Vector2.zero, size);
                var bg = card.gameObject.AddComponent<Image>();
                bg.color = new Color(parchment.r, parchment.g, parchment.b, 0.97f);
                var band = NewRect("Band", card);
                band.anchorMin = new Vector2(0f, 1f); band.anchorMax = Vector2.one; band.pivot = new Vector2(0.5f, 1f);
                band.anchoredPosition = Vector2.zero; band.sizeDelta = new Vector2(0f, 14f);
                band.gameObject.AddComponent<Image>().color = forest;
                return card;
            }
            Text Line(string name, RectTransform card, int size, Color color, TextAnchor align, float top, float height, FontStyle style = FontStyle.Normal)
            {
                var t = NewText(name, card, font, "", size, color, align);
                t.fontStyle = style;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                var r = t.rectTransform;
                r.anchorMin = new Vector2(0f, 1f); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0f, -top); r.sizeDelta = new Vector2(-80f, height);
                return t;
            }
            Button ButtonAt(string name, RectTransform card, string label, Color color)
            {
                var r = NewRect(name, card);
                Anchor(r, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(380f, 96f));
                var img = r.gameObject.AddComponent<Image>();
                img.color = color;
                var b = r.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                var t = NewText("Label", r, font, label, 40, ink, TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                Stretch(t.rectTransform);
                return b;
            }

            // M3: the briefing names the suspect and the wind and lists the three optional goals (a star each)
            var brief = Card("Briefing", new Vector2(1180f, 940f));
            var bTitle = Line("Title", brief, 58, ink, TextAnchor.UpperLeft, 50f, 76f, FontStyle.Bold);
            var bFacts = Line("Facts", brief, 32, forest, TextAnchor.UpperLeft, 136f, 44f, FontStyle.Bold);
            var bBody = Line("Body", brief, 34, ink, TextAnchor.UpperLeft, 200f, 330f);
            var bGoals = Line("Goals", brief, 32, ink, TextAnchor.UpperLeft, 548f, 190f);
            bGoals.lineSpacing = 1.15f;
            var start = ButtonAt("StartButton", brief, "Start hunt", amber);
            ((RectTransform)start.transform).anchoredPosition = new Vector2(0f, 70f);
            // M4: the gun taken on the hunt, left of Start (the view shows it only when the hunter owns two guns)
            var gun = ButtonAt("GunButton", brief, "Gun: Hunting rifle", new Color(parchment.r * 0.82f, parchment.g * 0.78f, parchment.b * 0.7f));
            var gunRect = (RectTransform)gun.transform;
            gunRect.anchoredPosition = new Vector2(-230f, 70f);
            gunRect.sizeDelta = new Vector2(420f, 96f);
            var gunText = gun.GetComponentInChildren<Text>();
            gunText.fontSize = 32;
            gunText.resizeTextForBestFit = true; gunText.resizeTextMinSize = 22; gunText.resizeTextMaxSize = 32;
            ((RectTransform)gunText.transform).sizeDelta = new Vector2(-24f, 0f);
            gun.gameObject.SetActive(false);
            // M4, hunt 6: the trail camera's night photo of the vixen beside the story on part two's briefing (the view
            // shows it only then, and narrows the story to make room)
            var photo = NewRect("Photo", brief);
            photo.anchorMin = photo.anchorMax = Vector2.one; photo.pivot = Vector2.one;
            photo.anchoredPosition = new Vector2(-40f, -204f); photo.sizeDelta = new Vector2(380f, 214f);
            var photoImg = photo.gameObject.AddComponent<RawImage>();
            photoImg.raycastTarget = false;
            var photoCap = NewText("Caption", photo, font, "", 26, forest, TextAnchor.UpperCenter);
            photoCap.fontStyle = FontStyle.Bold;
            var capRect = photoCap.rectTransform;
            capRect.anchorMin = Vector2.zero; capRect.anchorMax = new Vector2(1f, 0f); capRect.pivot = new Vector2(0.5f, 1f);
            capRect.anchoredPosition = new Vector2(0f, -8f); capRect.sizeDelta = new Vector2(0f, 36f);
            photo.gameObject.SetActive(false);

            var res = Card("Result", new Vector2(1180f, 960f));
            var rTitle = Line("Title", res, 62, ink, TextAnchor.UpperCenter, 46f, 80f, FontStyle.Bold);
            var rStars = Line("Stars", res, 76, amber, TextAnchor.UpperCenter, 130f, 96f);
            var rBody = Line("Body", res, 34, ink, TextAnchor.UpperCenter, 240f, 120f);
            var rGoals = Line("Goals", res, 30, ink, TextAnchor.UpperLeft, 380f, 140f);
            rGoals.lineSpacing = 1.1f;
            ((RectTransform)rGoals.transform).sizeDelta = new Vector2(-380f, 140f);   // a centred block, left aligned
            var rStats = Line("Stats", res, 30, new Color(ink.r, ink.g, ink.b, 0.8f), TextAnchor.UpperCenter, 540f, 50f);
            var rCoins = Line("Coins", res, 44, forest, TextAnchor.UpperCenter, 610f, 64f, FontStyle.Bold);
            var rLevel = Line("Level", res, 32, ink, TextAnchor.UpperCenter, 680f, 90f, FontStyle.Bold);   // M3: hunter XP and level
            // M5: beside the pay, an ad for the same once more; in its place after a lost hunt, one for another go
            var twice = AdOffer(res, "DoubleOffer", font, Vector2.one, new Vector2(-220f, -640f), new Vector2(360f, 80f));
            var retry = AdOffer(res, "RetryOffer", font, Vector2.one, new Vector2(-240f, -640f), new Vector2(400f, 80f));
            var again = ButtonAt("AgainButton", res, "Hunt again", new Color(parchment.r * 0.82f, parchment.g * 0.78f, parchment.b * 0.7f));
            var farm = ButtonAt("FarmButton", res, UiStrings.ResultToFarm.english, amber);   // the home screen (Phase 2)
            ((RectTransform)farm.transform).anchoredPosition = new Vector2(210f, 80f);
            // a tab on the card's left or right edge: a picture over a few words
            RectTransform Tab(string name, bool left, Color bandColour, Sprite picture, string words)
            {
                var tab = NewRect(name, res);
                tab.anchorMin = tab.anchorMax = new Vector2(left ? 0f : 1f, 0f);
                tab.pivot = new Vector2(left ? 1f : 0f, 0f);
                tab.anchoredPosition = new Vector2(left ? -20f : 20f, 40f);
                tab.sizeDelta = new Vector2(300f, 340f);
                tab.gameObject.AddComponent<Image>().color = new Color(parchment.r, parchment.g, parchment.b, 0.97f);
                var band = NewRect("Band", tab);
                band.anchorMin = new Vector2(0f, 1f); band.anchorMax = Vector2.one; band.pivot = new Vector2(0.5f, 1f);
                band.anchoredPosition = Vector2.zero; band.sizeDelta = new Vector2(0f, 14f);
                band.gameObject.AddComponent<Image>().color = bandColour;
                var icon = NewRect("Icon", tab);
                Anchor(icon, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(160f, 160f));
                var img = icon.gameObject.AddComponent<Image>();
                img.sprite = picture;
                img.preserveAspect = true;
                img.raycastTarget = false;
                var label = NewText("Label", tab, font, words, 34, ink, TextAnchor.MiddleCenter);
                label.fontStyle = FontStyle.Bold;
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 24; label.resizeTextMaxSize = 34;
                label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
                var lr = label.rectTransform;
                lr.anchorMin = Vector2.zero; lr.anchorMax = new Vector2(1f, 0f); lr.pivot = new Vector2(0.5f, 0f);
                lr.anchoredPosition = new Vector2(0f, 20f); lr.sizeDelta = new Vector2(-36f, 120f);
                tab.gameObject.SetActive(false);
                return tab;
            }
            // M4: leave the trail camera (shown only after a win while the camera is free)
            var camTab = Tab("CameraButton", false, forest, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_TrailCam.png"), UiStrings.CamLeave.english);
            var cam = camTab.gameObject.AddComponent<Button>();
            cam.targetGraphic = camTab.GetComponent<Image>();
            // Gate C: a sign of the pine forest's legend was found after this hunt
            var clueTab = Tab("LegendClue", true, amber, LegendArt.Track, UiStrings.LegendResult.english);

            var view = flow.gameObject.AddComponent<HuntFlowView>();
            SetRefs(view, ("briefing", brief.parent.gameObject), ("briefingTitle", bTitle), ("briefingBody", bBody),
                ("briefingFacts", bFacts), ("briefingGoals", bGoals), ("startButton", start), ("gunButton", gun), ("gunLabel", gunText),
                ("briefingPhoto", photoImg), ("briefingPhotoCaption", photoCap),
                ("result", res.parent.gameObject), ("resultTitle", rTitle), ("resultStars", rStars), ("resultBody", rBody),
                ("resultStats", rStats), ("resultGoals", rGoals), ("resultCoins", rCoins), ("resultLevel", rLevel), ("againButton", again), ("farmButton", farm),
                ("cameraButton", cam), ("clueTab", clueTab), ("doubleOffer", twice), ("retryOffer", retry));
            var so = new SerializedObject(view);
            SetArray(so.FindProperty("hideWithCards"), others.Cast<Object>().ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            // Gate B questions over the result card (shown only in playtest builds; the card builds itself)
            var survey = NewRect("PlaytestSurvey", root);
            Stretch(survey);
            SetRefs(survey.gameObject.AddComponent<PlaytestSurveyView>(), ("font", font));
        }
    }
}
