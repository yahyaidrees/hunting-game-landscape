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
    /// The Meadow's hunts 3 to 5 (Phase 2, M3): the fox, the golden jackal and a warier wolf, each with its own attack
    /// scene at the farm, trail, signs, kill and animal, switched on only in its own hunt (HuntSetup.parts). Laid out
    /// in the parts of the Meadow the first two hunts leave free: north-east, south-west and far west.
    /// Positions are spawn-relative (x right, z forward), like the first two trails.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string ThirdHuntPath = HuntsDataDir + "/Hunt_R01_03_HenHouse.asset";
        const string FourthHuntPath = HuntsDataDir + "/Hunt_R01_04_Jackal.asset";
        const string FifthHuntPath = HuntsDataDir + "/Hunt_R01_05_GreyWolf.asset";

        // Hunt 3: the fox squeezed into the yard by the hen house at first light, took a hen, and carried it round the
        // field's east side to its den under the rocks north-east of the farm (rock pile at 26, 62).
        static readonly Vector2[] FoxPath =
        {
            // (between the house's north side and the field wall, round the wall's east end: 27, 19.5 was in the house)
            new Vector2(21f, 17.9f), new Vector2(26.5f, 20.4f), new Vector2(33.2f, 21.2f), new Vector2(36f, 30f),
            new Vector2(37f, 39f), new Vector2(34.5f, 48f), new Vector2(31f, 55f), new Vector2(29f, 58.5f),
        };

        // Hunt 4: the jackal dug under the paddock's south fence at first light (owner, 2026-12-15: the opening and the hunt in the same light), took a lamb, and went south-west past
        // the lone fir (2, -31) to the big oak (-32, -36).
        static readonly Vector2[] JackalPath =
        {
            new Vector2(21f, -15.8f), new Vector2(17f, -19.5f), new Vector2(11f, -24f), new Vector2(5.5f, -26.5f),
            new Vector2(-3f, -28.5f), new Vector2(-12f, -31f), new Vector2(-20f, -33f), new Vector2(-27.5f, -37.5f),
        };

        // Hunt 5: a big grey wolf pulled a calf out under the paddock's west gate and dragged it far west, past the
        // stone pile (-42, -4), to the fir on the western edge (-90, 21). The longest trail in the Meadow.
        static readonly Vector2[] GreyWolfPath =
        {
            new Vector2(12f, -8.5f), new Vector2(6f, -11f), new Vector2(-2f, -12.5f), new Vector2(-12f, -14f),
            new Vector2(-22f, -12.5f), new Vector2(-34f, -10f), new Vector2(-45f, -9f), new Vector2(-56f, -2.5f),
            new Vector2(-66f, 5f), new Vector2(-76f, 12f), new Vector2(-84f, 19.5f),
        };

        // where hunts 3 to 5's prey lies (each trail's end) and where the daily hunt's prowler may lie up: no grass or
        // bushes over it, or the rescue (the resting animal) can't be seen
        static bool NearLaterKill(Vector2 rel, float clearance)
        {
            if (NearDailyRest(rel, clearance)) return true;
            foreach (var p in new[] { FoxPath, JackalPath, GreyWolfPath })
                if ((rel - p[p.Length - 1]).magnitude < 2.6f + clearance) return true;
            return false;
        }

        static Vector2 MidOf(Vector2[] path)
        {
            Vector2 min = path[0], max = path[0];
            foreach (var p in path) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return (min + max) * 0.5f;
        }

        // ---------- trails and signs (called with the other trails) ----------

        static void BuildLaterTrails(Transform root, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var feathers = LitMaterial("GB_Feathers", new Color(0.86f, 0.82f, 0.72f), log);
            var redHair = LitMaterial("GB_FoxHair", new Color(0.62f, 0.32f, 0.14f), log);
            var tanHair = LitMaterial("GB_JackalHair", new Color(0.66f, 0.52f, 0.32f), log);

            Trail NewTrail(string name, SpeciesTrackDefinition species, Vector2[] path, float age, string centreName)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.position = W(path[0]);
                var t = go.AddComponent<Trail>();
                t.species = species ? species : a.wolf;
                t.ageHours = age;
                t.printScale = 1.7f;        // as the second hunt: readable from standing height on grass
                t.minPrintOpacity = 1f;
                t.points.Clear();
                foreach (var p in path) t.points.Add(W(p));
                var centre = new GameObject(centreName).transform;
                centre.SetParent(go.transform, false);
                centre.position = W(MidOf(path));
                return t;
            }

            // ----- hunt 3: the fox and the hen -----
            var fox = NewTrail("Trail_Fox", a.fox, FoxPath, 2f, "MapCentre_H03");
            var f0 = AddClue(fox, "H3_Clue_0a_Feathers", ClueKind.FurOrTwig, W(new Vector2(19.6f, 15.8f)), 0f,
                "A burst of hen feathers by the hen house, and a hole torn low in the wire, the loose piece bent outward. " +
                "Something small and quick got in here, and went out the same way.", a, 1.4f);
            FurAndTwig(f0.transform, feathers, feathers);
            var f1 = AddClue(fox, "H3_Clue_0b_Hair", ClueKind.FurOrTwig, W(new Vector2(20.6f, 17f)), 0f,
                "Russet hairs with white tips caught on the wire where it pushed back out. Red and fine: a fox, carrying the hen east.", a, 1.4f);
            FurAndTwig(f1.transform, redHair, a.twig);
            AddClue(fox, "H3_Clue_1_Print", ClueKind.Footprint, W(FoxPath[2]), 0f,
                "A small, neat print, the toes close together, in a straight line with the next one. A fox walks like that, " +
                "each foot in front of the other.", a, 1.4f);
            var fs = AddClue(fox, "H3_Clue_2_Scat", ClueKind.Scat, W(FoxPath[4]), 0f,
                "Fox droppings left on a raised tuft, twisted, with a sharp smell. Foxes mark the way to their den like this.", a, 1.4f);
            Scatter(fs.transform, a.scat);
            var ff = AddClue(fox, "H3_Clue_3_Feathers", ClueKind.FurOrTwig, W(FoxPath[5]), 0f,
                "More feathers, dropped where it put the hen down to get a better grip. Still heading for the rocks.", a, 1.4f);
            FurAndTwig(ff.transform, feathers, a.twig);
            var fk = AddClue(fox, "H3_Clue_4_KillSite", ClueKind.KillSite, W(FoxPath[FoxPath.Length - 1]), 0f,
                "Feathers all over the flattened grass by the rocks: its den is close. The fox is right here, and the hen is still alive. Get low.", a, 2.2f);
            GroundDecal(fk.transform, "Patch", a.killSite, new Vector2(1.6f, 1.2f));
            Carcass(root, "Hen_H03", "Assets/_Game/Prefabs/Animals/Livestock/Chicken.prefab", 1f, W(FoxPath[FoxPath.Length - 1]), KillYaw(W, FoxPath) + 70f, fox.transform, log);

            // ----- hunt 4: the jackal and the lamb -----
            var jk = NewTrail("Trail_Jackal", a.jackal, JackalPath, 6f, "MapCentre_H04");
            var j0 = AddClue(jk, "H4_Clue_0a_Digging", ClueKind.ClawMarks, W(new Vector2(22f, -14.9f)), 0f,
                "Fresh earth thrown out under the bottom rail: something dug its way in this morning. The claw marks are " +
                "narrow, smaller than a wolf's.", a, 1.5f);
            var j1 = AddClue(jk, "H4_Clue_0b_Drag", ClueKind.DragMarks, W(new Vector2(19.5f, -17.2f)), 0f,
                "A thin drag line through the wet grass with wool in it. It pulled the lamb out through the hole and went south-west.", a, 1.4f);
            Vector3 jd = W(JackalPath[1]) - W(new Vector2(21f, -15f)); jd.y = 0f;
            j1.transform.rotation = Quaternion.LookRotation(jd.sqrMagnitude > 0.01f ? jd : Vector3.forward);
            GroundDecal(j1.transform, "Streak", a.drag, new Vector2(0.7f, jd.magnitude + 1f));
            AddDragLine(jk, a, log, fade: 0.8f, gaps: true);
            AddClue(jk, "H4_Clue_1_Print", ClueKind.Footprint, W(JackalPath[2]), 0f,
                "A dog-family print, bigger than a fox's, much smaller than a wolf's: about 7 cm. The two middle toes reach " +
                "well ahead. A jackal.", a, 1.4f);
            var js = AddClue(jk, "H4_Clue_2_Scat", ClueKind.Scat, W(JackalPath[4]), 0f,
                "Jackal droppings with seeds and hair in them. They eat anything. Fresh, this morning's: it came this way with the lamb.", a, 1.4f);
            Scatter(js.transform, a.scat);
            var jf = AddClue(jk, "H4_Clue_3_Hair", ClueKind.FurOrTwig, W(JackalPath[6]), 0f,
                "Coarse golden hair with black tips on a thorn, at knee height. It is heading for the big oak.", a, 1.4f);
            FurAndTwig(jf.transform, tanHair, a.twig);
            var jkill = AddClue(jk, "H4_Clue_4_KillSite", ClueKind.KillSite, W(JackalPath[JackalPath.Length - 1]), 0f,
                "Wool and flattened grass under the oak. The lamb is down but still breathing, and the jackal has come back to it. Get low and check the wind.", a, 2.4f);
            GroundDecal(jkill.transform, "Patch", a.killSite, new Vector2(1.9f, 1.4f));
            Carcass(root, "Lamb_H04", "Assets/_Game/Prefabs/Animals/Livestock/Sheep.prefab", LambScale, W(JackalPath[JackalPath.Length - 1]), KillYaw(W, JackalPath) + 75f, jk.transform, log);

            // ----- hunt 5: the grey wolf and the calf -----
            var gw = NewTrail("Trail_Wolf5", a.wolf, GreyWolfPath, 1.5f, "MapCentre_H05");
            var g0 = AddClue(gw, "H5_Clue_0a_Gate", ClueKind.ClawMarks, W(new Vector2(13.1f, -8.2f)), 0f,
                "Deep scrapes on the gatepost and blood on the bottom rail. Something big pulled a calf out under the gate: " +
                "the tooth holes are wide apart. A big wolf.", a, 1.5f);
            var g1 = AddClue(gw, "H5_Clue_0b_Drag", ClueKind.DragMarks, W(new Vector2(9.5f, -9.6f)), 0f,
                "A wide, heavy drag line heading west. It is strong enough to drag a calf a long way.", a, 1.4f);
            Vector3 gd = W(GreyWolfPath[1]) - W(GreyWolfPath[0]); gd.y = 0f;
            g1.transform.rotation = Quaternion.LookRotation(gd.sqrMagnitude > 0.01f ? gd : Vector3.forward);
            AddDragLine(gw, a, log, fade: 0.85f, gaps: true);
            AddClue(gw, "H5_Clue_1_Print", ClueKind.Footprint, W(GreyWolfPath[2]), 0f,
                "A wolf print over 12 cm long, pressed deep: a heavy animal, heavier than the wolves before.", a, 1.4f);
            var gs = AddClue(gw, "H5_Clue_2_Scat", ClueKind.Scat, W(GreyWolfPath[4]), 0f,
                "Wolf droppings right on the path, full of hair. It marks this way as its own: it has come here before.", a, 1.4f);
            Scatter(gs.transform, a.scat);
            var gf = AddClue(gw, "H5_Clue_3_Hair", ClueKind.FurOrTwig, W(GreyWolfPath[6]), 0f,
                "Long grey guard hairs on the stone pile where it rested with the calf. It is still going west.", a, 1.4f);
            FurAndTwig(gf.transform, a.fur, a.twig);
            AddClue(gw, "H5_Clue_4_Print", ClueKind.Footprint, W(GreyWolfPath[8]), 0f,
                "The prints are closer together and pressed in deeper at the front: it slowed down here, near the end of its trail.", a, 1.4f);
            var gk = AddClue(gw, "H5_Clue_5_KillSite", ClueKind.KillSite, W(GreyWolfPath[GreyWolfPath.Length - 1]), 0f,
                "The calf is here under the fir, still alive, and the wolf is close. This one is wary and strong: take your time, and only a clean shot.", a, 2.6f);
            GroundDecal(gk.transform, "Patch", a.killSite, new Vector2(2.4f, 1.8f));
            Carcass(root, "Calf_H05", "Assets/_Game/Prefabs/Animals/Livestock/Cow.prefab", 0.5f, W(GreyWolfPath[GreyWolfPath.Length - 1]), KillYaw(W, GreyWolfPath) + 80f, gw.transform, log);

            BuildVixenTrails(root, spawn, rot, a, log);   // hunt 6 (M4)
            BuildCacheTrails(root, spawn, rot, a, log);   // hunt 8 (M4): the jackal's cache
            BuildFoxGrassTrails(root, spawn, rot, a, log);   // hunt 9 (M4): the fox in the long grass
            BuildEscortTrails(root, spawn, rot, a, log);   // hunt 10 (M4): the pack leader's line to his den

            log.AppendLine($"later trails: fox {fox.points.Count} points, jackal {jk.points.Count}, grey wolf {gw.points.Count} " +
                           $"({fox.GetComponentsInChildren<Clue>(true).Length + jk.GetComponentsInChildren<Clue>(true).Length + gw.GetComponentsInChildren<Clue>(true).Length} signs)");
        }

        // The direction the hunter comes up the trail to the kill (its last leg), as a yaw in degrees.
        static float KillYaw(System.Func<Vector2, Vector3> w, Vector2[] path)
        {
            Vector3 d = w(path[path.Length - 1]) - w(path[path.Length - 2]); d.y = 0f;
            return d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
        }

        // How far ahead of its feet an animal's mouth is while eating (m): the front-most low point of its skin in its
        // eating clip. The animal is placed so its mouth is over its kill. Leaves the model in its first idle pose.
        static float MouthReach(GameObject animal)
        {
            var anim = animal.GetComponentInChildren<Animator>();
            var clips = anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.animationClips : new AnimationClip[0];
            var eat = clips.FirstOrDefault(c => c.name.EndsWith("_Eat") || c.name == "Wolfr_Eat");
            if (!eat) return 0.6f;
            eat.SampleAnimation(anim.gameObject, eat.length * 0.25f);
            float best = 0.2f;
            foreach (var smr in animal.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name.Contains("LOD") && !smr.name.Contains("LOD0")) continue;
                var m = new Mesh();
                smr.BakeMesh(m, true);
                foreach (var v in m.vertices)
                {
                    var l = animal.transform.InverseTransformPoint(smr.transform.TransformPoint(v));
                    if (l.y < 0.28f && l.z > best) best = l.z;
                }
                Object.DestroyImmediate(m);
            }
            var idle = clips.FirstOrDefault(c => c.name.Contains("Idle"));
            if (idle) idle.SampleAnimation(anim.gameObject, 0f);
            return best;
        }

        // The taken farm animal lying on its side at a kill site, hurt but alive: slow, shallow breathing (owner,
        // 2026-12-11: each is saved after the kill). Part of its hunt's trail, so only there in that hunt.
        static void Carcass(Transform root, string name, string prefabPath, float scale, Vector3 at, float yaw, Transform parent, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!prefab) { log.AppendLine($"WARNING: {name}: no {prefabPath}"); return; }
            // The lying pose is on a holder: the chicken's Animator sits on its prefab's root, and its clips set that
            // transform back upright in play (the hen stood up beside the fox, 2026-12-11).
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            var go = Puppet(prefab, name + "_Body", holder);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            holder.localScale = Vector3.one * scale;
            if (LieOnGround(holder, at, yaw)) return;   // the goat, sheep and cow lie in the pack's pose
            holder.SetPositionAndRotation(at, Lying(yaw));
            // ground it in the pose it shows in play (its first idle frame), not the bind pose (wings spread: it floated)
            var animator = go.GetComponentInChildren<Animator>();
            var clips = animator && animator.runtimeAnimatorController ? animator.runtimeAnimatorController.animationClips : new AnimationClip[0];
            var idle = clips.FirstOrDefault(c => c.name.Contains("Idle")) ?? clips.FirstOrDefault();
            if (idle)
            {
                idle.SampleAnimation(animator.gameObject, 0f);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
            }
            RestOnGround(holder, at.y);
            foreach (var anim in go.GetComponentsInChildren<Animator>(true)) anim.speed = 0.35f;   // breathing
        }

        // ---------- animals (called after the navigation mesh is baked) ----------

        static void PlaceLaterPredators(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            // side-on to the hunter coming up the trail (owner, 2026-12-04, for the first wolf), its mouth over the kill
            // (the carcass's near half: `bite` is how far into it)
            void Place(GameObject prefab, string name, Vector2[] path, float bite, AnimalBehaviourSettings settings)
            {
                if (!prefab) { log.AppendLine($"WARNING: {name}: no prefab, hunt has no animal"); return; }
                Vector3 kill = W(path[path.Length - 1]);
                Vector3 approach = kill - W(path[path.Length - 2]); approach.y = 0f; approach.Normalize();
                Vector3 face = Vector3.Cross(Vector3.up, approach);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
                go.name = name;
                go.transform.SetParent(root, true);
                go.transform.rotation = Quaternion.LookRotation(face);
                float reach = MouthReach(go);
                Vector3 pos = GroundPoint(kill - face * (reach + bite));
                if (NavMesh.SamplePosition(pos, out var hit, 1.5f, NavMesh.AllAreas)) pos = hit.position;
                go.transform.position = pos;
                if (settings)
                    foreach (var c in new Component[] { go.GetComponent<AnimalBrain>(), go.GetComponent<AnimalSenses>(), go.GetComponent<AnimalHealth>() })
                        if (c) SetRefs(c, ("settings", settings));
                log.AppendLine($"{name} placed side-on at its kill {pos}, mouth {reach:0.00} m ahead");
            }
            Place(a.foxPrefab, "Fox_H03", FoxPath, 0.16f, a.fox);
            Place(a.jackalPrefab, "Jackal_H04", JackalPath, 0.04f, a.jackal);   // second jackal: its nose reaches straight down, so it stands closer
            Place(a.wolfPrefab, "Wolf_H05", GreyWolfPath, 0.15f, EnsureFifthHuntWolf(a.wolf, log));
            PlaceVixen(root, spawn, rot, a, log);   // hunt 6 (M4)
            PlacePack(root, spawn, rot, a, log);    // hunt 7 (M4): the watchtower and the wild dogs
            PlaceCache(root, spawn, rot, a, log);   // hunt 8 (M4): the hides and the jackal
            PlaceFoxGrass(root, spawn, rot, a, log);   // hunt 9 (M4): the fox, its stops and the call spot
            PlaceEscort(root, spawn, rot, a, log);     // hunt 10 (M4): the goats' spots, the pack and the leader
        }

        // The fifth hunt's wolf: nearly the full wolf. It notices a careless hunter from far off, runs a long way before
        // it settles, and charges when wounded and cornered.
        static AnimalBehaviourSettings EnsureFifthHuntWolf(AnimalBehaviourSettings wolf, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Wolf_Hunt5.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(wolf, t);
            t.name = name;
            t.roamRadius = 8f; t.feedSeconds = 600f; t.fleeDistance = 70f;
            t.fleeSettles = true; t.guardsKill = true;
            t.hearingMultiplier = 1.05f; t.hearingRate = 0.85f;
            t.smellRange = 38f; t.smellRate = 1.3f;
            t.sightRange = 46f; t.fieldOfView = 180f; t.sightRate = 1.05f;
            t.stillVisibility = 0.09f; t.crouchVisibility = 0.42f;
            t.alertThreshold = 0.4f; t.suspicionDecay = 0.13f; t.panicDistance = 6f;
            t.maxHealth = 120f; t.woundedFleeDistance = 40f; t.recoverPerSecond = 0.2f;
            t.chargeDistance = 8f;
            EditorUtility.SetDirty(t);
            log.AppendLine("fifth hunt wolf: sight 46 m, smell 38 m, hearing x1.05, flees 70 m and settles, charges within 8 m when wounded");
            return t;
        }

        // ---------- hunt data and set-ups (called from BuildHuntSession) ----------

        static HuntSetup[] BuildLaterHuntSetups(Transform root, Transform session, MentorScript tutorial, StringBuilder log)
        {
            Clue Find(string n) => root.GetComponentsInChildren<Clue>(true).FirstOrDefault(c => c.name == n);
            AnimalBrain Animal(string n) => root.GetComponentsInChildren<AnimalBrain>(true).FirstOrDefault(b => b.name == n);
            var list = new List<HuntSetup>();
            HuntSetup Setup(string name, string defPath, string mentorPath, System.Action<HuntDefinition, MentorScript> configure,
                string animal, string trailName, string centreName, string[] scene, string kill, EnvTimeOfDay.Mode time)
            {
                var h = EnsureAsset<HuntDefinition>(defPath, log);
                var m = EnsureAsset<MentorScript>(mentorPath, log);
                if (h.mentor != m) h.mentor = m;
                m.speakerName = "Ranger"; m.farmerName = "Farmer";
                m.mentorPortrait = tutorial.mentorPortrait; m.farmerPortrait = tutorial.farmerPortrait;
                configure(h, m);
                h.guided = false; h.readSignsOnStep = true; h.rescueAfterKill = true;   // owner 2026-12-11: save the animal after the kill
                EditorUtility.SetDirty(h); EditorUtility.SetDirty(m);

                var s = new GameObject(name).AddComponent<HuntSetup>();
                s.transform.SetParent(session, false);
                var trail = root.Find(trailName);
                var centre = new GameObject("MapCentre").transform;
                centre.SetParent(s.transform, false);
                var c = trail ? trail.Find(centreName) : null;
                centre.position = c ? c.position : Vector3.zero;
                var target = Animal(animal);
                s.hunt = h; s.target = target; s.mapCentre = centre; s.timeOfDay = time;
                s.attackScene = scene.Select(Find).Where(x => x).ToArray();
                s.killSite = Find(kill);
                s.parts = new[] { trail ? trail.gameObject : null, target ? target.gameObject : null }.Where(p => p).ToArray();
                if (!target || !trail || !s.killSite) log.AppendLine($"WARNING: {name}: animal {(bool)target}, trail {(bool)trail}, kill site {(bool)s.killSite}");
                list.Add(s);
                return s;
            }

            Setup("Hunt_R01_H03", ThirdHuntPath, HuntsDataDir + "/Mentor_R01_H03.asset", ConfigureFoxHunt, "Fox_H03", "Trail_Fox", "MapCentre_H03",
                new[] { "H3_Clue_0a_Feathers", "H3_Clue_0b_Hair" }, "H3_Clue_4_KillSite", EnvTimeOfDay.Mode.Day);
            Setup("Hunt_R01_H04", FourthHuntPath, HuntsDataDir + "/Mentor_R01_H04.asset", ConfigureJackalHunt, "Jackal_H04", "Trail_Jackal", "MapCentre_H04",
                new[] { "H4_Clue_0a_Digging", "H4_Clue_0b_Drag" }, "H4_Clue_4_KillSite", EnvTimeOfDay.Mode.Dawn);
            Setup("Hunt_R01_H05", FifthHuntPath, HuntsDataDir + "/Mentor_R01_H05.asset", ConfigureGreyWolfHunt, "Wolf_H05", "Trail_Wolf5", "MapCentre_H05",
                new[] { "H5_Clue_0a_Gate", "H5_Clue_0b_Drag" }, "H5_Clue_5_KillSite", EnvTimeOfDay.Mode.Day);
            list.Add(BuildVixenSetup(root, session, tutorial, log));   // hunt 6 (M4): the vixen, trap and survey
            list.Add(BuildPackSetup(root, session, tutorial, log));    // hunt 7 (M4): the pack at the paddock
            list.Add(BuildCacheSetup(root, session, tutorial, log));   // hunt 8 (M4): the jackal's cache
            list.Add(BuildFoxGrassSetup(root, session, tutorial, log));   // hunt 9 (M4): the fox in the long grass
            list.Add(BuildEscortSetup(root, session, tutorial, log));   // hunt 10 (M4): the pack leader
            log.AppendLine($"later hunts: {list.Count} set up (fox, jackal, grey wolf, vixen, pack, cache, fox grass, pack leader)");
            return list.ToArray();
        }

        static MentorLine Say(string text, MentorSpeaker who = MentorSpeaker.Mentor) => new MentorLine(text, who);
        // the farmer's own line, in his voice (ElevenLabs "Bill", 2026-12-11)
        static MentorLine Farmer(string text, string clip) =>
            new MentorLine(text, MentorSpeaker.Farmer) { voice = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/Voice/Farmer/VO_Farmer_{clip}.mp3") };
        static MentorScript.SignLine Sign(ClueKind kind, string text) => new MentorScript.SignLine { kind = kind, line = Say(text) };

        static void ConfigureFoxHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H03";
            h.title = "The hen house";
            h.targetName = "the fox";
            h.predator = "Fox";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Fox.png");
            h.summary = "At first light, a fox slipped into the yard and took a hen.";
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.NoSense), new HuntGoal(GoalKind.UnderTime, 420f) };
            h.pointFirstSign = true;
            h.briefing =
                "At first light a fox squeezed under the wire by the hen house and carried off a hen. It will be back for the rest.\n\n" +
                "A fox is small and quick, with sharp ears and a sharp nose. Its prints are small and run in a straight line. " +
                "Read the signs by the hen house and follow it to its den.";
            h.investigateTitle = "Check the hen house";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Track the fox";
            h.trackDetail = "Signs found {found} of {total}";
            h.stalkTitle = "The fox is near";
            h.stalkDetail = "Small and sharp-eared: move slowly.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Find it before it goes to ground.";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One clean shot. The hen is back in the run, and that fox won't be back.";
            h.killTitle = "The fox is down";
            h.killText = "The fox is down and the hen is home. A shot just behind the shoulder would have been quicker.";
            h.rescueTitle = "Save the hen";
            h.rescueDetail = "Walk to her to carry her home.";
            h.rescueLabel = "Hen";
            h.escapedTitle = "It got away";
            h.escapedText = "The fox slipped away. It knows the way to the hen house now. Come in slower, from downwind.";
            h.stalkDistance = 22f;

            m.opening = Say("A fox, after my hens. It'll be back every morning unless I stop it.", MentorSpeaker.Farmer);
            m.investigate = Say("Start at the hen house. A fox leaves little, so look closely.");
            m.investigateHint = Say("Feathers by the hen house. That's where it got in.");
            m.track = Say("Small prints, one in front of the other. That's a fox. Follow them.");
            m.stalk = Say("Its den is close. A fox hears a twig snap at fifty paces. Slow.");
            m.followBlood = Say("It's hit. Follow the blood before it gets into the rocks.");
            m.firstSign = new List<MentorScript.SignLine>
            {
                Sign(ClueKind.FurOrTwig, "Red hair with white tips. A fox, no doubt."),
                Sign(ClueKind.Footprint, "See how the prints run in one line? Only a fox walks that neatly."),
                Sign(ClueKind.Scat, "It marks its way home. The den isn't far."),
                Sign(ClueKind.KillSite, "Feathers everywhere. It's right here, get down."),
                Sign(ClueKind.BloodTrail, "Blood. Quick, before it goes to ground."),
            };
            m.runningPrint = Say("These are far apart. It ran here.");
            m.livePrint = Say("Fresh prints. Slow down, it's close.");
            m.mapHint = Say("");
            m.senseHint = Say("Lost it? Hunter Sense lights up the trail ahead.");
            m.senseHintAfterSeconds = 45f;
            m.firstScope = Say("Small target. Breathe out, hold, squeeze.");
            m.alarmPredator = Say("Birds going up. Something small is moving over there.");
            m.alarmScold = Say("Hear that bird scolding? It's found our fox.");
            m.alarmHunter = Say("You flushed those birds. The fox heard that too.");
            m.miss = Say("Missed. It'll bolt. Breathe, and wait for it to stop.");
            m.wounded = Say("");
            m.fled = Say("It ran. Give it a minute, then follow the fresh prints. Slower this time.");
            m.rescue = Farmer("The hen's still alive! Get to her, quick.", "HenAlive");
            m.medicine = Say(""); m.treat = Say("");
            m.predatorFirst = Farmer("Leave the hen for now. That fox will be back for her. Deal with the fox first.", "FirstFox");
            m.minGapSeconds = 2f;
        }

        static void ConfigureJackalHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H04";
            h.title = "Under the fence";
            h.targetName = "the jackal";
            h.predator = "Jackal";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Jackal.png");
            h.summary = "At first light, a jackal dug under the paddock fence and took a lamb.";
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.AllSigns), new HuntGoal(GoalKind.OneShot) };
            h.pointFirstSign = false;
            h.briefing =
                "At first light something dug under the paddock's south fence and took a lamb. The ranger heard jackals calling in the night.\n\n" +
                "A jackal is bolder than a fox and comes back to its kill. Its prints are bigger than a fox's and smaller than a " +
                "wolf's. Find where it got in, and follow it in the half light.";
            h.investigateTitle = "Check the paddock fence";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Track the jackal";
            h.trackDetail = "Signs found {found} of {total}";
            h.stalkTitle = "The jackal is near";
            h.stalkDetail = "Stay low. Wind in your face.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Find it before it recovers.";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One clean shot, and the lamb is on her feet again. The jackals will keep away from this farm.";
            h.killTitle = "The jackal is down";
            h.killText = "The jackal is down and the lamb is drinking again. A shot just behind the shoulder would have been quicker.";
            h.rescueTitle = "Save the lamb";
            h.rescueDetail = "Walk to her.";
            h.medicineTitle = "Fetch water";
            h.medicineDetail = "Fill the bucket at the pond by the paddock.";
            h.treatTitle = "Water the lamb";
            h.treatDetail = "Take the bucket back to her.";
            h.rescueLabel = "Lamb";
            h.medicineLabel = "Pond";
            h.escapedTitle = "It got away";
            h.escapedText = "The jackal got away. It knows where the lambs are now. Come in slower, and from downwind.";
            h.stalkDistance = 25f;

            m.opening = Say("Jackals. I heard them calling in the night. Now a lamb is gone.", MentorSpeaker.Farmer);
            m.investigate = Say("Walk the south fence. It came in low.");
            m.investigateHint = Say("Look along the bottom of the south fence.");
            m.track = Say("Bigger than a fox, smaller than a wolf. Follow it.");
            m.stalk = Say("A jackal comes back to its kill. It's close. Slow.");
            m.followBlood = Say("It's hit. Follow the blood.");
            m.firstSign = new List<MentorScript.SignLine>
            {
                Sign(ClueKind.ClawMarks, "It dug under the rail. Narrow claws: not a wolf."),
                Sign(ClueKind.DragMarks, "It pulled the lamb out here and went south-west."),
                Sign(ClueKind.Footprint, "Seven centimetres, middle toes forward. A jackal."),
                Sign(ClueKind.Scat, "Seeds and hair. A jackal eats anything."),
                Sign(ClueKind.KillSite, "There's the lamb. The jackal won't be far: get low."),
                Sign(ClueKind.BloodTrail, "Blood. Watch the grass ahead."),
            };
            m.runningPrint = Say("Far apart. It ran here.");
            m.livePrint = Say("These are fresh. It came back this way.");
            m.mapHint = Say("");
            m.senseHint = Say("Hard to see in this light? Hunter Sense shows the next sign.");
            m.senseHintAfterSeconds = 45f;
            m.firstScope = Say("Easy. Breathe out, hold it, then squeeze.");
            m.alarmPredator = Say("Birds going up over there. Something's moving.");
            m.alarmScold = Say("That bird's scolding. Could be our jackal.");
            m.alarmHunter = Say("You flushed those birds. Everything nearby heard.");
            m.miss = Say("Missed. Stay still. It may stop to look back.");
            m.wounded = Say("");
            m.fled = Say("It ran. Its fresh prints will lead you to it. Go slower.");
            m.rescue = Farmer("The lamb... she's still breathing. Go to her.", "LambAlive");
            m.medicine = Farmer("She's alive, but she's weak... She needs water. There's the pond, down by the paddock.", "LambWater");
            m.treat = Farmer("Now take the water back to the lamb.", "WaterBack");
            m.predatorFirst = Farmer("Not yet. The jackal will come back for the lamb. Deal with it first.", "FirstJackal");
            m.minGapSeconds = 2f;
        }

        static void ConfigureGreyWolfHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H05";
            h.title = "The grey wolf";
            h.targetName = "the wolf";
            h.predator = "Wolf";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Wolf.png");
            h.summary = "A big grey wolf dragged a calf from the paddock, far to the west.";
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.Unseen), new HuntGoal(GoalKind.LongShot, 60f) };
            h.pointFirstSign = false;
            h.briefing =
                "A big grey wolf pulled a calf out under the paddock gate and dragged it far to the west. This is the one that " +
                "has been watching the farm.\n\n" +
                "It is older, warier and stronger than the others. It sees and smells you from much further away, and a " +
                "wounded wolf this size will turn on you. Take your time, keep the wind in your face, and only take a clean shot.";
            h.investigateTitle = "Check the paddock gate";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Track the grey wolf";
            h.trackDetail = "Signs found {found} of {total}";
            h.stalkTitle = "The grey wolf is near";
            h.stalkDetail = "It sees far. Use cover, stay low.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Careful: a hurt wolf this size will charge.";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One clean shot on the wariest wolf of them all, and the calf is back with its mother. The Meadow is quiet again.";
            h.killTitle = "The grey wolf is down";
            h.killText = "The grey wolf is down and the calf is safe. It took more than one shot: wait for it to stand side-on, then aim behind the shoulder.";
            h.rescueTitle = "Save the calf";
            h.rescueDetail = "Walk to him to lead him home.";
            h.medicineTitle = "Fetch the vaccine";
            h.medicineDetail = "The medicine box by the farmhouse.";
            h.treatTitle = "Vaccinate the calf";
            h.treatDetail = "Take the vaccine back to him.";
            h.rescueLabel = "Calf";
            h.medicineLabel = "Vaccine";
            h.escapedTitle = "It got away";
            h.escapedText = "The grey wolf got away. It saw you long before you saw it. Come in slower, use the bushes, keep the wind in your face.";
            h.stalkDistance = 32f;

            m.opening = Say("A calf this time. It's the big grey one, I know it.", MentorSpeaker.Farmer);
            m.investigate = Say("Start at the gate. Then we follow it, however far it went.");
            m.investigateHint = Say("The paddock's west gate. That's where it pulled the calf out.");
            m.track = Say("A long way west. Read every sign: this one doesn't make mistakes.");
            m.stalk = Say("It's close, and it sees further than the others. Bushes, wind, slow.");
            m.followBlood = Say("It's hit. Careful now: this one will charge.");
            m.firstSign = new List<MentorScript.SignLine>
            {
                Sign(ClueKind.ClawMarks, "Wide tooth holes. The biggest wolf yet."),
                Sign(ClueKind.DragMarks, "It dragged a whole calf. Strong animal."),
                Sign(ClueKind.Footprint, "Over twelve centimetres, pressed deep. Heavy."),
                Sign(ClueKind.Scat, "It marks this path. It's been here before."),
                Sign(ClueKind.FurOrTwig, "Long grey hair where it rested. Still going west."),
                Sign(ClueKind.KillSite, "The calf. It's here somewhere: don't move fast."),
                Sign(ClueKind.BloodTrail, "Blood. Stay ready, it may turn on you."),
            };
            m.runningPrint = Say("It ran here. Something spooked it.");
            m.livePrint = Say("Fresh, minutes old. Slow right down.");
            m.mapHint = Say("");
            m.senseHint = Say("Lost the trail? Hunter Sense will show the way.");
            m.senseHintAfterSeconds = 50f;
            m.firstScope = Say("Wait for it to stand side-on. Then breathe out, and squeeze.");
            m.alarmPredator = Say("Birds going up. That could be him.");
            m.alarmScold = Say("A bird scolding on the ground. He's there.");
            m.alarmHunter = Say("You flushed those birds. He'll know you're here.");
            m.miss = Say("Missed. Don't rush the next one.");
            m.wounded = Say("Hit, not clean. Ready yourself, he may come at you.");
            m.fled = Say("He ran. He'll stop when he thinks he's safe. Follow, slowly.");
            m.rescue = Farmer("The calf's alive! Go to him.", "CalfAlive");
            m.medicine = Farmer("That wolf bit him. He needs the rabies vaccine. It's in the medicine chest on the porch.", "VaccineNeeded");
            m.treat = Farmer("Got it. Now, back to the calf.", "VaccineBack");
            m.predatorFirst = Farmer("Leave the calf. The wolf is still out there, and he'll be back. Deal with him first.", "FirstWolf");
            m.minGapSeconds = 2f;
        }
    }
}
