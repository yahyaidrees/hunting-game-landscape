using Game.Farm;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The tag floating over a building: its level and name, or the running upgrade's time and progress, and an
    /// amber arrow when an upgrade can start now. Tapping it opens the building, like tapping the building.
    /// </summary>
    public sealed class BuildingMarker : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] TMP_Text level;
        [SerializeField] TMP_Text label;
        [SerializeField] GameObject progress;
        [SerializeField] RectTransform progressFill;
        [SerializeField] GameObject upgradeReady;

        /// <summary>The top bar's height and a margin (canvas units).</summary>
        const float TopClearance = 170f;

        FarmBuilding building;
        Camera cam;
        RectTransform rect, parent;
        float nextText;

        public FarmBuilding Building => building;
        public event System.Action<FarmBuilding> Tapped;

        public void Bind(FarmBuilding b, Camera camera)
        {
            building = b; cam = camera;
            rect = (RectTransform)transform;
            parent = (RectTransform)rect.parent;
            button.onClick.AddListener(() => Tapped?.Invoke(building));
            nextText = 0f;
        }

        void LateUpdate()
        {
            if (!building || !cam) return;
            Vector3 sp = cam.WorldToScreenPoint(building.MarkerPoint);
            bool visible = sp.z > 0f;
            if (visible)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, sp, null, out var local);
                // kept clear of the top bar and the screen edges (a building near the top keeps its tag in view)
                var area = parent.rect;
                float halfW = rect.rect.width * 0.5f;
                local.x = Mathf.Clamp(local.x, area.xMin + halfW + 16f, area.xMax - halfW - 16f);
                local.y = Mathf.Clamp(local.y, area.yMin + 24f, area.yMax - TopClearance - rect.rect.height);
                rect.anchoredPosition = local;
            }
            rect.localScale = visible ? Vector3.one : Vector3.zero;
            if (Time.unscaledTime >= nextText) Refresh();
        }

        void Refresh()
        {
            nextText = Time.unscaledTime + 0.25f;
            var def = building.Definition;
            var state = Game.Farm.Farm.State(def);
            if (state == null) return;
            level.text = state.level.ToString();
            if (state.Upgrading)
            {
                label.text = UiStrings.Duration(Game.Farm.Farm.SecondsLeft(def));
                progressFill.anchorMax = new Vector2(Mathf.Max(0.06f, Game.Farm.Farm.Progress(def)), 1f);
            }
            else label.text = def.title;
            progress.SetActive(state.Upgrading);
            bool ready = Game.Farm.Farm.Block(def) == UpgradeBlock.None && Game.Farm.Farm.CanAfford(Game.Farm.Farm.Cost(def));
            if (upgradeReady.activeSelf != ready) upgradeReady.SetActive(ready);
        }
    }
}
