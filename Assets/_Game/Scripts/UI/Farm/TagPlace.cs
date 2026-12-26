using System.Collections.Generic;
using UnityEngine;

namespace Game.UI.Farm
{
    /// <summary>
    /// Where a tag over the farm stands: above its building, but inside the screen, under the top bar (a building near
    /// the top keeps its tag in view) and beside the farm's buttons and cards at the two edges rather than behind them.
    /// </summary>
    public static class TagPlace
    {
        /// <summary>What a tag has outside its own rectangle: the bar of a running timer under it, and the amber dot at its
        /// upper right corner (canvas units).</summary>
        public const float BarHangs = 30f, DotSticksOut = 16f;
        /// <summary>The top bar with the materials under it, and a margin.</summary>
        const float TopBar = 170f;
        const float Edge = 16f, Bottom = 24f, Beside = 12f;
        /// <summary>So far over or under a button a tag begins to step aside, so that it does not hop when the farm is dragged.</summary>
        const float Approach = 60f;

        static readonly Vector3[] corners = new Vector3[4];

        /// <summary>Whether the view shows what a tag belongs to, and where that is in the tags' layer. Without this the tags of
        /// all that lies beyond the top edge would stand along it.</summary>
        /// <param name="area">The tags' layer, as large as the screen.</param>
        /// <param name="view">The canvas's own camera, or null when it lies over the screen.</param>
        /// <param name="width">The tag's: half of it may still hang in from the side.</param>
        /// <param name="always">Also when it lies outside the view, but not behind the camera.</param>
        public static bool InView(RectTransform area, Camera view, Vector3 screenPoint, float width, bool always, out Vector2 at)
        {
            at = default;
            if (screenPoint.z <= 0f) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, view, out at);
            var r = area.rect;
            return always || (at.y <= r.yMax && at.y >= r.yMin && at.x >= r.xMin - width * 0.5f && at.x <= r.xMax + width * 0.5f);
        }

        /// <summary>All that stands at the left and at the right edge of what lies over the farm, also what comes and goes: a tag
        /// has to go beside it. (What is in the middle, the ranger's strip and the messages, only passes.)</summary>
        public static void AtEdges(RectTransform screen, List<RectTransform> left, List<RectTransform> right)
        {
            left.Clear();
            right.Clear();
            foreach (RectTransform r in screen)
                if (r.anchorMax.x <= 0f) left.Add(r);
                else if (r.anchorMin.x >= 1f) right.Add(r);
        }

        /// <summary>Where those of the buttons that are there now stand in the tags' layer.</summary>
        public static void Boxes(List<RectTransform> buttons, RectTransform area, List<Rect> boxes)
        {
            boxes.Clear();
            foreach (var b in buttons)
            {
                if (!b || !b.gameObject.activeInHierarchy) continue;
                b.GetWorldCorners(corners);
                Vector2 min = area.InverseTransformPoint(corners[0]), max = area.InverseTransformPoint(corners[2]);
                boxes.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
            }
        }

        /// <summary>The clear place nearest to a point of the area, for a tag whose pivot is the middle of its lower edge.</summary>
        /// <param name="left">What stands at the left edge: a tag at its height goes to the right of it.</param>
        /// <param name="right">What stands at the right edge: a tag at its height goes to the left of it.</param>
        public static Vector2 Clear(Vector2 size, Rect area, Vector2 at, List<Rect> left, List<Rect> right)
        {
            float half = size.x * 0.5f;
            at.x = Mathf.Clamp(at.x, area.xMin + half + Edge, area.xMax - half - Edge);
            at.y = Mathf.Clamp(at.y, area.yMin + Bottom, area.yMax - TopBar - DotSticksOut - size.y);
            float x = at.x;
            foreach (var b in left) x = Mathf.Max(x, Mathf.Lerp(at.x, b.xMax + Beside + half, Near(b, at.y, size.y)));
            at.x = x;   // (the narrowest screen, 4:3, has room for a tag between the two sides)
            foreach (var b in right) x = Mathf.Min(x, Mathf.Lerp(at.x, b.xMin - Beside - DotSticksOut - half, Near(b, at.y, size.y)));
            at.x = x;
            return at;
        }

        // 1 while a tag is at a button's height, less over and under it, 0 from Approach on
        static float Near(Rect button, float low, float height)
            => 1f - Mathf.Clamp01(Mathf.Max(button.yMin - (low + height + DotSticksOut), low - BarHangs - button.yMax) / Approach);
    }
}
