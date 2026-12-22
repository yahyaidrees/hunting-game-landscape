using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Hunt;
using Game.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Editor
{
    /// <summary>
    /// Hunt 7, "The pack at the paddock" (game plan section 16, M4; designed 2026-12-21 on the owner's word to make the
    /// recommended choices): a night defence from a log watchtower just north of the paddock. The sheep and cows crowd
    /// into the paddock's north-east corner; wild dogs come out of the dark down five lanes (east, south-east, south,
    /// west past the pond, north-east by the big oak), stop at the edge of the lamp's reach, circle, and rush the fence
    /// by the flock. Three waves: two dogs, then three flanking at once, then three with the scarred leader, who holds
    /// back and cannot be killed tonight (he is hunt 10's quarry).
    /// Positions are spawn-relative (x right, z forward), like the trails.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string SeventhHuntPath = HuntsDataDir + "/Hunt_R01_07_Pack.asset";

        // the tower stands just north of the paddock's north fence (z -1), its ladder at the back, looking south
        static readonly Vector2 PackTowerAt = new Vector2(22.5f, 2.0f);
        // where the flock crowds: the paddock's north-east corner, by the house
        static readonly Vector2 PackFlockCorner = new Vector2(28.0f, -4.2f);
        static readonly Vector2 PackFlockHalf = new Vector2(3.0f, 2.5f);
        // outside the fence beside the flock: east side (x 31.3) and north side (z -1)
        static readonly Vector2[] PackBreaches = { new Vector2(32.4f, -3.0f), new Vector2(32.4f, -6.6f), new Vector2(27.0f, 0.1f) };
        // the lanes: (start in the dark, hold at the edge of the light)
        static readonly (string name, Vector2 start, Vector2 hold)[] PackLanes =
        {
            ("East", new Vector2(78f, -8f), new Vector2(52f, -6f)),
            ("SouthEast", new Vector2(64f, -46f), new Vector2(44f, -22f)),
            ("South", new Vector2(28f, -58f), new Vector2(26f, -30f)),
            ("West", new Vector2(-22f, -28f), new Vector2(4f, -21f)),
            ("NorthEast", new Vector2(66f, 26f), new Vector2(46f, 4f)),
        };
        const int PackDogs = 8;

        // ---------- the post and the pack (called after the navigation mesh is baked) ----------

        static void PlacePack(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            Vector3 OnNav(Vector3 p, float r, string what)
            {
                if (NavMesh.SamplePosition(p, out var hit, r, NavMesh.AllAreas)) return hit.position;
                log.AppendLine($"WARNING: pack: {what} {p} is off the navigation mesh");
                return p;
            }
            var old = root.Find("PackProps");
            if (old) Object.DestroyImmediate(old.gameObject);
            var props = new GameObject("PackProps").transform;
            props.SetParent(root, false);
            Transform Mark(Transform parent, string name, Vector3 at, Vector3 face)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                face.y = 0f;
                t.SetPositionAndRotation(at, face.sqrMagnitude > 0.001f ? Quaternion.LookRotation(face) : Quaternion.identity);
                return t;
            }

            // the watchtower, looking south over the paddock (its ladder, +Z in the prefab, at the back)
            var towerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.WatchtowerPrefab);
            if (!towerPrefab) towerPrefab = MeshyPropBuilder.Watchtower();
            Vector3 corner = W(PackFlockCorner);
            Transform platform = null;
            if (towerPrefab)
            {
                var tower = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab, root.gameObject.scene);
                tower.name = "Watchtower";
                tower.transform.SetParent(props, true);
                tower.transform.SetPositionAndRotation(W(PackTowerAt), rot);
                platform = tower.transform.Find("Platform");
                // its lantern, hung from the deck's front rail, lighting the ground below
                var lanternPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.LanternPrefab);
                if (!lanternPrefab) lanternPrefab = MeshyPropBuilder.Lantern();
                if (lanternPrefab && platform)
                {
                    var lantern = (GameObject)PrefabUtility.InstantiatePrefab(lanternPrefab, root.gameObject.scene);
                    lantern.name = "Lantern";
                    lantern.transform.SetParent(tower.transform, false);
                    var hook = lantern.transform.Find("Hook");
                    float hookY = hook ? hook.localPosition.y : MeshyPropBuilder.LanternHeight;
                    // under the deck's front edge (-Z: the paddock side), a hand's width in from the corner post
                    lantern.transform.localPosition = new Vector3(1.2f, platform.localPosition.y - 0.12f - hookY, platform.localPosition.z - 1.55f);
                    var flame = lantern.transform.Find("Flame");
                    var lightGo = new GameObject("LanternLight");
                    lightGo.transform.SetParent(flame ? flame : lantern.transform, false);
                    var l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.7f, 0.38f);
                    l.range = 11f; l.intensity = 2.2f;
                    l.shadows = LightShadows.None;
                    l.renderMode = LightRenderMode.ForcePixel;
                }
            }
            else log.AppendLine("WARNING: pack: no watchtower prefab (Game/Props: SourceAssets/Downloads/Meshy/Watchtower)");
            Vector3 standAt = platform ? platform.position + Vector3.up * 0.05f : W(PackTowerAt) + Vector3.up * 3.95f;
            Mark(props, "Stand", standAt, corner - standAt);
            var flockT = Mark(props, "FlockCorner", corner, Vector3.zero);
            flockT.rotation = rot;
            var breaches = new GameObject("Breaches").transform;
            breaches.SetParent(props, false);
            for (int i = 0; i < PackBreaches.Length; i++)
                Mark(breaches, "Breach_" + i, OnNav(W(PackBreaches[i]), 2f, "breach point"), corner - W(PackBreaches[i]));
            var lanes = new GameObject("Lanes").transform;
            lanes.SetParent(props, false);
            foreach (var (name, start, hold) in PackLanes)
            {
                var lane = new GameObject("Lane_" + name).transform;
                lane.SetParent(lanes, false);
                Vector3 s = OnNav(W(start), 8f, name + " start"), h = OnNav(W(hold), 5f, name + " hold");
                Mark(lane, "Start", s, h - s);
                Mark(lane, "Hold", h, corner - h);
            }
            Mark(props, "MapCentre_H07", W(new Vector2(30f, -12f)), Vector3.zero);

            // the pack: eight dogs and the scarred leader, all out of sight until their wave
            if (!a.wildDogPrefab || !a.wildDog) { log.AppendLine("WARNING: pack: no wild dog prefab, hunt 7 has no pack"); return; }
            Vector3 park = W(PackLanes[0].start);
            for (int i = 0; i < PackDogs; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(a.wildDogPrefab, root.gameObject.scene);
                go.name = $"WildDog_H07_{i}";
                go.transform.SetParent(root, true);
                go.transform.position = OnNav(park, 8f, "dog park") + new Vector3(i * 1.2f, 0f, 0f);
                go.transform.localScale = Vector3.one * (0.96f + 0.02f * (i % 4));   // not all the same size
                SetSettings(go, a.wildDog);
                go.SetActive(false);
            }
            var leader = (GameObject)PrefabUtility.InstantiatePrefab(a.wildDogPrefab, root.gameObject.scene);
            leader.name = "WildDog_Leader_H07";
            leader.transform.SetParent(root, true);
            leader.transform.position = OnNav(park, 8f, "dog park") + new Vector3(-1.5f, 0f, 0f);
            leader.transform.localScale = Vector3.one * 1.12f;
            SetSettings(leader, EnsurePackLeaderBehaviour(a.wildDog, "Behaviour_WildDog_Leader_H07", charges: false, log));
            ScarLeader(leader, log);
            leader.SetActive(false);
            log.AppendLine($"pack: tower at {W(PackTowerAt)}, stand {standAt}, {PackDogs} dogs and the leader, {PackLanes.Length} lanes");
        }

        static void SetSettings(GameObject animal, AnimalBehaviourSettings settings)
        {
            foreach (var c in new Component[] { animal.GetComponent<AnimalBrain>(), animal.GetComponent<AnimalSenses>(), animal.GetComponent<AnimalHealth>() })
                if (c) SetRefs(c, ("settings", settings));
        }

        // The scarred leader: bigger, darker and greyer at the muzzle than its pack (its own coat material), with a
        // pale scar across its face. Hunts 7 and 10.
        static void ScarLeader(GameObject leader, StringBuilder log)
        {
            string path = PredatorArt(WildDogSpec()) + "/Materials/M_WildDog_Leader.mat";
            var body = AssetDatabase.LoadAssetAtPath<Material>(PredatorArt(WildDogSpec()) + "/Materials/M_WildDog.mat");
            if (!body) { log.AppendLine("WARNING: pack: no M_WildDog to make the leader's coat from"); return; }
            var coat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!coat)
            {
                coat = new Material(body) { name = "M_WildDog_Leader" };
                AssetDatabase.CreateAsset(coat, path);
            }
            else coat.CopyPropertiesFromMaterial(body);
            coat.SetColor("_BaseColor", new Color(0.72f, 0.62f, 0.56f));   // older and darker, the red gone dull
            EditorUtility.SetDirty(coat);
            foreach (var r in leader.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(_ => coat).ToArray();
            // the scar: a pale streak over the left eye, on the head bone
            var head = leader.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "head");
            var eye = leader.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "EyeShine_L");
            if (head && eye)
            {
                var scarMat = LitMaterial("GB_WildDogScar", new Color(0.78f, 0.66f, 0.6f), log);
                var scar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(scar.GetComponent<Collider>());
                scar.name = "Scar";
                scar.transform.SetParent(head, true);
                scar.transform.position = eye.position + leader.transform.up * 0.018f - leader.transform.right * 0.012f;
                scar.transform.rotation = leader.transform.rotation * Quaternion.Euler(0f, 0f, 35f);
                Vector3 size = new Vector3(0.008f, 0.07f, 0.012f);
                Vector3 ls = head.lossyScale;
                scar.transform.localScale = new Vector3(size.x / ls.x, size.y / ls.y, size.z / ls.z);
                var mr = scar.GetComponent<MeshRenderer>();
                mr.sharedMaterial = scarMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // The pack's leader: bigger and stronger, warier than its dogs. In hunt 7 it never charges (it cannot be
        // killed there anyway); in hunt 10, cornered and wounded, it turns.
        static AnimalBehaviourSettings EnsurePackLeaderBehaviour(AnimalBehaviourSettings dog, string asset, bool charges, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>($"{AnimalsDataDir}/{asset}.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(dog, t);
            t.name = name;
            t.displayName = "Pack leader";
            t.maxHealth = 140f;
            t.sightRange = 52f; t.smellRange = 42f; t.alertThreshold = 0.38f;
            t.chargeDistance = charges ? 9f : 0f;
            t.woundedLeaves = !charges;
            EditorUtility.SetDirty(t);
            return t;
        }

        // ---------- the hunt's data and set-up (called from BuildLaterHuntSetups) ----------

        static HuntSetup BuildPackSetup(Transform root, Transform session, MentorScript tutorial, StringBuilder log)
        {
            var h = EnsureAsset<HuntDefinition>(SeventhHuntPath, log);
            var m = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_R01_H07.asset", log);
            m.speakerName = "Ranger"; m.farmerName = "Farmer";
            m.mentorPortrait = tutorial.mentorPortrait; m.farmerPortrait = tutorial.farmerPortrait;
            h.mentor = m;
            ConfigurePackHunt(h, m);
            EditorUtility.SetDirty(h); EditorUtility.SetDirty(m);

            var s = new GameObject("Hunt_R01_H07").AddComponent<HuntSetup>();
            s.transform.SetParent(session, false);
            var props = root.Find("PackProps");
            if (!props) { log.AppendLine("WARNING: pack: no props (PlacePack did not run)"); return s; }
            var dogs = Enumerable.Range(0, PackDogs).Select(i => root.Find($"WildDog_H07_{i}")).Where(t => t).Select(t => t.GetComponent<AnimalBrain>()).ToArray();
            var leaderT = root.Find("WildDog_Leader_H07");
            var leader = leaderT ? leaderT.GetComponent<AnimalBrain>() : null;
            var centre = new GameObject("MapCentre").transform;
            centre.SetParent(s.transform, false);
            centre.position = props.Find("MapCentre_H07").position;
            s.hunt = h; s.target = null; s.mapCentre = centre; s.timeOfDay = EnvTimeOfDay.Mode.Night;
            s.opening = OpeningKind.PackRaid;   // the pack at the fence, the farmer at the tower
            s.attackScene = new Game.Tracking.Clue[0];
            s.parts = new[] { props.gameObject }.Concat(dogs.Select(d => d.gameObject)).Concat(leader ? new[] { leader.gameObject } : new GameObject[0]).ToArray();

            // the flock: the paddock's sheep and cows
            var flock = root.GetComponentsInChildren<Livestock>(true).Where(l => l.name.StartsWith("Sheep") || l.name.StartsWith("Cow")).ToArray();
            var lamp = EnsureRifleLamp(log);
            var post = s.gameObject.AddComponent<WatchPost>();
            var so = new SerializedObject(post);
            so.FindProperty("stand").objectReferenceValue = props.Find("Stand");
            so.FindProperty("flockCorner").objectReferenceValue = props.Find("FlockCorner");
            so.FindProperty("flockHalf").vector2Value = PackFlockHalf;
            SetArray(so.FindProperty("breachPoints"), props.Find("Breaches").Cast<Transform>().Cast<Object>().ToArray());
            SetArray(so.FindProperty("flock"), flock.Cast<Object>().ToArray());
            var lanesP = so.FindProperty("lanes");
            var laneRoots = props.Find("Lanes").Cast<Transform>().ToArray();
            lanesP.arraySize = laneRoots.Length;
            for (int i = 0; i < laneRoots.Length; i++)
            {
                var e = lanesP.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("start").objectReferenceValue = laneRoots[i].Find("Start");
                e.FindPropertyRelative("hold").objectReferenceValue = laneRoots[i].Find("Hold");
            }
            // lanes: 0 east, 1 south-east, 2 south, 3 west, 4 north-east
            var waves = new[]
            {
                (lanes: new[] { 0, 2 }, stagger: 5f, leader: false, leaderLane: 0),
                (lanes: new[] { 3, 4, 1 }, stagger: 0.8f, leader: false, leaderLane: 0),   // the flank: opposite sides at once
                (lanes: new[] { 0, 2, 1 }, stagger: 2.5f, leader: true, leaderLane: 1),
            };
            var wavesP = so.FindProperty("waves");
            wavesP.arraySize = waves.Length;
            for (int i = 0; i < waves.Length; i++)
            {
                var e = wavesP.GetArrayElementAtIndex(i);
                var l = e.FindPropertyRelative("lanes");
                l.arraySize = waves[i].lanes.Length;
                for (int j = 0; j < waves[i].lanes.Length; j++) l.GetArrayElementAtIndex(j).intValue = waves[i].lanes[j];
                e.FindPropertyRelative("stagger").floatValue = waves[i].stagger;
                e.FindPropertyRelative("leader").boolValue = waves[i].leader;
                e.FindPropertyRelative("leaderLane").intValue = waves[i].leaderLane;
            }
            SetArray(so.FindProperty("dogs"), dogs.Cast<Object>().ToArray());
            so.FindProperty("leader").objectReferenceValue = leader;
            so.FindProperty("lamp").objectReferenceValue = lamp;
            so.FindProperty("packCall").objectReferenceValue = audioAssets?.wildDogCall;
            so.FindProperty("snarl").objectReferenceValue = audioAssets?.wildDogSnarl;
            so.FindProperty("sheepPanic").objectReferenceValue = EnsureFlockPanicCue(log);
            so.ApplyModifiedPropertiesWithoutUndo();

            if (dogs.Length < PackDogs || !leader || flock.Length == 0 || !lamp)
                log.AppendLine($"WARNING: hunt 7: dogs {dogs.Length}/{PackDogs}, leader {(bool)leader}, flock {flock.Length}, lamp {(bool)lamp}");
            log.AppendLine($"hunt 7: the pack at the paddock, {waves.Length} waves, flock of {flock.Length}");
            return s;
        }

        // The lamp on the rifle: a narrow spot on the hunter's view, off until a night defence switches it on.
        static Light EnsureRifleLamp(StringBuilder log)
        {
            var hunter = Object.FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include);
            var cam = hunter ? hunter.GetComponentInChildren<Camera>(true) : null;
            if (!cam) { log.AppendLine("WARNING: no hunter camera for the rifle lamp"); return null; }
            var old = cam.transform.Find("RifleLamp");
            if (old) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("RifleLamp");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0.12f, -0.1f, 0.2f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.96f, 0.86f);
            l.spotAngle = 30f; l.innerSpotAngle = 14f;
            l.range = 85f; l.intensity = 9f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            return l;
        }

        static Game.Core.Audio.SoundCue EnsureFlockPanicCue(StringBuilder log)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/Livestock/SHEEP_FlockPanic_01.mp3");
            if (!clip) return null;
            var mixer = audioAssets != null ? audioAssets.mixer : null;
            return Cue("Cue_Flock_Panic", c =>
            {
                c.clips = new[] { clip };
                c.output = mixer ? mixer.FindMatchingGroups("Animals").FirstOrDefault() : null;
                c.volume = 0.9f; c.minDistance = 8f; c.maxDistance = 160f; c.priority = 20; c.placeholderFor = "";
            }, log);
        }

        static void ConfigurePackHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H07";
            h.title = "The pack at the paddock";
            h.targetName = "the pack";
            h.predator = "WildDog";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_WildDog.png");
            h.summary = "A pack of wild dogs is circling the paddock at night. Hold it from the watchtower until they give up.";
            h.goals = new[] { new HuntGoal(GoalKind.NoBreach), new HuntGoal(GoalKind.LeaderHit), new HuntGoal(GoalKind.FewMisses, 3f) };
            h.pointFirstSign = false;
            h.guided = false; h.readSignsOnStep = false; h.rescueAfterKill = false;
            h.surveyWaitHours = 0f;
            h.stalkDistance = 0f;
            h.windDriftAt100m = 0f;
            h.briefing =
                "Wild dogs. A pack of them has been circling the paddock since dark, and the sheep have crowded into the " +
                "corner by the house.\n\n" +
                "Hold the paddock from the watchtower. Sweep the lamp along the dark: their eyes catch it. They stop at the " +
                "edge of the light, circle, then rush the fence. Drive them off before they reach the flock. The big one " +
                "with the scar leads them: if you get a shot at him, take it.";
            h.defendTitle = "Hold the paddock";
            h.defendDetail = "Wave {wave} of {waves}   Got through {found} of {total}";
            h.heldTitle = "The paddock held";
            h.heldText = "The pack broke off and ran into the dark. The sheep are safe tonight, but the scarred one got away. He'll be back.";
            h.overrunTitle = "The pack broke in";
            h.overrunText = "Too many got through to the flock. Keep the lamp moving, and shoot the ones closest to the fence first.";
            h.cleanKillTitle = h.heldTitle; h.cleanKillText = h.heldText;
            h.killTitle = h.heldTitle; h.killText = h.heldText;
            h.stalkTitle = "The pack is close";   // (the default said "wolf")
            h.escapedTitle = h.overrunTitle; h.escapedText = h.overrunText;

            m.opening = Say("Up you go. Keep that lamp moving.", MentorSpeaker.Farmer);
            m.defend = Say("Sweep the lamp along the dark. Look for eyes.");
            m.events = new List<MentorScript.EventLine>
            {
                Event("wave_1", "Whistling. East and south. Two of them."),
                Event("wave_2", "They're splitting up. Watch both sides!"),
                Event("wave_last", "There's the scarred one, hanging back. His dogs come first."),
                Event("wave_cleared", "Quiet... They'll try again. Keep watching.", repeat: true),
                Event("breach", "One's at the fence! The sheep!", repeat: true),
                Event("breach_last", "Another like that and they're in!", repeat: true),
                Event("leader_hit", "You hit the leader! He's running, and the pack's going with him."),
                Event("leader_leaves", "The leader's pulled back into the dark. He'll be back another night."),
                Event("held", "They've gone. The paddock held."),
                Event("overrun", "They're in the paddock. That's enough for tonight."),
            };
            m.investigate = Say(""); m.investigateHint = Say(""); m.track = Say(""); m.stalk = Say(""); m.followBlood = Say("");
            m.firstSign = new List<MentorScript.SignLine>();
            m.runningPrint = Say(""); m.livePrint = Say(""); m.mapHint = Say(""); m.senseHint = Say("");
            m.senseHintAfterSeconds = 0f;
            m.firstScope = Say("They're quick. Lead them a little when they run.");
            m.miss = Say(""); m.wounded = Say(""); m.fled = Say("");
            m.alarmPredator = Say(""); m.alarmScold = Say(""); m.alarmHunter = Say("");
            m.rescue = Say(""); m.medicine = Say(""); m.treat = Say(""); m.predatorFirst = Say(""); m.wrongTrail = Say("");
            m.minGapSeconds = 1.5f;
        }

        static MentorScript.EventLine Event(string key, string text, bool repeat = false, MentorSpeaker who = MentorSpeaker.Mentor) =>
            new MentorScript.EventLine { key = key, line = Say(text, who), repeat = repeat };
    }
}
