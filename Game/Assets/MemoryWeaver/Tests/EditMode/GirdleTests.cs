using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    public sealed class GirdleTests
    {
        /// <summary>The direction of a left arm, by its height in degrees and how far it is in front of sideways.</summary>
        static Vector3 Arm(float high, float front) =>
            Quaternion.AngleAxis(front, Vector3.up) * (Quaternion.AngleAxis(-high, Vector3.forward) * Vector3.down);

        /// <summary>Degrees the socket of the shoulder has turned up.</summary>
        static float Blade(float high, float front)
        {
            Vector3 socket = Quaternion.AngleAxis(35, Vector3.up) * Vector3.left;
            return Mathf.Asin((Girdle.Follow(Arm(high, front)).blade * socket).y) * Mathf.Rad2Deg;
        }

        [Test]
        public void HangingArmsLeaveTheShouldersDown()
        {
            var (collar, blade) = Girdle.Follow(Vector3.down);
            Assert.That(Quaternion.Angle(collar, Quaternion.identity), Is.LessThan(0.1f));
            Assert.That(Quaternion.Angle(blade, Quaternion.identity), Is.LessThan(0.1f));
        }

        // Measured adults: about 1.7 to 2.4 degrees at the joint for each one of the shoulder blade.
        [TestCase(0)]
        [TestCase(45)]
        [TestCase(90)]
        public void TheShoulderBladeGivesAThirdOfTheWayUp(float front)
        {
            float turned = Blade(120, front) - Blade(30, front);
            Assert.That((90 - turned) / turned, Is.InRange(1.6f, 2.5f));
        }

        [Test]
        public void TheCollarBoneRisesAndGoesBackWithAnArmAtTheSide()
        {
            Vector3 end = Girdle.Follow(Arm(150, 0)).collar * Vector3.left;
            Assert.That(end.y, Is.GreaterThan(0.1f));
            Assert.That(end.z, Is.LessThan(-0.1f));
        }

        [Test]
        public void SkinOverTheJointGoesHalfWay()
        {
            var arm = Quaternion.FromToRotation(Vector3.down, Arm(100, 0));
            var blade = Girdle.Follow(Arm(100, 0)).blade;
            var (over, along) = Girdle.Carry(Vector3.down, blade, arm);
            Assert.That(Vector3.Angle(over * Vector3.down, blade * Vector3.down), Is.EqualTo(Vector3.Angle(over * Vector3.down, arm * Vector3.down)).Within(2));
            Assert.That(Vector3.Angle(along * Vector3.down, arm * Vector3.down), Is.LessThan(2));
        }
    }
}
