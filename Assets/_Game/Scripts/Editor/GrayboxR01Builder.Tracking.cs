using System.IO;
using System.Text;
using Game.Tracking;
using Game.Hunt;
using Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>Tracking part of the graybox builder: data, print and glow textures, HUD, and the authored wolf trail.</summary>
    public static partial class GrayboxR01Builder
    {
        const string TrackingDataDir = Data + "/Tracking";
        const string TrackTexDir = "Assets/_Game/Art/Decals/Tracks";
        const string TrackingMatDir = "Assets/_Game/Art/Materials/Tracking";

        public sealed class TrackingAssets
        {
            public TrackingSettings settings;
            public ClueCatalog catalog;
            public SpeciesTrackDefinition wolf, fox, jackal, wildDog;
            public Material glow, killSite, scat, fur, twig, drag;
        }

        // ---------- assets ----------

        static SpeciesTrackDefinition EnsureTracks(string id, string display, Vector2 size, float step, float halfWidth, string hint,
            Material fresh, Material old, StringBuilder log)
        {
            string path = $"{TrackingDataDir}/Tracks_{char.ToUpperInvariant(id[0]) + id.Substring(1)}.asset";
            var t = AssetDatabase.LoadAssetAtPath<SpeciesTrackDefinition>(path);
            if (!t) { t = ScriptableObject.CreateInstance<SpeciesTrackDefinition>(); AssetDatabase.CreateAsset(t, path); log.AppendLine("created " + path); }
            t.speciesId = id; t.displayName = display; t.family = TrackFamily.DogFamily;
            t.printSize = size; t.walkStep = step; t.trackHalfWidth = halfWidth; t.printHint = hint;
            t.freshPrintMaterial = fresh; t.oldPrintMaterial = old;
            EditorUtility.SetDirty(t);
            return t;
        }

        static TrackingAssets EnsureTrackingAssets(StringBuilder log)
        {
            foreach (var f in new[] { TrackingDataDir, TrackTexDir, TrackingMatDir }) EnsureFolder(f);
            var a = new TrackingAssets();
            var source = AssetDatabase.LoadAssetAtPath<Material>(UrpDecalMat);

            // Decal draw order: surface patches 0 < kill site 2 < footprints 5 < clue glow 10.
            var fresh = DecalMaterial("M_Print_DogFamily_Fresh", "Print_DogFamily_Fresh.png", () => MakeDogPrint(false), source, log, 5);
            var old = DecalMaterial("M_Print_DogFamily_Old", "Print_DogFamily_Old.png", () => MakeDogPrint(true), source, log, 5);
            a.glow = DecalMaterial("M_ClueGlow", "ClueGlow_Ring.png", MakeGlowRing, source, log, 10);
            a.killSite = DecalMaterial("M_KillSite", "KillSite_Patch.png", MakeKillPatch, source, log, 2);
            a.drag = DecalMaterial("M_DragMarks", "DragMarks_Streak.png", MakeDragMarks, source, log, 2);
            a.scat = LitMaterial("GB_Scat", new Color(0.16f, 0.12f, 0.08f), log);
            a.fur = LitMaterial("GB_Fur", new Color(0.62f, 0.60f, 0.56f), log);
            a.twig = LitMaterial("GB_Twig", new Color(0.36f, 0.26f, 0.16f), log);

            a.settings = EnsureAsset<TrackingSettings>(TrackingDataDir + "/TrackingSettings.asset", log);
            if (!a.settings.glowMaterial) { a.settings.glowMaterial = a.glow; EditorUtility.SetDirty(a.settings); }

            string wolfPath = TrackingDataDir + "/Tracks_Wolf.asset";
            a.wolf = AssetDatabase.LoadAssetAtPath<SpeciesTrackDefinition>(wolfPath);
            if (!a.wolf)
            {
                a.wolf = ScriptableObject.CreateInstance<SpeciesTrackDefinition>();
                a.wolf.speciesId = "wolf";
                a.wolf.displayName = "Wolf";
                a.wolf.family = TrackFamily.DogFamily;
                // Real wolf prints are about 9.5 x 11.5 cm; drawn 1.5x larger so they read on a phone screen.
                a.wolf.printSize = new Vector2(0.14f, 0.17f);
                a.wolf.walkStep = 0.7f;
                a.wolf.trackHalfWidth = 0.06f;
                a.wolf.printHint = "Four toes with claw tips and a three-lobed heel pad: a dog-family print. " +
                                   "At about 11 cm long it is too big for a fox or a jackal. A wolf passed here.";
                AssetDatabase.CreateAsset(a.wolf, wolfPath);
                log.AppendLine("created " + wolfPath);
            }
            a.wolf.freshPrintMaterial = fresh;
            a.wolf.oldPrintMaterial = old;
            EditorUtility.SetDirty(a.wolf);

            // M3 predators. Prints drawn 1.5x real size like the wolf's, so they read on a phone.
            a.fox = EnsureTracks("fox", "Fox", new Vector2(0.075f, 0.09f), 0.45f, 0.03f,
                "A small dog-family print, about 6 cm long, narrow and oval, the toes tight together. " +
                "Too small for a wolf or a jackal: a fox passed here.", fresh, old, log);
            a.jackal = EnsureTracks("jackal", "Golden jackal", new Vector2(0.095f, 0.115f), 0.55f, 0.04f,
                "A dog-family print about 7 cm long: bigger than a fox's, much smaller than a wolf's, with the two middle " +
                "toes well ahead of the side toes. A jackal passed here.", fresh, old, log);
            // hunt 10's pack leader (M4)
            a.wildDog = EnsureTracks("wildDog", "Wild dog", new Vector2(0.12f, 0.14f), 0.62f, 0.05f,
                "A big dog-family print, about 9 cm long, the two middle toes joined at the base: bigger than a jackal's, " +
                "smaller than a wolf's. A wild dog passed here.", fresh, old, log);

            string catPath = TrackingDataDir + "/ClueCatalog.asset";
            a.catalog = AssetDatabase.LoadAssetAtPath<ClueCatalog>(catPath);
            if (!a.catalog)
            {
                a.catalog = ScriptableObject.CreateInstance<ClueCatalog>();
                void Add(ClueKind k, string n, string d) => a.catalog.entries.Add(new ClueCatalog.Entry { kind = k, displayName = n, description = d });
                Add(ClueKind.Footprint, "Footprint", "Count the toes and look for claw marks. Dog-family prints show claw tips; cat prints do not, because cats pull their claws in.");
                Add(ClueKind.Scat, "Scat", "Droppings tell you what passed and what it ate. Fresh scat is dark and moist; old scat is dry and pale.");
                Add(ClueKind.FurOrTwig, "Fur", "Hair snagged on grass or a bush shows the animal's size and the way it went.");
                Add(ClueKind.ClawMarks, "Claw marks", "Scratches on a tree mark territory. Their height shows how big the animal is.");
                Add(ClueKind.DragMarks, "Drag marks", "A wide scuffed line: a predator carried its kill this way.");
                Add(ClueKind.KillSite, "Kill site", "Predators come back to feed, often at dusk. Wait in cover downwind, or place a trail camera.");
                Add(ClueKind.BloodTrail, "Blood trail", "A wounded animal's path. Follow it before the animal recovers.");
                AssetDatabase.CreateAsset(a.catalog, catPath);
                log.AppendLine("created " + catPath);
            }
            EnsureBedInCatalog(a.catalog, log);   // M4: the daily hunt's resting place
            return a;
        }

        static Material DecalMaterial(string name, string textureFile, System.Func<byte[]> makeTexture, Material source, StringBuilder log, int drawOrder)
        {
            string texPath = $"{TrackTexDir}/{textureFile}";
            if (WriteIfChanged(texPath, makeTexture()))   // (written once before: a changed generator kept the old marks)
            {
                AssetDatabase.ImportAsset(texPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            string matPath = $"{TrackingMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                mat = new Material(source) { name = name };
                AssetDatabase.CreateAsset(mat, matPath);
                log.AppendLine("created " + matPath);
            }
            mat.SetTexture("Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetFloat("_DrawOrder", drawOrder);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LitMaterial(string name, Color color, StringBuilder log)
        {
            string path = $"{GrayboxMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, path);
            log.AppendLine("created " + path);
            return mat;
        }

        // ---------- textures ----------

        /// <summary>
        /// A dog-family (canid) print, top = direction of travel: three-lobed heel pad, four toes with the two middle
        /// toes leading, and claw tips in front of every toe. Old prints are softer, paler and crumbled.
        /// </summary>
        static byte[] MakeDogPrint(bool old)
        {
            const int n = 128;
            // x, y, radius x, radius y, rotation (radians); coordinates 0..1, y = forward
            var pads = new (float x, float y, float rx, float ry, float rot)[]
            {
                (0.50f, 0.31f, 0.19f, 0.14f, 0f),          // heel pad
                (0.38f, 0.24f, 0.10f, 0.09f, 0f),          // heel rear lobes
                (0.62f, 0.24f, 0.10f, 0.09f, 0f),
                (0.26f, 0.56f, 0.085f, 0.11f, -0.35f),     // outer toes
                (0.74f, 0.56f, 0.085f, 0.11f, 0.35f),
                (0.41f, 0.72f, 0.085f, 0.115f, -0.10f),    // middle toes, further forward
                (0.59f, 0.72f, 0.085f, 0.115f, 0.10f),
            };
            var claws = new (float x, float y, float rx, float ry, float rot)[]
            {
                (0.21f, 0.70f, 0.026f, 0.045f, -0.35f),
                (0.79f, 0.70f, 0.026f, 0.045f, 0.35f),
                (0.395f, 0.875f, 0.024f, 0.045f, -0.10f),
                (0.605f, 0.875f, 0.024f, 0.045f, 0.10f),
            };
            float edge = old ? 0.55f : 0.18f;
            Color ink = old ? new Color(0.30f, 0.24f, 0.17f) : new Color(0.11f, 0.075f, 0.05f);
            // around it, the grass pressed flat and the earth showing through: a soft dark patch that reads from a few
            // metres away, the print's shape inside it (owner, 2026-12-10: the prints were hard to see from standing)
            Color earth = old ? new Color(0.26f, 0.21f, 0.15f) : new Color(0.17f, 0.12f, 0.08f);
            float haloAlpha = old ? 0.28f : 0.42f;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float inside = 0f;
                foreach (var p in pads) inside = Mathf.Max(inside, Ellipse(u, v, p, edge));
                foreach (var c in claws) inside = Mathf.Max(inside, Ellipse(u, v, c, edge) * (old ? 0.5f : 0.85f));
                float a = inside;
                if (old)
                {
                    float crumble = Mathf.PerlinNoise(u * 14f + 3.1f, v * 14f + 7.7f);
                    a *= Mathf.Lerp(0.35f, 0.85f, crumble);
                }
                // fresh prints are darker (moist) in the middle and lighter at the pressed-out rim
                float shade = old ? 1f : Mathf.Lerp(1.6f, 0.85f, inside);
                float printA = Mathf.Clamp01(a) * (old ? 0.8f : 0.95f);
                float du = (u - 0.5f) / 0.41f, dv = (v - 0.55f) / 0.44f;
                float halo = (1f - Mathf.SmoothStep(0.55f, 1f, Mathf.Sqrt(du * du + dv * dv)))
                           * Mathf.Lerp(0.75f, 1f, Mathf.PerlinNoise(u * 9f + 1.3f, v * 9f + 5.1f)) * haloAlpha;
                float alpha = printA + halo * (1f - printA);
                Color col = Color.Lerp(earth, new Color(ink.r * shade, ink.g * shade, ink.b * shade), alpha > 0f ? printA / alpha : 0f);
                px[y * n + x] = new Color(col.r, col.g, col.b, alpha);
            }
            return Png(px, n);
        }

        static float Ellipse(float u, float v, (float x, float y, float rx, float ry, float rot) e, float edge)
        {
            float dx = u - e.x, dy = v - e.y;
            float c = Mathf.Cos(-e.rot), s = Mathf.Sin(-e.rot);
            float lx = dx * c - dy * s, ly = dx * s + dy * c;
            float d = 1f - Mathf.Sqrt((lx / e.rx) * (lx / e.rx) + (ly / e.ry) * (ly / e.ry));   // 1 at centre, 0 at the edge
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / edge));
        }

        static byte[] MakeGlowRing()
        {
            const int n = 128;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.36f) / 0.06f, 2f));
                float fill = 0.18f * Mathf.Clamp01(1f - r / 0.4f);
                px[y * n + x] = new Color(0.97f, 0.72f, 0.30f, Mathf.Clamp01(ring + fill) * (r < 0.5f ? 1f : 0f));
            }
            return Png(px, n);
        }

        static byte[] MakeKillPatch()
        {
            const int n = 128;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v) + 0.12f * (Mathf.PerlinNoise(u * 6f + 2f, v * 6f + 5f) - 0.5f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.42f - r) / 0.12f)) * 0.7f;
                float grain = 0.85f + 0.15f * Mathf.PerlinNoise(u * 30f, v * 30f);
                px[y * n + x] = new Color(0.20f * grain, 0.10f * grain, 0.07f * grain, a);
            }
            return Png(px, n);
        }

        static byte[] Png(Color[] px, int n) => PngRect(px, n, n);

        static byte[] PngRect(Color[] px, int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return png;
        }

        // ---------- HUD ----------

        static void AddTrackingHud(RectTransform safe, Font font, Sprite knob, Color parchment, Color forest)
        {
            Color ink = new Color32(0x26, 0x1E, 0x17, 0xFF);
            Color bark = new Color32(0x4A, 0x37, 0x28, 0xFF);
            Color amber = new Color32(0xE9, 0xA2, 0x3B, 0xFF);

            // Top left: objective and clue progress.
            var obj = NewRect("Objective", safe);
            Anchor(obj, new Vector2(0f, 1f), new Vector2(260f, -75f), new Vector2(480f, 104f));
            var objBg = obj.gameObject.AddComponent<Image>();
            objBg.color = new Color(forest.r, forest.g, forest.b, 0.75f); objBg.raycastTarget = false;
            var objTitle = NewText("Title", obj, font, "Track the wolf", 30, parchment, TextAnchor.UpperLeft);
            objTitle.fontStyle = FontStyle.Bold;
            Fill(objTitle.rectTransform, new Vector2(18f, 50f), new Vector2(-18f, -10f));
            var objProgress = NewText("Progress", obj, font, "Clues found 0 of 0", 24, parchment, TextAnchor.UpperLeft);
            objProgress.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fill(objProgress.rectTransform, new Vector2(18f, 8f), new Vector2(-18f, -50f));
            SetRefs(obj.gameObject.AddComponent<ObjectivePanelView>(), ("title", objTitle), ("progress", objProgress));

            // Left edge, middle: Hunter Sense.
            var sense = NewRect("HunterSense", safe);
            Anchor(sense, new Vector2(0f, 0.5f), new Vector2(110f, 40f), new Vector2(140f, 140f));
            var senseImg = sense.gameObject.AddComponent<Image>();
            senseImg.sprite = knob; senseImg.color = new Color(forest.r, forest.g, forest.b, 0.85f);
            var senseButton = sense.gameObject.AddComponent<Button>();
            senseButton.targetGraphic = senseImg;
            var cd = NewRect("Cooldown", sense);
            Fill(cd, Vector2.zero, Vector2.zero);
            var cdImg = cd.gameObject.AddComponent<Image>();
            cdImg.sprite = knob; cdImg.color = new Color(0f, 0f, 0f, 0.55f); cdImg.raycastTarget = false;
            cdImg.type = Image.Type.Filled; cdImg.fillMethod = Image.FillMethod.Vertical;
            cdImg.fillOrigin = (int)Image.OriginVertical.Top; cdImg.fillAmount = 0f;
            var senseLabel = NewText("Label", sense, font, "Sense", 28, parchment, TextAnchor.MiddleCenter);
            Fill(senseLabel.rectTransform, Vector2.zero, Vector2.zero);
            SetRefs(sense.gameObject.AddComponent<HunterSenseButtonView>(), ("button", senseButton), ("cooldownFill", cdImg), ("label", senseLabel));

            // Left edge, under Sense: the hunting dog (M4), shown only while it is on the hunt; labelled with its name.
            var dogHolder = NewRect("Dog", safe);
            Anchor(dogHolder, new Vector2(0f, 0.5f), new Vector2(110f, -120f), new Vector2(140f, 140f));
            var dogVisual = NewRect("Button", dogHolder);
            Fill(dogVisual, Vector2.zero, Vector2.zero);
            var dogGroup = dogVisual.gameObject.AddComponent<CanvasGroup>();
            var dogImg = dogVisual.gameObject.AddComponent<Image>();
            dogImg.sprite = knob; dogImg.color = new Color(bark.r, bark.g, bark.b, 0.88f);
            var dogButton = dogVisual.gameObject.AddComponent<Button>();
            dogButton.targetGraphic = dogImg;
            var dogIcon = NewRect("Icon", dogVisual);
            Anchor(dogIcon, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(84f, 84f));
            var dogIconImg = dogIcon.gameObject.AddComponent<Image>();
            dogIconImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Dog.png");
            dogIconImg.preserveAspect = true; dogIconImg.raycastTarget = false;
            var dogCd = NewRect("Cooldown", dogVisual);
            Fill(dogCd, Vector2.zero, Vector2.zero);
            var dogCdImg = dogCd.gameObject.AddComponent<Image>();
            dogCdImg.sprite = knob; dogCdImg.color = new Color(0f, 0f, 0f, 0.55f); dogCdImg.raycastTarget = false;
            dogCdImg.type = Image.Type.Filled; dogCdImg.fillMethod = Image.FillMethod.Vertical;
            dogCdImg.fillOrigin = (int)Image.OriginVertical.Top; dogCdImg.fillAmount = 0f;
            var dogLabel = NewText("Label", dogVisual, font, "Sheru", 24, parchment, TextAnchor.LowerCenter);
            dogLabel.resizeTextForBestFit = true; dogLabel.resizeTextMinSize = 14; dogLabel.resizeTextMaxSize = 24;
            dogLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fill(dogLabel.rectTransform, new Vector2(12f, 10f), new Vector2(-12f, -96f));
            dogVisual.gameObject.SetActive(false);
            SetRefs(dogHolder.gameObject.AddComponent<DogButtonView>(), ("visual", dogVisual.gameObject), ("button", dogButton),
                    ("cooldownFill", dogCdImg), ("label", dogLabel), ("group", dogGroup));

            // M4, the workshop's tools: a second column beside Sense and the dog, shown only while usable
            AddToolButton(safe, "PredatorCall", HuntTools.Tool.Call, new Vector2(250f, 40f), "I_PredatorCall", font, knob, bark, parchment);
            AddToolButton(safe, "WindChecker", HuntTools.Tool.WindChecker, new Vector2(250f, -120f), "I_WindChecker", font, knob, forest, parchment);

            // Right side, above crouch: Inspect (lantern amber: the main action while tracking).
            var inspect = NewRect("Inspect", safe);
            Anchor(inspect, new Vector2(1f, 0f), new Vector2(-620f, 320f), new Vector2(230f, 92f));
            var inspectVisual = NewRect("Button", inspect);
            Fill(inspectVisual, Vector2.zero, Vector2.zero);
            var inspImg = inspectVisual.gameObject.AddComponent<Image>();
            inspImg.color = amber;
            var inspButton = inspectVisual.gameObject.AddComponent<Button>();
            inspButton.targetGraphic = inspImg;
            var inspLabel = NewText("Label", inspectVisual, font, "Inspect", 34, ink, TextAnchor.MiddleCenter);
            inspLabel.fontStyle = FontStyle.Bold;
            Fill(inspLabel.rectTransform, Vector2.zero, Vector2.zero);
            SetRefs(inspect.gameObject.AddComponent<InspectButtonView>(), ("button", inspButton), ("visual", inspectVisual.gameObject));

            // Bottom centre, above the noise meter: the clue card.
            var cardHolder = NewRect("ClueCard", safe);
            Anchor(cardHolder, new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(880f, 260f));
            var card = NewRect("Panel", cardHolder);
            Fill(card, Vector2.zero, Vector2.zero);
            var cardImg = card.gameObject.AddComponent<Image>();
            cardImg.color = new Color(parchment.r, parchment.g, parchment.b, 0.97f);
            card.gameObject.AddComponent<Outline>().effectColor = new Color(bark.r, bark.g, bark.b, 0.9f);
            var header = NewRect("Header", card);
            header.anchorMin = new Vector2(0f, 1f); header.anchorMax = Vector2.one; header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = Vector2.zero; header.sizeDelta = new Vector2(0f, 58f);
            var headerImg = header.gameObject.AddComponent<Image>(); headerImg.color = forest; headerImg.raycastTarget = false;
            var cardTitle = NewText("Title", header, font, "", 32, parchment, TextAnchor.MiddleLeft);
            cardTitle.fontStyle = FontStyle.Bold;
            Fill(cardTitle.rectTransform, new Vector2(22f, 0f), new Vector2(-80f, 0f));
            var close = NewRect("Close", header);
            Anchor(close, new Vector2(1f, 0.5f), new Vector2(-34f, 0f), new Vector2(56f, 56f));
            var closeImg = close.gameObject.AddComponent<Image>(); closeImg.color = new Color(0f, 0f, 0f, 0f);
            var closeButton = close.gameObject.AddComponent<Button>(); closeButton.targetGraphic = closeImg;
            var closeLabel = NewText("X", close, font, "X", 32, parchment, TextAnchor.MiddleCenter);
            Fill(closeLabel.rectTransform, Vector2.zero, Vector2.zero);
            var fresh = NewText("Freshness", card, font, "", 26, bark, TextAnchor.UpperLeft);
            fresh.fontStyle = FontStyle.Italic;
            fresh.rectTransform.anchorMin = new Vector2(0f, 1f); fresh.rectTransform.anchorMax = Vector2.one;
            fresh.rectTransform.pivot = new Vector2(0.5f, 1f);
            fresh.rectTransform.anchoredPosition = new Vector2(0f, -68f); fresh.rectTransform.sizeDelta = new Vector2(-44f, 34f);
            var body = NewText("Body", card, font, "", 25, ink, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fill(body.rectTransform, new Vector2(22f, 14f), new Vector2(-22f, -108f));
            SetRefs(cardHolder.gameObject.AddComponent<ClueCardView>(),
                ("panel", card.gameObject), ("title", cardTitle), ("freshness", fresh), ("body", body), ("closeButton", closeButton));

            // Top right: hunter's map button and panel (the panel is last, so it draws over everything).
            var mapButtonRect = NewRect("MapButton", safe);
            Anchor(mapButtonRect, new Vector2(1f, 1f), new Vector2(-215f, -70f), new Vector2(180f, 80f));   // pause sits to its right
            var mapBtnImg = mapButtonRect.gameObject.AddComponent<Image>();
            mapBtnImg.color = new Color(forest.r, forest.g, forest.b, 0.85f);
            var mapButton = mapButtonRect.gameObject.AddComponent<Button>(); mapButton.targetGraphic = mapBtnImg;
            var mapLabel = NewText("Label", mapButtonRect, font, "Map", 32, parchment, TextAnchor.MiddleCenter);
            Fill(mapLabel.rectTransform, Vector2.zero, Vector2.zero);

            var mapPanel = NewRect("MapPanel", safe);
            Anchor(mapPanel, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(740f, 800f));
            var mapBg = mapPanel.gameObject.AddComponent<Image>();
            mapBg.color = new Color(parchment.r, parchment.g, parchment.b, 0.97f);
            mapPanel.gameObject.AddComponent<Outline>().effectColor = new Color(bark.r, bark.g, bark.b, 0.9f);
            var mapTitle = NewText("Title", mapPanel, font, "Hunter's map", 34, ink, TextAnchor.MiddleCenter);
            mapTitle.fontStyle = FontStyle.Bold;
            mapTitle.rectTransform.anchorMin = new Vector2(0f, 1f); mapTitle.rectTransform.anchorMax = Vector2.one;
            mapTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            mapTitle.rectTransform.anchoredPosition = new Vector2(0f, -10f); mapTitle.rectTransform.sizeDelta = new Vector2(0f, 56f);
            var mapArea = NewRect("Map", mapPanel);
            Fill(mapArea, new Vector2(24f, 84f), new Vector2(-24f, -76f));

            // the legend under the map (first playtest: testers did not know what the marks meant)
            var legend = NewRect("Legend", mapPanel);
            legend.anchorMin = Vector2.zero; legend.anchorMax = new Vector2(1f, 0f); legend.pivot = new Vector2(0.5f, 0f);
            legend.anchoredPosition = new Vector2(0f, 18f); legend.sizeDelta = new Vector2(-48f, 54f);
            void Key(string name, float x, Vector2 size, Color color, string label, bool triangle = false)
            {
                var mark = NewRect(name + "Mark", legend);
                Anchor(mark, new Vector2(0f, 0.5f), new Vector2(x, 0f), size);
                if (triangle)
                {
                    // the map's hunter mark is a triangle (the built-in font has no triangle character)
                    mark.gameObject.AddComponent<CanvasRenderer>();
                    var arrow = mark.gameObject.AddComponent<ArrowGraphic>();
                    arrow.color = color; arrow.raycastTarget = false;
                }
                else { var img = mark.gameObject.AddComponent<Image>(); img.color = color; img.raycastTarget = false; }
                var text = NewText(name, legend, font, label, 26, ink, TextAnchor.MiddleLeft);
                Anchor(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(x + 24f + 90f, 0f), new Vector2(180f, 44f));
            }
            Key("You", 20f, new Vector2(24f, 30f), new Color32(0xC8, 0x45, 0x2F, 0xFF), "You", triangle: true);
            Key("Trail", 230f, new Vector2(44f, 9f), new Color32(0xE9, 0xA2, 0x3B, 0xFF), "Trail read");
            Key("Sign", 470f, new Vector2(18f, 18f), new Color32(0x4A, 0x37, 0x28, 0xFF), "Sign");
            mapArea.gameObject.AddComponent<CanvasRenderer>();   // was not added automatically for this custom graphic
            var mapGraphic = mapArea.gameObject.AddComponent<TrailMapGraphic>();
            mapGraphic.raycastTarget = false;
            SetRefs(mapButtonRect.gameObject.AddComponent<MapPanelView>(),
                ("toggleButton", mapButton), ("panel", mapPanel.gameObject), ("map", mapGraphic));
        }

        static void Fill(RectTransform r, Vector2 offsetMin, Vector2 offsetMax)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = offsetMin; r.offsetMax = offsetMax;
        }

        // ---------- scene ----------

        // The wolf's path relative to the spawn (x right, z forward): from beside the camp, south through the mud,
        // west, across the rock patch (no prints there), then north-west to where it fed.
        // The tutorial trail (2026-12-02): an unbroken line of prints of about 95 m that skirts the rock patch at
        // (-16, 12) so no print is missing, ending about 78 m from the spawn at the kill site where the wolf feeds. The
        // first version (40 m, through the rocks) put the wolf inside its own senses' range of the pen, so it fled
        // before testers got near.
        static readonly Vector2[] WolfPath =
        {
            new Vector2(2f, 4f), new Vector2(-3f, -2f), new Vector2(-6f, -7f), new Vector2(-13f, -4f),
            new Vector2(-20f, 2f), new Vector2(-24f, 12f), new Vector2(-28f, 24f), new Vector2(-33f, 38f),
            new Vector2(-33f, 52f), new Vector2(-44f, 64f),   // (-33, 52): passes east of the fir at (-37, 47)
        };

        static void BuildTrackingScene(Transform root, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));

            var sysGo = new GameObject("TrackingSystem");
            sysGo.transform.SetParent(root, false);
            sysGo.transform.position = spawn + rot * new Vector3(-20f, 0f, 28f);   // centre of the hunter's map: the middle of the trail (45 m each side)
            var sys = sysGo.AddComponent<TrackingSystem>();
            SetRefs(sys, ("settings", a.settings), ("catalog", a.catalog));
            log.AppendLine($"tracking system refs: settings={(sys.Settings ? "ok" : "NULL")} (asset {(a.settings ? "ok" : "NULL")}), catalog={(sys.Catalog ? "ok" : "NULL")} (asset {(a.catalog ? "ok" : "NULL")})");

            var trailGo = new GameObject("Trail_Wolf");
            trailGo.transform.SetParent(root, false);
            trailGo.transform.position = W(WolfPath[0]);
            var trail = trailGo.AddComponent<Trail>();
            trail.species = a.wolf;
            trail.ageHours = 3f;
            trail.printScale = 1.8f;        // tutorial: larger, full-strength prints (testers missed real-size prints on grass;
            trail.minPrintOpacity = 1f;     // owner, 2026-12-10: still hard to see at 1.5 and 0.9)
            trail.points.Clear();
            foreach (var p in WolfPath) trail.points.Add(W(p));

            BuildAttackScene(root, trail, spawn, rot, a, log);   // the Investigate step, before the trail's own clues
            AddDragLine(trail, a, log);
            // Tutorial: three signs on the trail itself (the plan's 3 to 5 clues), each the next waypoint. Scat and fur
            // are taught in later hunts; the prints between the signs are never broken.
            AddClue(trail, "Clue_3_MudPrint", ClueKind.Footprint, W(WolfPath[2]), 0f,
                "A perfect print in soft mud: four toes, claw tips and a three-lobed heel pad. The toes point the way " +
                "the wolf went. Follow the prints from here.", a, 1.6f);
            AddClue(trail, "Clue_4_TrailPrint", ClueKind.Footprint, W(WolfPath[6]), 0f,
                "Another clear print: the wolf kept going this way, carrying the goat. Stay on the line of prints.", a, 1.6f);
            var kill = AddClue(trail, "Clue_5_KillSite", ClueKind.KillSite, W(WolfPath[WolfPath.Length - 1]), 0f,
                "The wolf dragged the young goat here to eat it. The goat is still alive, but hurt. " +
                "The wolf is close by: get low, check the wind, and end it with one clean shot.", a, 2.6f);
            GroundDecal(kill.transform, "Patch", a.killSite, new Vector2(2.2f, 1.6f));

            log.AppendLine($"wolf trail: {trail.points.Count} points, {trail.GetComponentsInChildren<Clue>(true).Length} clues");
            BuildSecondTrail(root, spawn, rot, a, log);
            BuildLaterTrails(root, spawn, rot, a, log);   // hunts 3 to 5 (M3)
            BuildDailyTrail(root, a, log);                // the daily hunt (M4)
        }

        // ---------- the second hunt (R01_H02, "The sheep thief") ----------

        // A wolf jumped the paddock's east fence with a sheep and went south-east, up the gentle slope, to eat under the
        // trees about 90 m from the camp. Older than the tutorial's trail, no drag line, no guiding marker: the player
        // reads the signs, follows the prints and uses Hunter Sense or the map when the prints fade.
        static readonly Vector2[] SecondWolfPath =
        {
            new Vector2(34.5f, -12.5f), new Vector2(40f, -16f), new Vector2(46f, -22f), new Vector2(49.5f, -30f),
            new Vector2(47f, -38f), new Vector2(51f, -46f), new Vector2(58f, -50.5f), new Vector2(64f, -55f),
            new Vector2(70f, -60f),
        };
        static readonly Vector2 SecondMapCentre = new Vector2(50f, -34f);

        static void BuildSecondTrail(Transform root, Vector3 spawn, Quaternion rot, TrackingAssets a, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var trailGo = new GameObject("Trail_Wolf2");
            trailGo.transform.SetParent(root, false);
            trailGo.transform.position = W(SecondWolfPath[0]);
            var trail = trailGo.AddComponent<Trail>();
            trail.species = a.wolf;
            trail.ageHours = 0.3f;          // minutes old: the hunt follows the day raid straight on (owner, 2026-12-08;
            // on grass the prints are drawn at minPrintOpacity either way, so they are as hard to see as when a night old)
            // still readable on grass (1.15x at 0.45 could not be seen from standing height: the first playtest's problem)
            trail.printScale = 1.7f;        // (owner, 2026-12-10: 1.35 at 0.8 were hard to see from standing height)
            trail.minPrintOpacity = 1f;
            trail.points.Clear();
            foreach (var p in SecondWolfPath) trail.points.Add(W(p));
            AddDragLine(trail, a, log, fade: 0.9f, gaps: true);   // the lamb's legs dragged now and then: a broken, fainter line

            // the attack scene at the paddock's east fence
            var marks = AddClue(trail, "H2_Clue_0a_FenceMarks", ClueKind.ClawMarks, W(new Vector2(32.1f, -10.2f)), 0f,
                "Lamb's wool caught on the top rail and fresh claw scrapes in the wood below it. Something jumped the fence " +
                "here, heavy with what it carried.", a, 1.5f);
            var tuft = AddClue(trail, "H2_Clue_0b_Tuft", ClueKind.FurOrTwig, W(new Vector2(33.6f, -11.8f)), 0f,
                "A tuft of lamb's wool tangled with coarse grey hair: the same wolf, carrying the lamb south-east.", a, 1.4f);
            FurAndTwig(tuft.transform, a.fur, a.twig);

            // on the trail
            var scat = AddClue(trail, "H2_Clue_1_Scat", ClueKind.Scat, W(SecondWolfPath[3]), 0f,
                "Wolf droppings on the path, full of hair and bone. Still wet and dark: it passed only minutes ago.", a, 1.4f);
            Scatter(scat.transform, a.scat);
            var fur = AddClue(trail, "H2_Clue_2_Fur", ClueKind.FurOrTwig, W(SecondWolfPath[5]), 0f,
                "Grey hair on a broken twig at wolf height. It pushed through here, still heading south-east.", a, 1.4f);
            FurAndTwig(fur.transform, a.fur, a.twig);
            AddClue(trail, "H2_Clue_3_Print", ClueKind.Footprint, W(SecondWolfPath[6]), 0f,
                "A wolf print, its edges still sharp: minutes old. The toes point up the slope, toward the trees.", a, 1.4f);
            var kill = AddClue(trail, "H2_Clue_4_KillSite", ClueKind.KillSite, W(SecondWolfPath[SecondWolfPath.Length - 1]), 0f,
                "Wool everywhere, the grass flattened, and the lamb lying in it, still breathing. The wolf is right here. Get low and check the wind.", a, 2.6f);
            GroundDecal(kill.transform, "Patch", a.killSite, new Vector2(2.2f, 1.6f));

            var centre = new GameObject("MapCentre_H02").transform;
            centre.SetParent(trailGo.transform, false);
            centre.position = W(SecondMapCentre);
            log.AppendLine($"second wolf trail: {trail.points.Count} points, {trail.GetComponentsInChildren<Clue>(true).Length} clues ({marks.name}, ...)");
        }

        static Clue AddClue(Trail trail, string name, ClueKind kind, Vector3 position, float extraAge, string hint,
                            TrackingAssets a, float glowSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(trail.transform, false);
            go.transform.position = position;
            var clue = go.AddComponent<Clue>();
            clue.kind = kind;
            clue.extraAgeHours = extraAge;
            clue.hintOverride = hint ?? "";
            var glow = GroundDecal(go.transform, "Glow", a.glow, new Vector2(glowSize, glowSize));
            glow.gameObject.SetActive(false);
            SetRefs(clue, ("glow", glow));
            return clue;
        }

        // Tutorial trail: the wolf dragged the goat all the way, so the scuffed drag line the player reads at the pen
        // carries on through the grass to the kill site, under the prints (draw order 2 below the prints' 5). In the
        // first playtest the prints alone were too small to follow on grass. Pieces of at most 4 m follow the ground.
        static void AddDragLine(Trail trail, TrackingAssets a, StringBuilder log, float fade = 0.95f, bool gaps = false)
        {
            if (!a.drag || trail.points.Count < 2) return;
            var line = new GameObject("DragLine").transform;
            line.SetParent(trail.transform, true);
            int pieces = 0;
            for (int i = 0; i < trail.points.Count - 1; i++)
            {
                Vector3 from = trail.points[i], to = trail.points[i + 1];
                Vector3 dir = to - from; dir.y = 0f;
                float length = dir.magnitude;
                if (length < 0.1f) continue;
                int n = Mathf.CeilToInt(length / 4f);
                for (int k = 0; k < n; k++)
                {
                    if (gaps && (i + k) % 3 == 2) continue;   // every third piece missing
                    Vector3 mid = Vector3.Lerp(from, to, (k + 0.5f) / n);
                    var piece = new GameObject("Drag_" + pieces).transform;
                    piece.SetParent(line, false);
                    piece.SetPositionAndRotation(GroundPoint(mid), Quaternion.LookRotation(dir.normalized));
                    var decal = GroundDecal(piece, "Streak", a.drag, new Vector2(1.1f, length / n + 0.4f));
                    decal.fadeFactor = fade;   // the tutorial's 0.95: 0.6 was too faint to follow alone on grass
                    pieces++;
                }
            }
            log.AppendLine($"drag line: {pieces} pieces along the trail");
        }

        static DecalProjector GroundDecal(Transform parent, string name, Material mat, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.25f, 0f);   // low box: a wolf lying on the patch stays clean
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var p = go.AddComponent<DecalProjector>();
            p.material = mat;
            p.size = new Vector3(size.x, size.y, 1.5f);
            p.pivot = new Vector3(0f, 0f, 0.75f);
            p.drawDistance = 80f;
            p.startAngleFade = 50f; p.endAngleFade = 75f;   // ground only, not animals or trunks
            return p;
        }

        // Graybox stand-ins until real clue models exist (plan: animal and clue art come later).
        static void Scatter(Transform parent, Material mat)
        {
            var spots = new[] { new Vector3(0f, 0.02f, 0f), new Vector3(0.06f, 0.02f, 0.04f), new Vector3(-0.05f, 0.02f, 0.05f) };
            for (int i = 0; i < spots.Length; i++)
                Primitive(PrimitiveType.Capsule, parent, "Scat_" + i, spots[i], Quaternion.Euler(90f, 35f * i, 0f), new Vector3(0.035f, 0.03f, 0.035f), mat);
        }

        static void FurAndTwig(Transform parent, Material fur, Material twig)
        {
            Primitive(PrimitiveType.Sphere, parent, "Fur", new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.13f, 0.045f, 0.09f), fur);
            Primitive(PrimitiveType.Cylinder, parent, "Twig", new Vector3(0.1f, 0.02f, 0.05f), Quaternion.Euler(0f, 30f, 85f), new Vector3(0.012f, 0.13f, 0.012f), twig);
        }

        static void Primitive(PrimitiveType type, Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
