using MemoryWeaver.Game;
using NUnit.Framework;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    public sealed class MotionTests
    {
        // ------------------------------------------------------------ springs

        [TestCase(0.6f)]
        [TestCase(1f)]
        public void SpringMovesTheSameAtAnyFrameRate(float damping)
        {
            Vector3 slow = Vector3.zero, slowSpeed = Vector3.zero, fast = Vector3.zero, fastSpeed = Vector3.zero;
            for (int i = 0; i < 6; i++) Spring.Follow(ref slow, ref slowSpeed, Vector3.right, 3, damping, 1 / 30f);
            for (int i = 0; i < 48; i++) Spring.Follow(ref fast, ref fastSpeed, Vector3.right, 3, damping, 1 / 240f);
            Assert.That(slow.x, Is.EqualTo(fast.x).Within(1e-3f));
            Assert.That(slowSpeed.x, Is.EqualTo(fastSpeed.x).Within(1e-2f));
        }

        [Test]
        public void SpringKeepsItsSpeedWhenTheGoalJumps()
        {
            Quaternion joint = Quaternion.identity;
            Vector3 speed = Vector3.zero;
            float fastest = 0, last = 0;
            for (int i = 0; i < 120; i++)
            {
                var goal = i < 20 ? Quaternion.Euler(0, 90, 0) : Quaternion.Euler(0, -90, 0);
                Spring.Follow(ref joint, ref speed, goal, 3, 0.8f, 1 / 120f);
                fastest = Mathf.Max(fastest, Mathf.Abs(speed.y - last));
                last = speed.y;
            }
            // A direct blend would jump by hundreds of radians per second here.
            Assert.That(fastest, Is.LessThan(12));
            Assert.That(Quaternion.Angle(joint, Quaternion.Euler(0, -90, 0)), Is.LessThan(2));
        }

        [Test]
        public void LooseSpringPassesItsMarkAndSettles()
        {
            Vector3 value = Vector3.zero, speed = Vector3.zero;
            float most = 0;
            for (int i = 0; i < 300; i++)
            {
                Spring.Follow(ref value, ref speed, Vector3.up, 4, 0.6f, 1 / 120f);
                most = Mathf.Max(most, value.y);
            }
            Assert.That(most, Is.InRange(1.03f, 1.2f));
            Assert.That(value.y, Is.EqualTo(1).Within(1e-3f));
        }

        // ------------------------------------------------------------ feet

        static Footwork.Wish Standing(Vector3 root, Vector3 velocity, float yaw = 0, bool isActing = false)
        {
            Vector3 side = Quaternion.Euler(0, yaw, 0) * Vector3.right * 0.1f;
            return new Footwork.Wish
            {
                root = root, velocity = velocity, yaw = yaw, legLength = 0.88f, halfWidth = 0.09f,
                rightGround = root + side, leftGround = root - side, rightYaw = yaw, leftYaw = yaw, isActing = isActing,
            };
        }

        [TestCase(1.4f, 120)]
        [TestCase(3f, 120)]
        [TestCase(5.4f, 30)]
        [TestCase(5.4f, 240)]
        public void FeetHoldTheGroundAndNeverJump(float speed, int framesPerSecond)
        {
            var feet = new Footwork();
            Vector3 root = Vector3.zero, velocity = Vector3.zero;
            float dt = 1f / framesPerSecond, longest = 0;
            int steps = 0;
            feet.Reset(Standing(root, velocity));
            feet.Landed += _ => steps++;
            var last = new[] { feet.Right, feet.Left };
            for (int i = 0; i < framesPerSecond * 4; i++)
            {
                velocity = Vector3.MoveTowards(velocity, Vector3.forward * speed, 26 * dt);
                root += velocity * dt;
                feet.Step(Standing(root, velocity), dt);
                var now = new[] { feet.Right, feet.Left };
                for (int f = 0; f < 2; f++)
                {
                    float moved = (now[f].ground - last[f].ground).magnitude;
                    if (now[f].isDown && last[f].isDown) Assert.That(moved, Is.LessThan(1e-4f), "A planted foot slid.");
                    longest = Mathf.Max(longest, moved / dt);
                }
                last = now;
            }
            Assert.That(steps, Is.InRange(5, 22));
            // A foot in the air passes the body, but it does not teleport.
            Assert.That(longest, Is.LessThan(speed * 5.5f + 2));
            Assert.That((feet.Right.ground - root).magnitude, Is.LessThan(1));
        }

        [Test]
        public void StoppingBringsBothFeetHome()
        {
            var feet = new Footwork();
            Vector3 root = Vector3.zero, velocity = Vector3.forward * 3;
            feet.Reset(Standing(root, velocity));
            for (int i = 0; i < 360; i++)
            {
                if (i > 120) velocity = Vector3.MoveTowards(velocity, Vector3.zero, 34 / 120f);
                root += velocity / 120f;
                feet.Step(Standing(root, velocity), 1 / 120f);
            }
            Assert.That(feet.IsWalking, Is.False);
            Assert.That(feet.Right.isDown && feet.Left.isDown);
            Assert.That((feet.Right.ground - root - Vector3.right * 0.1f).magnitude, Is.LessThan(0.12f));
            Assert.That((feet.Left.ground - root + Vector3.right * 0.1f).magnitude, Is.LessThan(0.12f));
        }

        [Test]
        public void TurningOnTheSpotTakesSteps()
        {
            var feet = new Footwork();
            feet.Reset(Standing(Vector3.zero, Vector3.zero));
            int steps = 0;
            feet.Landed += _ => steps++;
            for (int i = 0; i < 240; i++) feet.Step(Standing(Vector3.zero, Vector3.zero, Mathf.Min(120, i)), 1 / 120f);
            Assert.That(steps, Is.InRange(3, 10));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(feet.Right.yaw, 120)), Is.LessThan(33));
        }

        [Test]
        public void ARaisedAnkleKeepsTheBallOfTheFootDown()
        {
            const float ankle = 0.10f;
            foreach (float height in new[] { 0.10f, 0.13f, 0.16f })
            {
                var foot = new Footwork.Foot { pitch = Footwork.PitchFor(height, ankle) };
                Assert.That(Footwork.Ankle(foot, ankle).ankle.y, Is.EqualTo(height).Within(0.004f));
            }
        }
    }
}
