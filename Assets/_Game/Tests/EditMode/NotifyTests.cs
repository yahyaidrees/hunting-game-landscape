using System;
using System.Collections.Generic;
using Game.Farm;
using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Phone notifications (M4): quiet hours, the daily cap, and when the farm card asks.</summary>
    public sealed class NotifyTests
    {
        static readonly TimeSpan Pk = TimeSpan.FromHours(5);   // the owner's time zone; any offset works
        const int Quiet = 22, Wake = 8;

        // a local time on 2027-01-10 (+5) as Unix seconds
        static long At(int hour, int minute = 0, int day = 10) =>
            new DateTimeOffset(2027, 1, day, hour, minute, 0, Pk).ToUnixTimeSeconds();

        [Test]
        public void QuietHoursMoveToTheMorning()
        {
            Assert.AreEqual(At(14), NotifyRules.OutOfQuietHours(At(14), Pk, Quiet, Wake), "day time stays");
            Assert.AreEqual(At(8, 0, 11), NotifyRules.OutOfQuietHours(At(23, 30), Pk, Quiet, Wake), "late evening: next morning");
            Assert.AreEqual(At(8), NotifyRules.OutOfQuietHours(At(3, 15), Pk, Quiet, Wake), "small hours: this morning");
            Assert.AreEqual(At(8), NotifyRules.OutOfQuietHours(At(8), Pk, Quiet, Wake), "the end itself is not quiet");
            Assert.AreEqual(At(8, 0, 11), NotifyRules.OutOfQuietHours(At(22), Pk, Quiet, Wake), "the start is quiet");
            Assert.AreEqual(At(23), NotifyRules.OutOfQuietHours(At(23), Pk, 8, 8), "equal start and end: no quiet hours");
            Assert.AreEqual(At(15), NotifyRules.OutOfQuietHours(At(13), Pk, 12, 15), "a quiet window inside one day");
        }

        [Test]
        public void PlanDropsThePastAndKeepsTimeOrder()
        {
            var due = new[] { new Notice(NoticeKind.StorageFull, At(16)), new Notice(NoticeKind.Raid, At(12)), new Notice(NoticeKind.Raid, At(9)) };
            var plan = NotifyRules.Plan(due, null, At(10), Pk, Quiet, Wake, 2);
            Assert.AreEqual(2, plan.Count);
            Assert.AreEqual(At(12), plan[0].atUtc);
            Assert.AreEqual(NoticeKind.StorageFull, plan[1].kind);
        }

        [Test]
        public void CapKeepsTheMostImportantAndCountsWhatWasSent()
        {
            var due = new[]
            {
                new Notice(NoticeKind.StorageFull, At(11)), new Notice(NoticeKind.StorageFull, At(12)), new Notice(NoticeKind.Raid, At(18)),
            };
            var plan = NotifyRules.Plan(due, null, At(10), Pk, Quiet, Wake, 2);
            Assert.AreEqual(2, plan.Count);
            Assert.AreEqual(NoticeKind.StorageFull, plan[0].kind);
            Assert.AreEqual(At(11), plan[0].atUtc);
            Assert.AreEqual(NoticeKind.Raid, plan[1].kind, "the raid outranks the later storage notice");

            // one already sent today: only one more fits
            plan = NotifyRules.Plan(due, new List<long> { At(9) }, At(10), Pk, Quiet, Wake, 2);
            Assert.AreEqual(1, plan.Count);
            Assert.AreEqual(NoticeKind.Raid, plan[0].kind);

            // the night's notices land on the next morning, a new day with its own cap
            plan = NotifyRules.Plan(new[] { new Notice(NoticeKind.Raid, At(23)) }, new List<long> { At(9), At(12) }, At(20), Pk, Quiet, Wake, 2);
            Assert.AreEqual(1, plan.Count);
            Assert.AreEqual(At(8, 0, 11), plan[0].atUtc);
        }

        [Test]
        public void ReturningCountsWhatWasSentAndForgetsTheRest()
        {
            var d = new NotifyData();
            d.plannedUtc.AddRange(new[] { At(9), At(15) });
            d.sentUtc.Add(At(9, 0, 6));   // four days ago: forgotten
            NotifyRules.Returned(d, At(12));
            CollectionAssert.AreEqual(new[] { At(9) }, d.sentUtc);
            Assert.IsEmpty(d.plannedUtc);
        }

        [Test]
        public void TheFarmCardAsksAfterTheFirstWinAndOnceMore()
        {
            var d = new NotifyData();
            Assert.IsFalse(NotifyRules.ShouldAsk(d, false, 0, 0, At(10), 3), "no win yet");
            Assert.IsTrue(NotifyRules.ShouldAsk(d, false, 1, At(9), At(10), 3), "after the first win");
            Assert.IsFalse(NotifyRules.ShouldAsk(d, true, 1, At(9), At(10), 3), "already on");

            NotifyRules.Asked(d, At(10));
            Assert.AreEqual(1, d.asks);
            Assert.IsFalse(NotifyRules.ShouldAsk(d, false, 2, At(12, 0, 12), At(12, 0, 12), 3), "a win, but only two days on");
            Assert.IsFalse(NotifyRules.ShouldAsk(d, false, 1, At(9), At(12, 0, 14), 3), "four days on, but no win since");
            Assert.IsTrue(NotifyRules.ShouldAsk(d, false, 2, At(11, 0, 14), At(12, 0, 14), 3), "a win since, three days or more on");

            NotifyRules.Asked(d, At(12, 0, 14));
            Assert.IsFalse(NotifyRules.ShouldAsk(d, false, 5, At(12, 0, 30), At(13, 0, 30), 3), "two asks: Settings only");
        }
    }
}
