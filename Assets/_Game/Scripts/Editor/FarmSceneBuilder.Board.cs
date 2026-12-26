using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Editor.UiKit;
using Game.Hunt;
using Game.Tracking;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The hunt board (Phase 2 plan, M3): the Meadow seen from above, drawn onto parchment, with a pin where each
    /// story hunt starts (its attack scene) and the farm marked for orientation. The map is captured from the
    /// copied Meadow before the hunt is stripped, and each hunt's pin position is written into its HuntDefinition.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string MapDir = "Assets/_Game/Art/UI/Maps";
        const string MapPath = MapDir + "/T_Map_R01_Meadow.png";
        const string ParchmentRaw = "SourceAssets/Generated/Images/UI/T_Parchment_raw.png";
        const int MapSize = 1024;

        /// <summary>Where the farm sits on the map (0..1), for its marker.</summary>
        static Vector2 farmOnMap = new Vector2(0.5f, 0.5f);

        // ---------- the map ----------

        static void CaptureBoardMap(Scene scene, StringBuilder log)
        {
            var setups = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<HuntSetup>(true)).ToList();
            var farm = Find<Transform>(scene, "[Graybox]/Farm");
            var area = farm ? RendererBounds(farm) : new Bounds(Vector3.zero, Vector3.one * 40f);
            var farmCentre = area.center;
            var pins = new List<(HuntDefinition hunt, Vector3 at)>();
            foreach (var s in setups)
            {
                if (!s.hunt || s.GetComponent<DailyHuntLayout>()) continue;   // the daily hunt's pins are its routes', below
                // the Meadow's hunts all start at the farm (the pen, the paddock): the pin goes out along the trail,
                // toward where the predator went, so pins and the farm do not pile up
                var sign = s.attackScene?.FirstOrDefault(c => c);
                Vector3 start = sign ? sign.transform.position : s.mapCentre ? s.mapCentre.position : s.transform.position;
                Vector3 end = s.killSite ? s.killSite.transform.position : s.target ? s.target.transform.position : start;
                Vector3 at = Vector3.Lerp(start, end, 0.6f);
                pins.Add((s.hunt, at));
                area.Encapsulate(start);
                area.Encapsulate(end);
                // the whole hunt fits on the map: its trail's signs and where its animal starts
                foreach (var part in s.parts.Where(p => p))
                    foreach (var c in part.GetComponentsInChildren<Clue>(true)) area.Encapsulate(c.transform.position);
                if (s.target) area.Encapsulate(s.target.transform.position);
            }
            // the daily hunt (M4): a pin for each route, out toward where the prowler lies (the board shows today's)
            var daily = AssetDatabase.LoadAssetAtPath<DailyHuntConfig>("Assets/_Game/Data/Hunts/Resources/" + DailyHuntConfig.ResourceName + ".asset");
            var routes = daily ? daily.pens.SelectMany(p => p.routes).Where(r => r.points.Length >= 2).ToList() : new List<DailyHuntConfig.Route>();
            foreach (var r in routes) area.Encapsulate(r.points[r.points.Length - 1]);
            float size = Mathf.Max(area.size.x, area.size.z) * 1.3f;
            var min = new Vector3(area.center.x - size * 0.5f, 0f, area.center.z - size * 0.5f);
            Vector2 ToMap(Vector3 p) => new Vector2((p.x - min.x) / size, (p.z - min.z) / size);

            // the board must not give the trails away: hide every hunt's own parts (trail, signs, animal, story props)
            var huntOnly = setups.SelectMany(s => s.parts.Where(p => p && p.activeSelf)).Distinct().ToList();
            foreach (var p in huntOnly) p.SetActive(false);
            Img shot;
            try { shot = RenderFromAbove(scene, area.center, size, area.max.y + 200f); }
            finally { foreach (var p in huntOnly) if (p) p.SetActive(true); }
            InkTrees(shot, scene, min, size);
            var paper = OnParchment(shot);
            Directory.CreateDirectory(MapDir);
            paper.SavePng(MapPath);
            AssetDatabase.ImportAsset(MapPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(MapPath);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = MapSize;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();

            var spots = pins.Select(p => ClampPin(ToMap(p.at))).ToList();
            // only the board's own pins are spread (hunt 6's first part has a setup but no pin of its own)
            var story = AssetDatabase.LoadAssetAtPath<HuntCatalog>(HuntCatalogPath);
            var onBoard = Enumerable.Range(0, pins.Count)
                .Where(i => !story || story.story.Any(e => e.hunt == pins[i].hunt)).ToList();
            var shown = onBoard.Select(i => spots[i]).ToList();
            farmOnMap = ToMap(farmCentre);
            int nudged = Spread(shown, (farmOnMap + HuntBoardPanel.FarmCentre, HuntBoardPanel.FarmGap), (HuntBoardPanel.RegionAt, HuntBoardPanel.PinGap));
            for (int k = 0; k < onBoard.Count; k++) spots[onBoard[k]] = shown[k];
            for (int i = 0; i < pins.Count; i++)
            {
                pins[i].hunt.boardPin = spots[i];
                EditorUtility.SetDirty(pins[i].hunt);
            }
            foreach (var r in routes)
            {
                var uv = ToMap(Vector3.Lerp(r.points[0], r.points[r.points.Length - 1], 0.6f));
                r.boardPin = ClampPin(uv);
            }
            if (daily) EditorUtility.SetDirty(daily);
            if (story)
            {
                story.farmPin = farmOnMap;
                // the hunt's own map (MapPanelView) shows a window of the same painting
                story.map = AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath);
                story.mapMin = new Vector2(min.x, min.z);
                story.mapSize = size;
                EditorUtility.SetDirty(story);
            }
            AssetDatabase.SaveAssets();
            log.Append($"hunt board map {size:0} m wide, {pins.Count} pins ({nudged} moved apart), {routes.Count} daily routes; ");
        }

        static Vector2 ClampPin(Vector2 uv) => new Vector2(Mathf.Clamp(uv.x, HuntBoardPanel.PinArea.xMin, HuntBoardPanel.PinArea.xMax),
                                                           Mathf.Clamp(uv.y, HuntBoardPanel.PinArea.yMin, HuntBoardPanel.PinArea.yMax));

        /// <summary>Pushes the story pins apart until none covers another, the farm's marker or the next region's (hunts 7 to
        /// 10 start at the farm like the first ones, and their pins sat on 2, 3 and 6). Each moves as little as it can, the
        /// markers not at all. Returns how many moved.</summary>
        static int Spread(List<Vector2> spots, params (Vector2 at, Vector2 gap)[] markers)
        {
            var start = new List<Vector2>(spots);
            Vector2 gap = HuntBoardPanel.PinGap;
            for (int round = 0; round < 400; round++)
            {
                bool clear = true;
                for (int i = 0; i < spots.Count; i++)
                {
                    for (int j = i + 1; j < spots.Count; j++)
                    {
                        if (!TooClose(spots[i], spots[j], gap, i * 31 + j, out var push)) continue;
                        spots[i] = ClampPin(spots[i] - push * 0.5f);
                        spots[j] = ClampPin(spots[j] + push * 0.5f);
                        clear = false;
                    }
                    foreach (var marker in markers)   // a disc with its name under it
                        if (TooClose(marker.at, spots[i], marker.gap, i, out var off)) { spots[i] = ClampPin(spots[i] + off); clear = false; }
                }
                if (clear) break;
            }
            int moved = 0;
            for (int i = 0; i < spots.Count; i++) if ((spots[i] - start[i]).sqrMagnitude > 1e-6f) moved++;
            return moved;
        }

        /// <summary>True when b is closer to a than <paramref name="gap"/> allows; <paramref name="push"/> then moves b just
        /// clear of it (a little more, so the rounds settle).</summary>
        static bool TooClose(Vector2 a, Vector2 b, Vector2 gap, int seed, out Vector2 push)
        {
            push = Vector2.zero;
            float e = HuntBoardPanel.Apart(a, b, gap);
            if (e >= 1f) return false;
            if (e > 1e-4f) { push = (b - a) * (1.01f / e - 1f); return true; }
            // on top of each other: a fixed direction from the pair, so the build is the same every time
            float ang = seed * 2.39996f;
            push = new Vector2(Mathf.Cos(ang) * gap.x, Mathf.Sin(ang) * gap.y) * 1.01f;
            return true;
        }

        /// <summary>An orthographic shot straight down, north up, in the day light, the copied scene only.</summary>
        static Img RenderFromAbove(Scene scene, Vector3 centre, float size, float height)
        {
            // other open scenes (the Meadow itself) would draw into the shot: hide them meanwhile
            var hidden = new List<GameObject>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s == scene || !s.isLoaded) continue;
                foreach (var r in s.GetRootGameObjects()) if (r.activeSelf) { r.SetActive(false); hidden.Add(r); }
            }
            var env = Object.FindObjectsByType<EnvTimeOfDay>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(e => e.gameObject.scene == scene);
            if (env) { env.mode = EnvTimeOfDay.Mode.Day; env.Apply(); }
            bool fog = RenderSettings.fog;
            float lodBias = QualitySettings.lodBias;
            var go = new GameObject("MapCapture");
            SceneManager.MoveGameObjectToScene(go, scene);
            var rt = new RenderTexture(MapSize, MapSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            try
            {
                RenderSettings.fog = false;
                QualitySettings.lodBias = 20f;   // full detail trees from up high
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = size * 0.5f;
                cam.transform.SetPositionAndRotation(new Vector3(centre.x, height, centre.z), Quaternion.Euler(90f, 0f, 0f));
                cam.nearClipPlane = 1f;
                cam.farClipPlane = height + 200f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.42f, 0.5f, 0.3f);
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = true;
                cam.targetTexture = rt;
                // the scattered trees, shrubs and flowers draw themselves only while playing: queue them for this shot
                var draw = typeof(FarmScatterRenderer).GetMethod("Draw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                foreach (var scatter in Object.FindObjectsByType<FarmScatterRenderer>(FindObjectsSortMode.None))
                {
                    if (scatter.gameObject.scene != scene) continue;
                    scatter.Build();
                    draw?.Invoke(scatter, new object[] { cam });
                }
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, MapSize, MapSize), 0, 0);
                RenderTexture.active = prev;
                var img = new Img(MapSize, MapSize);
                var px = tex.GetPixels();
                for (int i = 0; i < px.Length; i++) img.px[i] = px[i];
                Object.DestroyImmediate(tex);
                return img;
            }
            finally
            {
                RenderSettings.fog = fog;
                QualitySettings.lodBias = lodBias;
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
                foreach (var r in hidden) if (r) r.SetActive(true);
            }
        }

        /// <summary>
        /// The trees are upright leaf cards, invisible from straight above: each is drawn the way a survey map draws
        /// trees, a scalloped canopy with an ink edge, sized by the tree.
        /// </summary>
        static void InkTrees(Img img, Scene scene, Vector3 min, float size)
        {
            float pxPerM = img.w / size;
            Color canopy = new Color(0.20f, 0.33f, 0.18f), dark = new Color(0.12f, 0.2f, 0.11f), ink = UiPalette.Ink;
            int drawn = 0;
            foreach (var scatter in Object.FindObjectsByType<FarmScatterRenderer>(FindObjectsSortMode.None))
            {
                if (scatter.gameObject.scene != scene || !scatter.data) continue;
                foreach (var cell in scatter.data.cells)
                {
                    var kind = scatter.data.kinds[cell.kind];
                    if (!kind.mesh || kind.detail || !(kind.name.Contains("Fir") || kind.name.Contains("Tree"))) continue;
                    bool conifer = kind.name.Contains("Fir") || kind.name.Contains("Deodar");
                    float baseR = Mathf.Max(kind.mesh.bounds.extents.x, kind.mesh.bounds.extents.z) * (conifer ? 0.75f : 0.85f);
                    for (int i = 0; i < cell.positionScale.Length; i++)
                    {
                        var ps = cell.positionScale[i];
                        float cx = (ps.x - min.x) * pxPerM, cy = (ps.z - min.z) * pxPerM;
                        float r = Mathf.Max(4f, baseR * ps.w * pxPerM);
                        if (cx < -r || cy < -r || cx > img.w + r || cy > img.h + r) continue;
                        Canopy(img, cx, cy, r, conifer ? dark : canopy, ink, i * 7 + cell.kind, conifer);
                        drawn++;
                    }
                }
            }
            Debug.Log($"[farm] board map: {drawn} trees inked");
        }

        static void Canopy(Img img, float cx, float cy, float r, Color fill, Color ink, int seed, bool conifer)
        {
            int lobes = conifer ? 9 : 6;
            float phase = seed * 1.7f;
            int x0 = Mathf.Max(0, (int)(cx - r * 1.2f)), x1 = Mathf.Min(img.w - 1, (int)(cx + r * 1.2f));
            int y0 = Mathf.Max(0, (int)(cy - r * 1.2f)), y1 = Mathf.Min(img.h - 1, (int)(cy + r * 1.2f));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dy, dx);
                float edge = r * (1f + (conifer ? 0.16f : 0.1f) * Mathf.Sin(a * lobes + phase));
                float sd = d - edge;   // negative inside
                if (sd > 1.5f) continue;
                Color c = img[x, y];
                // light from the top left: the canopy is lighter there
                float shade = Mathf.Clamp01(0.55f + 0.45f * (-(dx - dy) / Mathf.Max(1f, r * 1.4f)));
                Color body = Color.Lerp(fill * 0.8f, fill * 1.35f, shade);
                body.a = 1f;
                float inside = Mathf.Clamp01(0.5f - sd);
                c = Color.Lerp(c, body, inside * 0.92f);
                float line = Mathf.Clamp01(1f - Mathf.Abs(sd + 0.6f) / 1.1f);
                c = Color.Lerp(c, ink, line * 0.7f);
                img[x, y] = c;
            }
        }

        /// <summary>The shot as a hand-coloured survey map: muted, warm, printed onto the parchment, edges fading into the paper.</summary>
        static Img OnParchment(Img shot)
        {
            var raw = File.Exists(ParchmentRaw) ? Img.Load(ParchmentRaw) : null;
            var outImg = new Img(shot.w, shot.h);
            Color ink = UiPalette.Ink;
            for (int y = 0; y < shot.h; y++)
            for (int x = 0; x < shot.w; x++)
            {
                float u = (x + 0.5f) / shot.w, v = (y + 0.5f) / shot.h;
                Color paper = raw != null ? raw[Mathf.Min(raw.w - 1, (int)(u * raw.w)), Mathf.Min(raw.h - 1, (int)(v * raw.h))] : UiPalette.Parchment;
                Color c = shot[x, y];
                float g = c.grayscale;
                // muted and warm, a little more contrast so paths and clearings read
                Color m = Color.Lerp(new Color(g, g, g), c, 0.55f);
                m = new Color(Mathf.Pow(m.r, 0.9f) * 1.02f, Mathf.Pow(m.g, 0.9f) * 0.97f, Mathf.Pow(m.b, 0.9f) * 0.82f);
                // printed onto the paper (multiply), with the paper showing through
                Color printed = new Color(paper.r * (0.28f + 0.9f * m.r), paper.g * (0.28f + 0.9f * m.g), paper.b * (0.28f + 0.9f * m.b));
                // the colour fades into bare paper near the edges, behind a thin ink frame
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.015f, 0.075f, edge));
                Color o = Color.Lerp(paper, printed, fade);
                float frame = Mathf.Abs(edge - 0.012f) < 0.0022f ? 0.75f : 0f;
                o = Color.Lerp(o, ink, frame);
                o.a = 1f;
                outImg[x, y] = o;
            }
            return outImg;
        }

        // ---------- the panel ----------

        static HuntBoardPanel BoardUi(RectTransform root)
        {
            var p = Instance("Kit_Panel", root, "HuntBoard");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1720f, 960f);
            var body = (RectTransform)card.Find("Body");
            var title = Child<TMP_Text>(card, "Header/Title");

            // the map, square, on the left
            var frame = Kit.Rect("MapFrame", body);
            frame.anchorMin = new Vector2(0f, 0f); frame.anchorMax = new Vector2(0f, 1f); frame.pivot = new Vector2(0f, 0.5f);
            frame.offsetMin = new Vector2(0f, 0f); frame.offsetMax = new Vector2(796f, 0f);
            Kit.Image(frame, null, new Color(UiPalette.Ink.r, UiPalette.Ink.g, UiPalette.Ink.b, 0.55f));
            var map = Kit.Stretch(Kit.Rect("Map", frame), 4f, 4f, 4f, 4f);
            var mapImage = Kit.Image(map, AssetDatabase.LoadAssetAtPath<Sprite>(MapPath), Color.white);
            mapImage.preserveAspect = true;

            // the farm, for orientation
            var home = Kit.Place(Kit.Rect("Farm", map), farmOnMap, Vector2.zero, new Vector2(84f, 84f), new Vector2(0.5f, 0.5f));
            home.anchorMin = home.anchorMax = farmOnMap;
            Kit.Image(Kit.Place(Kit.Rect("Disc", home), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f), new Vector2(0.5f, 0.5f)),
                      Kit.Sprite("S_Circle"), new Color(UiPalette.Parchment.r, UiPalette.Parchment.g, UiPalette.Parchment.b, 0.9f));
            Kit.Image(Kit.Place(Kit.Rect("Icon", home), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66f, 66f), new Vector2(0.5f, 0.5f)),
                      Kit.Icon("GoatPen"), Color.white);
            var farmLabel = Kit.TextChild(home, "Label", "Your farm", Kit.Font.TitleSemi, 26f, UiPalette.Parchment, TextAlignmentOptions.Top, Kit.Style.Outlined);
            Kit.Place(farmLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -2f), new Vector2(220f, 36f), new Vector2(0.5f, 1f));

            var pin = PinTemplate(map);

            // the chosen hunt, on the right
            var info = Kit.Rect("Hunt", body);
            info.anchorMin = Vector2.zero; info.anchorMax = Vector2.one;
            info.offsetMin = new Vector2(844f, 0f); info.offsetMax = Vector2.zero;
            TMP_Text Line(string name, string text, Kit.Font font, float size, Color color, float top, float height, float left = 0f)
            {
                var t = Kit.TextChild(info, name, text, font, size, color, TextAlignmentOptions.TopLeft);
                var r = t.rectTransform;
                r.anchorMin = new Vector2(0f, 1f); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1f);
                r.offsetMin = new Vector2(left, -top - height); r.offsetMax = new Vector2(0f, -top);
                return t;
            }
            var region = Line("Region", "The Meadow   ★ 0 of 6", Kit.Font.BodyBold, 32f, UiPalette.Slate, 0f, 44f);
            FitOneLine(region, 22f);
            var divider = Kit.Rect("Divider", info);
            divider.anchorMin = new Vector2(0f, 1f); divider.anchorMax = Vector2.one; divider.pivot = new Vector2(0.5f, 1f);
            divider.offsetMin = new Vector2(0f, -60f); divider.offsetMax = new Vector2(0f, -52f);
            Kit.Image(divider, Kit.Sprite("S_Divider"), new Color(UiPalette.Ink.r, UiPalette.Ink.g, UiPalette.Ink.b, 0.5f), Image.Type.Sliced);
            var huntTitle = Line("Title", "The goat pen", Kit.Font.Title, 56f, UiPalette.Ink, 72f, 72f);
            FitOneLine(huntTitle, 36f);
            var suspectIcon = Kit.Place(Kit.Rect("SuspectIcon", info), new Vector2(0f, 1f), new Vector2(0f, -150f), new Vector2(76f, 76f), new Vector2(0f, 1f));
            var suspectImage = Kit.Image(suspectIcon, Kit.Icon("Wolf"), Color.white);
            suspectImage.preserveAspect = true;
            var suspect = Line("Suspect", "Suspect: Wolf", Kit.Font.BodyBold, 36f, UiPalette.Ink, 166f, 50f, 92f);
            var summary = Line("Summary", "", Kit.Font.Body, 31f, UiPalette.Ink, 240f, 92f);
            var coin = Kit.Place(Kit.Rect("CoinIcon", info), new Vector2(0f, 1f), new Vector2(0f, -344f), new Vector2(58f, 58f), new Vector2(0f, 1f));
            Kit.Image(coin, Kit.Icon("Coin"), Color.white).preserveAspect = true;
            var reward = Line("Reward", "Up to 250 coins", Kit.Font.BodyBold, 34f, UiPalette.Forest, 352f, 48f, 72f);
            var goalsTitle = Line("GoalsTitle", "Goals", Kit.Font.TitleSemi, 34f, UiPalette.Forest, 418f, 46f);
            var stars = new Image[3];
            var goals = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                float top = 470f + i * 58f;
                var s = Kit.Place(Kit.Rect("GoalStar" + i, info), new Vector2(0f, 1f), new Vector2(0f, -top), new Vector2(48f, 48f), new Vector2(0f, 1f));
                stars[i] = Kit.Image(s, Kit.Sprite("S_Star"), UiPalette.Amber);
                goals[i] = Line("Goal" + i, "Clean kill", Kit.Font.Body, 31f, UiPalette.Ink, top + 2f, 48f, 64f);
                FitOneLine(goals[i], 22f);
            }
            var go = Instance("Kit_ButtonMain", info, "HuntButton");
            Kit.Place(go, new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            var locked = Kit.TextChild(info, "Locked", "", Kit.Font.BodyBold, 32f, UiPalette.Slate, TextAlignmentOptions.MidlineRight);
            Kit.Place(locked.rectTransform, new Vector2(1f, 0f), new Vector2(0f, 30f), new Vector2(760f, 60f), new Vector2(1f, 0f));
            locked.gameObject.SetActive(false);

            var comp = p.gameObject.AddComponent<HuntBoardPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title), ("region", region), ("map", map),
                ("pinTemplate", pin), ("huntTitle", huntTitle), ("suspectIcon", suspectImage), ("suspect", suspect), ("summary", summary),
                ("reward", reward), ("goalsTitle", goalsTitle), ("huntButton", go.GetComponent<Button>()), ("huntLabel", Child<TMP_Text>(go, "Label")),
                ("lockedNote", locked), ("farmLabel", farmLabel));
            var so = new SerializedObject(comp);
            var sp = so.FindProperty("goalStars"); sp.arraySize = 3;
            var gp = so.FindProperty("goalTexts"); gp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                sp.GetArrayElementAtIndex(i).objectReferenceValue = stars[i];
                gp.GetArrayElementAtIndex(i).objectReferenceValue = goals[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            NextRegionPage(comp, info);   // Gate C: the pine forest, coming next
            p.gameObject.SetActive(false);
            return comp;
        }

        /// <summary>A hunt's pin: the predator in a round tag (the colour tells its state), a number, the stars under it.</summary>
        static HuntPin PinTemplate(RectTransform map)
        {
            var r = Kit.Place(Kit.Rect("PinTemplate", map), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 190f), new Vector2(0.5f, 0.35f));
            var hit = Kit.Image(r, null, new Color(0f, 0f, 0f, 0f), Image.Type.Simple, true);
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            r.gameObject.AddComponent<KitButton>();
            var bodyR = Kit.Place(Kit.Rect("Body", r), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(150f, 150f), new Vector2(0.5f, 1f));
            var ring = Kit.Place(Kit.Rect("Selected", bodyR), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f), new Vector2(0.5f, 0.5f));
            Kit.Image(ring, Kit.Sprite("S_Circle"), new Color(UiPalette.Parchment.r, UiPalette.Parchment.g, UiPalette.Parchment.b, 0.95f));
            var edge = Kit.Place(Kit.Rect("Edge", bodyR), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(122f, 122f), new Vector2(0.5f, 0.5f));
            Kit.Image(edge, Kit.Sprite("S_Circle"), UiPalette.Ink);
            var disc = Kit.Place(Kit.Rect("Disc", bodyR), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112f, 112f), new Vector2(0.5f, 0.5f));
            var discImage = Kit.Image(disc, Kit.Sprite("S_Circle"), UiPalette.Amber);
            var inner = Kit.Place(Kit.Rect("Inner", bodyR), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(94f, 94f), new Vector2(0.5f, 0.5f));
            Kit.Image(inner, Kit.Sprite("S_Circle"), UiPalette.Parchment);
            var icon = Kit.Place(Kit.Rect("Icon", bodyR), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f), new Vector2(0.5f, 0.5f));
            var iconImage = Kit.Image(icon, Kit.Icon("Wolf"), Color.white);
            iconImage.preserveAspect = true;
            var badge = Kit.Place(Kit.Rect("Number", bodyR), new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(46f, 46f), new Vector2(1f, 1f));
            Kit.Image(badge, Kit.Sprite("S_Circle"), UiPalette.Ink);
            var number = Kit.TextChild(badge, "Text", "1", Kit.Font.BodyBold, 28f, UiPalette.Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(number.rectTransform);
            var starRow = Kit.Place(Kit.Rect("Stars", r), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(132f, 46f), new Vector2(0.5f, 0f));
            Kit.Image(starRow, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var stars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var s = Kit.Place(Kit.Rect("Star" + i, starRow), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 38f, 0f), new Vector2(36f, 36f), new Vector2(0.5f, 0.5f));
                stars[i] = Kit.Image(s, Kit.Sprite("S_Star"), UiPalette.Amber);
            }
            // the daily hunt's pin (M4): a label under it in place of the stars
            var pill = Kit.Place(Kit.Rect("Label", r), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(132f, 46f), new Vector2(0.5f, 0f));
            Kit.Image(pill, Kit.Sprite("S_Pill"), UiPalette.Ink, Image.Type.Sliced);
            var labelText = Kit.TextChild(pill, "Text", "Daily", Kit.Font.BodyBold, 26f, UiPalette.Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(labelText.rectTransform);
            pill.gameObject.SetActive(false);
            var pin = r.gameObject.AddComponent<HuntPin>();
            Kit.SetRefs(pin, ("button", button), ("disc", discImage), ("icon", iconImage), ("selectedRing", ring.gameObject),
                        ("number", number), ("body", bodyR), ("labelPill", pill.gameObject), ("labelText", labelText));
            var so = new SerializedObject(pin);
            var sp = so.FindProperty("stars"); sp.arraySize = 3;
            for (int i = 0; i < 3; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = stars[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return pin;
        }
    }
}
