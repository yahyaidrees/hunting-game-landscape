using Game.Hunt;
using Game.Save;
using Game.Weapons;
using NUnit.Framework;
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
            Assert.IsTrue(WeaponLoadout.Owns(d, starter));
            Assert.IsFalse(WeaponLoadout.Owns(d, bolt));
            Assert.IsFalse(WeaponLoadout.Owns(d, null));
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
    }
}
