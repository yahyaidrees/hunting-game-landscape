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
    /// The Meadow's hunt 6, "The vixen" (M4; game plan section 16; owner, 2026-12-16): a trap and survey hunt in two
    /// parts. Part one, at dusk (the dawn light): her gap in the hen run (the hole the first fox tore), the cage trap set
    /// outside it, and her line east past the house to the big lone oak, where the trail camera is strapped on. Three
    /// hours later, part two at first light: the trap sprung and empty with red fur in its door, her fresh trail back
    /// to the oak, and there it splits. The fresh one goes north-east past the fir to where she lies up; the old one,
    /// from nights before, south-east to a cold bed by the rock. Positions are spawn-relative (x right, z forward).
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string SixthHuntPath = HuntsDataDir + "/Hunt_R01_06_Vixen.asset";
        const string SixthSetPath = HuntsDataDir + "/Hunt_R01_06a_VixenSet.asset";

        // the trap stands just outside the hole, its door (+Z) toward it; the hunter sets it from its far end. This is
        // its back end (its pivot): the door end is a trap's length west, at the wire (19.8) by the hole (2026-12-21:
        // from 20.35 its door end stood half a metre inside the run)
        static readonly Vector2 VixenTrapAt = new Vector2(19.92f + CageTrapBuilder.Length, 15.9f);
        static readonly Vector2 VixenTrapStand = new Vector2(21.55f, 15.5f);
        // the big lone oak east of the farm (the dressing's MD_TreeOak at about 43.0, 8.4): the camera tree
        static readonly Vector2 VixenOak = new Vector2(43.0f, 8.4f);

        // her way out every night: from the hole, north of the house like the first fox, then east to pass under the oak
        static readonly Vector2[] VixenLine =
        {
            new Vector2(20.4f, 15.9f), new Vector2(22.5f, 17.6f), new Vector2(26.5f, 20.4f), new Vector2(33.2f, 21.2f),
            new Vector2(37.8f, 16.8f), new Vector2(41.4f, 11.2f),
        };
        // last night's: on from the oak north-east, north of the fir (60.9, 19.8), to where she lies up
        static readonly Vector2[] VixenFresh =
        {
            new Vector2(41.4f, 11.2f), new Vector2(46f, 13f), new Vector2(51f, 17f), new Vector2(56.5f, 22.5f),
            new Vector2(62.5f, 26.5f), new Vector2(67.2f, 28.6f), new Vector2(71.5f, 29.8f),
        };
        // nights ago: from the oak south-east to an old bed in the lee of the rock (46.5, -6.5)
        static readonly Vector2[] VixenOld =
        {
            new Vector2(41.4f, 11.2f), new Vector2(42.0f, 7.0f), new Vector2(44.4f, 2.8f), new Vector2(46.8f, -1.0f), new Vector2(48.9f, -4.4f),
        };
        /// <summary>Where the camera looks: a point on her line short of the oak (she walks across its frame).</summary>
        static readonly Vector2 VixenCamLook = new Vector2(40.3f, 12.7f);

        static Vector2[] Concat(Vector2[] a, Vector2[] b) => a.Concat(b.Skip(1)).ToArray();

        // ---------- trails and signs (called with the other trails) ----------

        static void BuildVixenTrails(Transform root, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var redHair = LitMaterial("GB_FoxHair", new Color(0.62f, 0.32f, 0.14f), log);

            Trail NewTrail(string name, Vector2[] path, float age, string centreName, Vector2 centre)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.position = W(path[0]);
                var t = go.AddComponent<Trail>();
                t.species = a.fox;
                t.ageHours = age;
                t.printScale = 1.7f;        // as hunts 2 to 5: readable from standing height on grass
                t.minPrintOpacity = age >= 16f ? 0.55f : 1f;   // the old trail fainter, but still there to be judged
                t.points.Clear();
                foreach (var p in path) t.points.Add(W(p));
                if (centreName != null)
                {
                    var c = new GameObject(centreName).transform;
                    c.SetParent(go.transform, false);
                    c.position = W(centre);
                }
                return t;
            }

            // ----- part one: last night's line from the hole to the oak (a day old by dusk) -----
            var one = NewTrail("Trail_Vixen_Set", VixenLine, 14f, "MapCentre_H06a", MidOf(VixenLine));
            var s0 = AddClue(one, "H6a_Clue_0a_Hair", ClueKind.FurOrTwig, W(new Vector2(20.1f, 16.45f)), 0f,
                "Red hairs on the torn wire again, finer and paler than the last fox's. A vixen. She comes through the old " +
                "hole, and she has been coming every night.", a, 1.4f);
            FurAndTwig(s0.transform, redHair, a.twig);
            AddClue(one, "H6a_Clue_0b_Print", ClueKind.Footprint, W(new Vector2(21.6f, 16.9f)), 0f,
                "Small, neat prints going in and coming out on the same line, night after night. She knows her way, and she " +
                "goes out east.", a, 1.4f);
            var s2 = AddClue(one, "H6a_Clue_1_Scat", ClueKind.Scat, W(VixenLine[3]), 0f,
                "Fox droppings left on the wall's corner stone: she marks her way out. Still heading east.", a, 1.4f);
            Scatter(s2.transform, a.scat);
            var oak1 = AddClue(one, "H6a_Clue_2_Oak", ClueKind.FurOrTwig, W(VixenLine[VixenLine.Length - 1]), 0f,
                "Red hairs on the oak's bark where she brushes past it. Her prints pass under this tree every night: a " +
                "camera on its trunk will see her.", a, 1.8f);
            FurAndTwig(oak1.transform, redHair, a.twig);

            // ----- part two: last night's line again, fresh, and on to her bed; the old line beside it -----
            var two = NewTrail("Trail_Vixen", Concat(VixenLine, VixenFresh), 3f, "MapCentre_H06", MidOf(Concat(VixenLine, VixenFresh)));
            // at the trap's door end (toward the hole), the fur caught in the shut door's wire
            var t0 = AddClue(two, "H6_Clue_0a_Trap", ClueKind.FurOrTwig, W(new Vector2(VixenTrapAt.x - CageTrapBuilder.Length + 0.01f, VixenTrapAt.y)), 0f,
                "The cage trap is sprung and empty. Red fur is caught in the door: she was half in and pulled free. She " +
                "knows traps now, and she ran.", a, 1.6f);
            FurAndTwig(t0.transform, redHair, redHair);
            var tuft = t0.transform.Find("Fur");
            if (tuft) { tuft.localPosition = new Vector3(0f, 0.2f, 0.02f); tuft.localRotation = Quaternion.Euler(0f, 0f, 70f); }
            var stray = t0.transform.Find("Twig");
            if (stray) Object.DestroyImmediate(stray.gameObject);
            AddClue(two, "H6_Clue_0b_Print", ClueKind.Footprint, W(new Vector2(23.4f, 18.3f)), 0f,
                "Her prints from the trap, wide apart at first: she bolted. Then they settle into her trot east, the way " +
                "she goes every night.", a, 1.4f);
            var t2 = AddClue(two, "H6_Clue_1_Hair", ClueKind.FurOrTwig, W(VixenLine[3]), 0f,
                "Red hairs on the wall's corner stone, and they were not here at dusk. She came by a few hours ago.", a, 1.4f);
            FurAndTwig(t2.transform, redHair, a.twig);
            AddClue(two, "H6_Clue_2_Split", ClueKind.Footprint, W(VixenLine[VixenLine.Length - 1]), 0f,
                "Under the oak her prints go two ways: north-east, and south-east. One line is crisp, the other has " +
                "crumbled. Look closely before you choose.", a, 1.6f);
            AddClue(two, "H6_Clue_3_Print", ClueKind.Footprint, W(VixenFresh[2]), 0f,
                "Sharp edges, the grass still bent where she stepped: made in the night. This is her trail from the camera.", a, 1.4f);
            var t5 = AddClue(two, "H6_Clue_4_Scat", ClueKind.Scat, W(VixenFresh[4]), 0f,
                "Droppings, still damp. She went this way a few hours ago, toward the firs.", a, 1.4f);
            Scatter(t5.transform, a.scat);
            var bed = AddClue(two, "H6_Clue_5_Bed", ClueKind.Bed, W(VixenFresh[5]), 0f,
                "A hollow pressed in the grass, still warm, red hairs in it. She lay here and has moved on only a few " +
                "steps. Not a sound now.", a, 2.0f);
            GroundDecal(bed.transform, "Patch", a.killSite, new Vector2(1.2f, 0.9f));

            var old = NewTrail("Trail_Vixen_Old", VixenOld, 40f, null, Vector2.zero);
            AddClue(old, "H6_Old_1_Print", ClueKind.Footprint, W(VixenOld[2]), 0f,
                "Old prints, the edges crumbled and a blade of grass grown up through one. Two nights old at least.", a, 1.4f);
            var oldBed = AddClue(old, "H6_Old_2_Bed", ClueKind.Bed, W(VixenOld[VixenOld.Length - 1]), 0f,
                "An old bed in the lee of the rock, the grass springing back, and cold. She hasn't lain here for nights. " +
                "This isn't the way she went.", a, 2.0f);
            GroundDecal(oldBed.transform, "Patch", a.killSite, new Vector2(1.1f, 0.8f)).fadeFactor = 0.45f;

            // the props: part one's trap (set) and camera with the spots the hunter walks to; part two's sprung trap and camera
            Transform Spot(Transform parent, string name, Vector3 at)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.position = at;
                return t;
            }
            var setProps = new GameObject("VixenSetProps").transform;
            setProps.SetParent(root, false);
            VixenTrap(setProps, "CageTrap_Set", spawn, rot, true, log);
            var camSet = VixenCamera(setProps, "TrailCam_Set", spawn, rot, out var camStand, log);
            TrailCamLed(camSet, log);
            Spot(setProps, "TrapSpot", W(VixenTrapStand));
            Spot(setProps, "CameraSpot", camStand);
            // the point on her path the camera sees, turned the way she goes out (east, toward the oak): her photo shows that
            var lookAt = Spot(setProps, "CameraLook", W(VixenCamLook));
            Vector3 onward = W(VixenLine[VixenLine.Length - 1]) - W(VixenLine[VixenLine.Length - 2]); onward.y = 0f;
            lookAt.rotation = Quaternion.LookRotation(onward.normalized);
            var props = new GameObject("VixenProps").transform;
            props.SetParent(root, false);
            VixenTrap(props, "CageTrap_Sprung", spawn, rot, false, log);
            VixenCamera(props, "TrailCam_Oak", spawn, rot, out _, log);

            log.AppendLine($"vixen trails: set {one.points.Count} points, fresh {two.points.Count}, old {old.points.Count} " +
                           $"({one.GetComponentsInChildren<Clue>(true).Length + two.GetComponentsInChildren<Clue>(true).Length + old.GetComponentsInChildren<Clue>(true).Length} signs)");
        }

        // ---------- the vixen (called after the navigation mesh is baked) ----------

        static void PlaceVixen(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            if (!a.foxPrefab || !a.fox) { log.AppendLine("WARNING: vixen: no fox prefab, hunt 6 has no animal"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(a.foxPrefab, root.gameObject.scene);
            go.name = "Vixen_H06";
            go.transform.SetParent(root, true);
            go.transform.localScale = Vector3.one * 0.9f;   // a vixen is a little smaller than a dog fox
            Vector3 end = W(VixenFresh[VixenFresh.Length - 1]);
            Vector3 approach = end - W(VixenFresh[VixenFresh.Length - 2]); approach.y = 0f;
            if (NavMesh.SamplePosition(end, out var hit, 2f, NavMesh.AllAreas)) end = hit.position;
            go.transform.SetPositionAndRotation(end, Quaternion.LookRotation(Vector3.Cross(Vector3.up, approach.normalized)));
            var settings = EnsureVixenBehaviour(a.fox, log);
            foreach (var c in new Component[] { go.GetComponent<AnimalBrain>(), go.GetComponent<AnimalSenses>(), go.GetComponent<AnimalHealth>() })
                if (c) SetRefs(c, ("settings", settings));
            // she lies up where her fresh trail ends
            var brain = go.GetComponent<AnimalBrain>();
            if (brain)
            {
                var so = new SerializedObject(brain);
                so.FindProperty("startState").intValue = (int)AnimalState.LieUp;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            log.AppendLine($"vixen lying up at {end}");
        }

        // Hunt 6's vixen (game plan: "she bolts at the first noise"): the fox with sharper ears and a lower alarm, who
        // runs a shorter way and settles again, so her fresh running prints can be followed to where she stops.
        static AnimalBehaviourSettings EnsureVixenBehaviour(AnimalBehaviourSettings fox, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Fox_Vixen.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(fox, t);
            t.name = name;
            t.displayName = "Vixen";
            t.guardsKill = false;
            t.fleeDistance = 45f; t.fleeSettles = true;
            t.hearingMultiplier = 1.5f; t.hearingRate = 1.3f;
            t.alertThreshold = 0.34f; t.panicDistance = 7f;
            EditorUtility.SetDirty(t);
            log.AppendLine("vixen: hearing x1.5, alarm at 0.34, flees 45 m and settles");
            return t;
        }

        // ---------- props: the cage trap at the hole, the camera on the oak ----------

        static GameObject VixenTrap(Transform parent, string name, Vector3 spawn, Quaternion rot, bool set, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CageTrapBuilder.PrefabPath);
            if (!prefab) prefab = CageTrapBuilder.Build();
            if (!prefab) { log.AppendLine("WARNING: vixen: no cage trap prefab"); return new GameObject(name); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            go.name = name;
            go.transform.SetParent(parent, true);
            Vector3 at = GroundPoint(spawn + rot * new Vector3(VixenTrapAt.x, 0f, VixenTrapAt.y));
            go.transform.SetPositionAndRotation(at, rot * Quaternion.Euler(0f, -90f, 0f));   // its door (+Z) west, to the hole
            var open = go.transform.Find("DoorOpen");
            var shut = go.transform.Find("DoorShut");
            if (open) open.gameObject.SetActive(set);
            if (shut) shut.gameObject.SetActive(!set);
            if (set) TrapBait(go.transform, log).SetActive(true);
            return go;
        }

        /// <summary>The bait in a set cage trap: a lump of meat on the floor behind the treadle (hidden: the story drops it in).</summary>
        static GameObject TrapBait(Transform trap, StringBuilder log)
        {
            var old = trap.Find("Bait");
            if (old) Object.DestroyImmediate(old.gameObject);
            var bait = new GameObject("Bait").transform;
            bait.SetParent(trap, false);
            bait.localPosition = new Vector3(0.02f, 0.02f, 0.16f);
            var mat = LitMaterial("GB_TrapBait", new Color(0.42f, 0.13f, 0.1f), log);
            Primitive(PrimitiveType.Sphere, bait, "Meat", new Vector3(0f, 0.025f, 0f), Quaternion.Euler(0f, 30f, 0f), new Vector3(0.1f, 0.05f, 0.07f), mat);
            Primitive(PrimitiveType.Sphere, bait, "Meat2", new Vector3(0.035f, 0.02f, 0.03f), Quaternion.Euler(0f, -20f, 0f), new Vector3(0.06f, 0.04f, 0.05f), mat);
            bait.gameObject.SetActive(false);
            return bait.gameObject;
        }

        /// <summary>The trail camera's little red light, on its face (off: the story blinks it).</summary>
        static void TrailCamLed(GameObject cam, StringBuilder log)
        {
            var old = cam.transform.Find("Led");
            if (old) Object.DestroyImmediate(old.gameObject);
            // its body's box in its own space, from its vertices (world boxes swell once it is turned onto the trunk)
            bool any = false;
            var b = new Bounds();
            foreach (var mf in cam.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    Vector3 local = cam.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (!any) { b = new Bounds(local, Vector3.zero); any = true; } else b.Encapsulate(local);
                }
            }
            if (!any) return;
            string path = $"{GrayboxMatDir}/GB_TrailCamLed.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "GB_TrailCamLed" };
                mat.SetColor("_BaseColor", new Color(1f, 0.08f, 0.04f));
                AssetDatabase.CreateAsset(mat, path);
                log.AppendLine("created " + path);
            }
            var led = new GameObject("Led").transform;
            led.SetParent(cam.transform, false);
            led.localPosition = new Vector3(Mathf.Lerp(b.min.x, b.max.x, 0.25f), Mathf.Lerp(b.min.y, b.max.y, 0.8f), b.max.z + 0.002f);
            Primitive(PrimitiveType.Sphere, led, "Light", Vector3.zero, Quaternion.identity, Vector3.one * 0.012f, mat);
            led.gameObject.SetActive(false);
        }

        // The oak's trunk from the dressing's scatter: its middle and its radius at chest height toward a point (the
        // camera sits on the bark facing her path).
        static bool OakTrunk(Vector3 near, Vector3 toward, out Vector3 surface, out Vector3 outward)
        {
            surface = near; outward = Vector3.forward;
            var data = AssetDatabase.LoadAssetAtPath<FarmScatterData>(R01ScatterPath);
            if (!data) return false;
            float best = 6f; Vector3 trunk = Vector3.zero; float scale = 1f; Quaternion turn = Quaternion.identity; Mesh mesh = null;
            foreach (var c in data.cells)
            {
                var k = data.kinds[c.kind];
                if (k.detail || !k.mesh || !k.name.Contains("Oak")) continue;
                for (int i = 0; i < c.positionScale.Length; i++)
                {
                    var p = c.positionScale[i];
                    float d = new Vector2(p.x - near.x, p.z - near.z).magnitude;
                    if (d >= best) continue;
                    best = d; trunk = new Vector3(p.x, p.y, p.z); scale = p.w; turn = c.rotation[i]; mesh = k.mesh;
                }
            }
            if (!mesh) return false;
            outward = toward - trunk; outward.y = 0f; outward.Normalize();
            // the bark: the trunk's vertices between knee and head height, the farthest out toward the path
            float radius = 0.35f * scale;
            foreach (var v in mesh.vertices)
            {
                Vector3 w = turn * (v * scale);
                if (w.y < 0.6f || w.y > 1.4f) continue;
                Vector3 flat = new Vector3(w.x, 0f, w.z);
                if (flat.magnitude > 1.2f * scale) continue;   // the trunk, not a low branch
                if (Vector3.Angle(flat, outward) > 20f) continue;
                radius = Mathf.Max(radius, Vector3.Dot(flat, outward));
            }
            surface = trunk + outward * radius;
            return true;
        }

        static GameObject VixenCamera(Transform parent, string name, Vector3 spawn, Quaternion rot, out Vector3 standAt, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            Vector3 oak = W(VixenOak), look = W(VixenCamLook);
            if (!OakTrunk(oak, look, out var bark, out var outward))
            {
                log.AppendLine("WARNING: vixen: no oak in the dressing near the camera spot; the camera is on a guessed trunk");
                outward = (look - oak); outward.y = 0f; outward.Normalize();
                bark = oak + outward * 0.45f;
            }
            standAt = GroundPoint(bark + outward * 1.0f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.TrailCamPrefab);
            if (!prefab) prefab = MeshyPropBuilder.TrailCam();
            GameObject go = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene) : new GameObject();
            go.name = name;
            go.transform.SetParent(parent, true);
            Vector3 face = look - bark; face.y = 0f;
            // strapped at chest height, its back on the bark, its lens to her path
            go.transform.SetPositionAndRotation(new Vector3(bark.x, GroundPoint(bark).y + 0.85f, bark.z) + outward * 0.05f,
                                                Quaternion.LookRotation(face.normalized));
            if (!prefab) log.AppendLine("WARNING: vixen: no trail camera prefab (Game/Props: build it from SourceAssets/Downloads/Meshy/TrailCam)");
            return go;
        }

        // ---------- hunt data and set-ups (called from BuildLaterHuntSetups) ----------

        static HuntSetup BuildVixenSetup(Transform root, Transform session, MentorScript tutorial, StringBuilder log)
        {
            Clue Find(string n) => root.GetComponentsInChildren<Clue>(true).FirstOrDefault(c => c.name == n);
            Transform Spot(Transform parent, string name, Vector3 at)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.position = at;
                return t;
            }
            var sounds = EnsureToolSounds(log);
            var camCue = AssetDatabase.LoadAssetAtPath<Game.Core.Audio.SoundCue>(CueDir + "/Cue_TrailCamPlaced.asset");

            var h = EnsureAsset<HuntDefinition>(SixthHuntPath, log);
            var hs = EnsureAsset<HuntDefinition>(SixthSetPath, log);
            var m = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_R01_H06.asset", log);
            var ms = EnsureAsset<MentorScript>(HuntsDataDir + "/Mentor_R01_H06a.asset", log);
            foreach (var x in new[] { m, ms })
            {
                x.speakerName = "Ranger"; x.farmerName = "Farmer";
                x.mentorPortrait = tutorial.mentorPortrait; x.farmerPortrait = tutorial.farmerPortrait;
            }
            h.mentor = m; hs.mentor = ms;
            ConfigureVixenHunt(h, m);
            ConfigureVixenSet(hs, ms);
            foreach (var x in new Object[] { h, hs, m, ms }) EditorUtility.SetDirty(x);

            var trailSet = root.Find("Trail_Vixen_Set");
            var trail = root.Find("Trail_Vixen");
            var old = root.Find("Trail_Vixen_Old");
            var vixen = root.GetComponentsInChildren<AnimalBrain>(true).FirstOrDefault(b => b.name == "Vixen_H06");

            // part two: the hunt itself (the board's entry)
            var s = new GameObject("Hunt_R01_H06").AddComponent<HuntSetup>();
            s.transform.SetParent(session, false);
            var props = root.Find("VixenProps");
            var setProps = root.Find("VixenSetProps");
            if (!props || !setProps) { log.AppendLine("WARNING: vixen: no props (BuildVixenTrails did not run)"); return s; }
            var centre = Spot(s.transform, "MapCentre", trail ? trail.Find("MapCentre_H06").position : Vector3.zero);
            s.hunt = h; s.target = vixen; s.mapCentre = centre; s.timeOfDay = EnvTimeOfDay.Mode.Dawn;
            s.opening = OpeningKind.VixenMorning;   // the trap found sprung and empty (owner, 2026-12-21)
            s.attackScene = new[] { Find("H6_Clue_0a_Trap"), Find("H6_Clue_0b_Print") }.Where(x => x).ToArray();
            s.killSite = Find("H6_Clue_5_Bed");
            s.wrongTrail = old ? old.GetComponent<Trail>() : null;
            s.parts = new[] { trail ? trail.gameObject : null, old ? old.gameObject : null, vixen ? vixen.gameObject : null, props.gameObject }
                .Where(p => p).ToArray();

            // part one: the first visit, until the trap and the camera are out
            var p1 = new GameObject("PartOne").AddComponent<HuntSetup>();
            p1.transform.SetParent(s.transform, false);
            var centre1 = Spot(p1.transform, "MapCentre", trailSet ? trailSet.Find("MapCentre_H06a").position : Vector3.zero);
            p1.hunt = hs; p1.mapCentre = centre1; p1.timeOfDay = EnvTimeOfDay.Mode.Dawn;   // dusk: the warm low light
            p1.opening = OpeningKind.Vixen;   // she comes and escapes (owner, 2026-12-21)
            p1.attackScene = new[] { Find("H6a_Clue_0a_Hair"), Find("H6a_Clue_0b_Print") }.Where(x => x).ToArray();
            p1.killSite = Find("H6a_Clue_2_Oak");
            p1.trapSpot = setProps.Find("TrapSpot");
            p1.trapSet = setProps.Find("CageTrap_Set").gameObject;
            p1.cameraSpot = setProps.Find("CameraSpot");
            p1.cameraSet = setProps.Find("TrailCam_Set").gameObject;
            p1.cameraLook = setProps.Find("CameraLook");
            p1.trapSound = sounds.trapSet; p1.cameraSound = camCue;
            p1.parts = new[] { trailSet ? trailSet.gameObject : null, setProps.gameObject }.Where(p => p).ToArray();
            s.partOne = p1;

            if (!vixen || !trail || !old || !trailSet || !s.killSite || !p1.killSite)
                log.AppendLine($"WARNING: vixen: animal {(bool)vixen}, trails {(bool)trail}/{(bool)old}/{(bool)trailSet}, bed {(bool)s.killSite}, oak {(bool)p1.killSite}");
            log.AppendLine("hunt 6: the vixen, two parts (trap and camera, then the fresh trail)");
            return s;
        }

        static void ConfigureVixenSet(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H06_set";
            h.title = "The vixen";
            h.targetName = "the vixen";
            h.predator = "Fox";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Fox.png");
            h.summary = "A wary vixen comes for the hens every night. Set a cage trap at her gap and a camera on her path.";
            h.goals = new HuntGoal[0];
            h.pointFirstSign = true;
            h.guided = false; h.readSignsOnStep = true; h.rescueAfterKill = false;
            h.surveyWaitHours = 0f;
            h.briefing =
                "Another fox has found the hen house: a vixen, warier than the first. She comes every night and bolts at the " +
                "first sound, so there is no following her in the dark.\n\n" +
                "Read her way in at the hen run, set the cage trap at her gap, then find where her trail goes and strap the " +
                "trail camera on it. Come back once she has been.";
            h.investigateTitle = "Check the hen run";
            h.investigateDetail = "Signs read {found} of {total}";
            h.setTrapTitle = "Set the cage trap";
            h.setTrapDetail = "Just outside her gap in the wire.";
            h.trapLabel = "Trap";
            h.trackTitle = "Find her way out";
            h.trackDetail = "Signs found {found} of {total}";
            h.setCameraTitle = "Strap on the trail camera";
            h.setCameraDetail = "On the oak's trunk, facing her path.";
            h.cameraLabel = "Camera";
            h.setResultTitle = "The trap is set";
            h.setResultText = "The cage trap is at her gap and the camera is on the oak. Come back in {0} hours to see what they caught.";
            h.stalkDistance = 0f;

            // the opening cutscene says "She's back..." (VixenBack): the hunt starts on the plan instead
            m.opening = Say("Right. A trap at her gap, and a camera on her way out.", MentorSpeaker.Farmer);
            m.investigate = Say("Start at the hen run. Find where she gets in.");
            m.investigateHint = Say("The old hole in the wire, on the east side of the run.");
            m.setTrap = Say("Set the cage trap right outside her gap. Walk to it.");
            m.track = Say("Trap's set. Now follow her way out, and find a tree on her path for the camera.");
            m.setCamera = Say("This oak. Strap the camera on the trunk, facing her path.");
            m.firstSign = new System.Collections.Generic.List<MentorScript.SignLine>
            {
                Sign(ClueKind.FurOrTwig, "Paler, finer hair. A vixen."),
                Sign(ClueKind.Footprint, "In and out on one line. She comes the same way every night."),
                Sign(ClueKind.Scat, "She marks her way. East, past the house."),
            };
            m.runningPrint = Say(""); m.livePrint = Say("");
            m.mapHint = Say("");
            m.senseHint = Say("Lost her line? Hunter Sense shows the next sign.");
            m.senseHintAfterSeconds = 45f;
            m.firstScope = Say(""); m.miss = Say(""); m.wounded = Say(""); m.fled = Say("");
            m.alarmPredator = Say(""); m.alarmScold = Say("");
            m.alarmHunter = Say("Quiet. She'll hear about it from the birds.");
            m.rescue = Say(""); m.medicine = Say(""); m.treat = Say(""); m.predatorFirst = Say("");
            m.wrongTrail = Say("");
            m.minGapSeconds = 2f;
        }

        static void ConfigureVixenHunt(HuntDefinition h, MentorScript m)
        {
            h.huntId = "R01_H06";
            h.title = "The vixen";
            h.targetName = "the vixen";
            h.predator = "Fox";
            h.predatorIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Fox.png");
            h.summary = "A wary vixen comes for the hens every night. Trap her, film her, then follow her fresh trail.";
            h.goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.FreshTrail), new HuntGoal(GoalKind.Unseen) };
            h.pointFirstSign = false;
            h.guided = false; h.readSignsOnStep = true; h.rescueAfterKill = false;
            h.surveyWaitHours = 3f;
            h.photoCaption = "Trail camera, 2:14 a.m.";
            h.briefing =
                "The trap is sprung and empty: she was in it and pulled free. The camera on the oak caught her at 2:14, " +
                "heading east.\n\n" +
                "Where her prints split, judge which line is tonight's. She bolts at the first noise: move slowly, and keep " +
                "the wind in your face.";
            h.investigateTitle = "Check the trap";
            h.investigateDetail = "Signs read {found} of {total}";
            h.trackTitle = "Track the vixen";
            h.trackDetail = "Signs found {found} of {total}";
            h.stalkTitle = "The vixen is near";
            h.stalkDetail = "She hears everything. Slow and low.";
            h.followBloodTitle = "Follow the blood";
            h.followBloodDetail = "Find her before she goes to ground.";
            h.cleanKillTitle = "Clean kill";
            h.cleanKillText = "One clean shot on the warier fox. The trap and the camera did their work: the hens are safe.";
            h.killTitle = "The vixen is down";
            h.killText = "The vixen is down and the hens are safe. A shot just behind the shoulder would have been quicker.";
            h.escapedTitle = "She got away";
            h.escapedText = "The vixen slipped away. She will be back at the hen run. Read the fresh trail, and come in slower.";
            h.stalkDistance = 24f;

            // the morning cutscene says "The trap's sprung..." (VixenTrap): the hunt starts on what comes next
            m.opening = Say("She can't have gone far since. Let's see where she went.", MentorSpeaker.Farmer);
            m.investigate = Say("Look at the trap first. Then her prints.");
            m.investigateHint = Say("The cage trap, by the hole in the run.");
            m.track = Say("Her trail. Read it the way she went, past the house to the oak.");
            m.stalk = Say("She's close. She heard the last fox die. Slow.");
            m.followBlood = Say("She's hit. Follow the blood.");
            m.firstSign = new System.Collections.Generic.List<MentorScript.SignLine>
            {
                Sign(ClueKind.FurOrTwig, "Red fur in the door. She was in it, and pulled free."),
                Sign(ClueKind.Footprint, "Crisp prints are fresh. Crumbled ones are old. Judge them yourself now."),
                Sign(ClueKind.Scat, "Still damp. She went this way tonight."),
                Sign(ClueKind.Bed, "Still warm. She's right here: get down."),
                Sign(ClueKind.BloodTrail, "Blood. Quick, before she goes to ground."),
            };
            m.runningPrint = Say("Wide apart. She ran here.");
            m.livePrint = Say("Fresh, minutes old. She's close.");
            m.mapHint = Say("");
            m.senseHint = Say("Unsure which way? Hunter Sense shows the next sign.");
            m.senseHintAfterSeconds = 50f;
            m.firstScope = Say("Small target. Breathe out, hold, squeeze.");
            m.alarmPredator = Say("Birds going up. Something small is moving over there.");
            m.alarmScold = Say("That bird is scolding. It's found her.");
            m.alarmHunter = Say("You flushed those birds. She heard that.");
            m.miss = Say("Missed. She'll bolt. Let her settle, then follow.");
            m.wounded = Say("");
            m.fled = Say("She ran. Give her a minute, then follow the fresh prints. Slower this time.");
            m.rescue = Say(""); m.medicine = Say(""); m.treat = Say(""); m.predatorFirst = Say("");
            m.wrongTrail = Say("Cold. That's an old trail. Back to the oak, and take the fresh one.");
            m.minGapSeconds = 2f;
        }
    }
}
