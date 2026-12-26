using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Editor.UiKit
{
    /// <summary>
    /// Small CPU image operations for turning generated art into UI sprites: load, resample, colour-match,
    /// rounded shapes with soft edges, white-background removal. Images are float RGBA, row 0 at the bottom
    /// (Unity's order).
    /// </summary>
    public sealed class Img
    {
        public readonly int w, h;
        public readonly Color[] px;

        public Img(int w, int h) { this.w = w; this.h = h; px = new Color[w * h]; }
        public Img(int w, int h, Color fill) : this(w, h) { for (int i = 0; i < px.Length; i++) px[i] = fill; }

        public Color this[int x, int y] { get => px[y * w + x]; set => px[y * w + x] = value; }

        public static Img Load(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path))) throw new IOException("not an image: " + path);
            var img = new Img(tex.width, tex.height);
            var src = tex.GetPixels();
            Array.Copy(src, img.px, src.Length);
            UnityEngine.Object.DestroyImmediate(tex);
            return img;
        }

        public void SavePng(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Bilinear sample with wrap-around (u, v in pixels of this image).</summary>
        public Color SampleWrap(float u, float v)
        {
            u -= 0.5f; v -= 0.5f;
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            float fx = u - x0, fy = v - y0;
            Color P(int x, int y) => this[((x % w) + w) % w, ((y % h) + h) % h];
            return Color.Lerp(Color.Lerp(P(x0, y0), P(x0 + 1, y0), fx), Color.Lerp(P(x0, y0 + 1), P(x0 + 1, y0 + 1), fx), fy);
        }

        /// <summary>Area-averaged downscale (premultiplied, so transparent edges do not darken).</summary>
        public Img Resize(int nw, int nh)
        {
            var o = new Img(nw, nh);
            float sx = (float)w / nw, sy = (float)h / nh;
            for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
            {
                int x0 = Mathf.FloorToInt(x * sx), x1 = Mathf.Max(x0 + 1, Mathf.FloorToInt((x + 1) * sx));
                int y0 = Mathf.FloorToInt(y * sy), y1 = Mathf.Max(y0 + 1, Mathf.FloorToInt((y + 1) * sy));
                float r = 0, g = 0, b = 0, a = 0; int n = 0;
                for (int yy = y0; yy < y1 && yy < h; yy++)
                for (int xx = x0; xx < x1 && xx < w; xx++)
                {
                    var c = this[xx, yy];
                    r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a; n++;
                }
                o[x, y] = a > 1e-5f ? new Color(r / a, g / a, b / a, a / Mathf.Max(1, n)) : new Color(0, 0, 0, 0);
            }
            return o;
        }

        public Color Mean()
        {
            double r = 0, g = 0, b = 0;
            foreach (var c in px) { r += c.r; g += c.g; b += c.b; }
            return new Color((float)(r / px.Length), (float)(g / px.Length), (float)(b / px.Length), 1f);
        }

        /// <summary>Moves the mean colour to <paramref name="target"/> and scales the variation around it.</summary>
        public void MatchMean(Color target, float contrast = 1f)
        {
            var m = Mean();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                px[i] = new Color(Mathf.Clamp01(target.r + (c.r - m.r) * contrast), Mathf.Clamp01(target.g + (c.g - m.g) * contrast),
                                  Mathf.Clamp01(target.b + (c.b - m.b) * contrast), c.a);
            }
        }

        /// <summary>Greyscale around <paramref name="mean"/>, for sprites tinted by Image.color.</summary>
        public void ToGrey(float mean, float contrast)
        {
            float m = 0;
            foreach (var c in px) m += c.grayscale;
            m /= px.Length;
            for (int i = 0; i < px.Length; i++)
            {
                float v = Mathf.Clamp01(mean + (px[i].grayscale - m) * contrast);
                px[i] = new Color(v, v, v, px[i].a);
            }
        }
    }

    public static class Shape
    {
        /// <summary>Signed distance to a rounded rectangle (negative inside), in pixels, for pixel centre (x, y).</summary>
        public static float RoundRect(float x, float y, float w, float h, float r)
        {
            float px = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
            float py = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
            float outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(px, py), 0f) - r;
        }

        /// <summary>Rounded rectangle with only the top corners rounded (the bottom ones lie below the image).</summary>
        public static float TopRoundRect(float x, float y, float w, float h, float r) => RoundRect(x, y + r, w, h + r, r);

        /// <summary>Coverage 0..1 from a signed distance (one pixel of anti-aliasing).</summary>
        public static float Cover(float d) => Mathf.Clamp01(0.5f - d);

        /// <summary>Over-composites <paramref name="top"/> with <paramref name="alpha"/> onto <paramref name="c"/>.</summary>
        public static Color Over(Color c, Color top, float alpha)
        {
            alpha *= top.a;
            float a = alpha + c.a * (1f - alpha);
            if (a < 1e-5f) return new Color(0, 0, 0, 0);
            return new Color((top.r * alpha + c.r * c.a * (1f - alpha)) / a, (top.g * alpha + c.g * c.a * (1f - alpha)) / a,
                             (top.b * alpha + c.b * c.a * (1f - alpha)) / a, a);
        }

        /// <summary>Distance from point p to segment ab.</summary>
        public static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }
    }

    public static class Keying
    {
        /// <summary>
        /// Removes a plain white background: pixels close to white that connect to the image border become
        /// transparent; the soft ring next to the object fades out. Then trims to the object, pads it into a
        /// square of <paramref name="size"/> with <paramref name="margin"/> pixels free on each side.
        /// </summary>
        /// <param name="holes">Larger white parts inside the object are holes too (the middle of a gear); off for a picture
        /// whose inner white belongs to it (a flash, an eye, a shine).</param>
        public static Img CutOutWhite(Img src, int size, int margin, float hard = 0.05f, float soft = 0.16f, bool holes = true)
        {
            int w = src.w, h = src.h;
            var bg = new bool[w * h];
            var dist = new float[w * h];
            for (int i = 0; i < src.px.Length; i++)
            {
                var c = src.px[i];
                dist[i] = 1f - Mathf.Min(c.r, Mathf.Min(c.g, c.b));   // 0 = white
            }
            var q = new Queue<int>();
            void Seed(int x, int y) { int i = y * w + x; if (!bg[i] && dist[i] < soft) { bg[i] = true; q.Enqueue(i); } }
            for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
            for (int y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w;
                if (x > 0) Seed(x - 1, y);
                if (x < w - 1) Seed(x + 1, y);
                if (y > 0) Seed(x, y - 1);
                if (y < h - 1) Seed(x, y + 1);
            }

            // enclosed holes of plain white (the middle of a gear): large near-white regions the border fill missed
            var seen = new bool[w * h];
            var region = new List<int>();
            for (int start = 0; holes && start < w * h; start++)
            {
                if (seen[start] || bg[start] || dist[start] >= hard) continue;
                region.Clear();
                var rq = new Queue<int>();
                rq.Enqueue(start); seen[start] = true;
                while (rq.Count > 0)
                {
                    int i = rq.Dequeue(); region.Add(i);
                    int x = i % w, y = i / w;
                    void Try(int j) { if (!seen[j] && !bg[j] && dist[j] < soft) { seen[j] = true; rq.Enqueue(j); } }
                    if (x > 0) Try(i - 1);
                    if (x < w - 1) Try(i + 1);
                    if (y > 0) Try(i - w);
                    if (y < h - 1) Try(i + w);
                }
                if (region.Count > w * h / 400) foreach (int i in region) bg[i] = true;
            }

            var cut = new Img(w, h);
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var c = src.px[i];
                float a = 1f;
                if (bg[i]) a = Mathf.Clamp01((dist[i] - hard) / (soft - hard));
                if (a <= 0f) { cut.px[i] = new Color(0, 0, 0, 0); continue; }
                if (a < 1f)
                {
                    // the fringe was blended with white: take the white back out
                    c = new Color(Mathf.Clamp01((c.r - (1f - a)) / a), Mathf.Clamp01((c.g - (1f - a)) / a), Mathf.Clamp01((c.b - (1f - a)) / a));
                }
                cut.px[i] = new Color(c.r, c.g, c.b, a);
                if (a > 0.5f) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
            }
            if (maxX < 0) return new Img(size, size);

            // square crop around the object, then scale into the padded square
            int bw = maxX - minX + 1, bh = maxY - minY + 1, side = Mathf.Max(bw, bh);
            int cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
            var square = new Img(side, side);
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int sx = cx - side / 2 + x, sy = cy - side / 2 + y;
                square[x, y] = sx >= 0 && sy >= 0 && sx < w && sy < h ? cut[sx, sy] : new Color(0, 0, 0, 0);
            }
            int inner = size - 2 * margin;
            var scaled = square.Resize(inner, inner);
            var o = new Img(size, size);
            for (int y = 0; y < inner; y++)
            for (int x = 0; x < inner; x++) o[x + margin, y + margin] = scaled[x, y];
            return o;
        }
    }
}
