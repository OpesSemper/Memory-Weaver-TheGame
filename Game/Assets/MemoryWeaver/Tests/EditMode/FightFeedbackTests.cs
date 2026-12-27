using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    public class FightFeedbackTests
    {
        [TestCase(0u, false, true, HitTier.Glance)]
        [TestCase(2u, false, true, HitTier.Glance)]
        [TestCase(0u, true, true, HitTier.Critical)]
        [TestCase(2u, true, true, HitTier.Devastating)]
        [TestCase(1u, false, false, HitTier.Normal)]
        [TestCase(2u, false, false, HitTier.Critical)]
        public void TierFollowsAimAndComboStep(uint step, bool onLine, bool armoured, HitTier expected) =>
            Assert.That(HitInfo.TierOf(step, onLine, armoured), Is.EqualTo(expected));

        [Test]
        public void ForceGrowsWithDamageAndStopsAtOne()
        {
            float Force(int dealt) => new HitInfo(0, true, true, dealt, Vector3.zero).Force;
            Assert.That(Force(3), Is.LessThan(Force(12)));
            Assert.That(Force(500), Is.EqualTo(1));
        }

        [Test]
        public void ComboChangesTierAtTenTwentyFiveAndFifty()
        {
            var combo = new ComboCounter();
            for (int hit = 1; hit <= 60; hit++)
            {
                Assert.That(combo.Hit(), Is.EqualTo(hit is 10 or 25 or 50), $"hit {hit}");
                Assert.That(combo.Tier, Is.EqualTo(hit < 10 ? 0 : hit < 25 ? 1 : hit < 50 ? 2 : 3), $"hit {hit}");
            }
        }

        [Test]
        public void ComboEndsAfterAPauseAndEachHitRenewsIt()
        {
            var combo = new ComboCounter();
            combo.Hit();
            combo.Tick(ComboCounter.Window - 0.1f);
            combo.Hit();
            combo.Tick(ComboCounter.Window - 0.1f);
            Assert.That(combo.Count, Is.EqualTo(2));
            combo.Tick(0.2f);
            Assert.That(combo.Count, Is.Zero);
        }

        [Test]
        public void BarTrailWaitsThenDrainsAndNeverSitsBelowTheValue()
        {
            var bar = new DelayedBar();
            Assert.That(bar.Step(0.6f, 0.1f), Is.EqualTo(1));
            float trail = 1;
            for (int i = 0; i < 40; i++)
            {
                float next = bar.Step(0.6f, 0.1f);
                Assert.That(next, Is.LessThanOrEqualTo(trail).And.GreaterThanOrEqualTo(0.6f));
                trail = next;
            }
            Assert.That(trail, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(bar.Step(1, 0.1f), Is.EqualTo(1), "A refilled bar has no trail.");
        }
    }
}
