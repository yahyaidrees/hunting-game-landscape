using System.Linq;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The gun taken on a hunt (M4): the starting rifle by default, the saved choice only when it is owned.</summary>
    public sealed class WeaponLoadoutTests
    {
        WeaponKit starter, bolt;

        [SetUp]
        public void Make()
        {
            starter = Kit("");
            bolt = Kit("weapon_bolt_rifle");
        }

        [TearDown]
        public void Clean()
        {
            foreach (var k in new[] { starter, bolt }) { Object.DestroyImmediate(k.definition); Object.DestroyImmediate(k); }
        }

        static WeaponKit Kit(string item)
        {
            var k = ScriptableObject.CreateInstance<WeaponKit>();
            k.definition = ScriptableObject.CreateInstance<WeaponDefinition>();
            k.definition.itemId = item;
            return k;
        }

        [Test]
        public void TheStartingRifleNeedsNoItem()
        {
            var d = new SaveData();
            Assert.IsTrue(Guns.Owns(d, starter.definition));
            Assert.IsFalse(Guns.Owns(d, bolt.definition));
            Assert.IsFalse(Guns.Owns(d, null));
        }

        [Test]
        public void ANewSaveTakesTheStartingRifle()
        {
            Assert.AreSame(starter, WeaponLoadout.Pick(new SaveData(), new[] { starter, bolt }));
        }

        [Test]
        public void TheSavedChoiceIsTakenWhenOwned()
        {
            var d = new SaveData { huntWeapon = "weapon_bolt_rifle" };
            d.Grant("weapon_bolt_rifle");
            Assert.AreSame(bolt, WeaponLoadout.Pick(d, new[] { starter, bolt }));
            d.huntWeapon = "";
            Assert.AreSame(starter, WeaponLoadout.Pick(d, new[] { starter, bolt }));
        }

        [Test]
        public void AChoiceNotOwnedFallsBackToTheStartingRifle()
        {
            var d = new SaveData { huntWeapon = "weapon_bolt_rifle" };   // e.g. a hand-edited file
            Assert.AreSame(starter, WeaponLoadout.Pick(d, new[] { starter, bolt }));
            d.huntWeapon = null;
            Assert.AreSame(starter, WeaponLoadout.Pick(d, new[] { starter, bolt }));
        }

        [Test]
        public void AnOldSaveGetsNoChoice()
        {
            var d = new SaveData { huntWeapon = null };
            SaveMigrations.Migrate(d);
            Assert.AreEqual("", d.huntWeapon);
        }

        // ---------- the veteran's rifle (decision 7): a thank-you, not an advantage ----------

        static WeaponKit Built(string name) => AssetDatabase.LoadAssetAtPath<WeaponKit>($"Assets/_Game/Data/Weapons/{name}.asset");

        /// <summary>Everything about the gun but its name, the item that opens it and its place on the rack.</summary>
        static string Handling(WeaponDefinition w)
        {
            var copy = Object.Instantiate(w);
            copy.name = copy.displayName = copy.itemId = copy.description = copy.howToGet = "";
            copy.picture = null;
            copy.ownersOnly = false;
            string json = EditorJsonUtility.ToJson(copy, true);
            Object.DestroyImmediate(copy);
            return json;
        }

        [Test]
        public void TheVeteransRifleShootsLikeTheStartingRifle()
        {
            var first = Built("Kit_HuntingRifle");
            var veteran = Built("Kit_VeteranRifle");
            Assert.AreEqual(EconomyValues.VeteranSkin, veteran.definition.itemId, "the item every veteran is given opens it");
            Assert.AreNotEqual(first.definition.displayName, veteran.definition.displayName);
            Assert.AreEqual(Handling(first.definition), Handling(veteran.definition));

            var copy = Object.Instantiate(veteran);   // and how it is held, moves and sounds
            copy.name = first.name; copy.definition = first.definition; copy.viewModel = first.viewModel;
            Assert.AreEqual(EditorJsonUtility.ToJson(first, true), EditorJsonUtility.ToJson(copy, true));
            Object.DestroyImmediate(copy);
        }

        [Test]
        public void TheVeteransRifleHasItsOwnFinishAndMedallion()
        {
            var parts = Built("Kit_VeteranRifle").viewModel.GetComponentsInChildren<Renderer>(true);
            var gun = parts.First(r => r.name == "HuntingRifle").sharedMaterials;
            Assert.IsTrue(gun.Any(m => m && m.name == "M_VeteranRifle"));
            Assert.IsFalse(gun.Any(m => m && m.name == "M_HuntingRifle"));
            var medallion = parts.First(r => r.name == "Medallion");
            Assert.IsNotNull(medallion.sharedMaterial);
            Assert.Greater(medallion.GetComponent<MeshFilter>().sharedMesh.vertexCount, 0);
        }

        [Test]
        public void AVeteranCarriesTheVeteransRifle()
        {
            var kits = new[] { Built("Kit_HuntingRifle"), Built("Kit_VeteranRifle"), Built("Kit_BoltRifle") };
            var d = new SaveData();
            Assert.AreSame(kits[0], WeaponLoadout.Pick(d, kits));
            d.Grant(EconomyValues.VeteranSkin);
            d.huntWeapon = EconomyValues.VeteranSkin;
            Assert.AreSame(kits[1], WeaponLoadout.Pick(d, kits));
        }
    }
}
