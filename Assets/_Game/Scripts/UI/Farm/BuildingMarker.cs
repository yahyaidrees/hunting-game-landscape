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
    public sealed class BuildingMarker : FarmTag
    {
        [SerializeField] Button button;
        [SerializeField] TMP_Text level;
        [SerializeField] TMP_Text label;
        [SerializeField] GameObject progress;
        [SerializeField] RectTransform progressFill;
        [SerializeField] GameObject upgradeReady;

        FarmBuilding building;

        public FarmBuilding Building => building;
        public event System.Action<FarmBuilding> Tapped;

        public void Bind(FarmBuilding b)
        {
            building = b;
            button.onClick.AddListener(() => Tapped?.Invoke(building));
        }

        public override bool Point(out Vector3 world)
        {
            world = building ? building.MarkerPoint : default;
            return building;
        }

        public override void Refresh()
        {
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
