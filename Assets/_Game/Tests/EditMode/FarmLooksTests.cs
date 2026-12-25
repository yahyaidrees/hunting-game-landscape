using System.Linq;
using Game.Editor;
using Game.Farm;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>What the farm's buildings show as they are upgraded: every level brings something to see, and the panel
    /// promises nothing that is not there.</summary>
    public sealed class FarmLooksTests
    {
        const string Catalog = "Assets/_Game/Data/Farm/FarmCatalog.asset";

        [Test]
        public void APartComesWithItsLevelAndMayGoAgain()
        {
            var stays = new FarmBuilding.Look { from = 3 };
            Assert.That(new[] { 1, 2, 3, 6 }.Select(stays.ShownAt), Is.EqualTo(new[] { false, false, true, true }));
            var goes = new FarmBuilding.Look { from = 1, to = 1 };
            Assert.That(new[] { 1, 2, 6 }.Select(goes.ShownAt), Is.EqualTo(new[] { true, false, false }));
        }

        [Test]
        public void EveryLevelBringsSomethingToSee()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<FarmCatalog>(Catalog);
            Assert.That(catalog.buildings, Is.Not.Empty);
            foreach (var b in catalog.buildings)
                for (int level = 2; level <= b.MaxLevel; level++)
                    Assert.That(!string.IsNullOrEmpty(b.Level(level).brings) || b.Level(level).animals > b.Level(level - 1).animals, Is.True,
                                $"{b.title}: level {level} brings neither a part nor an animal");
        }

        [Test]
        public void WhatThePanelPromisesStandsInTheFarm()
        {
            var scene = EditorSceneManager.OpenPreviewScene(GameScenes.Farm);
            try
            {
                var buildings = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FarmBuilding>(true)).ToArray();
                Assert.That(buildings.Length, Is.EqualTo(AssetDatabase.LoadAssetAtPath<FarmCatalog>(Catalog).buildings.Count));
                foreach (var b in buildings)
                {
                    foreach (var look in b.Looks)
                    {
                        Assert.That(look.part, Is.Not.Null, $"{b.name}: a part of level {look.from} is missing");
                        Assert.That(look.part.activeSelf, Is.EqualTo(look.ShownAt(1)), $"{b.name}: {look.part.name} before its level");
                        Assert.That(look.part.GetComponentsInChildren<Renderer>(true), Is.Not.Empty, $"{b.name}: {look.part.name} is empty");
                    }
                    for (int level = 2; level <= b.Definition.MaxLevel; level++)
                        Assert.That(b.NewAt(level, out _), Is.EqualTo(!string.IsNullOrEmpty(b.Definition.Level(level).brings)),
                                    $"{b.Definition.title}, level {level}: the panel says \"{b.Definition.Level(level).brings}\"");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
