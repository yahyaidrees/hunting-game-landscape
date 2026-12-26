using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Editor.UiKit;
using Game.Farm;
using Game.Hunt;
using Game.UI;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// Builds the Farm scene, the home screen (Phase 2 plan, M2; decision 1: its own light scene, made from the
    /// farm we already have). The Meadow scene is copied whole (ground, vegetation, sky, light, ambience, the
    /// farmstead and its animals keep their exact look), then everything that belongs to the hunt is removed and
    /// the farm screen is added: the buildings players tap, extra animals that join as buildings level up,
    /// building sites shown during upgrades, the farm camera and the field-journal UI. Rebuild it after the
    /// Meadow's farm changes. The building data assets are created once and then only completed, so values tuned
    /// in the editor stay.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string DataDir = "Assets/_Game/Data/Farm";
        const string CatalogPath = DataDir + "/FarmCatalog.asset";
        const string HuntCatalogPath = "Assets/_Game/Data/Hunts/HuntCatalog_Story.asset";
        const string WoodMaterial = "Assets/_Game/Art/Environment/Farm/Materials/M_Farm_RoughWood.mat";

        static readonly string[] KeepRoots = { "AlpineEnv", "Sun", "PostProcess_Morning", "[Graybox]" };
        static readonly string[] KeepInGraybox = { "Farm", "GoatPen", "WindSystem", "Audio", "QualityTiers" };

        static Color Ink => UiPalette.Ink;
        static Color Parchment => UiPalette.Parchment;

        [MenuItem("Game/Farm/Build Farm Scene")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder("[farm] ");
            var catalog = EnsureData(log);
            EnsureDailyConfig(log);
            EnsureTrailCamConfig(log);
            EnsureLoginConfig(log);
            EnsureWorkshopConfig(log);
            EnsureStoreConfig(log);
            EnsurePassConfig(log);
            EnsureAdsConfig(log);
            EnsurePrivacyConfig(log);
            EnsureCloudConfig(log);
            CopyMeadow();

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(GameScenes.Farm, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                CaptureBoardMap(scene, log);   // M3: the hunt board's map, from the Meadow while its hunts are still in
                var background = Strip(scene, log);
                var buildings = PlaceBuildings(scene, catalog, log);
                var farmDog = PlaceDog(scene, log);   // M4: the kennel and the hunting dog
                var workshop = PlaceWorkshop(scene, log);   // M4: the workshop and the cage trap
                var woodpile = PlaceWoodpile(scene, log);    // the firewood pile gives wood
                var cam = AddCamera(scene, background, out var farmCamera);
                BuildUi(catalog, farmCamera, farmDog, workshop, woodpile, log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (previous.IsValid() && previous != scene) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            log.Append("saved ").Append(GameScenes.Farm);
            return log.ToString();
        }

        // ---------- data ----------

        static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{UiKitSprites.IconDir}/I_{name}.png");

        static FarmCatalog EnsureData(StringBuilder log)
        {
            Directory.CreateDirectory(DataDir);
            BuildingLevel L(int income, int animals, int loss, int coins, int leather) =>
                new BuildingLevel { incomePerHour = income, animals = animals, raidLossPercent = loss, coins = coins, leather = leather };

            // plan section 9: a full 8-hour storage is about one story hunt at the start (22 an hour: 176 coins);
            // the first three upgrades cost less than one hunt; timers 1 min, 5 min, 30 min, 2 h, 8 h
            var pen = EnsureBuilding("goat_pen", "Goat Pen", BuildingKind.Livestock, "GoatPen", "Goats", "GoatPen",
                "Healthy goats earn coins while you are away.",
                new[] { L(10, 3, 0, 0, 0), L(14, 4, 0, 60, 0), L(19, 4, 0, 120, 0), L(25, 5, 0, 250, 2), L(32, 6, 0, 500, 4), L(40, 6, 0, 900, 6) }, log);
            var paddock = EnsureBuilding("paddock", "Paddock", BuildingKind.Livestock, "Paddock", "Sheep", "Sheep",
                "Sheep and cows graze here. More room, more wool, more coins.",
                new[] { L(12, 3, 0, 0, 0), L(16, 4, 0, 70, 0), L(21, 4, 0, 140, 1), L(27, 5, 0, 280, 2), L(34, 6, 0, 550, 4), L(42, 6, 0, 1000, 6) }, log);
            var fences = EnsureBuilding("fences", "Fences", BuildingKind.Defence, "Fence", "", "",
                "Stronger fences and walls keep raiders off the animals: a raid takes less of the income.",
                new[] { L(0, 0, 50, 0, 0), L(0, 0, 44, 50, 1), L(0, 0, 38, 110, 1), L(0, 0, 32, 220, 3), L(0, 0, 26, 450, 5), L(0, 0, 20, 800, 8) }, log);
            // what can be seen from each level on (the parts: GrayboxR01Builder.FarmLooks); a level without one brings an animal
            Brings(pen, "New rails close the side the wolf tore open.", "The goats get a hay rack with a roof of its own.", "", "",
                        "A thatched roof keeps the rain off the goats.");
            Brings(paddock, "A water trough by the gate, and one more sheep.", "Two more rails go all the way round the fence.", "", "",
                            "The sheep get a thatched barn.");
            Brings(fences, "Red flags on a line round the paddock. Wolves do not like to pass them.", "A new stone wall along the west side of the field.",
                           "Lantern posts by the pens, the gate and the yard.", "The last wall round the field, and red flags for both pens.",
                           "A watchtower that looks out over the whole farm.");

            var catalog = AssetDatabase.LoadAssetAtPath<FarmCatalog>(CatalogPath);
            if (!catalog)
            {
                catalog = ScriptableObject.CreateInstance<FarmCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
                log.Append("farm catalog created; ");
            }
            catalog.buildings = new List<BuildingDefinition> { pen, paddock, fences };
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        static BuildingDefinition EnsureBuilding(string id, string title, BuildingKind kind, string icon, string animalsLabel, string animalsIcon,
                                                 string description, BuildingLevel[] levels, StringBuilder log)
        {
            string path = $"{DataDir}/Building_{title.Replace(" ", "")}.asset";
            var d = AssetDatabase.LoadAssetAtPath<BuildingDefinition>(path);
            if (!d)
            {
                d = ScriptableObject.CreateInstance<BuildingDefinition>();
                d.id = id; d.title = title; d.kind = kind; d.description = description;
                d.animalsLabel = animalsLabel; d.levels = levels;
                AssetDatabase.CreateAsset(d, path);
                log.Append($"{title} created; ");
            }
            if (!d.icon) d.icon = Icon(icon);
            if (!d.animalsIcon && animalsIcon != "") d.animalsIcon = Icon(animalsIcon);
            EditorUtility.SetDirty(d);
            return d;
        }

        /// <summary>Fills in what each level from 2 on brings, where nothing is written yet.</summary>
        static void Brings(BuildingDefinition d, params string[] from2)
        {
            for (int i = 0; i < from2.Length && i + 1 < d.levels.Length; i++)
                if (string.IsNullOrEmpty(d.levels[i + 1].brings)) d.levels[i + 1].brings = from2[i];
            EditorUtility.SetDirty(d);
        }

        // ---------- the scene: the Meadow, without the hunt ----------

        static void CopyMeadow()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.path == GameScenes.Meadow && s.isDirty) throw new System.Exception("save the Meadow scene first: the farm is copied from the file");
                if (s.path == GameScenes.Farm)
                {
                    if (SceneManager.sceneCount == 1) throw new System.Exception("open another scene before rebuilding the Farm scene");
                    EditorSceneManager.CloseScene(s, true);
                    i--;
                }
            }
            // the file is copied over the old one: the Farm scene keeps its GUID (build settings, references)
            File.Copy(GameScenes.Meadow, GameScenes.Farm, true);
            AssetDatabase.ImportAsset(GameScenes.Farm, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>Removes the hunt (player, HUDs, trails, wolves, story props). Returns the sky colour behind the camera.</summary>
        static Color Strip(Scene scene, StringBuilder log)
        {
            Color background = new Color(0.55f, 0.66f, 0.75f);
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.gameObject.scene == scene && c.name == "CameraPivot") background = c.backgroundColor;

            int removed = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!KeepRoots.Contains(root.name)) { Object.DestroyImmediate(root); removed++; continue; }
                if (root.name != "[Graybox]") continue;
                foreach (var child in root.transform.Cast<Transform>().ToArray())
                    if (!KeepInGraybox.Contains(child.name)) { Object.DestroyImmediate(child.gameObject); removed++; }
            }
            var env = Object.FindObjectsByType<EnvTimeOfDay>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(e => e.gameObject.scene == scene);
            if (env) { env.mode = EnvTimeOfDay.Mode.Day; EditorUtility.SetDirty(env); }
            log.Append($"Meadow copied, {removed} hunt objects removed; ");
            return background;
        }

        static T Find<T>(Scene scene, string path) where T : Component
        {
            var parts = path.Split('/');
            var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == parts[0]);
            if (!root) return null;
            var t = parts.Length == 1 ? root.transform : root.transform.Find(string.Join("/", parts.Skip(1)));
            return t ? t.GetComponent<T>() : null;
        }

        static Bounds RendererBounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.one);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static float GroundAt(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
                if (h.collider.GetComponentInParent<Livestock>() == null && h.collider.name.Contains("Ground") && h.point.y > best) best = h.point.y;
            if (float.IsNegativeInfinity(best))
                foreach (var h in hits) if (h.point.y > best) best = h.point.y;
            return float.IsNegativeInfinity(best) ? p.y : best;
        }

        // ---------- buildings ----------

        sealed class Placed
        {
            public FarmBuilding building;
            public Bounds bounds;
        }

        static List<Placed> PlaceBuildings(Scene scene, FarmCatalog catalog, StringBuilder log)
        {
            var root = new GameObject("FarmBuildings").transform;
            var herd = Find<Transform>(scene, "[Graybox]/Farm/Livestock");
            var animals = herd ? herd.Cast<Transform>().Select(t => t.gameObject).ToList() : new List<GameObject>();
            var goats = animals.Where(a => a.name == "Goat").ToList();
            var sheep = animals.Where(a => a.name == "Sheep").ToList();
            int added = Grow(goats, 6, 1001, GrayboxR01Builder.GoatPlaces) + Grow(sheep, 6, 1002);

            var placed = new List<Placed>
            {
                Building(root, catalog.Find("goat_pen"), RendererBounds(Find<Transform>(scene, "[Graybox]/GoatPen/Farm_GoatPen").transform),
                         goats, new Vector3(-1.2f, 0f, -3.2f), 5.4f),   // its tag clears the thatched roof of level 6
                Building(root, catalog.Find("paddock"), RendererBounds(Find<Transform>(scene, "[Graybox]/Farm/Farm_Paddock").transform),
                         sheep, new Vector3(-10.4f, 0f, 3.6f), 4.2f),
                Building(root, catalog.Find("fences"), RendererBounds(Find<Transform>(scene, "[Graybox]/Farm/StoneWalls").transform),
                         new List<GameObject>(), new Vector3(-4f, 0f, -5.4f), 3.0f),
            };
            int parts = 0;
            foreach (var p in placed) parts += AddLooks(scene, p.building, log);
            log.Append($"buildings: goat pen, paddock, fences; {added} animals and {parts} parts added for higher levels; ");
            return placed;
        }

        /// <summary>What the building's levels bring (GrayboxR01Builder.FarmLooks), each hidden until its level.</summary>
        static int AddLooks(Scene scene, FarmBuilding building, StringBuilder log)
        {
            var looks = GrayboxR01Builder.FarmLooks(building.Definition.id, building.transform, Find<Transform>(scene, "[Graybox]/GoatPen"),
                                                    Find<Transform>(scene, "[Graybox]/Farm"), log);
            var so = new SerializedObject(building);
            var list = so.FindProperty("looks");
            list.arraySize = looks.Count;
            for (int i = 0; i < looks.Count; i++)
            {
                var (part, from, to, still) = looks[i];
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("part").objectReferenceValue = part;
                e.FindPropertyRelative("from").intValue = from;
                e.FindPropertyRelative("to").intValue = to;
                e.FindPropertyRelative("still").boolValue = still;
                part.SetActive(from <= 1);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return looks.Count;
        }

        /// <summary>Adds copies of a herd's animals (same prefab, same area) until it has <paramref name="count"/>, each at
        /// its own of the <paramref name="places"/> (x and z from the area's middle, and which way it faces) or anywhere.</summary>
        static int Grow(List<GameObject> herd, int count, int seed, Vector3[] places = null)
        {
            if (herd.Count == 0) return 0;
            var rng = new System.Random(seed);
            int added = 0;
            while (herd.Count < count)
            {
                var source = herd[herd.Count % Mathf.Max(1, herd.Count)];
                var prefab = PrefabUtility.GetCorrespondingObjectFromSource(source);
                if (!prefab) break;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, source.scene);
                go.transform.SetParent(source.transform.parent, true);
                go.name = source.name;
                var from = new SerializedObject(source.GetComponent<Livestock>());
                var to = new SerializedObject(go.GetComponent<Livestock>());
                foreach (var f in new[] { "areaCentre", "areaHalf", "areaYaw", "idleStates", "walkState", "runState" })
                    to.CopyFromSerializedProperty(from.FindProperty(f));
                to.ApplyModifiedPropertiesWithoutUndo();
                Vector3 centre = from.FindProperty("areaCentre").vector3Value;
                Vector2 half = from.FindProperty("areaHalf").vector2Value;
                float yaw = from.FindProperty("areaYaw").floatValue;
                var local = new Vector3(((float)rng.NextDouble() * 2f - 1f) * half.x * 0.75f, 0f, ((float)rng.NextDouble() * 2f - 1f) * half.y * 0.75f);
                float turned = (float)rng.NextDouble() * 360f;
                if (places != null && herd.Count < places.Length) { var at = places[herd.Count]; local = new Vector3(at.x, 0f, at.y); turned = yaw + at.z; }
                var p = centre + Quaternion.Euler(0f, yaw, 0f) * local;
                p.y = GroundAt(p);
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, turned, 0f));
                herd.Add(go);
                added++;
            }
            return added;
        }

        static Placed Building(Transform root, BuildingDefinition def, Bounds b, List<GameObject> animals, Vector3 siteOffset, float markerHeight)
        {
            var go = new GameObject("Building_" + def.title.Replace(" ", ""));
            go.transform.SetParent(root, false);
            Vector3 c = b.center; c.y = GroundAt(c);
            go.transform.position = c;

            var tap = go.AddComponent<BoxCollider>();   // what a tap hits
            tap.isTrigger = true;
            tap.center = new Vector3(0f, b.size.y * 0.5f + 0.4f, 0f);
            tap.size = new Vector3(b.size.x + 1f, b.size.y + 2f, b.size.z + 1f);

            var marker = new GameObject("MarkerPoint").transform;
            marker.SetParent(go.transform, false);
            marker.position = new Vector3(c.x, b.max.y + markerHeight * 0.35f + 1.2f, c.z);

            var site = BuildingSite(go.transform, c + siteOffset);
            site.SetActive(false);

            var fb = go.AddComponent<FarmBuilding>();
            var so = new SerializedObject(fb);
            so.FindProperty("definition").objectReferenceValue = def;
            so.FindProperty("markerPoint").objectReferenceValue = marker;
            so.FindProperty("buildingSite").objectReferenceValue = site;
            var list = so.FindProperty("animals");
            list.arraySize = animals.Count;
            for (int i = 0; i < animals.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = animals[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return new Placed { building = fb, bounds = b };
        }

        /// <summary>A small building site shown while an upgrade runs: a plank stack and a timber frame with a cross beam.</summary>
        static GameObject BuildingSite(Transform parent, Vector3 at)
        {
            var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMaterial);
            var site = new GameObject("BuildingSite");
            site.transform.SetParent(parent, false);
            at.y = GroundAt(at);
            site.transform.position = at;
            void Box(string name, Vector3 local, Vector3 size, Vector3 euler)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = name;
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(site.transform, false);
                b.transform.localPosition = local;
                b.transform.localRotation = Quaternion.Euler(euler);
                b.transform.localScale = size;
                var r = b.GetComponent<MeshRenderer>();
                if (wood) r.sharedMaterial = wood;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            for (int i = 0; i < 4; i++)
                Box("Plank" + i, new Vector3(0.02f * i, 0.06f + i * 0.09f, 0.05f * (i % 2)), new Vector3(2.4f, 0.08f, 0.32f), new Vector3(0f, i * 4f - 6f, 0f));
            Box("PostL", new Vector3(-1.1f, 1.1f, 0.9f), new Vector3(0.14f, 2.2f, 0.14f), Vector3.zero);
            Box("PostR", new Vector3(1.1f, 1.1f, 0.9f), new Vector3(0.14f, 2.2f, 0.14f), Vector3.zero);
            Box("Beam", new Vector3(0f, 2.15f, 0.9f), new Vector3(2.5f, 0.14f, 0.16f), Vector3.zero);
            Box("Brace", new Vector3(0f, 1.15f, 0.9f), new Vector3(2.6f, 0.1f, 0.1f), new Vector3(0f, 0f, 38f));
            return site;
        }

        // ---------- the camera ----------

        static Camera AddCamera(Scene scene, Color background, out FarmCamera farmCamera)
        {
            var go = new GameObject("FarmCamera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1000f;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            go.AddComponent<AudioListener>();

            farmCamera = go.AddComponent<FarmCamera>();
            var home = new Vector3(18f, 0f, 3.5f);
            home.y = GroundAt(home);
            var so = new SerializedObject(farmCamera);
            so.FindProperty("cam").objectReferenceValue = cam;
            so.FindProperty("home").vector3Value = home;
            so.FindProperty("yaw").floatValue = 8f;
            so.FindProperty("distance").floatValue = 33f;
            so.FindProperty("distanceRange").vector2Value = new Vector2(14f, 46f);
            so.FindProperty("bounds").rectValue = Rect.MinMaxRect(2f, -12f, 30f, 24f);
            so.ApplyModifiedPropertiesWithoutUndo();
            // the editor shows the start view
            var rot = Quaternion.Euler(39f, 8f, 0f);
            go.transform.SetPositionAndRotation(home + rot * new Vector3(0f, 0f, -33f), rot);
            return cam;
        }

        // ---------- the screen ----------

        static GameObject Prefab(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit.PrefabDir}/{name}.prefab") ?? throw new System.Exception("kit prefab missing: " + name + " (Game/UI/Build UI Kit)");

        internal static RectTransform Instance(string prefab, Transform parent, string name)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(prefab), parent);
            go.name = name;
            return (RectTransform)go.transform;
        }

        internal static T Child<T>(Transform t, string path) where T : Component => t.Find(path).GetComponent<T>();

        internal static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var card = Kit.Place(Kit.Rect(name, parent), anchor, pos, size, anchor);
            var shadow = Kit.Stretch(Kit.Rect("Shadow", card), -30f, -40f, -30f, -18f);
            Kit.Image(shadow, Kit.Sprite("S_Shadow"), Color.white, Image.Type.Sliced);
            var paper = Kit.Stretch(Kit.Rect("Paper", card));
            Kit.Image(paper, Kit.Sprite("S_Panel"), Color.white, Image.Type.Tiled, true);
            return card;
        }

        static void BuildUi(FarmCatalog catalog, FarmCamera farmCamera, FarmDog farmDog, WorkshopParts workshop, FarmWoodpile woodpile, StringBuilder log)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();

            var canvasGo = new GameObject("FarmCanvas", typeof(RectTransform));
            canvasGo.layer = 5;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;   // plan section 12: scale by height
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)canvasGo.transform;

            var markers = Kit.Stretch(Kit.Rect("Markers", root));
            var tags = markers.gameObject.AddComponent<FarmTags>();
            var markerTemplate = Marker(markers);
            var tagTemplate = WorldTagTemplate(markers);

            var safe = Kit.Stretch(Kit.Rect("SafeArea", root));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            var top = TopBar(safe, out var refs);
            MaterialsRow(top);
            var income = IncomeCard(safe, out var incomeRefs);
            var right = RightSide(safe, out var rightRefs);
            var trapHint = RaidTrapHint(safe, out var trapHintLabel);
            DailyButton(safe, out var dailyRefs);
            LoginButton(safe, out var loginRefs);
            CameraButton(safe, out var cameraRefs);
            StoreButtons(safe, out var storeRefs);
            GunsButton(safe, out var gunsRefs);
            PassButton(safe, out var passRefs);
            var toast = Toast(safe);
            var guide = GuideUi(safe);

            var panel = BuildingPanelUi(root, out var panelComp);
            var board = BoardUi(root);
            var daily = DailyPanelUi(root, log);
            var login = LoginPanelUi(root, log);
            var trailCam = TrailCamPanelUi(root);
            var dogPanel = DogPanelUi(root);
            var workshopPanel = WorkshopPanelUi(root, log);
            var legend = LegendPanelUi(root, log);
            var gunRack = GunRackUi(root, true, log);
            var pass = PassPanelUi(root, log);
            var store = StorePanelUi(root, log);   // over the pass, and with it the thank-you card both use
            Kit.SetRefs(pass, ("overCard", Child<StoreThanks>(root, "StoreThanks")));
            var settings = SettingsPanelUi(root);
            var welcome = Welcome(root, out var welcomeRefs);
            var notifyAsk = NotifyAskUi(root, out var notifyRefs);
            NotificationSettingsSetup(log);
            var loading = Loading(root, out var loadingText);

            var sounds = GrayboxR01Builder.EnsureToolSounds(log);
            var view = new GameObject("FarmScreen").AddComponent<FarmHomeView>();
            Kit.SetRefs(view,
                ("catalog", AssetDatabase.LoadAssetAtPath<HuntCatalog>(HuntCatalogPath)), ("farmCatalog", catalog), ("farmCamera", farmCamera),
                ("farmLevel", refs.level), ("farmName", refs.name), ("hunterLevel", refs.hunter), ("levelFill", refs.fill), ("settingsButton", refs.settings), ("settings", settings),
                ("coinsPlus", refs.coinsPlus), ("gemsPlus", refs.gemsPlus),
                ("incomeTitle", incomeRefs.title), ("incomeAmount", incomeRefs.amount), ("incomeRate", incomeRefs.rate),
                ("storageFill", incomeRefs.fill), ("collectButton", incomeRefs.button), ("collectLabel", incomeRefs.label), ("doubleOffer", incomeRefs.doubled),
                ("raidAlert", rightRefs.raid), ("raidButton", rightRefs.raidButton), ("raidTitle", rightRefs.raidTitle), ("raidLoss", rightRefs.raidLoss),
                ("huntButton", rightRefs.hunt), ("huntLabel", rightRefs.huntLabel), ("huntNext", rightRefs.huntNext),
                ("buildingPanel", panelComp), ("markerPrefab", markerTemplate), ("tags", tags), ("toast", toast), ("board", board), ("legend", legend),
                ("welcome", welcome), ("welcomeTitle", welcomeRefs.title), ("welcomeBody", welcomeRefs.body),
                ("welcomeOk", welcomeRefs.ok), ("welcomeOkLabel", welcomeRefs.okLabel),
                ("ask", notifyAsk), ("askTitle", notifyRefs.title), ("askBody", notifyRefs.body), ("askIcon", notifyRefs.icon),
                ("askYes", notifyRefs.yes), ("askYesLabel", notifyRefs.yesLabel), ("askNo", notifyRefs.no), ("askNoLabel", notifyRefs.noLabel),
                ("alertsIcon", Kit.Icon("Wolf")), ("cloudIcon", Kit.Icon("Cloud")),
                ("loadingCover", loading), ("loadingText", loadingText), ("guide", guide),
                ("daily", daily), ("dailyButton", dailyRefs.button), ("dailyLabel", dailyRefs.label),
                ("dailyBadge", dailyRefs.badge), ("dailyBadgeCount", dailyRefs.count),
                ("login", login), ("loginButton", loginRefs.button), ("loginLabel", loginRefs.label), ("loginBadge", loginRefs.badge),
                ("trailCam", trailCam), ("cameraButton", cameraRefs.button), ("cameraLabel", cameraRefs.label), ("cameraBadge", cameraRefs.badge),
                ("dogPanel", dogPanel), ("farmDog", farmDog),
                ("store", store), ("storeButton", storeRefs.button), ("storeLabel", storeRefs.label),
                ("gunRack", gunRack), ("gunsButton", gunsRefs.button), ("gunsLabel", gunsRefs.label), ("gunsBadge", gunsRefs.badge),
                ("pass", pass), ("passButton", passRefs.button), ("passTitle", passRefs.title), ("passLine", passRefs.line),
                ("passBadge", passRefs.badge), ("passBadgeCount", passRefs.count),
                ("starterTag", storeRefs.starter), ("starterTitle", storeRefs.starterTitle), ("starterTime", storeRefs.starterTime), ("starterDot", storeRefs.starterDot),
                ("workshopPanel", workshopPanel), ("farmWorkshop", workshop.workshop), ("farmTrap", workshop.trap),
                ("tagPrefab", tagTemplate), ("farmWoodpile", woodpile), ("woodIcon", Kit.Icon("Wood")),
                ("woodCue", sounds.wood), ("collectCue", sounds.collect), ("buildCue", sounds.build), ("builtCue", sounds.built), ("raidCue", sounds.raid), ("raidTrapHint", trapHint), ("raidTrapHintLabel", trapHintLabel), ("workshopIcon", Kit.Icon("Workshop")), ("trapIcon", Kit.Icon("CageTrap")));
            log.Append("screen: top bar, income card, daily and rewards buttons, raid alert and Hunt button, building markers and panel, hunt board with the pine forest's page, the journal's page about the legend, daily panel, login panel, camera button and trail camera panel, dog panel, workshop panel and tags, store and starter tag, gun rack, hunter pass, settings, toast, veteran welcome, question card; ");
        }

        // the tag over a building
        static BuildingMarker Marker(RectTransform layer)
        {
            var r = Kit.Place(Kit.Rect("MarkerTemplate", layer), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 68f), new Vector2(0.5f, 0f));
            var bg = Kit.Image(r, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced, true);
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            r.gameObject.AddComponent<KitButton>();
            var circle = Kit.Place(Kit.Rect("LevelCircle", r), new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(64f, 64f), new Vector2(0f, 0.5f));
            Kit.Image(circle, Kit.Sprite("S_Circle"), UiPalette.Forest);
            var level = Kit.TextChild(circle, "Level", "1", Kit.Font.BodyBold, 34f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(level.rectTransform);
            var label = Kit.TextChild(r, "Label", "Goat Pen", Kit.Font.TitleSemi, 32f, Parchment, TextAlignmentOptions.MidlineLeft, Kit.Style.Outlined);
            Kit.Stretch(label.rectTransform, 78f, 0f, 14f, 0f);
            FitOneLine(label, 22f);

            var progress = Kit.Bar(r, "Progress", new Vector2(280f, 22f), UiPalette.Amber, 0.3f);
            Kit.Place(progress, new Vector2(0.5f, 0f), new Vector2(0f, -8f), new Vector2(280f, 22f), new Vector2(0.5f, 1f));
            progress.gameObject.SetActive(false);

            var ready = Kit.Place(Kit.Rect("UpgradeReady", r), Vector2.one, new Vector2(16f, 16f), new Vector2(50f, 50f), Vector2.one);
            Kit.Image(ready, Kit.Sprite("S_Circle"), UiPalette.Amber);
            var arrow = Kit.Place(Kit.Rect("Arrow", ready), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f), new Vector2(0.5f, 0.5f));
            Kit.Image(arrow, Kit.Sprite("S_Arrow"), Ink);
            arrow.localRotation = Quaternion.Euler(0f, 0f, 90f);
            ready.gameObject.SetActive(false);

            var m = r.gameObject.AddComponent<BuildingMarker>();
            Kit.SetRefs(m, ("button", button), ("level", level), ("label", label), ("progress", progress.gameObject),
                        ("progressFill", progress.Find("Fill")), ("upgradeReady", ready.gameObject));
            r.gameObject.SetActive(false);
            return m;
        }

        struct TopRefs { public TMP_Text level, name, hunter; public RectTransform fill; public Button settings, coinsPlus, gemsPlus; }

        static RectTransform TopBar(RectTransform safe, out TopRefs refs)
        {
            var bar = Kit.Rect("TopBar", safe);
            bar.anchorMin = new Vector2(0f, 1f); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(0f, -150f); bar.offsetMax = Vector2.zero;

            var badge = Instance("Kit_LevelBadge", bar, "Level");
            Kit.Place(badge, new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(124f, 124f), new Vector2(0f, 1f));
            var name = Kit.TextChild(bar, "FarmName", "Hill Farm", Kit.Font.Title, 40f, Parchment, TextAlignmentOptions.BottomLeft, Kit.Style.Outlined);
            Kit.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(166f, -18f), new Vector2(360f, 54f), new Vector2(0f, 1f));
            var xp = Kit.Bar(bar, "LevelBar", new Vector2(300f, 28f), UiPalette.Amber, 0.42f);
            Kit.Place(xp, new Vector2(0f, 1f), new Vector2(168f, -84f), new Vector2(300f, 28f), new Vector2(0f, 1f));
            var hunter = Kit.TextChild(bar, "HunterLevel", "Hunter level 1", Kit.Font.BodyBold, 26f, Parchment, TextAlignmentOptions.TopLeft, Kit.Style.Outlined);
            Kit.Place(hunter.rectTransform, new Vector2(0f, 1f), new Vector2(170f, -116f), new Vector2(360f, 34f), new Vector2(0f, 1f));

            var settings = Instance("Kit_RoundButton", bar, "Settings");
            Kit.Place(settings, Vector2.one, new Vector2(-26f, -18f), new Vector2(104f, 104f), Vector2.one);
            var gems = Instance("Kit_CurrencyCounter", bar, "Gems");
            Kit.Place(gems, Vector2.one, new Vector2(-158f, -34f), new Vector2(250f, 72f), Vector2.one);
            Child<Image>(gems, "Icon").sprite = Kit.Icon("Gem");
            var so = new SerializedObject(gems.GetComponent<CurrencyCounter>());
            so.FindProperty("currency").enumValueIndex = (int)Game.Save.Currency.Gems;
            so.ApplyModifiedPropertiesWithoutUndo();
            var coins = Instance("Kit_CurrencyCounter", bar, "Coins");
            Kit.Place(coins, Vector2.one, new Vector2(-448f, -34f), new Vector2(300f, 72f), Vector2.one);

            refs = new TopRefs
            {
                level = Child<TMP_Text>(badge, "Level"), name = name, hunter = hunter, fill = (RectTransform)xp.Find("Fill"),
                settings = settings.GetComponent<Button>(), coinsPlus = Child<Button>(coins, "Plus"), gemsPlus = Child<Button>(gems, "Plus"),
            };
            return bar;
        }

        struct IncomeRefs { public TMP_Text title, amount, rate, label; public RectTransform fill; public Button button; public AdOfferButton doubled; }

        static RectTransform IncomeCard(RectTransform safe, out IncomeRefs refs)
        {
            var card = Card(safe, "Income", Vector2.zero, new Vector2(40f, 40f), new Vector2(460f, 300f));
            var title = Kit.TextChild(card, "Title", "Livestock income", Kit.Font.TitleSemi, 32f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -18f), new Vector2(404f, 44f), new Vector2(0f, 1f));
            var coin = Kit.Place(Kit.Rect("Coin", card), new Vector2(0f, 1f), new Vector2(22f, -66f), new Vector2(80f, 80f), new Vector2(0f, 1f));
            Kit.Image(coin, Kit.Icon("Coin"), Color.white);
            var amount = Kit.TextChild(card, "Amount", "0", Kit.Font.BodyBold, 52f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Place(amount.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -66f), new Vector2(180f, 80f), new Vector2(0f, 1f));
            var rate = Kit.TextChild(card, "Rate", "22/h", Kit.Font.Body, 28f, UiPalette.Slate, TextAlignmentOptions.MidlineRight);
            Kit.Place(rate.rectTransform, new Vector2(1f, 1f), new Vector2(-26f, -66f), new Vector2(170f, 80f), new Vector2(1f, 1f));
            var bar = Kit.Bar(card, "Storage", new Vector2(408f, 24f), UiPalette.Forest, 0.3f);
            Kit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(408f, 24f), new Vector2(0.5f, 1f));
            var button = Kit.Button(card, "Collect", "Collect", 'S', UiPalette.Amber, Ink);
            var br = (RectTransform)button.transform;
            Kit.Place(br, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(300f, 84f), new Vector2(0.5f, 0f));
            refs = new IncomeRefs
            {
                title = title, amount = amount, rate = rate, fill = (RectTransform)bar.Find("Fill"), button = button,
                label = Child<TMP_Text>(br, "Label"),
                // M5: twice as much for an ad; Collect makes room for it (FarmHomeView)
                doubled = AdOffer(card, "DoubleOffer", 'S', new Vector2(0.5f, 0f), new Vector2(119f, 18f), new Vector2(174f, 84f)),
            };
            return card;
        }

        struct RightRefs { public GameObject raid; public Button raidButton, hunt; public TMP_Text raidTitle, raidLoss, huntLabel, huntNext; }

        static RectTransform RightSide(RectTransform safe, out RightRefs refs)
        {
            var hunt = Kit.Button(safe, "HuntButton", "Hunt", 'L', UiPalette.Amber, Ink);
            var hr = (RectTransform)hunt.transform;
            Kit.Place(hr, new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            var next = Kit.TextChild(safe, "NextHunt", "The Goat Pen", Kit.Font.TitleSemi, 30f, Parchment, TextAlignmentOptions.BottomRight, Kit.Style.Outlined);
            Kit.Place(next.rectTransform, new Vector2(1f, 0f), new Vector2(-48f, 166f), new Vector2(452f, 44f), new Vector2(1f, 0f));
            FitOneLine(next, 22f);   // no wider than the button: the tags over the farm stand beside both

            var raid = Kit.Button(safe, "RaidAlert", "", 'M', UiPalette.Alert, Parchment, Kit.Style.Outlined, "Wolf");
            var rr = (RectTransform)raid.transform;
            Kit.Place(rr, new Vector2(1f, 0f), new Vector2(-40f, 222f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            var label = Child<TMP_Text>(rr, "Label");
            Object.DestroyImmediate(label.gameObject);
            var icon = (RectTransform)rr.Find("Icon");
            Kit.Place(icon, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(84f, 84f), new Vector2(0f, 0.5f));
            var title = Kit.TextChild(rr, "Title", "Wolves near the paddock!", Kit.Font.TitleSemi, 31f, Parchment, TextAlignmentOptions.BottomLeft, Kit.Style.Outlined);
            Kit.Stretch(title.rectTransform, 114f, 58f, 18f, 12f);
            FitOneLine(title, 22f);
            var loss = Kit.TextChild(rr, "Loss", "Income -50% until you hunt", Kit.Font.Body, 25f, Parchment, TextAlignmentOptions.TopLeft, Kit.Style.Outlined);
            Kit.Stretch(loss.rectTransform, 114f, 14f, 18f, 64f);
            FitOneLine(loss, 18f);
            raid.gameObject.SetActive(false);

            refs = new RightRefs
            {
                raid = raid.gameObject, raidButton = raid, raidTitle = title, raidLoss = loss,
                hunt = hunt, huntLabel = Child<TMP_Text>(hr, "Label"), huntNext = next,
            };
            return hr;
        }

        /// <summary>One line that shrinks to fit (longer languages, longer names).</summary>
        internal static void FitOneLine(TMP_Text t, float min)
        {
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = min;
        }

        static FarmToast Toast(RectTransform safe)
        {
            var r = Kit.Place(Kit.Rect("Toast", safe), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1000f, 76f), new Vector2(0.5f, 1f));
            Kit.Image(r, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            r.gameObject.AddComponent<CanvasGroup>();
            var t = Kit.TextChild(r, "Text", "", Kit.Font.Body, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(t.rectTransform, 30f, 0f, 30f, 0f);
            t.enableAutoSizing = true; t.fontSizeMin = 22f; t.fontSizeMax = 32f;   // two lines fit (an upgrade and a farm level)
            var toast = r.gameObject.AddComponent<FarmToast>();
            Kit.SetRefs(toast, ("text", t));
            return toast;
        }

        static RectTransform BuildingPanelUi(RectTransform root, out BuildingPanel comp)
        {
            var p = Instance("Kit_Panel", root, "BuildingPanel");
            Kit.Stretch(p);
            var card = p.Find("Card");
            var body = card.Find("Body");
            var title = Child<TMP_Text>(card, "Header/Title");

            var pic = Kit.Place(Kit.Rect("Picture", body), new Vector2(0f, 1f), new Vector2(0f, -10f), new Vector2(300f, 300f), new Vector2(0f, 1f));
            var picture = Kit.Image(pic, Kit.Icon("GoatPen"), Color.white);
            var level = Kit.TextChild(body, "Level", "Level 1  ›  2", Kit.Font.BodyBold, 38f, Ink, TextAlignmentOptions.Center);
            Kit.Place(level.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -318f), new Vector2(300f, 56f), new Vector2(0f, 1f));

            var stats = new KitStatRow[3];
            for (int i = 0; i < 3; i++)
            {
                var row = Instance("Kit_StatRow", body, "Stat" + i);
                Kit.Place(row, new Vector2(0f, 1f), new Vector2(360f, -16f - i * 92f), new Vector2(620f, 76f), new Vector2(0f, 1f));
                stats[i] = row.GetComponent<KitStatRow>();
            }
            var note = Kit.TextChild(body, "Note", "", Kit.Font.Body, 28f, UiPalette.Slate, TextAlignmentOptions.BottomLeft);
            Kit.Place(note.rectTransform, Vector2.zero, new Vector2(360f, 168f), new Vector2(640f, 80f), Vector2.zero);
            var divider = Kit.Rect("Divider", body);
            divider.anchorMin = Vector2.zero; divider.anchorMax = new Vector2(1f, 0f); divider.pivot = new Vector2(0.5f, 0f);
            divider.offsetMin = new Vector2(0f, 150f); divider.offsetMax = new Vector2(0f, 158f);
            Kit.Image(divider, Kit.Sprite("S_Divider"), new Color(Ink.r, Ink.g, Ink.b, 0.5f), Image.Type.Sliced);

            // the price and the Upgrade button
            var cost = Kit.Stretch(Kit.Rect("Cost", body));
            var costLabel = Kit.TextChild(cost, "CostLabel", "Cost", Kit.Font.Body, 34f, new Color(Ink.r, Ink.g, Ink.b, 0.78f), TextAlignmentOptions.MidlineLeft);
            Kit.Place(costLabel.rectTransform, Vector2.zero, new Vector2(0f, 34f), new Vector2(96f, 76f), Vector2.zero);
            var prices = Kit.Place(Kit.Rect("Prices", cost), Vector2.zero, new Vector2(100f, 34f), new Vector2(440f, 76f), Vector2.zero);
            var h = prices.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 22f; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            (GameObject, TMP_Text) Price(string icon)
            {
                var item = Kit.Rect("Price_" + icon, prices);
                var ih = item.gameObject.AddComponent<HorizontalLayoutGroup>();
                ih.spacing = 6f; ih.childAlignment = TextAnchor.MiddleLeft;
                ih.childControlWidth = true; ih.childControlHeight = true; ih.childForceExpandWidth = false; ih.childForceExpandHeight = false;
                var ic = Kit.Rect("Icon", item);
                Kit.Image(ic, Kit.Icon(icon), Color.white);
                var le = ic.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = 64f;
                var t = Kit.TextChild(item, "Amount", "0", Kit.Font.BodyBold, 40f, Ink, TextAlignmentOptions.MidlineLeft);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                return (item.gameObject, t);
            }
            var (coinGo, coinAmount) = Price("Coin");
            var (leatherGo, leatherAmount) = Price("Leather");
            var (woodGo, woodAmount) = Price("Wood");
            var (ironGo, ironAmount) = Price("Iron");
            var up = Instance("Kit_ButtonMain", cost, "Upgrade");
            Kit.Place(up, new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(460f, 120f), new Vector2(1f, 0f));

            // the running upgrade
            var prog = Kit.Stretch(Kit.Rect("Progress", body));
            var progTitle = Kit.TextChild(prog, "Title", "Upgrading to level 2", Kit.Font.TitleSemi, 32f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Place(progTitle.rectTransform, Vector2.zero, new Vector2(0f, 92f), new Vector2(520f, 46f), Vector2.zero);
            var bar = Kit.Bar(prog, "Bar", new Vector2(500f, 30f), UiPalette.Amber, 0.3f);
            Kit.Place(bar, Vector2.zero, new Vector2(0f, 56f), new Vector2(500f, 30f), Vector2.zero);
            var left = Kit.TextChild(prog, "TimeLeft", "4 min left", Kit.Font.Body, 30f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Place(left.rectTransform, Vector2.zero, new Vector2(0f, 8f), new Vector2(500f, 44f), Vector2.zero);
            var finish = Kit.Button(prog, "Finish", "Finish  5", 'L', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Gem");
            var fr = (RectTransform)finish.transform;
            Kit.Place(fr, new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            var finishLabel = Child<TMP_Text>(fr, "Label");
            finishLabel.font = Kit.FontAsset(Kit.Font.BodyBold);
            finishLabel.fontSharedMaterial = Kit.OutlinedMaterial(Kit.Font.BodyBold);
            finishLabel.fontSize = 46f;
            // M5: time off for an ad, where the third line of figures is while nothing is being built
            var cut = AdOffer(prog, "CutOffer", 'M', new Vector2(0f, 1f), new Vector2(360f, -206f), new Vector2(420f, 92f));
            prog.gameObject.SetActive(false);

            var max = Kit.TextChild(body, "MaxLevel", "Highest level reached", Kit.Font.TitleSemi, 38f, UiPalette.Forest, TextAlignmentOptions.Center);
            max.rectTransform.anchorMin = Vector2.zero; max.rectTransform.anchorMax = new Vector2(1f, 0f); max.rectTransform.pivot = new Vector2(0.5f, 0f);
            max.rectTransform.offsetMin = new Vector2(0f, 30f); max.rectTransform.offsetMax = new Vector2(0f, 110f);
            max.gameObject.SetActive(false);

            // the panel's own message strip, just under the card (two lines: an upgrade and a farm level)
            var tr = Kit.Place(Kit.Rect("Toast", card), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(900f, 72f), new Vector2(0.5f, 1f));
            Kit.Image(tr, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            tr.gameObject.AddComponent<CanvasGroup>();
            var tt = Kit.TextChild(tr, "Text", "", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(tt.rectTransform, 30f, 0f, 30f, 0f);
            tt.enableAutoSizing = true; tt.fontSizeMin = 20f; tt.fontSizeMax = 32f;
            var toast = tr.gameObject.AddComponent<FarmToast>();
            Kit.SetRefs(toast, ("text", tt));

            comp = p.gameObject.AddComponent<BuildingPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title), ("picture", picture), ("level", level), ("note", note),
                ("incomeIcon", Kit.Icon("Income")), ("shieldIcon", Kit.Icon("Shield")), ("timerIcon", Kit.Icon("Timer")),
                ("costGroup", cost.gameObject), ("costLabel", costLabel),
                ("coinCost", coinGo), ("leatherCost", leatherGo), ("woodCost", woodGo), ("ironCost", ironGo),
                ("coinAmount", coinAmount), ("leatherAmount", leatherAmount), ("woodAmount", woodAmount), ("ironAmount", ironAmount),
                ("upgradeButton", up.GetComponent<Button>()), ("upgradeLabel", Child<TMP_Text>(up, "Label")),
                ("progressGroup", prog.gameObject), ("progressTitle", progTitle), ("progressFill", bar.Find("Fill")),
                ("timeLeft", left), ("finishButton", finish), ("finishAmount", finishLabel), ("cutOffer", cut), ("maxNote", max), ("toast", toast));
            var so = new SerializedObject(comp);
            var list = so.FindProperty("stats");
            list.arraySize = stats.Length;
            for (int i = 0; i < stats.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = stats[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return p;
        }

        struct WelcomeRefs { public TMP_Text title, body, okLabel; public Button ok; }

        static KitPanel Welcome(RectTransform root, out WelcomeRefs refs)
        {
            var p = Instance("Kit_Panel", root, "Welcome");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1180f, 870f);
            var body = card.Find("Body");
            // the present itself on top: the veteran's rifle
            var gun = Kit.Image(Kit.Rect("Rifle", body), Kit.Icon("VeteranRifle"), Color.white, Image.Type.Simple);
            gun.preserveAspect = true;
            Kit.Place(gun.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1010f, 224f), new Vector2(0.5f, 1f));
            var text = Kit.TextChild(body, "Text", "", Kit.Font.Body, 32f, Ink, TextAlignmentOptions.Center);
            text.enableAutoSizing = true; text.fontSizeMin = 24f; text.fontSizeMax = 32f;
            Kit.Stretch(text.rectTransform, 20f, 144f, 20f, 240f);
            var ok = Instance("Kit_ButtonMain", body, "Ok");
            Kit.Place(ok, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(460f, 120f), new Vector2(0.5f, 0f));
            refs = new WelcomeRefs { title = Child<TMP_Text>(card, "Header/Title"), body = text, ok = ok.GetComponent<Button>(), okLabel = Child<TMP_Text>(ok, "Label") };
            p.gameObject.SetActive(false);
            return p.GetComponent<KitPanel>();
        }

        static GameObject Loading(RectTransform root, out TMP_Text text)
        {
            var cover = Kit.Stretch(Kit.Rect("Loading", root));
            var img = Kit.Image(cover, null, new Color(0.09f, 0.12f, 0.09f, 0.94f), Image.Type.Simple, true);
            img.preserveAspect = false;
            text = Kit.TextChild(cover, "Text", "Loading...", Kit.Font.TitleSemi, 44f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(text.rectTransform);
            cover.gameObject.SetActive(false);
            return cover.gameObject;
        }
    }
}
