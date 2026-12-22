using Game.Hunt;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The story order, and opening a later hunt for testing (the editor menu and the board in test builds).</summary>
    public sealed class HuntCatalogTests
    {
        HuntCatalog catalog;

        [SetUp]
        public void SetUp()
        {
            catalog = ScriptableObject.CreateInstance<HuntCatalog>();
            catalog.story = new HuntCatalog.Entry[5];
            for (int i = 0; i < catalog.story.Length; i++)
            {
                var h = ScriptableObject.CreateInstance<HuntDefinition>();
                h.huntId = "R01_H0" + (i + 1);
                catalog.story[i] = new HuntCatalog.Entry { hunt = h, scene = "R01_Meadow_Graybox" };
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var e in catalog.story) Object.DestroyImmediate(e.hunt);
            Object.DestroyImmediate(catalog);
        }

        [Test]
        public void OpenUpToMarksOnlyTheHuntsBefore()
        {
            var save = new SaveData();
            Assert.AreEqual(3, catalog.OpenUpTo(save, 3));
            Assert.IsTrue(save.IsHuntDone("R01_H01") && save.IsHuntDone("R01_H02") && save.IsHuntDone("R01_H03"));
            Assert.IsFalse(save.IsHuntDone("R01_H04"), "the chosen hunt itself stays to be played");
            Assert.AreEqual("R01_H04", catalog.Next(save).hunt.huntId);
            Assert.IsTrue(catalog.TutorialDone(save), "the game then opens on the farm");
            Assert.AreEqual(0, save.TotalStars, "no stars are given");
        }

        [Test]
        public void OpenUpToKeepsHuntsAlreadyWon()
        {
            var save = new SaveData();
            save.MarkHuntDone("R01_H02");
            save.MarkHuntDone("R01_H05");
            Assert.AreEqual(2, catalog.OpenUpTo(save, 3), "only H01 and H03 are new");
            Assert.IsTrue(save.IsHuntDone("R01_H05"), "a later win is not taken away");
            Assert.AreEqual(0, catalog.OpenUpTo(save, 0), "the first hunt needs nothing");
            Assert.AreEqual(1, catalog.OpenUpTo(save, 99), "past the end: all of them");
        }
    }
}
