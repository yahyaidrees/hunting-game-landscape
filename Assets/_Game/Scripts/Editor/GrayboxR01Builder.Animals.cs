using System.Text;
using Game.Animals;
using Game.Core.Wind;
using Game.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>Animals and wind part of the graybox builder: data, placeholder wolf, navigation mesh, wind HUD.</summary>
    public static partial class GrayboxR01Builder
    {
        const string AnimalsDataDir = Data + "/Animals";
        const string WorldDataDir = Data + "/World";
        const string WolfPrefabPath = "Assets/_Game/Prefabs/Animals/Wolf_Placeholder.prefab";
        const string NavMeshPath = "Assets/_Game/Scenes/Graybox/R01_Meadow_Graybox_NavMesh.asset";

        public sealed class AnimalAssets
        {
            public WindSettings wind;
            public AnimalBehaviourSettings wolf;
            /// <summary>The tutorial hunt's wolf: the same animal with duller senses and a gentler escape.</summary>
            public AnimalBehaviourSettings wolfTutorial;
            /// <summary>The second hunt's wolf: sharper than the tutorial's, gentler than the story hunts' full wolf.</summary>
            public AnimalBehaviourSettings wolfHunt2;
            public GameObject wolfPrefab;
            /// <summary>M3 predators (null when their source is not in staging).</summary>
            public AnimalBehaviourSettings fox, jackal, wildDog;
            public GameObject foxPrefab, jackalPrefab, wildDogPrefab;
        }

        // The first hunt is the tutorial (plan section 10, first session: "inspect one clue, follow one track, one
        // shot"). In the first playtest (2026-12-01) the full wolf saw and smelled testers long before they reached it
        // and fled "every time". This copy of its settings notices the hunter much later, stays at its kill, runs a
        // short way when alarmed or hit, recovers slowly and never charges. The full wolf is for later story hunts.
        static AnimalBehaviourSettings EnsureTutorialWolf(AnimalBehaviourSettings wolf, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Wolf_Tutorial.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(wolf, t);
            t.name = name;
            t.roamRadius = 6f; t.feedSeconds = 600f; t.fleeDistance = 30f;
            t.fleeSettles = true;   // a spooked wolf or a miss never ends the tutorial: it runs, stops, and waits
            t.guardsKill = true;    // owner, 2026-12-07: always found eating beside the goat, with look-around pauses
            t.hearingMultiplier = 0.5f; t.hearingRate = 0.5f;
            t.smellRange = 14f; t.smellRate = 0.8f;
            t.sightRange = 25f; t.fieldOfView = 160f; t.sightRate = 0.7f;
            t.stillVisibility = 0.05f; t.crouchVisibility = 0.3f;
            t.alertThreshold = 0.55f; t.suspicionDecay = 0.2f; t.panicDistance = 4f;
            t.woundedFleeDistance = 18f; t.recoverPerSecond = 0.15f;
            t.chargeDistance = 0f;   // no charge in the first hunt
            EditorUtility.SetDirty(t);
            log.AppendLine("tutorial wolf: sight 25 m, smell 14 m, hearing x0.5, flees 30 m and stays, wounded runs 18 m, no charge");
            return t;
        }

        // The second hunt (no marker, no coach): a wolf that notices a careless hunter at about two thirds of the full
        // wolf's ranges, runs 45 m when sure and then settles (a spooked wolf never ends the hunt yet), and charges when
        // wounded and cornered. The full wolf is kept for the story hunts after the slice.
        static AnimalBehaviourSettings EnsureSecondHuntWolf(AnimalBehaviourSettings wolf, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Wolf_Hunt2.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(wolf, t);
            t.name = name;
            t.roamRadius = 8f; t.feedSeconds = 600f; t.fleeDistance = 45f;
            t.fleeSettles = true;
            t.hearingMultiplier = 0.85f; t.hearingRate = 0.75f;
            t.smellRange = 28f; t.smellRate = 1.1f;
            t.sightRange = 38f; t.fieldOfView = 140f; t.sightRate = 0.9f;
            t.stillVisibility = 0.08f; t.crouchVisibility = 0.38f;
            t.alertThreshold = 0.45f; t.suspicionDecay = 0.15f; t.panicDistance = 5f;
            t.woundedFleeDistance = 30f; t.recoverPerSecond = 0.12f;
            t.chargeDistance = 6f;   // wounded and cornered, it turns on the hunter
            EditorUtility.SetDirty(t);
            log.AppendLine("second hunt wolf: sight 38 m, smell 28 m, hearing x0.85, flees 45 m and stays, charges within 6 m when wounded");
            return t;
        }

        static AnimalAssets EnsureAnimalAssets(Material blood, StringBuilder log)
        {
            foreach (var f in new[] { AnimalsDataDir, WorldDataDir, "Assets/_Game/Prefabs/Animals" }) EnsureFolder(f);
            var a = new AnimalAssets
            {
                wind = EnsureAsset<WindSettings>(WorldDataDir + "/WindSettings_R01.asset", log),
                wolf = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Wolf.asset", log),
            };
            a.wolfTutorial = EnsureTutorialWolf(a.wolf, log);
            a.wolfHunt2 = EnsureSecondHuntWolf(a.wolf, log);
            var mat = LitMaterial("GB_WolfPlaceholder", new Color(0.42f, 0.40f, 0.37f), log);
            a.wolfPrefab = BuildWolfPrefab(a.wolf, mat, blood, log);              // grey placeholder, kept as a fallback
            var real = EnsureRealWolf(a.wolf, blood, log);
            if (real) a.wolfPrefab = real;
            a.fox = EnsureFoxBehaviour(a.wolf, log);
            a.foxPrefab = EnsurePredator(FoxSpec(), a.fox, blood, log);
            a.jackal = EnsureJackalBehaviour(a.wolf, log);
            a.jackalPrefab = EnsurePredator(JackalSpec(), a.jackal, blood, log);
            a.wildDog = EnsureWildDogBehaviour(a.wolf, log);
            a.wildDogPrefab = EnsurePredator(WildDogSpec(), a.wildDog, blood, log);
            return a;
        }

        // Grey stand-in at wolf size (about 0.8 m at the shoulder, 1.4 m long) until the real wolf is through the pipeline.
        static GameObject BuildWolfPrefab(AnimalBehaviourSettings behaviour, Material mat, Material blood, StringBuilder log)
        {
            var root = new GameObject("Wolf_Placeholder");
            try
            {
                var agent = root.AddComponent<NavMeshAgent>();
                agent.speed = behaviour.walkSpeed;
                agent.radius = 0.35f;
                agent.height = 0.9f;
                agent.angularSpeed = 240f;
                agent.acceleration = 8f;
                agent.stoppingDistance = 0.2f;
                agent.autoBraking = true;

                var senses = root.AddComponent<AnimalSenses>();
                SetRefs(senses, ("settings", behaviour));
                var brain = root.AddComponent<AnimalBrain>();
                SetRefs(brain, ("settings", behaviour), ("senses", senses));

                var visual = new GameObject("Visual").transform;
                visual.SetParent(root.transform, false);
                Primitive(PrimitiveType.Capsule, visual, "Body", new Vector3(0f, 0.58f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.36f, 0.5f, 0.36f), mat);
                Primitive(PrimitiveType.Sphere, visual, "Head", new Vector3(0f, 0.78f, 0.6f), Quaternion.identity, new Vector3(0.26f, 0.26f, 0.3f), mat);
                Primitive(PrimitiveType.Cube, visual, "Snout", new Vector3(0f, 0.74f, 0.8f), Quaternion.identity, new Vector3(0.1f, 0.1f, 0.18f), mat);
                Primitive(PrimitiveType.Cube, visual, "EarL", new Vector3(-0.07f, 0.94f, 0.56f), Quaternion.identity, new Vector3(0.05f, 0.1f, 0.03f), mat);
                Primitive(PrimitiveType.Cube, visual, "EarR", new Vector3(0.07f, 0.94f, 0.56f), Quaternion.identity, new Vector3(0.05f, 0.1f, 0.03f), mat);
                Primitive(PrimitiveType.Cylinder, visual, "Tail", new Vector3(0f, 0.55f, -0.62f), Quaternion.Euler(-50f, 0f, 0f), new Vector3(0.07f, 0.22f, 0.07f), mat);
                foreach (var (x, z) in new[] { (-0.12f, 0.35f), (0.12f, 0.35f), (-0.12f, -0.35f), (0.12f, -0.35f) })
                    Primitive(PrimitiveType.Cylinder, visual, "Leg", new Vector3(x, 0.2f, z), Quaternion.identity, new Vector3(0.07f, 0.2f, 0.07f), mat);
                AddWolfCombat(root, behaviour, visual, blood);

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, WolfPrefabPath);
                log.AppendLine("saved " + WolfPrefabPath);
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void AddWindHud(RectTransform safe, Font font, Color parchment, Color forest)
        {
            Color amber = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
            var panel = NewRect("Wind", safe);
            Anchor(panel, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(340f, 84f));
            var bg = panel.gameObject.AddComponent<Image>();
            bg.color = new Color(forest.r, forest.g, forest.b, 0.75f); bg.raycastTarget = false;
            var arrowRect = NewRect("Arrow", panel);
            Anchor(arrowRect, new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(44f, 58f));
            arrowRect.gameObject.AddComponent<CanvasRenderer>();
            var arrow = arrowRect.gameObject.AddComponent<ArrowGraphic>();
            arrow.color = amber; arrow.raycastTarget = false;
            var label = NewText("Label", panel, font, "Wind", 28, parchment, TextAnchor.MiddleLeft);
            label.fontStyle = FontStyle.Bold;
            Fill(label.rectTransform, new Vector2(92f, 0f), new Vector2(-10f, 0f));
            SetRefs(panel.gameObject.AddComponent<WindIndicatorView>(), ("arrow", arrowRect), ("label", label), ("arrowGraphic", arrow));
        }

        static void BuildAnimalScene(Transform root, Vector3 spawn, Quaternion rot, AnimalAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));

            var windGo = new GameObject("WindSystem");
            windGo.transform.SetParent(root, false);
            SetRefs(windGo.AddComponent<WindSystem>(), ("settings", a.wind));

            // Navigation mesh over the hunting area (ground collider only; scattered nature has no colliders yet).
            var navGo = new GameObject("NavMesh");
            navGo.transform.SetParent(root, false);
            navGo.transform.position = spawn + rot * new Vector3(-12f, 0f, 14f);
            var surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.size = new Vector3(200f, 80f, 200f);
            surface.center = Vector3.zero;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~(1 << ConcealmentLayer);   // bushes are walk-through cover, not obstacles
            surface.BuildNavMesh();
            BuildAudioScene(root, log);
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath)) AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            log.AppendLine("baked " + NavMeshPath);

            // The wolf feeds at the end of its trail (the kill site).
            // Owner 2026-12-04: the wolf stands beside the wounded goat, side-on to the hunter coming up the trail, its
            // head down over the goat (its Feed state plays the eating clip; the jaw is about 0.83 m ahead of its feet,
            // further with the head lowered).
            Vector3 kill = W(WolfPath[WolfPath.Length - 1]);
            Vector3 approach = kill - W(WolfPath[WolfPath.Length - 2]); approach.y = 0f; approach.Normalize();
            Vector3 face = Vector3.Cross(Vector3.up, approach);   // side-on to the hunter
            Vector3 pos = GroundPoint(kill - face * 0.95f);
            if (NavMesh.SamplePosition(pos, out var hit, 1.5f, NavMesh.AllAreas)) pos = hit.position;
            var wolf = (GameObject)PrefabUtility.InstantiatePrefab(a.wolfPrefab, root.gameObject.scene);
            wolf.transform.SetParent(root, true);
            wolf.transform.SetPositionAndRotation(pos, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity);
            // this scene's hunt is the tutorial: its wolf uses the tutorial settings (brain, senses and health)
            if (a.wolfTutorial)
            {
                foreach (var c in new Component[] { wolf.GetComponent<AnimalBrain>(), wolf.GetComponent<AnimalSenses>(), wolf.GetComponent<AnimalHealth>() })
                    if (c) SetRefs(c, ("settings", a.wolfTutorial));
            }
            log.AppendLine($"wolf placed at the kill site {pos} ({(a.wolfTutorial ? "tutorial" : "full")} senses)");

            // the second hunt's wolf, lying up by its kill under the trees (switched on only in that hunt)
            Vector3 kill2 = W(SecondWolfPath[SecondWolfPath.Length - 1]);
            Vector3 pos2 = W(SecondWolfPath[SecondWolfPath.Length - 1] + new Vector2(1.6f, -1.2f));
            if (NavMesh.SamplePosition(pos2, out var hit2, 5f, NavMesh.AllAreas)) pos2 = hit2.position;
            var wolf2 = (GameObject)PrefabUtility.InstantiatePrefab(a.wolfPrefab, root.gameObject.scene);
            wolf2.name = "Wolf_H02";
            wolf2.transform.SetParent(root, true);
            Vector3 face2 = kill2 - pos2; face2.y = 0f;
            wolf2.transform.SetPositionAndRotation(pos2, face2.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face2) : Quaternion.identity);
            if (a.wolfHunt2)
                foreach (var c in new Component[] { wolf2.GetComponent<AnimalBrain>(), wolf2.GetComponent<AnimalSenses>(), wolf2.GetComponent<AnimalHealth>() })
                    if (c) SetRefs(c, ("settings", a.wolfHunt2));
            log.AppendLine($"second hunt's wolf placed at {pos2}");
            PlaceLaterPredators(root, spawn, rot, a, log);   // hunts 3 to 5: the fox, the jackal, the grey wolf
            PlaceDailyPredators(root, spawn, rot, a, log);   // the daily hunt (M4): its routes and resting predators
        }
    }
}
