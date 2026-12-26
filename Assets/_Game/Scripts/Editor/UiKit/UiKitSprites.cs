using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.UI.Kit;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.UiKit
{
    /// <summary>
    /// Makes the kit's sprites from the generated art (ChatGPT via Codex, in SourceAssets/Generated/Images/UI):
    /// the parchment panel and wooden header tile at any size, the leather buttons are grey (tinted per use, the
    /// main action amber), and the icons lose their white background. Shapes, ink borders and stitches are
    /// drawn here so every 9-slice border is exact.
    /// </summary>
    public static class UiKitSprites
    {
        public const string RawDir = "SourceAssets/Generated/Images/UI";
        public const string SpriteDir = "Assets/_Game/Art/UI/Sprites/Kit";
        public const string IconDir = "Assets/_Game/Art/UI/Icons";

        public static readonly string[] Icons = { "Coin", "Gem", "Badge", "Wood", "Iron", "Leather", "Settings", "Timer", "GoatPen", "Income",
                                                     "Paddock", "Fence", "Shield", "Wolf", "Sheep", "Fox", "Jackal",
                                                     "Chest", "ChestOpen", "Missions", "Track", "Scope", "Hammer", "Calendar", "TrailCam", "Dog", "Kennel",
                                                     "Workshop", "CageTrap", "PredatorCall", "WindChecker", "WildDog",
                                                     "Store", "Gems1", "Gems2", "Gems3", "Gems4", "Gems5", "Coins1", "Coins2", "Coins3",
                                                     "NoAds", "StarterPack", "BuildersLoad", "Watch",
                                                     "Sound", "Picture", "Controls", "Privacy", "Pass", "PassPoint", "Cloud",
                                                     // the hunt screen (2026-12-25)
                                                     "Sense", "Map", "Inspect", "Reload", "Crouch", "Stand", "Breath", "Fire", "Bird", "Hand" };

        /// <summary>Icons with white parts of their own (the flash of a shot, the white of an eye) and no hole to see through.</summary>
        static readonly HashSet<string> solidIcons = new HashSet<string> { "Sense", "Map", "Inspect", "Reload", "Crouch", "Stand", "Breath", "Fire", "Bird", "Hand" };

        /// <summary>Icons shown large on a screen are cut out at this size (the rest at 256 px).</summary>
        static readonly Dictionary<string, int> largeIcons = new Dictionary<string, int> { { "StarterPack", 512 }, { "Gems5", 512 }, { "Pass", 512 } };

        /// <summary>Pictures rendered from a 3D model (Tools/ImageGen/finish_render_icon.py), imported as they are: the bolt-action
        /// rifle, the veteran's rifle, and the gun rack's crossed rifles (crossed_rifles_icon.py).</summary>
        public static readonly string[] RenderedIcons = { "Rifle", "VeteranRifle", "Guns" };

        static readonly Color Ink = UiPalette.Ink;

        /// <summary>The grey leather's mean: light enough that tinting never clips (UiPalette.TintFor uses the same).</summary>
        public const float LeatherGrey = UiPalette.LeatherGrey;

        /// <summary>Sprite path → 9-slice border (left, bottom, right, top) to apply on import.</summary>
        static readonly Dictionary<string, Vector4> borders = new Dictionary<string, Vector4>();

        public static string Build()
        {
            var log = new StringBuilder();
            borders.Clear();
            Directory.CreateDirectory(SpriteDir);
            Directory.CreateDirectory(IconDir);

            var parchment = Img.Load($"{RawDir}/T_Parchment_raw.png");
            var wood = Img.Load($"{RawDir}/T_Wood_raw.png");
            var leather = Img.Load($"{RawDir}/T_Leather_raw.png");

            Panel(parchment, log);
            Header(wood, log);
            Button("S_Btn_L", 460, 120, 26, leather, log);
            Button("S_Btn_M", 340, 104, 24, leather, log);
            Button("S_Btn_S", 220, 84, 20, leather, log);
            Button("S_Btn_Round", 120, 120, 60, leather, log);
            Button("S_Btn_RoundL", 240, 240, 120, leather, log);   // the hunt's thumb controls
            Pill(log);
            Shadow(log);
            Bars(log);
            Glyphs(log);
            HuntPieces(log);
            int icons = IconsCutOut(log);

            AssetDatabase.Refresh();
            foreach (var kv in borders) Import(kv.Key, kv.Value);
            foreach (var name in Icons.Concat(RenderedIcons))
            {
                var p = $"{IconDir}/I_{name}.png";
                if (File.Exists(p)) Import(p, Vector4.zero);
            }
            log.Append($"sprites: {borders.Count} kit sprites, {icons} icons");
            return log.ToString();
        }

        static string Save(Img img, string name, Vector4 border)
        {
            var path = $"{SpriteDir}/{name}.png";
            img.SavePng(path);
            borders[path] = border;
            return path;
        }

        static void Import(string path, Vector4 border)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!ti) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.spriteBorder = border;
            ti.spritePixelsPerUnit = 100f;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;   // needed for tiled and sliced images
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
        }

        // ---------- parchment panel ----------

        /// <summary>
        /// 480 px: a 384 px parchment period in the middle and 48 px borders that continue the same period, so the
        /// Tiled image repeats without seams; rounded corners, a thin ink border and slightly darkened edges.
        /// </summary>
        static void Panel(Img parchment, StringBuilder log)
        {
            const int P = 384, B = 48, S = P + 2 * B;
            const float R = 22f;
            var tile = parchment.Resize(P, P);
            tile.MatchMean(UiPalette.Parchment, 0.85f);
            var img = new Img(S, S);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Shape.RoundRect(x + 0.5f, y + 0.5f, S, S, R);
                var c = tile.SampleWrap(x - B + 0.5f, y - B + 0.5f);
                float edge = Mathf.Clamp01(1f + d / 30f);            // 1 at the edge, 0 thirty pixels in
                float k = 1f - 0.13f * edge * edge;
                c = new Color(c.r * k, c.g * k * 0.995f, c.b * k * 0.97f, 1f);
                c = Shape.Over(c, Ink, 0.88f * Mathf.Clamp01(2.0f - Mathf.Abs(d + 1.9f)));   // the ink line along the edge, about 3 px
                c.a = Shape.Cover(d);
                img[x, y] = c;
            }
            Save(img, "S_Panel", new Vector4(B, B, B, B));
            log.AppendLine("panel: parchment 384 px period, ink border, 48 px borders (Tiled)");
        }

        // ---------- wooden header strip ----------

        /// <summary>92 px tall plank strip, 288 px period with 28 px ends; rounded top corners, dark bottom edge.</summary>
        static void Header(Img wood, StringBuilder log)
        {
            const int P = 288, B = 28, H = 92, W = P + 2 * B;
            const float R = 17f;
            var tile = wood.Resize(P, P);
            tile.MatchMean(Color.Lerp(UiPalette.Bark, Color.white, 0.06f), 1.15f);
            const int band0 = 99;   // the middle plank of three, clear of the seams
            var img = new Img(W, H);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float d = Shape.TopRoundRect(x + 0.5f, y + 0.5f, W, H, R);
                var c = tile.SampleWrap(x - B + 0.5f, band0 + y + 0.5f);
                float v = Mathf.Lerp(0.84f, 1.06f, y / (float)H);    // light from above
                c = new Color(c.r * v, c.g * v, c.b * v, 1f);
                if (y >= H - 3) c = Shape.Over(c, Color.white, 0.10f);                      // top highlight
                c = Shape.Over(c, Ink, 0.85f * Mathf.Clamp01(3.5f - y));                    // bottom edge line
                c = Shape.Over(c, Ink, 0.85f * Mathf.Clamp01(1.8f - Mathf.Abs(d + 1.5f)));  // rim at the rounded top
                c.a = Shape.Cover(d);
                img[x, y] = c;
            }
            Save(img, "S_Header", new Vector4(B, 0, B, 0));
            log.AppendLine("header: wood plank strip 92 px, 288 px period (Tiled)");
        }

        // ---------- stitched leather buttons (grey, tinted per use) ----------

        static void Button(string name, int W, int H, float R, Img leather, StringBuilder log)
        {
            var tile = leather.Resize(256, 256);
            tile.ToGrey(LeatherGrey, 2.4f);
            const float inset = 9f, dash = 11f, gap = 7f;
            var img = new Img(W, H);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float d = Shape.RoundRect(fx, fy, W, H, R);
                var c = tile.SampleWrap(fx, fy);
                // a soft bevel: lighter along the top, darker along the bottom
                float top = Mathf.Clamp01(1f - (H - fy) / 12f), bottom = Mathf.Clamp01(1f - fy / 14f);
                float k = 1f + 0.10f * top - 0.18f * bottom;
                c = new Color(c.r * k, c.g * k, c.b * k, 1f);
                // stitches along the inset path
                float s = PathPosition(fx, fy, W, H, R);
                bool on = Mathf.Repeat(s, dash + gap) < dash;
                float ring = Mathf.Abs(d + inset);
                if (on)
                {
                    float shadow = Mathf.Clamp01(1.6f - Mathf.Abs(Shape.RoundRect(fx, fy + 1.2f, W, H, R) + inset));
                    c = Shape.Over(c, new Color(0.15f, 0.12f, 0.1f), 0.35f * shadow);
                    c = Shape.Over(c, new Color(1f, 0.98f, 0.94f), 0.9f * Mathf.Clamp01(1.6f - ring));
                }
                c = Shape.Over(c, new Color(0.18f, 0.16f, 0.14f), 0.9f * Mathf.Clamp01(1.5f - Mathf.Abs(d + 1.2f)));   // dark rim
                c.a = Shape.Cover(d);
                img[x, y] = c;
            }
            float b = Mathf.Min(R + 16f, Mathf.Min(W, H) * 0.5f - 1f);
            Save(img, name, new Vector4(b, b, b, b));
            log.AppendLine($"button {name}: {W}x{H}, stitched grey leather");
        }

        /// <summary>A position along the rounded-rectangle outline (for even stitch spacing).</summary>
        static float PathPosition(float x, float y, float w, float h, float r)
        {
            float cx = w * 0.5f, cy = h * 0.5f;
            float hx = cx - r, hy = cy - r;
            float dx = x - cx, dy = y - cy;
            if (Mathf.Abs(dx) <= hx) return x;                // top and bottom runs
            if (Mathf.Abs(dy) <= hy) return y + 1000f;         // side runs
            // corners: arc length around the corner's centre
            float ccx = cx + Mathf.Sign(dx) * hx, ccy = cy + Mathf.Sign(dy) * hy;
            return Mathf.Atan2(y - ccy, x - ccx) * (r - 9f) + 2000f;
        }

        // ---------- flat pieces ----------

        static void Pill(StringBuilder log)
        {
            const int W = 160, H = 72; const float R = 36f;
            var img = new Img(W, H);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float d = Shape.RoundRect(x + 0.5f, y + 0.5f, W, H, R);
                var c = new Color(Ink.r, Ink.g, Ink.b, 0.78f);
                c = Shape.Over(c, UiPalette.Parchment, 0.35f * Mathf.Clamp01(1.2f - Mathf.Abs(d + 1.5f)));
                c.a *= Shape.Cover(d);
                img[x, y] = c;
            }
            Save(img, "S_Pill", new Vector4(36, 36, 36, 36));
            log.AppendLine("pill: dark counter background");
        }

        static void Shadow(StringBuilder log)
        {
            const int S = 128; const float R = 30f, blur = 22f;
            var img = new Img(S, S);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Shape.RoundRect(x + 0.5f - blur, y + 0.5f - blur, S - 2 * blur, S - 2 * blur, R);
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d + blur * 0.3f) / blur));
                img[x, y] = new Color(0f, 0f, 0f, 0.5f * a);
            }
            Save(img, "S_Shadow", new Vector4(60, 60, 60, 60));
        }

        static void Bars(StringBuilder log)
        {
            const int W = 64, H = 28; const float R = 14f;
            var back = new Img(W, H);
            var fill = new Img(W, H);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float d = Shape.RoundRect(x + 0.5f, y + 0.5f, W, H, R);
                float inner = Mathf.Clamp01(1f - (H - y) / 8f);   // shade under the top edge
                var b = new Color(Ink.r, Ink.g, Ink.b, 0.62f + 0.25f * inner);
                // a parchment rim, so the empty track reads on bright grass and on dark wood alike (owner's style check)
                b = Shape.Over(b, UiPalette.Parchment, 0.85f * Mathf.Clamp01(1.6f - Mathf.Abs(d + 1.3f)));
                b.a *= Shape.Cover(d);
                back[x, y] = b;
                float hl = Mathf.Clamp01(1f - (H - 3 - y) / 7f);
                float v = 0.86f + 0.14f * hl;
                fill[x, y] = new Color(v, v, v, Shape.Cover(d + 2f));
            }
            Save(back, "S_BarBack", new Vector4(14, 14, 14, 14));
            Save(fill, "S_BarFill", new Vector4(14, 14, 14, 14));
        }

        /// <summary>White glyphs, tinted in use: a circle, the close cross, a plus, an arrow.</summary>
        static void Glyphs(StringBuilder log)
        {
            Glyph("S_Circle", 64, p => (p - new Vector2(32, 32)).magnitude - 31f);
            Glyph("S_Cross", 96, p => Mathf.Min(Shape.Segment(p, new Vector2(24, 24), new Vector2(72, 72)),
                                                Shape.Segment(p, new Vector2(24, 72), new Vector2(72, 24))) - 8f);
            Glyph("S_Plus", 64, p => Mathf.Min(Shape.Segment(p, new Vector2(32, 12), new Vector2(32, 52)),
                                               Shape.Segment(p, new Vector2(12, 32), new Vector2(52, 32))) - 6.5f);
            Glyph("S_Arrow", 64, p => Mathf.Min(Shape.Segment(p, new Vector2(10, 32), new Vector2(50, 32)),
                                      Mathf.Min(Shape.Segment(p, new Vector2(34, 16), new Vector2(52, 32)),
                                                Shape.Segment(p, new Vector2(34, 48), new Vector2(52, 32)))) - 5f);
            Glyph("S_Check", 64, p => Mathf.Min(Shape.Segment(p, new Vector2(12, 32), new Vector2(26, 18)),
                                                Shape.Segment(p, new Vector2(26, 18), new Vector2(52, 46))) - 6f);
            Glyph("S_Star", 96, p => StarDistance(p, new Vector2(48f, 46f), 44f, 19f) - 1.5f);
            Glyph("S_Divider", 128, p => Mathf.Abs(p.y - 4f) - 1.3f + Mathf.Max(0f, 14f - Mathf.Min(p.x, 128 - p.x)) * 0.12f, 8);
            borders[$"{SpriteDir}/S_Divider.png"] = new Vector4(32, 0, 32, 0);
            log.AppendLine("glyphs: circle, cross, plus, arrow, divider");
        }

        /// <summary>Signed distance to a five-pointed star (point up), negative inside.</summary>
        static float StarDistance(Vector2 p, Vector2 c, float outer, float inner)
        {
            var v = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? outer : inner;
                v[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = 9; i < 10; j = i++)
            {
                d = Mathf.Min(d, Shape.Segment(p, v[j], v[i]));
                if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) inside = !inside;
            }
            return inside ? -d : d;
        }

        static void Glyph(string name, int size, System.Func<Vector2, float> sdf, int height = 0)
        {
            int h = height > 0 ? height : size;
            var img = new Img(size, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < size; x++)
                img[x, y] = new Color(1f, 1f, 1f, Shape.Cover(sdf(new Vector2(x + 0.5f, y + 0.5f))));
            Save(img, name, Vector4.zero);
        }

        // ---------- the hunt screen's own pieces ----------

        /// <summary>
        /// What only the hunt needs: the move stick's base, rings (the noise around the stick, the ping around a control),
        /// a smooth disc for cooldowns, the compass needle, the guide's diamond, the pause bars, a star with an ink edge, the
        /// portrait's frame, the red edge of a knock-down and a quarter of the scope picture.
        /// </summary>
        static void HuntPieces(StringBuilder log)
        {
            Glyph("S_Disc", 256, p => (p - new Vector2(128, 128)).magnitude - 126.5f);
            Ring("S_Ring", 320, 150f, 13f);                 // thick: filled round the stick
            Ring("S_RingThin", 256, 122f, 5f);              // the ping
            Glyph("S_Pause", 64, p => Mathf.Min(Shape.Segment(p, new Vector2(22, 15), new Vector2(22, 49)),
                                                Shape.Segment(p, new Vector2(42, 15), new Vector2(42, 49))) - 6.2f);
            StickBase();
            // framed glyphs: a white body and an ink edge, so a tint colours the body and the edge stays dark
            Framed("S_Needle", 128, p => Polygon(p, new Vector2(64, 118), new Vector2(104, 18), new Vector2(64, 40), new Vector2(24, 18)) - 4f, 6f);
            Framed("S_Diamond", 96, p => Polygon(p, new Vector2(48, 84), new Vector2(84, 48), new Vector2(48, 12), new Vector2(12, 48)) - 6f, 6f);
            Framed("S_StarInk", 192, p => StarDistance(p, new Vector2(96f, 91f), 84f, 38f) - 4f, 8f);
            PortraitFrame();
            Vignette();
            ScopeQuarter();
            log.AppendLine("hunt pieces: stick, rings, disc, needle, diamond, star, frame, vignette, scope");
        }

        static void Ring(string name, int size, float radius, float width)
        {
            var c = new Vector2(size * 0.5f, size * 0.5f);
            Glyph(name, size, p => Mathf.Abs((p - c).magnitude - radius) - width * 0.5f);
        }

        /// <summary>A shape with a white body and an ink border of its own inside its edge.</summary>
        static void Framed(string name, int size, System.Func<Vector2, float> sdf, float border)
        {
            var img = new Img(size, size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = sdf(new Vector2(x + 0.5f, y + 0.5f));
                float body = Shape.Cover(d + border);
                float v = Mathf.Lerp(0.9f, 1f, y / (float)size);   // light from above
                var c = Color.Lerp(Ink, new Color(v, v, v, 1f), body);
                c.a = Shape.Cover(d);
                img[x, y] = c;
            }
            Save(img, name, Vector4.zero);
        }

        /// <summary>Signed distance to a closed polygon, negative inside.</summary>
        static float Polygon(Vector2 p, params Vector2[] v)
        {
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                d = Mathf.Min(d, Shape.Segment(p, v[j], v[i]));
                if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) inside = !inside;
            }
            return inside ? -d : d;
        }

        /// <summary>Under the move stick: see-through ink with a parchment rim and a chevron for each way to walk.</summary>
        static void StickBase()
        {
            const int S = 288;
            var mid = new Vector2(S * 0.5f, S * 0.5f);
            var img = new Img(S, S);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) - mid;
                float r = p.magnitude, d = r - 141f;
                var c = new Color(Ink.r, Ink.g, Ink.b, Mathf.Lerp(0.20f, 0.46f, Mathf.Clamp01(r / 141f)));
                c = Shape.Over(c, UiPalette.Parchment, 0.75f * Mathf.Clamp01(2.2f - Mathf.Abs(d + 3.5f)));
                // the four chevrons, folded onto one
                var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
                if (q.x > q.y) q = new Vector2(q.y, q.x);
                float chevron = Shape.Segment(q, new Vector2(0f, 122f), new Vector2(15f, 109f)) - 3.4f;
                float on = Shape.Cover(chevron);
                if (on > 0f) { float a = c.a; c = Color.Lerp(c, UiPalette.Parchment, 0.8f * on); c.a = Mathf.Lerp(a, 0.85f, on); }
                c.a *= Shape.Cover(d);
                img[x, y] = c;
            }
            Save(img, "S_StickBase", Vector4.zero);
        }

        /// <summary>A leather and brass frame with an empty middle, laid over a square portrait (its corners hide under it).</summary>
        static void PortraitFrame()
        {
            const int S = 96; const float R = 20f, W = 10f;
            var brass = UiPalette.Hex(0xC08A3E);
            var img = new Img(S, S);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Shape.RoundRect(x + 0.5f, y + 0.5f, S, S, R);
                float inner = Shape.RoundRect(x + 0.5f - W, y + 0.5f - W, S - 2 * W, S - 2 * W, R - 5f);
                float light = Mathf.Lerp(0.72f, 1.12f, y / (float)S);
                var c = new Color(brass.r * light, brass.g * light, brass.b * light, 1f);
                c = Shape.Over(c, Ink, 0.95f * Mathf.Clamp01(2.6f - Mathf.Abs(d + 1.6f)));       // the outer ink line
                c = Shape.Over(c, Ink, 0.85f * Mathf.Clamp01(1.8f - Mathf.Abs(inner - 1.0f)));   // and the inner one
                c.a = Shape.Cover(d) * Shape.Cover(-inner);
                img[x, y] = c;
            }
            Save(img, "S_Frame", new Vector4(30, 30, 30, 30));
        }

        /// <summary>Clear in the middle, solid toward the edges of the screen (stretched over it, tinted in use).</summary>
        static void Vignette()
        {
            const int S = 128;
            var img = new Img(S, S);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 3f) + Mathf.Pow(Mathf.Abs(v), 3f), 1f / 3f);
                img[x, y] = new Color(1f, 1f, 1f, 0.12f + 0.88f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.05f, r)));
            }
            Save(img, "S_Vignette", Vector4.zero);
        }

        /// <summary>The scope's dark surround, a quarter of it (the lower left corner is the middle of the view): four of them,
        /// turned, give the round view the sharpness of a picture twice the size. The cross hairs are drawn by the screen.</summary>
        static void ScopeQuarter()
        {
            const int S = 512;
            var img = new Img(S, S);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float r = new Vector2(x + 0.5f, y + 0.5f).magnitude / S;     // 1 at the edge of the screen's height
                float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.952f, 0.962f, r));
                float shade = 0.55f * Mathf.Pow(Mathf.Clamp01(Mathf.InverseLerp(0.72f, 0.955f, r)), 2.2f);
                float glint = 0.35f * Mathf.Clamp01(1f - Mathf.Abs(r - 0.968f) / 0.004f);   // the tube's thin lit rim
                float a = Mathf.Max(outside, shade);
                img[x, y] = new Color(glint, glint * 0.95f, glint * 0.85f, a);
            }
            Save(img, "S_ScopeQuarter", Vector4.zero);
        }

        // ---------- icons ----------

        static int IconsCutOut(StringBuilder log)
        {
            int n = 0;
            foreach (var name in Icons)   // rendered icons are finished pictures already
            {
                var raw = $"{RawDir}/Icons/I_{name}_raw.png";
                if (!File.Exists(raw)) { log.AppendLine($"icon {name}: not generated yet"); continue; }
                var cut = Keying.CutOutWhite(Img.Load(raw), largeIcons.TryGetValue(name, out int large) ? large : 256, 6, holes: !solidIcons.Contains(name));
                cut.SavePng($"{IconDir}/I_{name}.png");
                n++;
            }
            return n;
        }
    }
}
