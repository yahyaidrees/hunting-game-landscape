using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Small props made in Meshy text-to-3D (PBR) for the hunts' stories (owner, 2026-12-11): the wooden water bucket
    /// and the hen house. Copies the download (SourceAssets/Downloads/Meshy/&lt;name&gt;: model.fbx and tex_0_*.png) into
    /// Art/Environment/Props/&lt;name&gt;, packs metallic and roughness for URP Lit, and saves a prefab scaled to a real
    /// height with its pivot on the ground at its centre. Safe to run again.
    /// </summary>
    public static class MeshyPropBuilder
    {
        public const string BucketPrefab = "Assets/_Game/Prefabs/Props/WaterBucket.prefab";
        public const string HenHousePrefab = "Assets/_Game/Prefabs/Props/HenHouse.prefab";
        public const string KennelPrefab = "Assets/_Game/Prefabs/Props/Kennel.prefab";
        public const string WorkshopPrefab = "Assets/_Game/Prefabs/Props/Workshop.prefab";
        public const string WorkshopFramePrefab = "Assets/_Game/Prefabs/Props/WorkshopFrame.prefab";
        public const float WorkshopHeight = 3.3f;
        // turns the models so their open fronts face local +Z (checked in composite shots after building):
        // the Meshy workshop already opens to +Z; the frame was made with its gables on Z, so it turns to match the workshop's ridge.
        const float WorkshopFrontYaw = 0f, WorkshopFrameFrontYaw = 90f;
        /// <summary>The kennel to its roof's ridge (M4: the hunting dog's home, a shepherd dog lies in its doorway).</summary>
        public const float KennelHeight = 1.05f;
        /// <summary>The Meshy kennel's doorway faces this way in its own space (degrees about Y from +Z); the prefab turns it to +Z.</summary>
        const float KennelDoorYaw = 0f;

        /// <summary>The bucket stands this tall with its handle up (a farm bucket: about 30 cm of wood).</summary>
        public const float BucketHeight = 0.44f;
        /// <summary>The hen house to its roof's ridge: a coop a man looks down into.</summary>
        public const float HenHouseHeight = 1.5f;

        [MenuItem("Game/Props/Build Bucket and Hen House (Meshy)")]
        public static void BuildMenu() { Bucket(); HenHouse(); Debug.Log("props: bucket and hen house"); }

        public static GameObject Bucket() => Build("Bucket", "WaterBucket", BucketPrefab, BucketHeight, Color.white, 0.25f, false, null);

        /// <summary>The hen house, its door (and the foot of its ramp) toward its local +Z, with a "RampFoot" marker.</summary>
        public static GameObject HenHouse() => Build("HenHouse", "HenHouse", HenHousePrefab, HenHouseHeight,
            new Color(0.62f, 0.58f, 0.53f), 0.12f, true, MarkRamp);   // Meshy's wood is new pine: aged to the farm's weathered timber (darker after seeing it by the house)

        /// <summary>The kennel (second Meshy try: closed walls, one arched doorway), its doorway toward its local +Z.</summary>
        public static GameObject Kennel() => Build("Kennel_v2", "Kennel", KennelPrefab, KennelHeight,
            new Color(0.66f, 0.6f, 0.53f), 0.1f, false, (root, b) =>
            {
                var mesh = root.transform.Find("Mesh");
                mesh.RotateAround(new Vector3(b.center.x, 0f, b.center.z), Vector3.up, -KennelDoorYaw);
            });

        /// <summary>The workshop (M4): an open-fronted timber shed with a bench and an anvil, its front toward local +Z.</summary>
        public static GameObject Workshop() => Build("Workshop", "Workshop", WorkshopPrefab, WorkshopHeight,
            new Color(0.8f, 0.76f, 0.7f), 0.12f, true, (root, b) => Turn(root, b, WorkshopFrontYaw));

        /// <summary>The workshop going up (its first day): a bare timber frame on the same footing.</summary>
        public static GameObject WorkshopFrame() => Build("WorkshopFrame", "WorkshopFrame", WorkshopFramePrefab, WorkshopHeight * 1.05f,
            new Color(0.82f, 0.74f, 0.64f), 0.1f, false, (root, b) => Turn(root, b, WorkshopFrameFrontYaw));

        public const string TrailCamPrefab = "Assets/_Game/Prefabs/Props/TrailCam.prefab";
        /// <summary>A trail camera about 15 cm tall (M4, hunt 6: strapped to the oak on the vixen's path).</summary>
        public const float TrailCamHeight = 0.16f;
        /// <summary>The Meshy camera's lens faces this way in its own space (degrees about Y from +Z); the prefab turns it to +Z.</summary>
        const float TrailCamLensYaw = 90f;   // its big round lens is on its +X side, the strap behind (checked in a render, 2026-12-16)

        /// <summary>The trail camera (Meshy), its lens toward local +Z, its back (the strap) toward -Z.</summary>
        public static GameObject TrailCam() => Build("TrailCam", "TrailCam", TrailCamPrefab, TrailCamHeight,
            Color.white, 0.25f, false, (root, b) => Turn(root, b, -TrailCamLensYaw));

        public const string WatchtowerPrefab = "Assets/_Game/Prefabs/Props/Watchtower.prefab";
        /// <summary>The watchtower to the top of its corner posts (hunt 7): its floor about 3.6 m up, a man's waist at the rail.</summary>
        public const float WatchtowerHeight = 5.0f;
        public const string LanternPrefab = "Assets/_Game/Prefabs/Props/Lantern.prefab";
        public const float LanternHeight = 0.32f;

        /// <summary>
        /// The watchtower (hunt 7, the pack at the paddock): an open machan of lashed logs from a ChatGPT reference
        /// image (Meshy image to 3D). Turned so its ladder leans toward local +Z, with a "Platform" marker on its floor
        /// (centre), a "LadderFoot" marker, a floor collider and a low rail collider all round.
        /// </summary>
        public static GameObject Watchtower() => Build("Watchtower", "Watchtower", WatchtowerPrefab, WatchtowerHeight,
            new Color(0.86f, 0.82f, 0.78f), 0.08f, false, MarkPlatform);

        /// <summary>A kerosene hurricane lantern (hunt 7: hung on the tower), with a "Flame" marker in its globe.</summary>
        public static GameObject Lantern() => Build("Lantern", "Lantern", LanternPrefab, LanternHeight, Color.white, 0.35f, false, (root, b) =>
        {
            var flame = new GameObject("Flame").transform;
            flame.SetParent(root.transform, false);
            flame.localPosition = new Vector3(0f, b.size.y * 0.5f, 0f);
            var hook = new GameObject("Hook").transform;
            hook.SetParent(root.transform, false);
            hook.localPosition = new Vector3(0f, b.size.y, 0f);
        });

        public const string BrushHidePrefab = "Assets/_Game/Prefabs/Props/BrushHide.prefab";
        /// <summary>The brush hide to the top of its stakes (hunt 8): a crouching man's eyes and rifle just clear it (at 1.15 m
        /// it hid the cache from him, 2026-12-21).</summary>
        public const float BrushHideHeight = 0.85f;

        /// <summary>
        /// A curved screen of stakes, lashed rails and cut leafy branches (hunt 8, the jackal's cache) from a ChatGPT
        /// reference (Meshy image to 3D). Turned so its long side runs along X and it bulges toward local +Z (the way
        /// the hunter watches); a "Seat" marker behind it, on its hollow side, is where he crouches.
        /// </summary>
        public static GameObject BrushHide() => Build("BrushHide", "BrushHide", BrushHidePrefab, BrushHideHeight,
            new Color(0.86f, 0.84f, 0.8f), 0.1f, false, (root, b) =>
            {
                var mesh = root.transform.Find("Mesh");
                var c = new Vector3(b.center.x, 0f, b.center.z);
                if (b.size.x < b.size.z) mesh.RotateAround(c, Vector3.up, 90f);   // its long side along X
                b = Bounds(mesh.gameObject);
                // an arc's points crowd toward its bulge, so their mean lies on the bulging side of the box's centre
                var pts = Points(mesh.gameObject);
                float meanZ = pts.Average(p => p.z);
                if (meanZ < b.center.z) mesh.RotateAround(c, Vector3.up, 180f);
                b = Bounds(mesh.gameObject);
                var seat = new GameObject("Seat").transform;
                seat.SetParent(root.transform, false);
                seat.localPosition = new Vector3(b.center.x, 0f, b.min.z - 0.75f);
                Debug.Log($"brush hide: {b.size.x:0.00} x {b.size.z:0.00} m, bulge toward +Z (mean {meanZ - b.center.z:+0.00;-0.00} m)");
            });

        static void MarkPlatform(GameObject root, Bounds b)
        {
            var mesh = root.transform.Find("Mesh");
            float H = b.size.y;
            // the ladder's foot: the lowest points farthest out (the four posts stand inside the footprint)
            var pts = Points(mesh.gameObject);
            Vector3 c = new Vector3(b.center.x, 0f, b.center.z);
            var feet = pts.Where(p => p.y < b.min.y + H * 0.05f).ToList();
            var far = feet.OrderByDescending(p => new Vector2(p.x - c.x, p.z - c.z).sqrMagnitude).Take(Mathf.Max(1, feet.Count / 10)).ToList();
            Vector3 foot = far.Aggregate(Vector3.zero, (s, p) => s + p) / far.Count;
            Vector3 dir = new Vector3(foot.x - c.x, 0f, foot.z - c.z);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            yaw = Mathf.Round(yaw / 90f) * 90f;   // square to the tower's sides
            mesh.RotateAround(c, Vector3.up, -yaw);
            b = Bounds(mesh.gameObject);
            pts = Points(mesh.gameObject);
            // the floor: the height between 55% and 85% up where the most vertices lie (the planks)
            int bins = 60; var count = new int[bins];
            foreach (var p in pts)
            {
                float t = (p.y - b.min.y) / H;
                if (t < 0.55f || t > 0.85f) continue;
                count[Mathf.Clamp((int)((t - 0.55f) / 0.3f * bins), 0, bins - 1)]++;
            }
            int best = System.Array.IndexOf(count, count.Max());
            float floorY = b.min.y + H * (0.55f + (best + 1f) / bins * 0.3f);
            // its extent: the posts (the points above the floor) bound it
            var top = pts.Where(p => p.y > floorY + 0.2f).ToList();
            Vector3 tmin = top.Aggregate(Vector3.positiveInfinity, Vector3.Min), tmax = top.Aggregate(Vector3.negativeInfinity, Vector3.Max);
            Vector3 centre = new Vector3((tmin.x + tmax.x) * 0.5f, floorY, (tmin.z + tmax.z) * 0.5f);
            Vector2 half = new Vector2(tmax.x - tmin.x, tmax.z - tmin.z) * 0.5f;
            var platform = new GameObject("Platform").transform;
            platform.SetParent(root.transform, false);
            platform.localPosition = centre;
            var ladder = new GameObject("LadderFoot").transform;
            ladder.SetParent(root.transform, false);
            float footZ = pts.Where(p => p.y < b.min.y + H * 0.05f).Max(p => p.z);
            ladder.localPosition = new Vector3(centre.x, 0f, footZ);
            var floor = root.AddComponent<BoxCollider>();
            floor.center = centre - new Vector3(0f, 0.1f, 0f);
            floor.size = new Vector3(half.x * 2f, 0.2f, half.y * 2f);
            // a rail all round, a little higher than the real one, so nothing walks off the edge
            foreach (var (o, s) in new[] { (new Vector3(half.x, 0.55f, 0f), new Vector3(0.1f, 1.1f, half.y * 2f)), (new Vector3(-half.x, 0.55f, 0f), new Vector3(0.1f, 1.1f, half.y * 2f)),
                                           (new Vector3(0f, 0.55f, half.y), new Vector3(half.x * 2f, 1.1f, 0.1f)), (new Vector3(0f, 0.55f, -half.y), new Vector3(half.x * 2f, 1.1f, 0.1f)) })
            {
                var rail = root.AddComponent<BoxCollider>();
                rail.center = centre + o; rail.size = s;
            }
            Debug.Log($"watchtower: floor {floorY:0.00} m up, {half.x * 2f:0.0} x {half.y * 2f:0.0} m, ladder turned {yaw} deg to +Z");
        }

        static void Turn(GameObject root, Bounds b, float yaw)
        {
            if (Mathf.Approximately(yaw, 0f)) return;
            var mesh = root.transform.Find("Mesh");
            mesh.RotateAround(new Vector3(b.center.x, 0f, b.center.z), Vector3.up, yaw);
            var box = root.GetComponent<BoxCollider>();
            if (box && (Mathf.Approximately(Mathf.Abs(yaw), 90f) || Mathf.Approximately(Mathf.Abs(yaw), 270f)))
                box.size = new Vector3(box.size.z, box.size.y, box.size.x);
        }

        static GameObject Build(string source, string name, string prefabPath, float height, Color tint, float smoothness, bool collider,
            System.Action<GameObject, Bounds> extra)
        {
            string src = $"SourceAssets/Downloads/Meshy/{source}/";
            string art = $"Assets/_Game/Art/Environment/Props/{name}/";
            Directory.CreateDirectory(art);
            string model = art + name + ".fbx", colour = art + $"T_{name}_BaseColor.png", normal = art + $"T_{name}_Normal.png", mask = art + $"T_{name}_MetalSmooth.png";
            bool changed = false;
            void Copy(string from, string to) { if (!File.Exists(to) && File.Exists(src + from)) { File.Copy(src + from, to); changed = true; } }
            Copy("model.fbx", model);
            Copy("tex_0_base_color.png", colour);
            Copy("tex_0_normal.png", normal);
            if (!File.Exists(mask) && File.Exists(src + "tex_0_roughness.png")) { PackMetalSmooth(src + "tex_0_metallic.png", src + "tex_0_roughness.png", mask); changed = true; }
            if (changed) AssetDatabase.Refresh();

            if (AssetImporter.GetAtPath(model) is ModelImporter mi &&
                (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation || mi.animationType != ModelImporterAnimationType.None))
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.SaveAndReimport();
            }
            Texture2D Tex(string path, bool isNormal, bool linear)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return null;
                ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !linear;
                ti.maxTextureSize = 1024;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                { name = "Android", overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
                ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            string matPath = art + $"M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", Tex(colour, false, false));
            mat.SetColor("_BaseColor", tint);
            var n = Tex(normal, true, true);
            mat.SetTexture("_BumpMap", n);
            if (n) mat.EnableKeyword("_NORMALMAP");
            var ms = Tex(mask, false, true);
            mat.SetTexture("_MetallicGlossMap", ms);
            if (ms) mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            if (!asset) { Debug.LogError("prop: no model at " + model); return null; }
            var root = new GameObject(name);
            try
            {
                var mesh = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                mesh.name = "Mesh";
                mesh.transform.SetParent(root.transform, false);
                foreach (var r in mesh.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                var b = Bounds(mesh);
                mesh.transform.localScale *= height / Mathf.Max(0.01f, b.size.y);
                b = Bounds(mesh);
                mesh.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
                b = Bounds(mesh);
                if (collider)
                {
                    var c = root.AddComponent<BoxCollider>();
                    c.center = b.center; c.size = b.size;
                }
                extra?.Invoke(root, b);
                Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // The hen house's ramp runs down to the ground in front of its door: the lowest vertices away from the legs. The
        // model is turned so they lie toward local +Z, the box collider is kept to the house (the ramp is walked over),
        // and a marker is put at the ramp's foot.
        static void MarkRamp(GameObject root, Bounds b)
        {
            var mesh = root.transform.Find("Mesh");
            var pts = Points(mesh.gameObject);
            float low = b.min.y + b.size.y * 0.06f;
            var feet = pts.Where(p => p.y < low).ToList();
            // the ramp's foot: the low points farthest from the centre (the legs stand inside the box's footprint)
            Vector3 c = new Vector3(b.center.x, 0f, b.center.z);
            var far = feet.OrderByDescending(p => new Vector2(p.x - c.x, p.z - c.z).sqrMagnitude).Take(Mathf.Max(1, feet.Count / 8)).ToList();
            Vector3 foot = far.Aggregate(Vector3.zero, (s, p) => s + p) / far.Count;
            Vector3 dir = new Vector3(foot.x - c.x, 0f, foot.z - c.z);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            mesh.RotateAround(Vector3.zero, Vector3.up, -yaw);   // the ramp toward +Z
            b = Bounds(mesh.gameObject);
            mesh.position -= new Vector3(b.center.x, 0f, b.center.z);
            pts = Points(mesh.gameObject);
            b = Bounds(mesh.gameObject);
            // the house itself: the points above the ramp's top (a third of the way up)
            var house = pts.Where(p => p.y > b.min.y + b.size.y * 0.3f).ToList();
            Vector3 hmin = house.Aggregate(Vector3.positiveInfinity, Vector3.Min), hmax = house.Aggregate(Vector3.negativeInfinity, Vector3.Max);
            var col = root.GetComponent<BoxCollider>();
            if (col) { col.center = new Vector3((hmin.x + hmax.x) * 0.5f, b.size.y * 0.5f, (hmin.z + hmax.z) * 0.5f); col.size = new Vector3(hmax.x - hmin.x, b.size.y, hmax.z - hmin.z); }
            var marker = new GameObject("RampFoot").transform;
            marker.SetParent(root.transform, false);
            float footZ = pts.Where(p => p.y < b.min.y + b.size.y * 0.06f).Max(p => p.z);
            marker.localPosition = new Vector3(0f, 0f, footZ);
            var door = new GameObject("Door").transform;
            door.SetParent(root.transform, false);
            door.localPosition = new Vector3(0f, b.size.y * 0.32f, hmax.z);   // the door's sill, on the house's front
        }

        static System.Collections.Generic.List<Vector3> Points(GameObject go)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) list.Add(m.MultiplyPoint3x4(v));
            }
            return list;
        }

        static Bounds Bounds(GameObject go)
        {
            var pts = Points(go);
            if (pts.Count == 0) return new Bounds();
            var b = new Bounds(pts[0], Vector3.zero);
            foreach (var p in pts) b.Encapsulate(p);
            return b;
        }

        static void PackMetalSmooth(string metallicPath, string roughnessPath, string outPath)
        {
            var metal = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var rough = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (File.Exists(metallicPath)) metal.LoadImage(File.ReadAllBytes(metallicPath));
            rough.LoadImage(File.ReadAllBytes(roughnessPath));
            var r = rough.GetPixels32();
            var m = metal.width == rough.width && metal.height == rough.height ? metal.GetPixels32() : null;
            var o = new Color32[r.Length];
            for (int i = 0; i < o.Length; i++) { byte mv = m != null ? m[i].r : (byte)0; o[i] = new Color32(mv, mv, mv, (byte)(255 - r[i].r)); }
            var outTex = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, false, true);
            outTex.SetPixels32(o);
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(metal); Object.DestroyImmediate(rough); Object.DestroyImmediate(outTex);
        }
    }
}
