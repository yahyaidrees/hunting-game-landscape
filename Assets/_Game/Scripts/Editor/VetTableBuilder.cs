using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The treatment table in the goat shelter (owner, 2026-12-07: "make it a proper medical table, you can make its
    /// model with meshi.ai"). Meshy text-to-3D (meshy-t2.5, PBR): a rustic wooden farm table with a tray and a bottle.
    /// This copies the download into the project, makes its URP material and a prefab scaled to a working height.
    /// </summary>
    public static class VetTableBuilder
    {
        const string SourceDir = "SourceAssets/Downloads/Meshy/VetTable/";
        const string ArtDir = "Assets/_Game/Art/Environment/Props/VetTable/";
        const string ModelPath = ArtDir + "VetTable.fbx";
        public const string PrefabPath = "Assets/_Game/Prefabs/Props/VetTable.prefab";
        const string MaterialPath = ArtDir + "M_VetTable.mat";

        /// <summary>Length of the table along its long side once scaled: it fits the shelter's right half, clear of the
        /// middle post and the haystack.</summary>
        public const float Length = 1.3f;
        /// <summary>Height of the flat work surface, measured on the mesh. Just under the farmer's hips (0.72 m): at 0.8 m
        /// the goat lay at his chest (owner, 2026-12-08).</summary>
        public const float TopHeight = 0.68f;

        [MenuItem("Game/Props/Build Vet Table (Meshy)")]
        public static void BuildMenu() => Debug.Log("vet table: " + AssetDatabase.GetAssetPath(Build()));

        /// <summary>The prefab, built if it is missing. Its pivot is on the ground at the table's centre and its long
        /// side runs along local X.</summary>
        public static GameObject Build()
        {
            CopySources();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (!model) { Debug.LogError("vet table: no model at " + ModelPath); return null; }
            var mat = Material();

            var root = new GameObject("VetTable");
            try
            {
                var mesh = (GameObject)PrefabUtility.InstantiatePrefab(model);
                mesh.name = "Mesh";
                mesh.transform.SetParent(root.transform, false);
                foreach (var r in mesh.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;

                // scale to the wanted length and height, then stand it on the ground at the centre
                var b = Bounds(mesh);
                float scale = Length / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                float lift = TopHeight / Mathf.Max(0.01f, SurfaceHeight(mesh, b));
                // the FBX root carries its own x100 file scale; it is not turned, so its Y is the world's up
                mesh.transform.localScale = Vector3.Scale(mesh.transform.localScale, new Vector3(scale, lift, scale));
                if (b.size.z > b.size.x) mesh.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * mesh.transform.localRotation;
                b = Bounds(mesh);
                mesh.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
                b = Bounds(mesh);

                var col = root.AddComponent<BoxCollider>();
                col.center = b.center; col.size = b.size;

                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // The work surface above the model's lowest point: where a ray straight down first meets the mesh, over the
        // middle of the top and a little either side of it along its length (the lowest of the three, should one hit
        // something standing on it). By the triangles: the top is a few large faces, with no vertices in its middle
        // (this model's top is flat and its highest point, but a regenerated one may carry a rim or a tray).
        static float SurfaceHeight(GameObject go, Bounds b)
        {
            float surface = float.MaxValue;
            foreach (float u in new[] { -0.2f, 0f, 0.2f })
            {
                float x = b.center.x + u * b.size.x, z = b.center.z;
                float hit = float.MinValue;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.sharedMesh) continue;
                    var m = mf.transform.localToWorldMatrix;
                    var v = mf.sharedMesh.vertices;
                    var tris = mf.sharedMesh.triangles;
                    for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
                    for (int i = 0; i < tris.Length; i += 3)
                        if (HeightOver(v[tris[i]], v[tris[i + 1]], v[tris[i + 2]], x, z, out float y)) hit = Mathf.Max(hit, y);
                }
                if (hit > float.MinValue) surface = Mathf.Min(surface, hit);
            }
            return surface == float.MaxValue ? b.size.y : surface - b.min.y;
        }

        // the height of triangle abc over the point (x, z), if it lies over it
        static bool HeightOver(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y)
        {
            y = 0f;
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f) return false;
            float wa = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
            float wb = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
            float wc = 1f - wa - wb;
            if (wa < 0f || wb < 0f || wc < 0f) return false;
            y = wa * a.y + wb * b.y + wc * c.y;
            return true;
        }

        static Bounds Bounds(GameObject go)
        {
            // from the vertices: a renderer's bounds are not up to date on an object made this frame
            bool any = false;
            var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            return b;
        }

        static void CopySources()
        {
            Directory.CreateDirectory(ArtDir);
            bool changed = false;
            void Copy(string from, string to)
            {
                if (File.Exists(ArtDir + to) || !File.Exists(SourceDir + from)) return;
                File.Copy(SourceDir + from, ArtDir + to);
                changed = true;
            }
            Copy("model.fbx", "VetTable.fbx");
            Copy("texture_0.png", "VetTable_BaseColor.png");
            Copy("texture_0_normal.png", "VetTable_Normal.png");
            if (changed) AssetDatabase.Refresh();

            if (AssetImporter.GetAtPath(ModelPath) is ModelImporter mi &&
                (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation))
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.SaveAndReimport();
            }
            Texture(ArtDir + "VetTable_BaseColor.png", false);
            Texture(ArtDir + "VetTable_Normal.png", true);
        }

        static void Texture(string path, bool normal)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == type && ti.maxTextureSize == 1024) return;
            ti.textureType = type;
            ti.maxTextureSize = 1024;   // a prop seen up close only in two short shots
            ti.SaveAndReimport();
        }

        static Material Material()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "VetTable_BaseColor.png"));
            mat.SetColor("_BaseColor", Color.white);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "VetTable_Normal.png");
            mat.SetTexture("_BumpMap", normal);
            if (normal) mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.22f);   // worn, oiled wood
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
