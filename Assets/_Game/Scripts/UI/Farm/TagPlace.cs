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

        /// <param name="tag">Its pivot is the middle of its lower edge.</param>
        /// <param name="area">The tags' layer, as large as the screen.</param>
        public static void Put(RectTransform tag, RectTransform area, Vector3 screenPoint, RectTransform[] leftButtons)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, null, out var at);
            tag.anchoredPosition = Clear(tag.rect.size, area, at, leftButtons);
        }

        /// <summary>The clear place nearest to a point of the area.</summary>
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
