using Game.Core.Consent;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>The name on a settings row and the small line under it, in the player's language.</summary>
    public sealed class SettingLabel : MonoBehaviour
    {
        [SerializeField] SettingKey key;
        [SerializeField] TMP_Text title;
        [Tooltip("May be empty: some names say it all.")]
        [SerializeField] TMP_Text note;

        void OnEnable() { Privacy.Changed += Refresh; Refresh(); }
        void OnDisable() => Privacy.Changed -= Refresh;

        void Refresh()
        {
            title.text = UiStrings.SettingName(key);
            if (note) note.text = UiStrings.SettingNote(key);   // the ones on the Privacy page say what the switch stands for now
        }
    }
}
