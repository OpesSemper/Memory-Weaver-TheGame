using System;
using MemoryWeaver.Combat;
using NUnit.Framework;

namespace MemoryWeaver.Tests
{
    /// <summary>Proves that C# and the Rust library agree on layout and behaviour.</summary>
    public class CombatSessionTests
    {
        static CombatSnapshot Run(CombatSession session, uint ticks)
        {
            CombatSnapshot snapshot = default;
            for (uint i = 0; i < ticks; i++) snapshot = session.Step(false, false);
            return snapshot;
        }

        [Test]
        public void LibraryLoadsWithTheExpectedVersion() =>
            Assert.That(CombatSession.NativeAbiVersion, Is.EqualTo(CombatSession.ExpectedAbiVersion));

        [Test]
        public void AttackIsActiveExactlyBetweenStartupAndRecovery()
        {
            var config = CombatConfig.Default;
            using var session = new CombatSession(config);
            var snapshot = session.Step(true, false);
            Assert.That(snapshot.action, Is.EqualTo(CombatAction.Attack));
            Assert.That(snapshot.IsHitActive, Is.False);

            Assert.That(Run(session, config.attack1.startup).IsHitActive, Is.True);
            Assert.That(Run(session, config.attack1.active).IsHitActive, Is.False);
            Assert.That(Run(session, config.attack1.recovery).action, Is.EqualTo(CombatAction.Idle));
        }

        [Test]
        public void BufferedPressesChainThreeSteps()
        {
            using var session = new CombatSession(CombatConfig.Default);
            uint highest = 0, swings = 0;
            for (int i = 0; i < 70; i++)
            {
                var snapshot = session.Step(i % 10 == 0, false);
                highest = Math.Max(highest, snapshot.comboStep);
                swings = snapshot.swingId;
            }
            Assert.That(highest, Is.EqualTo(2));
            Assert.That(swings, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void DodgeCancelsAnAttackAndIsSafeAtFirst()
        {
            var config = CombatConfig.Default;
            using var session = new CombatSession(config);
            session.Step(true, false);
            Run(session, config.attack1.dodgeFrom);
            var snapshot = session.Step(false, true);
            Assert.That(snapshot.action, Is.EqualTo(CombatAction.Dodge));
            Assert.That(snapshot.IsInvulnerable, Is.True);
            Assert.That(Run(session, config.dodgeSafeTicks).IsInvulnerable, Is.False);
        }

        [Test]
        public void ParryTurnsABlowInsideItsWindowAndFreesTheNextAttack()
        {
            var config = CombatConfig.Default;
            using var session = new CombatSession(config);
            Assert.That(session.Step(false, false, true).action, Is.EqualTo(CombatAction.Parry));
            Run(session, config.parryWindow - 1);
            Assert.That(session.ReceiveBlow(), Is.EqualTo(Defence.Parried));
            Assert.That(session.Step(true, false).action, Is.EqualTo(CombatAction.Attack));
        }

        [Test]
        public void LateParryAndBareGuardAreHit()
        {
            var config = CombatConfig.Default;
            using var session = new CombatSession(config);
            Assert.That(session.ReceiveBlow(), Is.EqualTo(Defence.Hit));
            session.Step(false, false, true);
            Run(session, config.parryWindow);
            Assert.That(session.ReceiveBlow(), Is.EqualTo(Defence.Hit));
        }

        [Test]
        public void ArmourTakesFullDamageOnlyOnTheWeakLine()
        {
            using var session = new CombatSession(CombatConfig.Default);
            var target = new CombatTarget { health = 100, armour = 100 };
            var on = session.ResolveHit(2, true, target);
            var off = session.ResolveHit(2, false, target);
            Assert.That(on.target.armour, Is.EqualTo(72));
            Assert.That(off.target.armour, Is.EqualTo(93));
            Assert.That(on.target.health, Is.EqualTo(100));
        }

        [Test]
        public void UnusableConfigIsRejected() =>
            Assert.Throws<ArgumentException>(() => new CombatSession(default));
    }
}
