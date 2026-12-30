using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    public enum Joint { Hips, Chest, Head, ArmR, ForeR, HandR, ArmL, ForeL, HandL, LegR, ShinR, LegL, ShinL }

    /// <summary>A sparse set of joint angles. Joints that are not listed keep the pose underneath.</summary>
    public sealed class Pose
    {
        public static readonly int JointCount = Enum.GetValues(typeof(Joint)).Length;

        public readonly Quaternion[] Rotations = new Quaternion[JointCount];
        public readonly bool[] Used = new bool[JointCount];
        public readonly Vector3 HipOffset;

        /// <summary>A pose to stand in. Feet may keep walking under an action made only of these and of arms.</summary>
        public bool IsStance { get; private set; }

        public Pose AsStance()
        {
            IsStance = true;
            return this;
        }

        public bool Matches(Pose other)
        {
            if (HipOffset != other.HipOffset) return false;
            for (int i = 0; i < JointCount; i++)
                if (Used[i] != other.Used[i] || Rotations[i] != other.Rotations[i]) return false;
            return true;
        }

        /// <param name="hipOffset">Offset of the hips as a share of leg length.</param>
        public Pose(Vector3 hipOffset, params (Joint joint, float x, float y, float z)[] angles)
        {
            HipOffset = hipOffset;
            foreach (var (joint, x, y, z) in angles)
            {
                Rotations[(int)joint] = Quaternion.Euler(x, y, z);
                Used[(int)joint] = true;
            }
        }
    }

    public readonly struct PoseKey
    {
        public readonly float Time;
        public readonly Pose Pose;
        /// <summary>The way to this key is a blow that runs from the hips to the hand.</summary>
        public readonly bool IsStroke;

        public PoseKey(float time, Pose pose, bool isStroke = false)
        {
            Time = time;
            Pose = pose;
            IsStroke = isStroke;
        }
    }

    /// <summary>
    /// Poses a character in code, so moves stay on the ticks of the combat rules: a stance, a walk over it, and timed
    /// actions over both. Poses are only goals. Every joint follows its goal on a spring, the hips first and the hands
    /// last, so motion runs through the body, passes its mark a little and settles. The feet follow
    /// <see cref="Footwork"/>, and blows, starts and stops push the same springs.
    /// </summary>
    public sealed class Figure : MonoBehaviour
    {
        /// <summary>
        /// How a joint follows its goal: swings per second, how soon it settles, how early it starts in an action, and its
        /// own part of a stroke, as shares of it. The hips lead and the hand comes last, as in a throw, and the blade
        /// still arrives on the tick of the rules.
        /// </summary>
        readonly struct Follow
        {
            public readonly float Frequency, Damping, Lead, From, To;
            public Follow(float frequency, float damping, float lead, float from, float to) =>
                (Frequency, Damping, Lead, From, To) = (frequency, damping, lead, from, to);
        }

        // In the order of Joint. Legs only aim the knees here, so theirs are plain, and keep to the hips so that feet do not slide.
        static readonly Follow[] Follows =
        {
            new(8.5f, 0.85f, 0.040f, -0.2f, 0.75f), new(8, 0.8f, 0.030f, 0, 0.8f), new(6.5f, 0.85f, 0.030f, 0, 0.8f),
            new(8, 0.74f, 0.024f, 0.2f, 0.95f), new(7.5f, 0.68f, 0.016f, 0.3f, 0.95f), new(7.5f, 0.62f, 0.008f, 0.45f, 1),
            new(7, 0.72f, 0.020f, 0.2f, 0.95f), new(6.5f, 0.66f, 0.010f, 0.3f, 0.95f), new(6.5f, 0.62f, 0.004f, 0.45f, 1),
            new(9, 1, 0.03f, -0.2f, 0.75f), new(9, 1, 0.03f, -0.2f, 0.75f), new(9, 1, 0.03f, -0.2f, 0.75f), new(9, 1, 0.03f, -0.2f, 0.75f),
        };

        // Muscles are loose at rest and tight in an action.
        const float LooseTension = 0.5f, WalkTension = 0.8f, ActionTension = 1.6f;

        /// <summary>The joint each joint hangs from, in the order of <see cref="Joint"/>.</summary>
        static readonly Joint[] Parents =
        {
            Joint.Hips, Joint.Hips, Joint.Chest, Joint.Chest, Joint.ArmR, Joint.ForeR, Joint.Chest, Joint.ArmL, Joint.ForeL,
            Joint.Hips, Joint.LegR, Joint.Hips, Joint.LegL,
        };

        [SerializeField] Body body;
        [SerializeField] float armSwing = 1f;
        [Tooltip("A body in a Resources folder outside the repository. Without that file the body in the scene stays.")]
        [SerializeField] string localBody = "";

        readonly Quaternion[] _current = new Quaternion[Pose.JointCount];
        readonly Quaternion[] _target = new Quaternion[Pose.JointCount];
        readonly Quaternion[] _facing = new Quaternion[Pose.JointCount];
        readonly Vector3[] _turning = new Vector3[Pose.JointCount];
        readonly Footwork _feet = new();
        readonly Sway _sway = new();
        MaterialPropertyBlock _block;
        PoseKey[] _action;
        Vector3 _hips, _hipsSpeed, _velocity, _lag, _lagSpeed, _look, _lookSpeed, _rightKnee = Vector3.forward, _leftKnee = Vector3.forward;
        float _actionTime, _airborne, _walk, _run, _clock, _tension = 1, _loosened, _effort, _yaw, _yawSpeed, _ceiling = 9, _tip, _seed, _vanish, _flash;
        bool _holdLast, _actionMovesLegs, _snapFeet = true, _snapAll = true;

        static readonly int VanishId = Shader.PropertyToID("_Vanish");
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        /// <summary>How the body moves over the ground, set on every tick.</summary>
        public Vector3 Velocity { get; set; }
        public float Speed => Velocity.magnitude;
        public Footwork Feet => _feet;
        public Sway Sway => _sway;
        public bool Paused { get; set; }
        public Pose Stance { get; set; } = Poses.Calm;
        /// <summary>Replaces the stance at a run, when the stance itself would look odd in motion.</summary>
        public Pose RunningStance { get; set; }
        public Transform LookTarget { get; set; }
        public Body Body => body;
        /// <summary>The held weapon points along its forward axis from the grip.</summary>
        public Transform Blade => body.Weapon.transform;
        public Vector3 HandPosition => body[Bone.HandL].position;
        public Vector3 StrikingHand => body[Bone.HandR].position;

        /// <summary>0 is solid, 1 is gone.</summary>
        public float Vanish
        {
            get => _vanish;
            set
            {
                _vanish = value;
                _block ??= new MaterialPropertyBlock();
                foreach (var part in body.Renderers)
                {
                    part.GetPropertyBlock(_block);
                    _block.SetFloat(VanishId, value);
                    part.SetPropertyBlock(_block);
                    part.enabled = value < 0.99f;
                }
            }
        }

        public bool WeaponShown
        {
            set
            {
                if (body.Weapon) body.Weapon.SetActive(value);
            }
        }

        public void Bind(Body shownBody, float swing = 1)
        {
            body = shownBody;
            armSwing = swing;
        }

        public void UseLocalBody(string resource) => localBody = resource;

        /// <summary>Lights the whole figure for a moment after a hit.</summary>
        public void Flash(float strength) => SetFlash(Mathf.Max(_flash, strength));

        /// <summary>Plays timed poses over the stance. holdLast keeps the final pose until Stop.</summary>
        /// <param name="airborne">Seconds in which both feet are off the ground and move with the body.</param>
        public void Play(PoseKey[] action, bool holdLast = false, float airborne = 0)
        {
            _action = action;
            _actionTime = 0;
            _holdLast = holdLast;
            _airborne = airborne;
            _actionMovesLegs = Array.Exists(action, key => key.Pose.Used[(int)Joint.LegR] && !key.Pose.IsStance);
        }

        public void Stop() => _action = null;

        /// <summary>Throws the body off balance: the chest goes with the blow, and the head and arms follow late.</summary>
        /// <param name="direction">In the world.</param>
        /// <param name="strength">1 is a hard hit.</param>
        public void Shove(Vector3 direction, float strength)
        {
            Vector3 way = body.transform.InverseTransformDirection(direction);
            way.y = 0;
            way.Normalize();
            Vector3 over = Vector3.Cross(Vector3.up, way) * strength;
            _turning[(int)Joint.Hips] += over * 3;
            _turning[(int)Joint.Chest] += over * 11 + Vector3.up * (way.x * 5 * strength);
            _turning[(int)Joint.Head] -= over * 9;
            _turning[(int)Joint.ArmR] -= over * 10;
            _turning[(int)Joint.ArmL] -= over * 10;
            _turning[(int)Joint.ForeR] -= over * 7;
            _turning[(int)Joint.ForeL] -= over * 7;
            _hipsSpeed += (way * 0.9f + Vector3.down * 0.7f) * strength;
            _loosened = Mathf.Max(_loosened, Mathf.Clamp01(0.4f + 0.5f * strength));
        }

        /// <summary>Forgets motion, because the body was put somewhere else.</summary>
        /// <param name="all">Also takes the current pose at once, for a cut to another scene.</param>
        public void Snap(bool all)
        {
            _snapFeet = true;
            _snapAll |= all;
        }

        void Awake()
        {
            for (int i = 0; i < _current.Length; i++) _current[i] = Quaternion.identity;
            _seed = transform.GetSiblingIndex() * 7.3f + transform.parent.GetSiblingIndex() * 13.7f;
            if (localBody.Length == 0) return;
            var local = Resources.Load<Body>(localBody);
            if (!local)
            {
                Debug.LogWarning($"No {localBody} in a Resources folder, so {transform.parent.name} keeps its stand-in body.");
                return;
            }
            body.gameObject.SetActive(false);
            Destroy(body.gameObject);
            body = Instantiate(local, transform);
        }

        void SetFlash(float value)
        {
            _flash = value;
            _block ??= new MaterialPropertyBlock();
            foreach (var part in body.Renderers)
            {
                part.GetPropertyBlock(_block);
                _block.SetFloat(FlashId, value);
                part.SetPropertyBlock(_block);
            }
        }

        void LateUpdate()
        {
            if (_flash > 0)
            {
                // Runs through hit-stop, when the body itself only shivers on the spot.
                SetFlash(Mathf.MoveTowards(_flash, 0, Time.deltaTime * 4.5f));
                body.transform.localPosition = Paused ? Vector3.right * (Mathf.Sin(Time.time * 190) * 0.05f * _flash) : Vector3.zero;
            }
            float dt = Paused ? 0 : Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0) return;
            _clock += dt;
            Sense(dt);
            ApplyStance();
            Vector3 hips = Stance.HipOffset;
            if (RunningStance != null) hips = Vector3.Lerp(hips, RunningStance.HipOffset, _walk * _run);
            ApplyGait();
            ApplyAction(ref hips, dt);
            Breathe();
            Chain(_target);
            Vector3 standing = body.HipsHome + hips * body.LegLength;
            standing.y -= body.Clearance(_facing, standing);
            if (IsLeaping && _airborne < 5) standing.y += 0.15f * body.LegLength * Mathf.Sin(Mathf.PI * _actionTime / _airborne);
            MoveFeet(standing, dt);
            Balance();
            for (int i = 0; i < _current.Length; i++)
            {
                if (_snapAll) (_current[i], _turning[i]) = (_target[i], Vector3.zero);
                else Spring.Follow(ref _current[i], ref _turning[i], _target[i], Follows[i].Frequency * _tension, Follows[i].Damping, dt);
            }
            Chain(_current);
            LookAhead(dt);
            Show(standing, dt);
            _snapAll = false;
        }

        bool IsActing => _action != null && _actionMovesLegs;
        bool IsLeaping => _action != null && _actionTime < _airborne;

        /// <summary>Reads how the body moves: speed, change of speed, turning, and how tired it is.</summary>
        void Sense(float dt)
        {
            if (_snapFeet) _velocity = _lag = Velocity;
            _velocity = Vector3.Lerp(_velocity, Velocity, Ease.Damp(22, dt));
            Spring.Follow(ref _lag, ref _lagSpeed, _velocity, 1.1f, 1, dt);
            float speed = _velocity.magnitude;
            _run = Mathf.Lerp(_run, _feet.Run, Ease.Damp(10, dt));
            _walk = Mathf.MoveTowards(_walk, _feet.IsWalking ? Mathf.Clamp01(speed / 1.1f) : 0, dt * 6);
            _effort = Mathf.Clamp01(_effort + dt * (_action != null || speed > 4 ? 0.22f : -0.12f));

            float yaw = transform.eulerAngles.y;
            float turned = _snapFeet ? 0 : Mathf.DeltaAngle(_yaw, yaw) / dt;
            _yaw = yaw;
            _yawSpeed = Mathf.Lerp(_yawSpeed, turned, Ease.Damp(12, dt));

            _loosened = Mathf.MoveTowards(_loosened, 0, dt * 2.6f);
            float tension = _action != null ? ActionTension : Mathf.Lerp(LooseTension, WalkTension, _walk);
            _tension = Mathf.Lerp(_tension, tension, Ease.Damp(_action != null ? 40 : 7, dt)) * (1 - 0.35f * _loosened * dt * 8);
        }

        void ApplyStance()
        {
            var running = RunningStance;
            float share = running == null ? 0 : _walk * _run;
            for (int i = 0; i < _target.Length; i++)
            {
                _target[i] = Stance.Used[i] ? Stance.Rotations[i] : Quaternion.identity;
                if (share > 0) _target[i] = Quaternion.Slerp(_target[i], running.Used[i] ? running.Rotations[i] : Quaternion.identity, share);
            }
        }

        /// <summary>Nobody holds perfectly still, in a stance or in a move: breath, and weight that wanders from foot to foot.</summary>
        void Breathe()
        {
            float rate = Mathf.Lerp(1.6f, 3.4f, _effort), depth = 1 + 1.6f * _effort;
            float breath = Mathf.Sin(_clock * rate) * depth, rest = 1 - _walk;
            float drift = Wander(0.23f, 0), glance = Wander(0.31f, 5);
            Turn(Joint.Chest, -breath * 1.1f, drift * 2.5f * rest, -drift * 1.6f * rest);
            Turn(Joint.Hips, 0, drift * 2 * rest, drift * 1.6f * rest);
            Turn(Joint.Head, breath * 0.5f + Wander(0.27f, 9) * 2 * rest, glance * 5 * rest, drift * 1.5f * rest);
            Turn(Joint.ArmR, breath * 0.6f, 0, breath * 1.4f);
            Turn(Joint.ArmL, breath * 0.6f, 0, -breath * 1.4f);
            Turn(Joint.ForeR, Wander(0.4f, 13) * 3 * rest, 0, 0);
            Turn(Joint.ForeL, Wander(0.4f, 17) * 3 * rest, 0, 0);
        }

        /// <summary>A slow, never repeating value between about -1 and 1.</summary>
        float Wander(float speed, float channel) => (Mathf.PerlinNoise(_clock * speed + _seed, channel + _seed) - 0.5f) * 2.4f;

        /// <summary>The upper body of a walk or a run. The arms swing against the legs, each part a little after the one before.</summary>
        void ApplyGait()
        {
            if (_walk < 0.01f) return;
            float Swing(float late) => Mathf.Cos((_feet.Phase - late) * 2 * Mathf.PI);
            float twist = Swing(0), arm = Swing(0.02f), fore = Swing(0.07f), twice = Mathf.Cos((_feet.Phase - _feet.Duty * 0.5f) * 4 * Mathf.PI);
            float w = _walk, reach = Mathf.Lerp(20, 40, _run) * armSwing * w;
            bool isArmed = RunningStance != null;
            Turn(Joint.Hips, 0, -twist * (5 + 6 * _run) * w, Swing(_feet.Duty * 0.5f) * (3 - _run) * w);
            Turn(Joint.Chest, (2 + 8 * _run + twice * (1 + 1.5f * _run)) * w, twist * (10 + 13 * _run) * w, -Swing(_feet.Duty * 0.5f) * 2 * w);
            Turn(Joint.ArmL, -(arm + 0.12f) * reach, 0, -5 * _run * w);
            Turn(Joint.ForeL, -(8 + 62 * _run + Mathf.Max(-0.4f, fore) * (14 + 16 * _run)) * w * armSwing, 0, 0);
            float carried = isArmed ? 0.4f : 1;
            Turn(Joint.ArmR, (arm - 0.12f) * reach * carried, 0, 5 * _run * w * carried);
            Turn(Joint.ForeR, -(8 + 62 * _run + Mathf.Max(-0.4f, -fore) * (14 + 16 * _run)) * w * armSwing * carried, 0, 0);
            Turn(Joint.HandR, -fore * 6 * w, 0, 0);
            Turn(Joint.HandL, fore * 6 * w, 0, 0);
        }

        void ApplyAction(ref Vector3 hips, float dt)
        {
            if (_action == null) return;
            _actionTime += dt;
            float length = _action[^1].Time;
            if (_actionTime >= length && !_holdLast)
            {
                _action = null;
                return;
            }
            for (int i = 0; i < _target.Length; i++)
            {
                // The hips start a move and the hand ends it.
                var (a, b, t) = Between(_actionTime + Follows[i].Lead, Follows[i]);
                if (!a.Used[i] && !b.Used[i]) continue;
                Quaternion from = a.Used[i] ? a.Rotations[i] : _target[i], to = b.Used[i] ? b.Rotations[i] : _target[i];
                _target[i] = Quaternion.SlerpUnclamped(from, to, t);
            }
            var (start, end, share) = Between(_actionTime + 0.04f, Follows[(int)Joint.Hips]);
            hips = Vector3.LerpUnclamped(start.HipOffset, end.HipOffset, share);
        }

        /// <summary>When a joint reaches a key. Its part of a stroke starts and ends at times of its own.</summary>
        float TimeOf(int key, in Follow joint)
        {
            float time = _action[key].Time;
            if (_action[key].IsStroke) return Mathf.Lerp(_action[key - 1].Time, time, joint.To);
            if (key + 1 < _action.Length && _action[key + 1].IsStroke) return Mathf.LerpUnclamped(time, _action[key + 1].Time, joint.From);
            // Held for as long as the whole body holds it.
            if (key > 0 && _action[key - 1].IsStroke && _action[key - 1].Pose == _action[key].Pose) return time - _action[key - 1].Time + TimeOf(key - 1, joint);
            return time;
        }

        (Pose from, Pose to, float share) Between(float time, in Follow joint)
        {
            time = Mathf.Min(time, _action[^1].Time);
            int next = 1;
            while (next < _action.Length - 1 && TimeOf(next, joint) < time) next++;
            PoseKey a = _action[next - 1], b = _action[next];
            // Nothing alive stops dead in a held pose: it goes on a little, slower and slower.
            if (next > 1 && a.Pose == b.Pose) return (_action[next - 2].Pose, b.Pose, 1 + 0.09f * (1 - Mathf.Exp(-5 * (time - TimeOf(next - 1, joint)))));
            return (a.Pose, b.Pose, Ease.InOut(Mathf.InverseLerp(TimeOf(next - 1, joint), TimeOf(next, joint), time)));
        }

        /// <summary>Leans into a start, back into a stop and inward in a turn.</summary>
        void Balance()
        {
            Vector3 pull = body.transform.InverseTransformDirection(_velocity - _lag);
            pull.y = 0;
            float angle = Mathf.Min(pull.magnitude * 3.4f, 15) * (IsActing ? 0.4f : 1);
            var lean = Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, pull));
            _target[(int)Joint.Hips] = Quaternion.Slerp(Quaternion.identity, lean, 0.45f) * _target[(int)Joint.Hips];
            _target[(int)Joint.Chest] = Quaternion.Slerp(Quaternion.identity, lean, 0.55f) * _target[(int)Joint.Chest];
        }

        void Chain(Quaternion[] local)
        {
            _facing[0] = local[0];
            for (int i = 1; i < local.Length; i++) _facing[i] = _facing[(int)Parents[i]] * local[i];
        }

        /// <summary>The head turns first, keeps level while the body moves, and finds what the figure looks at.</summary>
        void LookAhead(float dt)
        {
            var goal = new Vector3(0, Mathf.Clamp(_yawSpeed * 0.10f, -38, 38), 0.55f * Mathf.Max(_walk, Mathf.Clamp01(Mathf.Abs(_yawSpeed) / 90)));
            if (LookTarget)
            {
                Vector3 local = transform.InverseTransformDirection(LookTarget.position - body[Bone.Head].position);
                goal.x = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25, 25);
                goal.y = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -62, 62);
                goal.z = 0.75f;
            }
            else if (IsActing) goal.z = 0;
            if (_snapAll) (_look, _lookSpeed) = (goal, Vector3.zero);
            else Spring.Follow(ref _look, ref _lookSpeed, goal, 1.9f, 0.95f, dt);
            float weight = Mathf.Clamp01(_look.z);
            // The shoulders come along for part of the way.
            ref var chest = ref _facing[(int)Joint.Chest];
            if (!IsActing) chest = Quaternion.Euler(0, _look.y * 0.18f * weight, 0) * chest;
            ref var head = ref _facing[(int)Joint.Head];
            head = Quaternion.Slerp(head, Quaternion.Euler(_look.x, _look.y, 0), weight);
        }

        // ------------------------------------------------------------ legs

        void MoveFeet(Vector3 standing, float dt)
        {
            var root = body.transform;
            var wish = new Footwork.Wish
            {
                root = root.position, velocity = _velocity, yaw = root.eulerAngles.y, legLength = body.LegLength, halfWidth = body.HalfWidth,
                isActing = IsActing, isLoose = IsLeaping,
            };
            (wish.rightGround, wish.rightYaw, wish.rightLift, wish.rightPitch) = FootOfPose(0, standing);
            (wish.leftGround, wish.leftYaw, wish.leftLift, wish.leftPitch) = FootOfPose(1, standing);
            if (_snapFeet) _feet.Reset(wish);
            _snapFeet = false;
            _feet.Step(wish, dt);
        }

        /// <summary>Turns the leg angles of a pose into a place on the ground. A raised heel leaves the ball of the foot down.</summary>
        (Vector3 ground, float yaw, float lift, float pitch) FootOfPose(int side, Vector3 hips)
        {
            var (ankle, _) = body.Trace(side, _facing, hips);
            Vector3 thigh = _facing[(int)(side == 0 ? Joint.LegR : Joint.LegL)] * Vector3.forward;
            Vector3 shin = _facing[(int)(side == 0 ? Joint.ShinR : Joint.ShinL)] * Vector3.forward;
            Vector3 ahead = new Vector2(thigh.x, thigh.z).sqrMagnitude > new Vector2(shin.x, shin.z).sqrMagnitude ? thigh : shin;
            float yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            float pitch = Footwork.PitchFor(ankle.y, body.AnkleHeight);
            var (flat, _) = Footwork.Ankle(new Footwork.Foot { yaw = yaw, pitch = pitch }, body.AnkleHeight);
            Vector3 ground = new(ankle.x - flat.x, 0, ankle.z - flat.z);
            return (body.transform.TransformPoint(ground), body.transform.eulerAngles.y + yaw, Mathf.Max(0, ankle.y - flat.y), pitch);
        }

        void Show(Vector3 standing, float dt)
        {
            float leg = body.LegLength;
            // A walk rises over the standing foot; a run sinks onto it and flies between steps.
            float over = Mathf.Cos((_feet.Phase - _feet.Duty * 0.5f) * 4 * Mathf.PI);
            float bob = Mathf.Lerp(0.017f, -0.034f, _run) * over;
            float side = Mathf.Cos((_feet.Phase - _feet.Duty * 0.5f) * 2 * Mathf.PI) * Mathf.Lerp(0.022f, 0.010f, _run);
            Vector3 walking = body.HipsHome + new Vector3(side, -0.030f - 0.030f * _run + bob, 0) * leg;
            Vector3 goal = Vector3.Lerp(standing, walking, _walk);
            goal.x += Wander(0.23f, 0) * 0.014f * leg * (1 - _walk);
            goal.y -= Mathf.Min(0.012f * (_velocity - _lag).magnitude, 0.06f) * leg;
            if (_snapAll) (_hips, _hipsSpeed) = (goal, Vector3.zero);
            else Spring.Follow(ref _hips, ref _hipsSpeed, goal, _action != null ? 7.5f : Mathf.Lerp(2.4f, 7, _walk), 0.8f, dt);

            var right = Target(_feet.Right, 0, ref _rightKnee, dt);
            var left = Target(_feet.Left, 1, ref _leftKnee, dt);
            float ceiling = 9, lowest = body.HipsHome.y * 0.42f;
            if (!IsLeaping)
            {
                if (_feet.Right.HoldsWeight) ceiling = Mathf.Min(ceiling, body.HighestHips(0, _facing[0], _hips, right.ankle));
                if (_feet.Left.HoldsWeight) ceiling = Mathf.Min(ceiling, body.HighestHips(1, _facing[0], _hips, left.ankle));
            }
            // Down at once, or a leg would stretch; up smoothly.
            _ceiling = ceiling < _ceiling || _snapAll ? Mathf.Max(lowest, ceiling) : Mathf.Lerp(_ceiling, Mathf.Min(ceiling, _ceiling + 0.3f), Ease.Damp(16, dt));
            Vector3 hips = _hips;
            hips.y = Mathf.Min(hips.y, _ceiling);
            float tip = body.PelvisTip(_facing, hips, right, left);
            _tip = _snapAll ? tip : Mathf.Lerp(_tip, tip, Ease.Damp(12, dt));
            body.Apply(_facing, hips, right, left, _tip);

            _sway.Step(body, dt, _snapAll);
            _block ??= new MaterialPropertyBlock();
            foreach (var part in body.Swaying)
            {
                part.GetPropertyBlock(_block);
                _sway.Write(_block);
                part.SetPropertyBlock(_block);
            }
        }

        Body.FootTarget Target(in Footwork.Foot foot, int side, ref Vector3 knee, float dt)
        {
            var root = body.transform;
            var (ankle, facing) = Footwork.Ankle(foot, body.AnkleHeight);
            facing = Quaternion.Inverse(root.rotation) * facing;
            // Walking knees point where the feet do; a pose aims its own.
            Vector3 ahead = facing * Vector3.forward;
            ahead.y = 0;
            Vector3 aim = Vector3.Slerp(_facing[(int)(side == 0 ? Joint.LegR : Joint.LegL)] * Vector3.forward, ahead.normalized, _walk);
            knee = _snapAll ? aim : Vector3.Slerp(knee, aim, Ease.Damp(18, dt));
            return new Body.FootTarget { ankle = root.InverseTransformPoint(ankle), facing = facing, knee = knee };
        }

        void Turn(Joint joint, float x, float y, float z) => _target[(int)joint] *= Quaternion.Euler(x, y, z);
    }
}
