using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>
    /// What the farm's buildings gain as they are upgraded (relaunch plan, section 8: the farm shows your history, each
    /// building with at least three looks), in the farmstead's own timber, thatch and stone. For the farm scene only: the
    /// hunts keep the farm as the wolf left it. New timber is paler than the old, so that what is new shows from afar.
    /// Goat pen: 2 the torn side mended, 3 a hay rack, 6 a thatched roof. Paddock: 2 a trough, 3 two more rails all the way
    /// round, 6 a sheep barn. Fences: 2 red flags on a line round the paddock (wolves do not like to pass them), 3 a wall
    /// on the field's west side, 4 lantern posts, 5 the field's last wall and flags round the two pens, 6 the watchtower.
    /// The other levels bring an animal. Each level's sentence is in FarmSceneBuilder.EnsureData.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        static readonly Vector2 BarnAt = new Vector2(16.9f, 0.6f);
        const float BarnYaw = -5.2f;                                        // along the paddock's fence, open toward it
        static readonly Vector2 TroughAt = new Vector2(14.45f, -3.4f);
        static readonly Vector2 FarmTowerAt = new Vector2(6.6f, 13.2f);     // behind the goat pen: over both pens and the paddock
        static readonly (Vector2 a, Vector2 b) WestWall = (new Vector2(15.6f, 22f), new Vector2(15.6f, 30.4f));
        static readonly (Vector2 a, Vector2 b) NorthWall = (new Vector2(16.2f, 30.4f), new Vector2(30.2f, 30.4f));
        /// <summary>Lantern posts, each with the way its arm points (degrees): the goat pen, the paddock's gate and its far
        /// corner, the yard by the hens.</summary>
        static readonly (Vector2 at, float arm)[] LanternPosts =
            { (new Vector2(3.9f, 3.1f), 60f), (new Vector2(12.5f, -4.5f), 150f), (new Vector2(31.5f, -0.9f), 200f), (new Vector2(19.4f, 10.7f), 120f) };

        /// <summary>
        /// Builds a building's parts under it and returns them, each with the level it comes with, the last one it is shown at
        /// (0: for good) and whether it only takes the place of another. The first of the goat pen's is the meadow's own
        /// fence with its torn rails, which goes when it is mended.
        /// </summary>
        internal static List<(GameObject part, int from, int to, bool still)> FarmLooks(string id, Transform building, Transform pen, Transform farm, StringBuilder log)
        {
            if (farmMats == null) farmMats = EnsureFarmMaterials(log);
            var old = farmMats;
            // the look meshes draw new timber in the place of the roof boards, fresh hay, and cloth in the place of the water
            var timber = new FarmMats { bark = old.bark, wood = old.wood, endGrain = old.endGrain, water = old.water,
                                        roof = Newer("M_Farm_NewWood", old.wood, new Color(1.36f, 1.2f, 0.94f)),
                                        hay = Newer("M_Farm_Thatch", old.hay, new Color(1.27f, 1.2f, 1.06f)) };
            var cloth = new FarmMats { bark = old.bark, wood = old.wood, endGrain = old.endGrain, hay = timber.hay, roof = timber.roof, water = FlagCloth() };
            // the farm scene is the meadow's copy: its middle, where the hunter starts, is at zero
            Vector3 W(Vector2 rel) => GroundPoint(new Vector3(rel.x, 0f, rel.y));

            var looks = new List<(GameObject part, int from, int to, bool still)>();
            Transform Part(string name, Transform space, int from, bool still = false)
            {
                var t = new GameObject(name).transform;
                t.SetParent(building, false);
                t.SetPositionAndRotation(space.position, space.rotation);
                looks.Add((t.gameObject, from, 0, still));
                return t;
            }

            switch (id)
            {
                case "goat_pen":
                    looks.Add((pen.Find("Farm_GoatPen").gameObject, 1, 1, false));
                    MendedPen(Part("Look_Fence", pen, 2, true), Part("Look_Mended", pen, 2), timber);
                    HayRack(Part("Look_HayRack", pen, 3), timber);
                    PenRoof(Part("Look_Roof", pen, 6), timber);
                    break;

                case "paddock":
                {
                    var part = Part("Look_Trough", farm, 2);
                    var m = new FarmMesh();
                    Vector3 at = part.InverseTransformPoint(W(TroughAt));
                    Trough(m, at, Quaternion.identity, 2.2f, 503);
                    m.Build("Farm_Look_Trough", part, old);
                    SolidBox(part, "Trough", at + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0.55f, 0.5f, 2.3f));

                    part = Part("Look_Rails", farm, 3);
                    m = new FarmMesh();
                    var posts = PaddockPosts(part, W, out var gate);
                    var tops = PaddockRails(new FarmMesh(), null, posts, gate);   // the same posts as the meadow's, only to know their tops
                    var rng = new System.Random(504);
                    for (int i = 0; i + 1 < posts.Length; i++)
                        if (!gate.Contains(i))
                            foreach (float f in new[] { 0.19f, 0.58f })   // between and under the two there are (0.385, 0.77)
                                NewRail(m, Vector3.Lerp(posts[i], tops[i], f), Vector3.Lerp(posts[i + 1], tops[i + 1], f), rng);
                    m.Build("Farm_Look_PaddockRails", part, timber);

                    SheepBarn(Part("Look_Barn", farm, 6), W(BarnAt), Quaternion.Euler(0f, BarnYaw, 0f), timber);
                    break;
                }

                case "fences":
                {
                    var part = Part("Look_Flags", farm, 2);
                    var m = new FarmMesh();
                    var posts = PaddockPosts(part, W, out var gate);
                    FlagLine(m, posts, gate, 1.12f, new System.Random(511));
                    Unshadowed(m.Build("Farm_Look_FlagsPaddock", part, cloth));

                    var pieces = WallPieces().FindAll(p => p.name.EndsWith("_old"));   // new walls are whole: the other two pieces are ruins
                    if (pieces.Count == 0) log.AppendLine("WARNING: farm looks: stone wall pieces missing, no new walls");
                    else
                    {
                        part = Part("Look_WallWest", farm, 3);
                        WallRun(part, part, part, W, WestWall.a, WestWall.b, pieces, new System.Random(512));
                        part = Part("Look_WallNorth", farm, 5);
                        WallRun(part, part, part, W, NorthWall.a, NorthWall.b, pieces, new System.Random(515));
                    }

                    LanternsOnPosts(Part("Look_Lanterns", farm, 4), W, timber, log);

                    // the two pens get their flags as well: all round, but for the hens' gate and the side the wolf tore open
                    part = Part("Look_FlagsPens", farm, 5);
                    m = new FarmMesh();
                    var flagRng = new System.Random(516);
                    Vector3 At(float x, float z) => part.InverseTransformPoint(W(new Vector2(x, z)));
                    float x0 = PenCentre.x - PenHalf, x1 = PenCentre.x + PenHalf, z0 = PenCentre.y - PenHalf, z1 = PenCentre.y + PenHalf;
                    FlagLine(m, new[] { At(x0, PenCentre.y), At(x0, z1), At(PenCentre.x, z1), At(x1, z1), At(x1, PenCentre.y), At(x1, z0), At(PenCentre.x, z0), At(x0, z0) },
                             null, 1.02f, flagRng);
                    float midX = (RunMin.x + RunMax.x) * 0.5f, midZ = (RunMin.y + RunMax.y) * 0.5f;
                    FlagLine(m, new[] { At(RunGateEast, RunMin.y), At(RunMax.x, RunMin.y), At(RunMax.x, midZ), At(RunMax.x, RunMax.y), At(midX, RunMax.y), At(RunMin.x, RunMax.y),
                                        At(RunMin.x, midZ), At(RunMin.x, RunMin.y), At(RunGateWest, RunMin.y) }, null, 1.02f, flagRng);
                    Unshadowed(m.Build("Farm_Look_FlagsPens", part, cloth));

                    Tower(Part("Look_Watchtower", farm, 6), W(FarmTowerAt), log);
                    break;
                }
            }
            return looks;
        }

        // ---------- the goat pen ----------

        /// <summary>The meadow's fence, post for post, without its torn rails, and new rails where they were.</summary>
        static void MendedPen(Transform fence, Transform part, FarmMats mats)
        {
            float h = PenHalf;
            var m = new FarmMesh();
            var (middle, middleTop, corner, cornerTop) = PenSides(m, null);
            m.Build("Farm_Look_PenFence", fence, mats);
            m = new FarmMesh();
            var rng = new System.Random(501);
            for (int r = 0; r < 3; r++)
            {
                float f = (r + 1f) / 3.6f;
                NewRail(m, Vector3.Lerp(middle, middleTop, f), Vector3.Lerp(corner, cornerTop, f), rng);
            }
            // a brace nailed across them on the outside
            m.Rail(new Vector3(-h - 0.1f, 0.22f, -0.12f), new Vector3(-h - 0.1f, 1f, -h + 0.12f), RailThick, rng, FarmMesh.Roof);
            m.Build("Farm_Look_PenMended", part, mats);
            SolidBox(part, "FenceSpan", new Vector3(-h, PenHeight * 0.5f, -h * 0.5f), Quaternion.identity, new Vector3(0.15f, PenHeight, h));
        }

        /// <summary>A hay rack behind the pen's north rails: a V of slats full of hay under a small board roof.</summary>
        static void HayRack(Transform part, FarmMats mats)
        {
            var m = new FarmMesh();
            var rng = new System.Random(502);
            const float half = 1.05f, deep = 0.36f, high = 1.76f, low = 0.5f, rim = 1.12f;
            float z0 = PenHalf + 0.82f;
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z0 + z);
            foreach (float x in new[] { -half, half })
            foreach (float z in new[] { -deep, deep })
                m.Log(P(x, -0.15f, z), P(x, high, z * 0.9f), 0.05f, 0.045f, 6, rng, 1.2f, false, true);
            m.Log(P(-half, low, 0f), P(half, low, 0f), 0.05f, 0.045f, 6, rng);
            foreach (float side in new[] { -1f, 1f })
            {
                m.Log(P(-half, rim, side * deep), P(half, rim, side * deep), 0.04f, 0.035f, 6, rng);
                for (int i = 0; i < 9; i++)
                {
                    float x = Mathf.Lerp(-half + 0.1f, half - 0.1f, i / 8f);
                    m.Log(P(x, low, 0f), P(x, rim, side * deep), 0.018f, 0.018f, 4, rng, 1.2f, false, false);
                }
            }
            foreach (float x in new[] { -0.62f, 0f, 0.62f })
                m.Lathe(P(x, low + 0.12f, 0f), new[] { new Vector2(0.12f, 0f), new Vector2(0.3f, 0.3f), new Vector2(0.38f, 0.5f), new Vector2(0.3f, 0.68f), new Vector2(0.12f, 0.8f), new Vector2(0.02f, 0.82f) },
                        9, rng, FarmMesh.Hay, 1.2f, 0.18f);
            // the roof: three lapped boards a side
            const float ridge = 2f, fall = 29f;
            foreach (float side in new[] { -1f, 1f })
            {
                var tilt = Quaternion.Euler(side * fall, 0f, 0f);
                for (int i = 0; i < 3; i++)
                    m.Box(P(0f, ridge, 0f) + tilt * new Vector3(0f, (2 - i) * 0.018f, side * (0.13f + i * 0.24f)), tilt, new Vector3(2f * half + 0.5f, 0.03f, 0.27f), 1.2f, FarmMesh.Roof, true, Shift(rng));
            }
            m.Log(P(-half - 0.18f, ridge - 0.05f, 0f), P(half + 0.18f, ridge - 0.05f, 0f), 0.04f, 0.035f, 6, rng);
            m.Build("Farm_Look_HayRack", part, mats);
            SolidBox(part, "HayRack", new Vector3(0f, 0.6f, z0), Quaternion.identity, new Vector3(2f * half, 1.2f, 2f * deep + 0.1f));
        }

        /// <summary>A thatched roof on six posts over the pen's north half and its hay rack.</summary>
        static void PenRoof(Transform part, FarmMats mats)
        {
            var m = new FarmMesh();
            var rng = new System.Random(505);
            var at = new Vector3(0f, 0f, PenHalf + 0.1f);
            const float halfW = 2.25f, halfD = 1.5f, eave = 2.05f, ridge = 3f;
            Gable(m, at, Quaternion.identity, halfW, halfD, eave, ridge, rng);
            foreach (float x in new[] { -halfW, halfW })
            {
                foreach (float z in new[] { -halfD, halfD })
                    m.Log(at + new Vector3(x, -0.2f, z), at + new Vector3(x, eave, z), 0.09f, 0.08f, 7, rng, 1.2f, false, true);
                m.Log(at + new Vector3(x, -0.2f, 0f), at + new Vector3(x, ridge - 0.1f, 0f), 0.09f, 0.075f, 7, rng, 1.2f, false, false);
                foreach (float z in new[] { -halfD, 0f, halfD })
                    SolidBox(part, "Post", at + new Vector3(x, 1f, z), Quaternion.identity, new Vector3(0.2f, 2f, 0.2f));
            }
            m.Build("Farm_Look_PenRoof", part, mats);
        }

        // ---------- the paddock ----------

        /// <summary>A thatched barn, boarded at the back and the sides and open to the front (-Z), straw and a heap of hay in it.</summary>
        static void SheepBarn(Transform part, Vector3 worldAt, Quaternion worldRot, FarmMats mats)
        {
            Vector3 at = part.InverseTransformPoint(worldAt);
            var rot = Quaternion.Inverse(part.rotation) * worldRot;
            var m = new FarmMesh();
            var rng = new System.Random(506);
            const float halfW = 2.2f, halfD = 1.25f, eave = 1.95f, ridge = 2.95f;
            Vector3 P(float x, float y, float z) => at + rot * new Vector3(x, y, z);
            foreach (float x in new[] { -halfW, 0f, halfW })
            foreach (float z in new[] { -halfD, halfD })
                m.Log(P(x, -0.2f, z), P(x, eave, z), 0.1f, 0.085f, 7, rng, 1.2f, false, true);
            Gable(m, at, rot, halfW, halfD, eave, ridge, rng);
            float Under(float z) => ridge - (ridge - eave) / halfD * Mathf.Abs(z) - 0.1f;
            Planks(m, P(-halfW, 0f, halfD + 0.12f), P(halfW, 0f, halfD + 0.12f), P(0f, 0f, 0f), t => eave - 0.05f, rng);
            foreach (float side in new[] { -1f, 1f })
                Planks(m, P(side * (halfW + 0.12f), 0f, -halfD), P(side * (halfW + 0.12f), 0f, halfD), P(0f, 0f, 0f), t => Under(Mathf.Lerp(-halfD, halfD, t)), rng);
            m.Box(P(0f, 0.02f, 0.05f), rot, new Vector3(2f * halfW - 0.1f, 0.07f, 2f * halfD - 0.1f), 1.4f, FarmMesh.Hay, false);
            m.Lathe(P(1.25f, 0.04f, 0.5f), new[] { new Vector2(0.62f, 0f), new Vector2(0.66f, 0.2f), new Vector2(0.5f, 0.5f), new Vector2(0.22f, 0.72f), new Vector2(0.02f, 0.78f) }, 11, rng, FarmMesh.Hay, 1.2f, 0.18f);
            m.Build("Farm_Look_SheepBarn", part, mats);
            SolidBox(part, "Back", P(0f, 0.95f, halfD + 0.12f), rot, new Vector3(2f * halfW, 1.9f, 0.12f));
            foreach (float side in new[] { -1f, 1f })
                SolidBox(part, "Side", P(side * (halfW + 0.12f), 0.95f, 0f), rot, new Vector3(0.12f, 1.9f, 2f * halfD));
        }

        // ---------- the fences ----------

        /// <summary>Posts with a lantern hung from an arm.</summary>
        static void LanternsOnPosts(Transform part, System.Func<Vector2, Vector3> W, FarmMats mats, StringBuilder log)
        {
            const float size = 1.6f, armAt = 2.3f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.LanternPrefab);
            if (!prefab) log.AppendLine("WARNING: farm looks: no lantern prefab, the posts stay bare");
            var m = new FarmMesh();
            var rng = new System.Random(513);
            foreach (var (rel, arm) in LanternPosts)
            {
                Vector3 foot = part.InverseTransformPoint(W(rel)), dir = Quaternion.Euler(0f, arm, 0f) * Vector3.forward;
                m.Log(foot - Vector3.up * 0.2f, foot + Vector3.up * (armAt + 0.25f), 0.08f, 0.065f, 7, rng, 1.2f, false, true);
                m.Log(foot + Vector3.up * armAt, foot + Vector3.up * (armAt + 0.05f) + dir * 0.7f, 0.045f, 0.035f, 6, rng);
                m.Log(foot + Vector3.up * (armAt - 0.42f), foot + Vector3.up * armAt + dir * 0.42f, 0.03f, 0.03f, 5, rng, 1.2f, false, false);
                SolidBox(part, "Post", foot + Vector3.up * 1.1f, Quaternion.identity, new Vector3(0.18f, 2.2f, 0.18f));
                if (!prefab) continue;
                var lantern = (GameObject)PrefabUtility.InstantiatePrefab(prefab, part.gameObject.scene);
                lantern.name = "Lantern";
                lantern.transform.SetParent(part, false);
                lantern.transform.localScale = Vector3.one * size;
                lantern.transform.localPosition = foot + dir * 0.58f + Vector3.up * (armAt + 0.01f - LanternHook(lantern) * size);
                lantern.transform.localRotation = Quaternion.Euler(0f, arm + 25f, 0f);
            }
            m.Build("Farm_Look_LanternPosts", part, mats);
        }

        static float LanternHook(GameObject lantern)
        {
            var hook = lantern.transform.Find("Hook");
            return hook ? hook.localPosition.y : MeshyPropBuilder.LanternHeight;
        }

        /// <summary>The watchtower of hunt 7, its ladder at the back, looking south over the farm.</summary>
        static void Tower(Transform part, Vector3 at, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.WatchtowerPrefab);
            if (!prefab) { log.AppendLine("WARNING: farm looks: no watchtower prefab"); return; }
            var tower = (GameObject)PrefabUtility.InstantiatePrefab(prefab, part.gameObject.scene);
            tower.name = "Watchtower";
            tower.transform.SetParent(part, true);
            tower.transform.SetPositionAndRotation(at, Quaternion.identity);
            TowerLantern(tower.transform, tower.transform.Find("Platform"));
        }

        /// <summary>The tower's lantern, hung under the deck's front edge (-Z), a hand's width in from the corner post.</summary>
        static GameObject TowerLantern(Transform tower, Transform platform)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.LanternPrefab);
            if (!prefab) prefab = MeshyPropBuilder.Lantern();
            if (!prefab || !platform) return null;
            var lantern = (GameObject)PrefabUtility.InstantiatePrefab(prefab, tower.gameObject.scene);
            lantern.name = "Lantern";
            lantern.transform.SetParent(tower, false);
            lantern.transform.localPosition = new Vector3(1.2f, platform.localPosition.y - 0.12f - LanternHook(lantern), platform.localPosition.z - 1.55f);
            return lantern;
        }

        // ---------- pieces ----------

        static Vector2 Shift(System.Random rng) => new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());

        /// <summary>A new rail between two posts, its ends inside them.</summary>
        static void NewRail(FarmMesh m, Vector3 a, Vector3 b, System.Random rng)
        {
            Vector3 dir = (b - a).normalized;
            m.Rail(a - dir * 0.04f, b + dir * 0.04f, RailThick, rng, FarmMesh.Roof);
        }

        /// <summary>
        /// A gable roof on wall plates, its ridge along x: plates, ridge pole, tie beams and rafters, and three courses of
        /// thatch down each slope, each lying over the head of the next.
        /// </summary>
        static void Gable(FarmMesh m, Vector3 at, Quaternion rot, float halfW, float halfD, float eave, float ridge, System.Random rng)
        {
            const float over = 0.35f;
            Vector3 P(float x, float y, float z) => at + rot * new Vector3(x, y, z);
            float fall = (ridge - eave) / halfD;
            foreach (float side in new[] { -1f, 1f })
                m.Log(P(-halfW - 0.2f, eave, side * halfD), P(halfW + 0.2f, eave, side * halfD), 0.08f, 0.075f, 7, rng);
            m.Log(P(-halfW - 0.2f, ridge - 0.06f, 0f), P(halfW + 0.2f, ridge - 0.06f, 0f), 0.07f, 0.065f, 7, rng);
            foreach (float x in new[] { -halfW, halfW })
                m.Log(P(x, eave, -halfD), P(x, eave, halfD), 0.07f, 0.065f, 6, rng, 1.2f, false, false);
            for (int i = 0; i < 4; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = Mathf.Lerp(-halfW - 0.12f, halfW + 0.12f, i / 3f);
                    m.Log(P(x, ridge - 0.08f, 0f), P(x, eave - fall * over * 0.7f - 0.08f, side * (halfD + over * 0.7f)), 0.05f, 0.045f, 5, rng, 1.2f, false, true);
                }
            float full = 2f * halfW + 0.7f;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 top = new Vector3(0f, ridge, 0f), down = new Vector3(0f, eave - fall * over, side * (halfD + over)) - top;
                Vector3 up = Vector3.Cross(down, Vector3.right).normalized;
                if (up.y < 0f) up = -up;
                const int courses = 3;
                const float lap = 0.14f;
                float step = down.magnitude / courses;
                for (int i = courses - 1; i >= 0; i--)   // from the eaves up
                {
                    float from = i * step - (i > 0 ? lap : 0f);
                    m.Thatch(at + rot * (top + down.normalized * from), rot * Vector3.right, rot * down.normalized, rot * up, full, (i + 1) * step - from, 0.05f, 0.19f, rng);
                }
            }
            m.Log(P(-full * 0.5f - 0.03f, ridge + 0.09f, 0f), P(full * 0.5f + 0.03f, ridge + 0.09f, 0f), 0.15f, 0.14f, 8, rng, 1.4f, true, true, FarmMesh.Hay);
        }

        /// <summary>
        /// Upright new boards from a to b, as high as <paramref name="high"/> says on the way (0 to 1), a little ragged at
        /// the top; and behind the gaps between them a wall in the shade, or the meadow would flicker through on phones.
        /// </summary>
        static void Planks(FarmMesh m, Vector3 a, Vector3 b, Vector3 inside, System.Func<float, float> high, System.Random rng)
        {
            Vector3 dir = (b - a).normalized;
            float len = Vector3.Distance(a, b), least = float.MaxValue;
            var r = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.24f));
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n, h = high(t);
                least = Mathf.Min(least, h);
                h -= (float)rng.NextDouble() * 0.07f;
                m.Box(Vector3.Lerp(a, b, t) + Vector3.up * (h * 0.5f - 0.05f), r, new Vector3(len / n * 0.93f, h, 0.03f), 1.2f, FarmMesh.Roof, true, Shift(rng));
            }
            Vector3 mid = (a + b) * 0.5f, inward = Vector3.Cross(dir, Vector3.up);
            if (Vector3.Dot(inward, inside - mid) < 0f) inward = -inward;
            m.Box(mid + inward * 0.06f + Vector3.up * ((least - 0.12f) * 0.5f - 0.05f), r, new Vector3(len, least - 0.12f, 0.02f));
        }

        /// <summary>A cord along a fence's outside, sagging a little from post to post, with red strips of cloth hanging from it.</summary>
        static void FlagLine(FarmMesh m, Vector3[] posts, HashSet<int> gaps, float height, System.Random rng)
        {
            const float outside = 0.14f, every = 0.6f;
            Vector3 centre = Vector3.zero;
            foreach (var p in posts) centre += p / posts.Length;
            for (int i = 0; i + 1 < posts.Length; i++)
            {
                if (gaps != null && gaps.Contains(i)) continue;
                Vector3 along = posts[i + 1] - posts[i];
                along.y = 0f;
                float len = along.magnitude;
                along /= len;
                Vector3 outward = Vector3.Cross(Vector3.up, along);
                if (Vector3.Dot(outward, (posts[i] + posts[i + 1]) * 0.5f - centre) < 0f) outward = -outward;
                Vector3 a = posts[i] + Vector3.up * height + outward * outside, b = posts[i + 1] + Vector3.up * height + outward * outside;
                Vector3 mid = (a + b) * 0.5f - Vector3.up * 0.07f;
                foreach (var (from, to) in new[] { (a, mid), (mid, b) })
                    m.Box((from + to) * 0.5f, Quaternion.LookRotation(to - from), new Vector3(0.025f, 0.025f, Vector3.Distance(from, to)), 1.2f, FarmMesh.Wood, false);
                int n = Mathf.Max(2, Mathf.RoundToInt(len / every));
                for (int k = 0; k < n; k++)
                {
                    float t = (k + 0.5f) / n;
                    m.Flag(t < 0.5f ? Vector3.Lerp(a, mid, t * 2f) : Vector3.Lerp(mid, b, t * 2f - 1f), along, outward, 0.24f, 0.44f + (float)rng.NextDouble() * 0.12f, rng);
                }
            }
        }

        static void Unshadowed(GameObject go) => go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        sealed partial class FarmMesh
        {
            /// <summary>One course of thatch on a slope, from its upper edge's middle: thin at its head, thick at its foot, which
            /// is uneven; the reeds run down it. (No underside: nothing looks up at it.)</summary>
            public void Thatch(Vector3 head, Vector3 across, Vector3 down, Vector3 up, float width, float length, float thin, float thick, System.Random rng)
            {
                const float tile = 1.4f;
                const int rows = 2;
                float Any() => (float)rng.NextDouble() * 2f - 1f;
                int n = Mathf.CeilToInt(width / 0.4f), start = v.Count;
                var shift = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
                Vector2 Uv(float x, float d) => new Vector2(x / tile, -d / tile) + shift;
                for (int r = 0; r <= rows; r++)
                for (int i = 0; i <= n; i++)
                {
                    float x = (i / (float)n - 0.5f) * width, d = length * r / rows + (r == rows ? 0.05f * Any() : 0f);
                    float lift = Mathf.Lerp(thin, thick, r / (float)rows) + 0.015f * Any();
                    Vert(head + across * x + down * d + up * lift, (up + across * (0.22f * Any()) + down * (0.16f * Any())).normalized, Uv(x, d));
                }
                bool turned = Vector3.Dot(Vector3.Cross(across, down), up) < 0f;   // which way round the corners go
                void Face(int a, int b, int c, int e) { if (turned) { Tri(Hay, a, c, b); Tri(Hay, b, c, e); } else { Tri(Hay, a, b, c); Tri(Hay, b, e, c); } }
                for (int r = 0; r < rows; r++)
                for (int i = 0; i < n; i++)
                    Face(start + r * (n + 1) + i, start + r * (n + 1) + i + 1, start + (r + 1) * (n + 1) + i, start + (r + 1) * (n + 1) + i + 1);
                // the cut ends of the reeds: along the foot, and at the two gables
                void Edge(int[] rim, Vector3 normal)
                {
                    int s = v.Count;
                    foreach (int k in rim)
                    {
                        Vector3 p = v[k];
                        float above = Vector3.Dot(p - head, up);
                        Vert(p, normal, uv[k]);
                        Vert(p - up * (above + 0.02f), normal, uv[k] + new Vector2(0f, -(above + 0.02f) / tile));
                    }
                    for (int i = 0; i + 1 < rim.Length; i++)
                    {
                        int a = s + i * 2;
                        bool outward = Vector3.Dot(Vector3.Cross(v[a + 2] - v[a], v[a + 1] - v[a]), normal) > 0f;
                        if (outward) { Tri(Hay, a, a + 2, a + 1); Tri(Hay, a + 1, a + 2, a + 3); }
                        else { Tri(Hay, a, a + 1, a + 2); Tri(Hay, a + 1, a + 3, a + 2); }
                    }
                }
                var foot = new int[n + 1];
                for (int i = 0; i <= n; i++) foot[i] = start + rows * (n + 1) + i;
                Edge(foot, (down + up * 0.35f).normalized);
                var left = new int[rows + 1];
                var right = new int[rows + 1];
                for (int r = 0; r <= rows; r++) { left[r] = start + r * (n + 1); right[r] = left[r] + n; }
                Edge(left, -across);
                Edge(right, across);
            }

            /// <summary>A strip of cloth hanging from a point, a little askew; seen from both sides (its material is).</summary>
            public void Flag(Vector3 at, Vector3 along, Vector3 outward, float width, float length, System.Random rng)
            {
                float Any() => (float)rng.NextDouble() * 2f - 1f;
                Vector3 half = along * (width * 0.5f), foot = Vector3.down * length + outward * (0.05f + 0.04f * Any()) + along * (0.06f * Any());
                Vector3 normal = (outward + Vector3.up * 0.7f + along * (0.3f * Any())).normalized;   // the sky's light on either side
                int i0 = Vert(at - half, normal, new Vector2(0f, 1f));
                Vert(at + half, normal, new Vector2(1f, 1f));
                Vert(at + half * (0.85f + 0.2f * Any()) + foot + Vector3.up * (0.05f * Any()), normal, new Vector2(1f, 0f));
                Vert(at - half * (0.85f + 0.2f * Any()) + foot + Vector3.up * (0.05f * Any()), normal, new Vector2(0f, 0f));
                Tri(Water, i0, i0 + 1, i0 + 2);
                Tri(Water, i0, i0 + 2, i0 + 3);
            }
        }

        // ---------- materials ----------

        /// <summary>The same material, not weathered yet.</summary>
        static Material Newer(string name, Material old, Color tint)
        {
            var m = LookMaterial(name);
            m.CopyPropertiesFromMaterial(old);
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material FlagCloth()
        {
            var m = LookMaterial("M_Farm_Flag");
            m.SetColor("_BaseColor", new Color(0.55f, 0.1f, 0.075f));
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material LookMaterial(string name)
        {
            string path = $"{FarmMatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
