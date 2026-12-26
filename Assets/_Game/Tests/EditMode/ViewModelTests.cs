using System.Collections.Generic;
using System.Linq;
using Game.Editor;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The hunter's hands and guns: light enough for a phone (owner, 2026-12-25), and whole after the reducer.</summary>
    public sealed class ViewModelTests
    {
        const int MostTriangles = 12000;

        readonly List<Object> made = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (var o in made) if (o) Object.DestroyImmediate(o);
            made.Clear();
        }

        static WeaponKit[] Kits() => AssetDatabase.FindAssets("t:WeaponKit", new[] { "Assets/_Game/Data/Weapons" })
            .Select(g => AssetDatabase.LoadAssetAtPath<WeaponKit>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

        static Mesh MeshOf(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;

        [Test]
        public void EveryGunKeepsItsBudget()
        {
            Assert.GreaterOrEqual(Kits().Length, 3);
            foreach (var kit in Kits())
            {
                var parts = kit.viewModel.GetComponentsInChildren<Renderer>(true);
                Assert.LessOrEqual(parts.Sum(r => MeshReducer.Triangles(MeshOf(r))), MostTriangles, kit.name);
                Assert.LessOrEqual(parts.Length, 4, kit.name + ": each part is a draw of its own");
                Assert.AreEqual(1, parts.Count(r => r.name.StartsWith("Arm")), kit.name + ": both arms are one part");
            }
        }

        [Test]
        public void EveryGunIsWhole()
        {
            foreach (var kit in Kits())
                foreach (var r in kit.viewModel.GetComponentsInChildren<Renderer>(true))
                {
                    var mesh = MeshOf(r);
                    string what = kit.name + " " + r.name;
                    Assert.IsNotNull(mesh, what);
                    Assert.AreEqual(mesh.vertexCount - 1, mesh.triangles.Max(), what + ": its points and its triangles do not belong together");
                    Assert.AreEqual(mesh.subMeshCount, r.sharedMaterials.Length, what);
                    foreach (var m in r.sharedMaterials)
                    {
                        Assert.IsNotNull(m, what + ": no material");
                        Assert.IsTrue(AssetDatabase.GetAssetPath(m).StartsWith("Assets/_Game/"), what + ": a material that is not ours: " + m.name);
                    }
                }
        }

        [Test]
        public void NoModelIsRoundedToAGrid()
        {
            // the old project's "High" moved every point of the rifle by up to 2 mm: the metal before the hunter's eye looked crumpled
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game" }))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as ModelImporter;
                if (!importer) continue;
                var most = importer.assetPath.Contains("/Weapons/") ? ModelImporterMeshCompression.Off : ModelImporterMeshCompression.Medium;
                Assert.LessOrEqual((int)importer.meshCompression, (int)most, importer.assetPath);
            }
        }

        [Test]
        public void TheLightRifleShowsNoHoles()
        {
            var kit = Kits().First(k => k.name == "Kit_HuntingRifle");
            var light = (GameObject)Object.Instantiate(kit.viewModel); made.Add(light);
            var full = (GameObject)Object.Instantiate(kit.viewModel); made.Add(full);
            var file = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Weapons/HuntingRifle/Model/FP_HuntingRifle.fbx");
            full.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "HuntingRifle").sharedMesh =
                file.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "HuntingRifle").sharedMesh;

            // held still, half a step aside, and at the bolt between two of the moments the reducer was shown
            var clips = kit.animations;
            var looks = new List<WeaponKitBuilder.Moment>
            {
                new WeaponKitBuilder.Moment { clip = clips[WeaponViewModel.RoleClip(WeaponViewModel.Idle)] },
                new WeaponKitBuilder.Moment { clip = clips[WeaponViewModel.RoleClip(WeaponViewModel.Idle)], move = new Vector3(0.014f, -0.011f, -0.006f), turn = new Vector3(2f, 2f, -3f) },
                new WeaponKitBuilder.Moment { clip = clips[WeaponViewModel.RoleClip(WeaponViewModel.Fire)], at = 0.5f },
            };
            var before = Pictures(full, looks, kit); var after = Pictures(light, looks, kit);
            for (int i = 0; i < looks.Count; i++)
            {
                int covered = before[i].Count(t => t >= 0), open = Enumerable.Range(0, before[i].Length).Count(k => before[i][k] >= 0 && after[i][k] < 0);
                Assert.Greater(covered, 100000, "the rifle is not in the picture");
                Assert.Less(open, covered * 0.002f, "moment " + i + ": points where the background shows through or beside the rifle");
            }
        }

        static List<int[]> Pictures(GameObject model, List<WeaponKitBuilder.Moment> looks, WeaponKit kit)
        {
            var views = WeaponKitBuilder.SampleViews(model, looks, kit.hipPosition, kit.modelOffset);
            var parts = views.Keys.ToArray();
            var triangles = parts.Select(r => { var m = MeshOf(r); return Enumerable.Range(0, m.subMeshCount).SelectMany(s => m.GetTriangles(s)).ToArray(); }).ToArray();
            return looks.Select((_, i) => DepthPicture.Drawn(parts.Select(r => views[r][i].at).ToArray(), triangles)).ToList();
        }

        // ---------- what a picture shows ----------

        // an upright square across the camera's view, facing it (or away), side by side with the next one when they touch
        static (Vector3[] at, int[] triangles) Square(float x, float z, float half, bool facing = true)
        {
            var at = new[] { new Vector3(x - half, -half, z), new Vector3(x - half, half, z), new Vector3(x + half, half, z), new Vector3(x + half, -half, z) };
            return (at, facing ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 });
        }

        static float[][] SeenOf(params (Vector3[] at, int[] triangles)[] parts) => DepthPicture.Seen(parts.Select(p => p.at).ToArray(), parts.Select(p => p.triangles).ToArray());

        [Test]
        public void WhatIsCoveredOrTurnedAwayIsNotSeen()
        {
            var seen = SeenOf(Square(0f, 1f, 0.1f), Square(0f, 1.2f, 0.05f), Square(0.3f, 1f, 0.05f, facing: false), Square(3f, 1f, 0.05f), Square(0.1f, 1.5f, 0.12f));
            CollectionAssert.AreEqual(new[] { 1f, 1f }, seen[0], "in front");
            CollectionAssert.AreEqual(new[] { 0f, 0f }, seen[1], "behind it");
            CollectionAssert.AreEqual(new[] { 0f, 0f }, seen[2], "its back to the camera");
            CollectionAssert.AreEqual(new[] { 0f, 0f }, seen[3], "out of the picture");
            CollectionAssert.AreEqual(new[] { 1f, 1f }, seen[4], "looks out beside the first");
        }

        [Test]
        public void WhatTouchesASeenTriangleCountsALittle()
        {
            // a box's front, and its side that is turned away but shares the front's edge
            var at = new[] { new Vector3(0f, 0f, 1f), new Vector3(0f, 0.1f, 1f), new Vector3(0.1f, 0.1f, 1f), new Vector3(0.1f, 0f, 1f), new Vector3(0.1f, 0.1f, 1.2f), new Vector3(0.1f, 0f, 1.2f) };
            var seen = SeenOf((at, new[] { 0, 1, 2, 0, 2, 3, 3, 2, 4, 3, 4, 5 }))[0];
            CollectionAssert.AreEqual(new[] { 1f, 1f, DepthPicture.Beside, DepthPicture.Beside }, seen);
        }

        [Test]
        public void TheScopeLiesAlongTheBarrel()
        {
            int seen = 0;
            foreach (var path in AssetDatabase.FindAssets("VM_ t:Prefab", new[] { "Assets/_Game/Prefabs/Weapons" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var scope = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Scope");
                if (!scope) continue;   // (the model has its own)
                var gun = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.bones.Contains(scope.parent) && s.bones.Any(b => b.name == "Bolt1") && s.name != "Arms");
                var bind = gun.sharedMesh.bindposes;
                // the bolt runs in the bore, along its bone's x axis
                var bolt = bind[System.Array.IndexOf(gun.bones, scope.parent)] * bind[System.Array.FindIndex(gun.bones, b => b.name == "Bolt1")].inverse;
                Assert.Less(Vector3.Angle(scope.localRotation * Vector3.forward, -(Vector3)bolt.GetColumn(0)), 0.1f, path + ": the scope points beside the barrel (degrees)");
                seen++;
            }
            Assert.GreaterOrEqual(seen, 2, "the hunting rifle and the veteran's");
        }

        // ---------- the new guns' bolt ----------

        static readonly string[] NewGuns = { "OakClassic", "AmmoStock", "CamoSilencer", "StagHunter" };

        /// <summary>A new gun's skin lies in the gun's own frame: metres from the weapon bone, x right, y up, z to the muzzle.
        /// Its points, those that stay and those that go with the bolt.</summary>
        static (Vector3[] gun, Vector3[] bolt) Points(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Weapons/VM_{name}.prefab");
            Assert.IsNotNull(model, name + " is not built");
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == name);
            int bolt = System.Array.FindIndex(skin.bones, b => b.name == "Bolt1");
            var weights = skin.sharedMesh.boneWeights;
            var at = skin.sharedMesh.vertices;
            return (at.Where((_, i) => weights[i].boneIndex0 != bolt).ToArray(), at.Where((_, i) => weights[i].boneIndex0 == bolt).ToArray());
        }

        const float Bore = 0.0337f, Breech = 0.1175f;   // m: over the weapon bone, and where the receivers end

        [Test]
        public void ANewGunHasTheBoltInItsBore([ValueSource(nameof(NewGuns))] string name)
        {
            var (gun, bolt) = Points(name);
            Assert.Greater(bolt.Length, 100, "points that go with the bolt");
            var body = bolt.Where(p => p.z > Breech + 0.005f).ToArray();
            Assert.IsNotEmpty(body, "the bolt reaches into the receiver");
            Assert.Less(body.Max(p => new Vector2(p.x, p.y - Bore).magnitude), 0.011f, "in the bore (the band of its claw is the widest: 5 cm inside, it never comes out)");
            Assert.Greater(bolt.Max(p => p.x), 0.03f, "its handle is on the right");
            Assert.Greater(bolt.Min(p => p.x), -0.012f, "and only there");
            // the barrel runs on in the same line
            var tip = gun.Where(p => p.z > gun.Max(q => q.z) - 0.03f).ToArray();
            Assert.Less(Mathf.Abs((tip.Min(p => p.x) + tip.Max(p => p.x)) / 2f), 0.01f, "the muzzle, sideways");
            Assert.Greater(tip.Max(p => p.z), 0.65f, "the muzzle is in front");
        }

        [Test]
        public void ANewGunLeavesRoomForItsBolt([ValueSource(nameof(NewGuns))] string name)
        {
            var (gun, _) = Points(name);
            // behind the receiver lies a channel as wide as the bolt
            var inTheWay = gun.Where(p => p.z > 0.03f && p.z < Breech - 0.002f && new Vector2(p.x, p.y - Bore).magnitude < 0.0085f);
            Assert.AreEqual(0, inTheWay.Count(), "points of the gun where the bolt slides");
            // and on the right the wood has a notch for the handle: nothing above the line of the handle's arm
            float Arm(float x) => 0.0262f - 1.514f * (x - 0.0075f);
            bool ByTheArm(Vector3 p) => p.x > 0.011f && p.x < 0.021f && p.z > 0.1055f && p.z < Breech - 0.002f && p.y < Bore + 0.01f && p.y > Arm(p.x) + 0.002f;
            Assert.AreEqual(0, gun.Count(ByTheArm), "points of the gun where the handle lies");
        }

        [Test]
        public void TheScopeStaysOutOfTheEyeAtAShot()
        {
            foreach (var kit in Kits())
            {
                Assert.Greater(GrayboxR01Builder.ScopeToEye(kit), 0.08f, kit.name + ": the camera cuts the eyepiece open");
                Assert.GreaterOrEqual(kit.kickBack, 0.25f, kit.name + ": a shot is still felt");
            }
            Assert.AreEqual(1f, Kits().First(k => k.name == "Kit_HuntingRifle").kickBack, "its scope lies far forward");
        }

        // ---------- the reloads ----------

        static readonly Quaternion OnWeaponBone = Quaternion.LookRotation(new Vector3(-0.99756f, 0f, -0.06986f), Vector3.forward);

        static AnimationClip Clip(WeaponKit kit, string role) => kit.animations[WeaponViewModel.RoleClip(role)];

        [Test]
        public void AReloadEndsWithTheBoltShutAndTheHandOnTheGrip()
        {
            // (the file's reload of a gun that is not empty is in three parts; the game played only the first, and the bolt snapped shut)
            foreach (var kit in Kits())
            {
                var rig = (GameObject)Object.Instantiate(kit.viewModel); made.Add(rig);
                var bones = rig.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith(".R") || t.name.EndsWith(".L") || t.name == "Bolt1" || t.name == "Weapon").ToArray();
                Clip(kit, WeaponViewModel.Idle).SampleAnimation(rig, 0f);
                var idle = bones.Select(b => b.position).ToArray();
                foreach (var role in new[] { WeaponViewModel.Reload, WeaponViewModel.ReloadEmpty })
                {
                    var clip = Clip(kit, role);
                    var bolt = bones.First(b => b.name == "Bolt1"); var gun = bones.First(b => b.name == "Weapon");
                    float Bolt(float t) { clip.SampleAnimation(rig, t); return (Quaternion.Inverse(gun.rotation * OnWeaponBone) * (bolt.position - gun.position)).z; }
                    float shut = Bolt(0f);
                    Assert.Greater(Enumerable.Range(0, 20).Max(i => shut - Bolt(clip.length * i / 20f)), 0.03f, $"{kit.name} {role}: the bolt slides back");
                    clip.SampleAnimation(rig, clip.length);
                    for (int i = 0; i < bones.Length; i++) Assert.Less(Vector3.Distance(bones[i].position, idle[i]), 0.004f, $"{kit.name} {role}: {bones[i].name} at the end");
                }
            }
        }

        [Test]
        public void TheHandDoesNotReachThroughAClosedRifle([ValueSource(nameof(NewGuns))] string name)
        {
            // it used to load them from above, like the open hunting rifle: fingers came out of the wood on the left
            var kit = Kits().First(k => k.name == "Kit_" + name);
            var rig = (GameObject)Object.Instantiate(kit.viewModel); made.Add(rig);
            var arms = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Arms");
            var weights = arms.sharedMesh.boneWeights;
            var right = Enumerable.Range(0, weights.Length).Where(i => arms.bones[weights[i].boneIndex0].name.EndsWith(".R")).ToArray();
            var gun = rig.GetComponentsInChildren<Transform>(true).First(t => t.name == "Weapon");
            var mesh = new Mesh(); made.Add(mesh);
            foreach (var role in new[] { WeaponViewModel.Reload, WeaponViewModel.ReloadEmpty })
            {
                var clip = Clip(kit, role);
                for (float t = 0f; t < clip.length; t += 0.1f)
                {
                    clip.SampleAnimation(rig, t);
                    arms.BakeMesh(mesh, true);
                    var at = mesh.vertices;
                    var toGun = Matrix4x4.TRS(gun.position, gun.rotation * OnWeaponBone, Vector3.one).inverse * Matrix4x4.TRS(arms.transform.position, arms.transform.rotation, Vector3.one);
                    int through = right.Select(i => toGun.MultiplyPoint3x4(at[i])).Count(p => p.z > Breech && p.z < 0.30f && p.y > Bore - 0.05f && p.y < Bore + 0.017f && p.x < -0.017f);
                    Assert.AreEqual(0, through, $"{role} at {t:0.0} s: points of the hand on the left of the receiver");
                }
            }
        }

        // ---------- the reducer ----------

        // a hilly square of two materials on two bones
        Mesh Hills(int side)
        {
            var points = new List<Vector3>(); var uv = new List<Vector2>(); var weights = new List<BoneWeight>();
            for (int y = 0; y <= side; y++)
                for (int x = 0; x <= side; x++)
                {
                    float u = x / (float)side, v = y / (float)side;
                    points.Add(new Vector3(u, 0.05f * Mathf.Sin(u * 7f) * Mathf.Cos(v * 5f), v));
                    uv.Add(new Vector2(u, v));
                    weights.Add(new BoneWeight { boneIndex0 = 0, boneIndex1 = 1, weight0 = 1f - u, weight1 = u });
                }
            var sets = new[] { new List<int>(), new List<int>() };
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    int a = y * (side + 1) + x, b = a + side + 1;
                    sets[x * 2 < side ? 0 : 1].AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var mesh = new Mesh { name = "Hills" };
            made.Add(mesh);
            mesh.SetVertices(points); mesh.SetUVs(0, uv);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity };
            mesh.subMeshCount = 2;
            for (int s = 0; s < 2; s++) mesh.SetTriangles(sets[s], s);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        Mesh Less(Mesh from, int triangles)
        {
            var less = MeshReducer.Reduce(from, null, new MeshReducer.Options { triangles = triangles }, "Less");
            if (less != from) made.Add(less);
            return less;
        }

        [Test]
        public void TheReducerReachesItsNumberAndKeepsWhatAMeshNeeds()
        {
            var hills = Hills(40);
            Assert.AreEqual(3200, MeshReducer.Triangles(hills));
            var less = Less(hills, 800);
            Assert.LessOrEqual(MeshReducer.Triangles(less), 800);
            Assert.Greater(MeshReducer.Triangles(less), 700, "no more than asked for");
            Assert.AreEqual(3200, MeshReducer.Triangles(hills), "the mesh it came from stays as it was");

            Assert.AreEqual(2, less.subMeshCount);
            Assert.IsTrue(Enumerable.Range(0, 2).All(s => less.GetIndexCount(s) > 0), "both materials");
            Assert.AreEqual(less.vertexCount, less.boneWeights.Length);
            Assert.AreEqual(less.vertexCount, less.uv.Length);
            Assert.AreEqual(less.vertexCount, less.normals.Length);
            Assert.AreEqual(less.vertexCount, less.tangents.Length);
            Assert.AreEqual(2, less.bindposes.Length);
            Assert.AreEqual(less.vertexCount - 1, less.triangles.Max());
            Assert.Less((less.bounds.size - hills.bounds.size).magnitude, 0.02f, "its outline stays");
        }

        [Test]
        public void TheReducerKeepsTheShape()
        {
            var hills = Hills(40);
            var less = Less(hills, 800);
            // no point of the fine mesh is further from the light one than this
            var p = less.vertices; var t = less.triangles;
            float worst = 0f;
            foreach (var v in hills.vertices.Where((_, i) => i % 7 == 0))
            {
                float best = float.MaxValue;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector2 q = new Vector2(v.x, v.z), a = new Vector2(p[t[i]].x, p[t[i]].z), b = new Vector2(p[t[i + 1]].x, p[t[i + 1]].z), c = new Vector2(p[t[i + 2]].x, p[t[i + 2]].z);
                    float whole = Cross(b - a, c - a);
                    if (Mathf.Abs(whole) < 1e-9f) continue;
                    float wb = Cross(q - a, c - a) / whole, wc = Cross(b - a, q - a) / whole, wa = 1f - wb - wc;
                    if (wa < -1e-3f || wb < -1e-3f || wc < -1e-3f) continue;
                    best = Mathf.Min(best, Mathf.Abs(wa * p[t[i]].y + wb * p[t[i + 1]].y + wc * p[t[i + 2]].y - v.y));
                }
                Assert.Less(best, 1f, "a hole at " + v);
                worst = Mathf.Max(worst, best);
            }
            Assert.Less(worst, 0.006f);
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        [Test]
        public void TheReducerDoesNotFrayAnOpenEdge()
        {
            // a flat sheet: nothing but its rim holds it. Once a corner of the rim was gone, the rest used to unravel for nothing
            var points = new List<Vector3>(); var triangles = new List<int>();
            const int side = 20;
            for (int y = 0; y <= side; y++) for (int x = 0; x <= side; x++) points.Add(new Vector3(x / (float)side, 0f, y / (float)side));
            for (int y = 0; y < side; y++) for (int x = 0; x < side; x++) { int a = y * (side + 1) + x, b = a + side + 1; triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            var sheet = new Mesh { name = "Sheet" };
            made.Add(sheet);
            sheet.SetVertices(points); sheet.SetTriangles(triangles, 0); sheet.RecalculateNormals(); sheet.RecalculateBounds();

            var less = Less(sheet, 60);
            Assert.LessOrEqual(MeshReducer.Triangles(less), 60);
            var p = less.vertices; var t = less.triangles;
            float area = 0f;
            for (int i = 0; i < t.Length; i += 3) area += Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]).y * 0.5f;
            Assert.AreEqual(1f, area, 0.001f, "the whole sheet is still there");
        }

        [Test]
        public void AMeshThatIsLightEnoughStaysItself()
        {
            var hills = Hills(10);
            Assert.AreSame(hills, Less(hills, 500));
        }

        [Test]
        public void ASkinnedMeshSavedAgainIsReplacedWhole()
        {
            // Unity's copy into a mesh with bones keeps the old points under the new triangles (the guns came out in splinters)
            const string path = "Assets/_Game/Tests/EditMode/Temp_SaveMesh.asset";
            try
            {
                WeaponKitBuilder.SaveMesh(Object.Instantiate(Hills(12)), path);
                string guid = AssetDatabase.AssetPathToGUID(path);
                var small = Object.Instantiate(Hills(6));
                int points = small.vertexCount;
                var saved = WeaponKitBuilder.SaveMesh(small, path);
                Assert.AreEqual(points, saved.vertexCount);
                Assert.AreEqual(points - 1, saved.triangles.Max());
                Assert.AreEqual(points, saved.boneWeights.Length);
                Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path));
            }
            finally { AssetDatabase.DeleteAsset(path); }
        }
    }
}
