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
        /// <summary>Height of the flat tabletop: a work table at the farmer's waist (the model comes low and long, so its
        /// legs are stretched).</summary>
        public const float TopHeight = 0.8f;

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
                float lift = TopHeight / Mathf.Max(0.01f, b.size.y);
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
