using System;
using Game.Save;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The story hunts in the order they are played, each with the region scene that lays it out. The Boot scene
    /// reads it to choose the first scene, the farm to offer the next hunt (and from M3, the hunt board).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Hunt/Hunt Catalog", fileName = "HuntCatalog")]
    public sealed class HuntCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public HuntDefinition hunt;
            [Tooltip("The scene's name (in the build).")]
            public string scene;
        }

        public Entry[] story = Array.Empty<Entry>();

        [Tooltip("The farm's place on the hunt board's map (0..1 from its bottom left); the farm builder writes it.")]
        public Vector2 farmPin = new Vector2(0.5f, 0.5f);

        [Header("The region's painted map (the farm builder draws it for the hunt board and writes these)")]
        public Texture2D map;
        [Tooltip("The ground's corner at the map's bottom left (x, z), and how many metres the map covers.")]
        public Vector2 mapMin;
        public float mapSize;

        /// <summary>The first hunt (the tutorial).</summary>
        public Entry First => story.Length > 0 ? story[0] : default;

        /// <summary>The first story hunt not yet finished with a kill; when all are done, the last one again.</summary>
        public Entry Next(SaveData save)
        {
            foreach (var e in story)
                if (e.hunt && !save.IsHuntDone(e.hunt.huntId)) return e;
            return story.Length > 0 ? story[story.Length - 1] : default;
        }

        /// <summary>Every story hunt is finished.</summary>
        public bool AllDone(SaveData save)
        {
            foreach (var e in story)
                if (e.hunt && !save.IsHuntDone(e.hunt.huntId)) return false;
            return true;
        }

        /// <summary>The tutorial is finished: from now on the game opens on the farm.</summary>
        public bool TutorialDone(SaveData save) => !First.hunt || save.IsHuntDone(First.hunt.huntId);

        /// <summary>For testing (the editor's Game/Save menu, the board in test builds): marks every story hunt before
        /// <paramref name="index"/> as won, so that one opens on the board. Nothing is paid and no stars are given; hunts
        /// after it are left as they are. Returns how many hunts were newly marked.</summary>
        public int OpenUpTo(SaveData save, int index)
        {
            int marked = 0;
            for (int i = 0; i < index && i < story.Length; i++)
                if (story[i].hunt && save.MarkHuntDone(story[i].hunt.huntId)) marked++;
            return marked;
        }
    }
}
