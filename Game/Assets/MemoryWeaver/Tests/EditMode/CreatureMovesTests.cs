using MemoryWeaver.Game;
using NUnit.Framework;

namespace MemoryWeaver.Tests
{
    public sealed class CreatureMovesTests
    {
        static readonly CreatureMoves[] Moves = { CreatureMoves.Pounce, CreatureMoves.Bite };

        [TestCaseSource(nameof(Moves))]
        public void AWarningComesBeforeTheBlow(CreatureMoves move)
        {
            Assert.That(move.Warn, Is.LessThan(move.HitFrom));
            Assert.That(move.HitFrom, Is.LessThan(move.HitTo));
            Assert.That(move.HitTo, Is.LessThan(move.End));
            Assert.That(move.GlintTick, Is.GreaterThan(0));
            Assert.That(move.HitFrom * 60 - move.GlintTick, Is.EqualTo(Foe.GlintTicks).Within(0.51f));
        }

        [TestCase(2.0f)]
        [TestCase(3.0f)]
        [TestCase(3.9f)]
        public void APounceArrivesInReachOfWhereThePlayerStood(float distanceAtTakeOff)
        {
            float extra = CreatureMoves.ExtraFor(distanceAtTakeOff);
            float covered = CreatureMoves.Travel(CreatureMoves.Pounce.HitFrom, extra) - CreatureMoves.Travel(CreatureMoves.Pounce.Warn, extra);
            Assert.That(distanceAtTakeOff - covered, Is.InRange(0.8f, CreatureMoves.Pounce.Reach));
        }

        [Test]
        public void TheWayOfAPounceNeverGoesBackAndEndsWithTheClip()
        {
            float last = 0;
            for (int tick = 0; tick <= 120; tick++)
            {
                float now = CreatureMoves.Travel(tick / 60f, 2);
                Assert.That(now, Is.GreaterThanOrEqualTo(last));
                last = now;
            }
            Assert.That(last, Is.EqualTo(3.6f).Within(1e-4f));
        }

        [Test]
        public void ThePawsStandStillBeforeTheLeapAndAfterTheLanding()
        {
            Assert.That(CreatureMoves.Travel(0.74f, 2), Is.Zero);
            float landed = CreatureMoves.Travel(1.18f, 2) - CreatureMoves.ClipTravel(1.18f), end = CreatureMoves.Travel(1.86f, 2) - CreatureMoves.ClipTravel(1.86f);
            Assert.That(landed, Is.EqualTo(end).Within(1e-4f));
        }
    }
}
