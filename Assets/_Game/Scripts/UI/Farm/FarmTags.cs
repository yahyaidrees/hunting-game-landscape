using System.Collections.Generic;
using UnityEngine;

namespace Game.UI.Farm
{
    /// <summary>A tag floating over something on the farm (a building, the workshop, the woodpile). <see cref="FarmTags"/> stands it at its place.</summary>
    public abstract class FarmTag : MonoBehaviour
    {
        /// <summary>Stays at the screen's edge when what it belongs to is out of view (the ranger's arrow points at it).</summary>
        public bool Pinned { get; set; }

        /// <summary>The point it floats over; false when there is nothing to show now.</summary>
        public abstract bool Point(out Vector3 world);

        /// <summary>Brings its words up to date, a few times a second while it can be seen.</summary>
        public abstract void Refresh();

        // FarmTags' notes
        internal Vector2 place, aside;
        internal bool seen;
        internal float nextText;
    }

    /// <summary>
    /// Stands the farm's tags, each frame: over what they belong to, inside the screen and beside its buttons
    /// (<see cref="TagPlace"/>), and none on another. Of two that would, the one that belongs further up keeps its place and the other slides under it. What the
    /// view does not show has no tag.
    /// </summary>
    [DefaultExecutionOrder(20)]   // after the camera has moved, before the ranger's arrow at one of them (FarmGuide)
    public sealed class FarmTags : MonoBehaviour
    {
        /// <summary>So much room is between two tags (canvas units).</summary>
        const float Between = 8f;
        const float RefreshSeconds = 0.25f, SlidePerSecond = 12f;

        readonly List<FarmTag> tags = new List<FarmTag>(), standing = new List<FarmTag>();
        readonly List<RectTransform> left = new List<RectTransform>(), right = new List<RectTransform>();
        readonly List<Rect> boxes = new List<Rect>(), leftBoxes = new List<Rect>(), rightBoxes = new List<Rect>();
        Camera cam;
        RectTransform area;

        /// <param name="screen">What lies over the farm: the tags keep clear of the buttons and cards at its two edges.</param>
        public void Bind(Camera camera, RectTransform screen)
        {
            cam = camera;
            TagPlace.AtEdges(screen, left, right);
            area = (RectTransform)transform;
        }

        public void Add(FarmTag tag) => tags.Add(tag);

        void LateUpdate()
        {
            if (cam) Stand(null, Time.unscaledDeltaTime);
        }

        /// <param name="view">The canvas's own camera, or null when it lies over the screen.</param>
        void Stand(Camera view, float seconds)
        {
            standing.Clear();
            foreach (var t in tags)
            {
                bool was = t.seen;
                t.seen = t.Point(out var world) && TagPlace.InView(area, view, cam.WorldToScreenPoint(world), ((RectTransform)t.transform).rect.width, t.Pinned, out t.place);
                t.transform.localScale = t.seen ? Vector3.one : Vector3.zero;
                if (!t.seen) continue;
                if (!was) t.aside = new Vector2(float.NaN, 0f);   // it comes up where it belongs, without sliding there
                // the highest first
                int i = standing.Count;
                standing.Add(t);
                for (; i > 0 && standing[i - 1].place.y < t.place.y; i--) standing[i] = standing[i - 1];
                standing[i] = t;
            }
            boxes.Clear();
            TagPlace.Boxes(left, area, leftBoxes);
            TagPlace.Boxes(right, area, rightBoxes);
            foreach (var t in standing)
            {
                var r = (RectTransform)t.transform;
                Vector2 size = r.rect.size, at = TagPlace.Clear(size, area.rect, t.place, leftBoxes, rightBoxes), free = at;
                for (int guard = 0; guard < 8 && Hit(free, size, out var other); guard++)
                    free = TagPlace.Clear(size, area.rect, new Vector2(free.x, other.yMin - Between - size.y), leftBoxes, rightBoxes);
                boxes.Add(Box(free, size));
                // the camera's movement is followed at once, only the step aside takes its time
                t.aside = float.IsNaN(t.aside.x) ? free - at : Vector2.Lerp(t.aside, free - at, 1f - Mathf.Exp(-SlidePerSecond * seconds));
                r.anchoredPosition = at + t.aside;
                if (Time.unscaledTime < t.nextText) continue;
                t.nextText = Time.unscaledTime + RefreshSeconds;
                t.Refresh();
            }
        }

        bool Hit(Vector2 at, Vector2 size, out Rect other)
        {
            var box = Box(at, size);
            foreach (var b in boxes) if (b.Overlaps(box)) { other = b; return true; }
            other = default;
            return false;
        }

        // a tag's pivot is the middle of its lower edge
        static Rect Box(Vector2 at, Vector2 size) => new Rect(at.x - size.x * 0.5f, at.y - TagPlace.BarHangs, size.x, size.y + TagPlace.BarHangs);
    }
}
