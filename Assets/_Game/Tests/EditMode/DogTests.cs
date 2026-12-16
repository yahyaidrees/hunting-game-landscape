using System;
using Game.Economy;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The hunting dog (Phase 2 plan, M4; decision 3): it comes the day after the first farm visit, once, with a clean name.</summary>
    public sealed class DogTests
    {
        static int Day(int offset) => DailyRules.DayKey(new DateTime(2026, 12, 16).AddDays(offset));

        [Test]
        public void ItComesTheDayAfterTheFirstVisitNotBefore()
        {
            var d = new DogData();
            Assert.IsFalse(DogRules.Due(d, Day(3)), "no farm visit yet");
            Assert.IsTrue(DogRules.Begin(d, Day(0)));
            Assert.IsFalse(DogRules.Begin(d, Day(1)), "the first day is noted once");
            Assert.AreEqual(Day(0), d.firstDay);
            Assert.IsFalse(DogRules.Due(d, Day(0)), "not on the first day");
            Assert.IsFalse(DogRules.Adopt(d, "Moti", Day(0), 100), "cannot be named on the first day");
            Assert.IsTrue(DogRules.Due(d, Day(1)));
            Assert.IsTrue(DogRules.Due(d, Day(9)), "a later visit still finds it waiting");
        }

        [Test]
        public void NamedOnceThenItStays()
        {
            var d = new DogData();
            DogRules.Begin(d, Day(0));
            Assert.IsTrue(DogRules.Adopt(d, "Moti", Day(1), 1234));
            Assert.IsTrue(d.arrived);
            Assert.AreEqual(1234, d.arrivedUtc);
            Assert.AreEqual("Moti", d.name);
            Assert.IsFalse(DogRules.Due(d, Day(2)), "already here");
            Assert.IsFalse(DogRules.Adopt(d, "Raja", Day(2), 99), "a second adoption changes nothing");
            Assert.AreEqual("Moti", d.name);
            Assert.IsFalse(DogRules.Begin(d, Day(5)), "a dog that is here needs no first day");
        }

        [Test]
        public void RenameOnlyOnceItIsHere()
        {
            var d = new DogData();
            Assert.IsFalse(DogRules.Rename(d, "Raja"));
            DogRules.Begin(d, Day(0));
            DogRules.Adopt(d, "Moti", Day(1), 1);
            Assert.IsTrue(DogRules.Rename(d, "  raja "));
            Assert.AreEqual("Raja", d.name);
        }

        [Test]
        public void NamesAreCleanedToSomethingShortAndPlain()
        {
            Assert.AreEqual("Sheru", DogRules.CleanName("  sheru  "));
            Assert.AreEqual("Big moti", DogRules.CleanName("big    moti"), "spaces collapsed; only the first letter is raised");
            Assert.AreEqual("Bbold", DogRules.CleanName("<b>bold"), "no rich-text tags");
            Assert.AreEqual(DogRules.Names[0], DogRules.CleanName(""), "empty: the first offered name");
            Assert.AreEqual(DogRules.Names[0], DogRules.CleanName("!!! ???"), "nothing left: the first offered name");
            Assert.AreEqual(DogRules.MaxNameLength, DogRules.CleanName("Abcdefghijklmnopqrstuvwxyz").Length);
            Assert.AreEqual("O'malley-2", DogRules.CleanName("o'malley-2"), "apostrophes and hyphens kept");
            Assert.AreEqual("Тузик", DogRules.CleanName("тузик"), "any alphabet");
        }

        [Test]
        public void SuggestionsAreOfferedNamesAndChange()
        {
            for (double r = 0; r < 1; r += 0.05)
            {
                string s = DogRules.Suggest("Moti", r);
                Assert.Contains(s, DogRules.Names);
                Assert.AreNotEqual("Moti", s);
            }
            Assert.AreEqual(DogRules.Names[0], DogRules.Suggest("", 0));
            Assert.Contains(DogRules.Suggest("", 0.9999), DogRules.Names);
            foreach (var n in DogRules.Names) Assert.AreEqual(n, DogRules.CleanName(n), "offered names survive cleaning");
        }

        [Test]
        public void ANameShowsEvenWithoutOneSaved()
        {
            Assert.AreEqual(DogRules.Names[0], DogRules.NameOf(new DogData()));
            Assert.AreEqual("Lali", DogRules.NameOf(new DogData { name = "Lali" }));
        }

        [Test]
        public void AnOldSaveWithoutTheDogLoads()
        {
            var json = JsonUtility.ToJson(new SaveData());
            json = json.Replace("\"dog\":", "\"dog_old\":");
            var d = JsonUtility.FromJson<SaveData>(json);
            Assert.IsNotNull(d.dog);
            Assert.IsFalse(d.dog.arrived);
            Assert.AreEqual(0, d.dog.firstDay);
        }
    }
}
