using UnityEngine;

namespace Game.UI.Farm
{
    /// <summary>
    /// Where a tag over the farm stands: above its building, but inside the screen, under the top bar (a building near
    /// the top keeps its tag in view) and beside the farm's buttons on the left rather than behind them.
    /// </summary>
    public static class TagPlace
    {
        /// <summary>The top bar's height and a margin (canvas units).</summary>
        const float TopClearance = 170f;
        const float Edge = 16f, Bottom = 24f, Beside = 12f;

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

        /// <summary>The clear place nearest to a point of the area, for a tag whose pivot is the middle of its lower edge.</summary>
        public static Vector2 Clear(Vector2 size, RectTransform area, Vector2 at, RectTransform[] leftButtons)
        {
            var r = area.rect;
            float halfW = size.x * 0.5f;
            at.x = Mathf.Clamp(at.x, r.xMin + halfW + Edge, r.xMax - halfW - Edge);
            at.y = Mathf.Clamp(at.y, r.yMin + Bottom, r.yMax - TopClearance - size.y);
            foreach (var b in leftButtons)
            {
                if (!b || !b.gameObject.activeInHierarchy) continue;
                b.GetWorldCorners(corners);
                Vector2 min = area.InverseTransformPoint(corners[0]), max = area.InverseTransformPoint(corners[2]);
                if (at.y < max.y && at.y + size.y > min.y) at.x = Mathf.Max(at.x, max.x + Beside + halfW);
            }
            return at;
        }
    }
}
