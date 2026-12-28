using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Decides where both feet are. A foot on the ground stays exactly where it was put down, however the body moves
    /// over it, and it takes a step to change that. Walking, running, turning on the spot, lunging and stumbling
    /// back from a blow all come from this one rule.
    /// </summary>
    public sealed class Footwork
    {
        /// <summary>One foot in the world. The position is under the ankle, on the ground, for a foot that lies flat.</summary>
        public struct Foot
        {
            public Vector3 ground;
            public float yaw, lift, pitch;
            public bool isDown;
            /// <summary>On the ground, or about to be: the leg has to reach it.</summary>
            public readonly bool HoldsWeight => isDown || progress > 0.55f;

            internal Vector3 from;
            internal float fromYaw, fromLift, fromPitch, progress, length;
            /// <summary>The place in the cycle at which this foot left the ground.</summary>
            internal float begun;
        }

        /// <summary>What the body does and where its pose would like the feet, in the world.</summary>
        public struct Wish
        {
            public Vector3 root, velocity;
            public float yaw, legLength, halfWidth;
            /// <summary>Right foot, then left foot. Lift is the height of the sole above the ground.</summary>
            public Vector3 rightGround, leftGround;
            public float rightYaw, leftYaw, rightLift, leftLift, rightPitch, leftPitch;
            /// <summary>An action places the feet: they step quickly, and both may be in the air.</summary>
            public bool isActing;
            /// <summary>The feet leave the ground and move with the body, as in a leap.</summary>
            public bool isLoose;
        }

        const float StartWalking = 0.55f, StopWalking = 0.3f;
        // From the ankle to the ball of the foot and to the heel.
        const float Ball = 0.13f, Heel = 0.05f;

        readonly Foot[] _feet = new Foot[2];
        Vector3 _rightDrift, _leftDrift;
        float _phase;
        bool _wasLoose;

        public event Action<Vector3> Landed;

        public Foot Right => _feet[0];
        public Foot Left => _feet[1];
        public bool IsWalking { get; private set; }
        /// <summary>The right foot lands at 0 and the left at 0.5.</summary>
        public float Phase => _phase;
        /// <summary>0 is a walk, 1 is a run with both feet off the ground between steps.</summary>
        public float Run { get; private set; }
        /// <summary>The share of a cycle that a foot spends on the ground.</summary>
        public float Duty { get; private set; } = 0.62f;

        /// <summary>Puts both feet where the pose wants them, after the body was placed somewhere else.</summary>
        public void Reset(in Wish wish)
        {
            for (int i = 0; i < 2; i++)
            {
                var goal = Goal(wish, i);
                _feet[i] = new Foot { ground = goal.ground, yaw = goal.yaw, lift = goal.lift, pitch = goal.pitch, isDown = true };
            }
            IsWalking = _wasLoose = false;
        }

        public void Step(in Wish wish, float deltaTime)
        {
            float speed = wish.velocity.magnitude;
            Run = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.7f, 3.4f, speed));
            Duty = Mathf.Lerp(0.62f, 0.32f, Run);
            if (wish.isLoose)
            {
                Float(wish, deltaTime);
                return;
            }
            if (_wasLoose) Touch(wish);
            bool walks = !wish.isActing && speed > (IsWalking ? StopWalking : StartWalking);
            if (walks && !IsWalking) StartCycle(wish);
            IsWalking = walks;
            if (walks) Walk(wish, speed, deltaTime);
            else Place(wish, deltaTime);
        }

        /// <summary>Where the ankle is, and how the foot is turned, with the heel or the ball as the pivot.</summary>
        public static (Vector3 ankle, Quaternion facing) Ankle(in Foot foot, float ankleHeight)
        {
            var heading = Quaternion.Euler(0, foot.yaw, 0);
            var tilt = Quaternion.Euler(foot.pitch, 0, 0);
            float pivot = foot.pitch > 0 ? Ball : -Heel;
            Vector3 ankle = new Vector3(0, foot.lift, pivot) + tilt * new Vector3(0, ankleHeight, -pivot);
            return (foot.ground + heading * ankle, heading * tilt);
        }

        /// <summary>How far the heel is up when the ankle is raised and the ball of the foot stays on the ground.</summary>
        public static float PitchFor(float ankle, float ankleHeight)
        {
            float reach = Mathf.Sqrt(ankleHeight * ankleHeight + Ball * Ball), rest = Mathf.Atan2(Ball, ankleHeight) * Mathf.Rad2Deg;
            return Mathf.Max(0, rest - Mathf.Acos(Mathf.Clamp(ankle / reach, -1, 1)) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------ walking

        /// <summary>Two steps, in metres. People lengthen their stride and quicken it together.</summary>
        static float Stride(in Wish wish, float speed)
        {
            float length = wish.legLength * (1.05f + 0.42f * speed);
            // Sideways and backward steps are shorter, so the legs do not cross.
            Vector3 way = Quaternion.Euler(0, -wish.yaw, 0) * wish.velocity / speed;
            return length * Mathf.Lerp(1, 0.6f, Mathf.Abs(way.x)) * (way.z < 0 ? Mathf.Lerp(1, 0.75f, -way.z) : 1);
        }

        void StartCycle(in Wish wish)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_feet[i].isDown) continue;
                // This foot is on its way already.
                _phase = Mathf.Repeat(Duty + (1 - Duty) * _feet[i].progress - i * 0.5f, 1);
                _feet[i].begun = Duty;
                return;
            }
            // The foot that is farther behind goes first. The other one is under the body already, not in front of it,
            // so the cycle starts a little before the middle of its time on the ground.
            bool isRightBehind = Vector3.Dot(_feet[0].ground - _feet[1].ground, wish.velocity) <= 0;
            _phase = Mathf.Repeat(Duty * 0.3f + (isRightBehind ? 0.5f : 0), 1);
        }

        void Walk(in Wish wish, float speed, float deltaTime)
        {
            float stride = Stride(wish, speed), cycle = stride / speed;
            _phase = Mathf.Repeat(_phase + deltaTime / cycle, 1);
            Vector3 way = wish.velocity / speed;
            float toeOff = Mathf.Lerp(34, 52, Run), strike = Mathf.Lerp(-16, 4, Run);
            for (int i = 0; i < 2; i++)
            {
                ref var foot = ref _feet[i];
                float p = Mathf.Repeat(_phase + i * 0.5f, 1), side = i == 0 ? 1 : -1;
                float behind = Vector3.Dot(wish.root - foot.ground, way), rest = Mathf.Lerp(0.5f, 0.58f, Run);
                // A foot leaves early when the body has already gone as far past it as a full step would.
                bool isPassed = behind > Duty * stride * rest + 0.04f;
                bool onGround = p < Duty && (foot.isDown ? !isPassed : p < Duty * 0.5f && !isPassed);
                if (onGround)
                {
                    if (!foot.isDown) Land(ref foot);
                    float t = p / Duty;
                    // It rolls from the heel to the flat sole, and at the end up onto the ball.
                    float roll = Mathf.Lerp(foot.fromPitch, 0, Mathf.SmoothStep(0, 1, t / 0.18f));
                    foot.pitch = roll + toeOff * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.6f, 1, t));
                    foot.lift = Mathf.MoveTowards(foot.lift, 0, deltaTime);
                    continue;
                }
                if (foot.isDown) Lift(ref foot, p);
                float u = Mathf.Clamp01((p - foot.begun) / Mathf.Max(0.05f, 1 - foot.begun));
                foot.progress = u;
                float narrow = wish.halfWidth * Mathf.Lerp(1, 0.55f, Run) * side;
                // It comes down as far ahead of the body as it will be behind when it leaves the ground.
                Vector3 landing = wish.root + wish.velocity * ((1 - p) * cycle) + way * (Duty * stride * (1 - rest))
                    + Quaternion.Euler(0, wish.yaw, 0) * Vector3.right * narrow;
                Swing(ref foot, landing, StepYaw(wish, way, side), u, Mathf.Lerp(0.07f, 0.27f, Run) * wish.legLength, strike);
            }
        }

        /// <summary>Feet point where the body faces, turned a little toward the way it goes.</summary>
        static float StepYaw(in Wish wish, Vector3 way, float side)
        {
            float turn = Mathf.DeltaAngle(wish.yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
            if (Mathf.Abs(turn) > 90) turn = Mathf.DeltaAngle(180, turn);
            return wish.yaw + Mathf.Clamp(turn * 0.5f, -35, 35) + 5 * side;
        }

        // ------------------------------------------------------------ standing and acting

        void Place(in Wish wish, float deltaTime)
        {
            float rightNeed = Need(wish, 0), leftNeed = Need(wish, 1);
            int first = rightNeed >= leftNeed ? 0 : 1;
            for (int n = 0; n < 2; n++)
            {
                int i = n == 0 ? first : 1 - first;
                ref var foot = ref _feet[i];
                var goal = Goal(wish, i);
                if (foot.isDown)
                {
                    foot.pitch = Mathf.Lerp(foot.pitch, goal.pitch, Ease.Damp(14, deltaTime));
                    foot.lift = Mathf.Lerp(foot.lift, goal.lift, Ease.Damp(14, deltaTime));
                    if (Need(wish, i) < 1 || (!wish.isActing && !_feet[1 - i].isDown)) continue;
                    float distance = (goal.ground - foot.ground).magnitude;
                    foot.length = wish.isActing ? Mathf.Clamp(0.11f + 0.09f * distance, 0.11f, 0.2f) : Mathf.Clamp(0.2f + 0.2f * distance, 0.22f, 0.4f);
                    Lift(ref foot, 0);
                }
                foot.progress = Mathf.Min(1, foot.progress + deltaTime / Mathf.Max(0.08f, foot.length));
                Vector3 landing = goal.ground + Vector3.ClampMagnitude(wish.velocity, 6) * ((1 - foot.progress) * foot.length);
                float height = Mathf.Clamp((landing - foot.from).magnitude * 0.22f, 0.025f, 0.12f);
                Swing(ref foot, landing, goal.yaw, foot.progress, height, goal.pitch);
                foot.lift += goal.lift * foot.progress;
                if (foot.progress >= 1) Land(ref foot);
            }
        }

        /// <summary>How badly a foot wants to move: 1 is enough for a step.</summary>
        float Need(in Wish wish, int i)
        {
            var goal = Goal(wish, i);
            float far = (goal.ground - _feet[i].ground).magnitude / (wish.isActing ? 0.07f : 0.11f);
            return Mathf.Max(far, Mathf.Abs(Mathf.DeltaAngle(goal.yaw, _feet[i].yaw)) / 32);
        }

        // ------------------------------------------------------------ in the air

        void Float(in Wish wish, float deltaTime)
        {
            for (int i = 0; i < 2; i++)
            {
                ref var foot = ref _feet[i];
                ref var drift = ref i == 0 ? ref _rightDrift : ref _leftDrift;
                var goal = Goal(wish, i);
                if (!_wasLoose) drift = foot.ground - goal.ground;
                float blend = Ease.Damp(20, deltaTime);
                drift = Vector3.Lerp(drift, Vector3.zero, blend);
                foot.ground = goal.ground + drift;
                foot.yaw = Mathf.LerpAngle(foot.yaw, goal.yaw, blend);
                foot.lift = Mathf.Lerp(foot.lift, goal.lift, blend);
                foot.pitch = Mathf.Lerp(foot.pitch, goal.pitch, blend);
                foot.isDown = false;
            }
            _wasLoose = true;
            IsWalking = false;
        }

        /// <summary>Back to the ground: each foot reaches for it from where it is.</summary>
        void Touch(in Wish wish)
        {
            _wasLoose = false;
            for (int i = 0; i < 2; i++)
            {
                _feet[i].length = 0.12f;
                Lift(ref _feet[i], 0);
            }
        }

        // ------------------------------------------------------------ one step

        static void Lift(ref Foot foot, float begun)
        {
            foot.isDown = false;
            foot.from = foot.ground;
            foot.fromYaw = foot.yaw;
            foot.fromLift = foot.lift;
            foot.fromPitch = foot.pitch;
            foot.begun = begun;
            foot.progress = 0;
        }

        void Land(ref Foot foot)
        {
            foot.isDown = true;
            foot.fromPitch = foot.pitch;
            foot.ground.y = GroundHeight(foot.ground);
            Landed?.Invoke(foot.ground);
        }

        static void Swing(ref Foot foot, Vector3 landing, float yaw, float t, float height, float endPitch)
        {
            landing.y = GroundHeight(landing);
            float along = Mathf.Lerp(t, Ease.InOut(t), 0.75f);
            foot.ground = Vector3.Lerp(foot.from, landing, along);
            foot.yaw = Mathf.LerpAngle(foot.fromYaw, yaw, along);
            // The heel comes up soon after the toes leave, and the foot reaches forward low.
            foot.lift = foot.fromLift * (1 - along) + height * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f));
            foot.pitch = Mathf.Lerp(foot.fromPitch, endPitch, Mathf.SmoothStep(0, 1, t * 1.15f));
        }

        static float GroundHeight(Vector3 at) =>
            // Loose things are not floor, and neither are the characters.
            Physics.Raycast(at + Vector3.up * 0.45f, Vector3.down, out var hit, 0.9f, Layers.Floor, QueryTriggerInteraction.Ignore) ? hit.point.y : at.y;

        static (Vector3 ground, float yaw, float lift, float pitch) Goal(in Wish wish, int i) => i == 0
            ? (wish.rightGround, wish.rightYaw, wish.rightLift, wish.rightPitch)
            : (wish.leftGround, wish.leftYaw, wish.leftLift, wish.leftPitch);
    }
}
