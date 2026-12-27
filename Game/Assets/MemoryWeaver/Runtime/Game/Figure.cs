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

        public PoseKey(float time, Pose pose)
        {
            Time = time;
            Pose = pose;
        }
    }

    /// <summary>
    /// Poses a character in code, so moves stay on the ticks of the combat rules: a stance, a gait over it,
    /// timed actions over both, and a look toward a target. The <see cref="Body"/> shows the result.
    /// </summary>
    public sealed class Figure : MonoBehaviour
    {
        const float BlendIn = 0.05f, BlendOut = 0.16f;

        // How far the hips may sink, in leg lengths, for the feet to reach the floor. Little of it leaves a run its airborne moments.
        const float SinkStanding = 1, SinkWalking = 0.07f, SinkRunning = 0.085f;

        /// <summary>The joint each joint hangs from, in the order of <see cref="Joint"/>.</summary>
        static readonly Joint[] Parents =
        {
            Joint.Hips, Joint.Hips, Joint.Chest, Joint.Chest, Joint.ArmR, Joint.ForeR, Joint.Chest, Joint.ArmL, Joint.ForeL,
            Joint.Hips, Joint.LegR, Joint.Hips, Joint.LegL,
        };

        [SerializeField] Body body;
        [Tooltip("Metres for two steps, in leg lengths, at a walk and at a run.")]
        [SerializeField] float walkStride = 1.75f, runStride = 3.3f;
        [SerializeField] float armSwing = 1f;
        [Tooltip("A body in a Resources folder outside the repository. Without that file the body in the scene stays.")]
        [SerializeField] string localBody = "";

        readonly Quaternion[] _current = new Quaternion[Pose.JointCount];
        readonly Quaternion[] _target = new Quaternion[Pose.JointCount];
        readonly Quaternion[] _facing = new Quaternion[Pose.JointCount];
        MaterialPropertyBlock _block;
        Vector3 _hipOffset;
        PoseKey[] _action;
        float _actionTime, _actionWeight, _gait, _run, _speed, _clock, _vanish, _flash;
        bool _holdLast;

        static readonly int VanishId = Shader.PropertyToID("_Vanish");
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        public float Speed { get; set; }
        public bool Paused { get; set; }
        public Pose Stance { get; set; } = Poses.Calm;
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
        public void Play(PoseKey[] action, bool holdLast = false)
        {
            _action = action;
            _actionTime = 0;
            _holdLast = holdLast;
        }

        public void Stop() => _action = null;

        void Awake()
        {
            for (int i = 0; i < _current.Length; i++) _current[i] = Quaternion.identity;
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
            float dt = Paused ? 0 : Time.deltaTime;
            if (dt <= 0) return;
            _clock += dt;
            _speed = Mathf.Lerp(_speed, Speed, Ease.Damp(14, dt));
            _run = Mathf.Clamp01((_speed - 2f) / 3f);
            _gait += _speed / (Mathf.Lerp(walkStride, runStride, _run) * body.LegLength) * dt * Mathf.PI * 2;

            Vector3 hips = Vector3.zero;
            ApplyStance(ref hips);
            ApplyGait();
            float blend = Ease.Damp(22, dt);
            ApplyAction(ref hips, dt);
            for (int i = 0; i < _current.Length; i++)
            {
                // Actions are authored to the tick, so they drive joints directly; the rest is damped.
                bool driven = _action != null && _actionWeight > 0.98f;
                _current[i] = driven ? _target[i] : Quaternion.Slerp(_current[i], _target[i], blend);
                _facing[i] = i == 0 ? _current[i] : _facing[(int)Parents[i]] * _current[i];
            }
            _hipOffset = Vector3.Lerp(_hipOffset, hips, _action != null ? Ease.Damp(40, dt) : blend);
            LookAtTarget();
            float moving = Mathf.Clamp01(_speed / 1.2f) * (1 - _actionWeight);
            body.Apply(_facing, _hipOffset, Mathf.Lerp(SinkStanding, Mathf.Lerp(SinkWalking, SinkRunning, _run), moving));
        }

        void ApplyStance(ref Vector3 hips)
        {
            float breath = Mathf.Sin(_clock * 2.1f);
            for (int i = 0; i < _target.Length; i++)
                _target[i] = Stance.Used[i] ? Stance.Rotations[i] : Quaternion.identity;
            hips = Stance.HipOffset + Vector3.up * (breath * 0.006f);
            Turn(Joint.Chest, breath * 1.2f, 0, 0);
            Turn(Joint.ArmR, 0, 0, breath * 1.5f);
            Turn(Joint.ArmL, 0, 0, -breath * 1.5f);
        }

        void ApplyGait()
        {
            float amount = Mathf.Clamp01(_speed / 1.2f);
            if (amount < 0.02f) return;
            float s = Mathf.Sin(_gait), c = Mathf.Cos(_gait);
            float swing = 25 + 21 * _run;
            Blend(Joint.LegR, Quaternion.Euler(-s * swing - 6 * _run, 0, 0), amount);
            Blend(Joint.LegL, Quaternion.Euler(s * swing - 6 * _run, 0, 0), amount);
            Blend(Joint.ShinR, Quaternion.Euler(Mathf.Max(0, c) * (42 + 46 * _run) + 7 + 5 * _run, 0, 0), amount);
            Blend(Joint.ShinL, Quaternion.Euler(Mathf.Max(0, -c) * (42 + 46 * _run) + 7 + 5 * _run, 0, 0), amount);
            Turn(Joint.ArmL, -s * swing * 0.95f * armSwing * amount, 0, 0);
            Turn(Joint.ArmR, s * swing * 0.55f * armSwing * amount, 0, 0);
            Turn(Joint.ForeL, -(12 + 52 * _run) * amount * armSwing, 0, 0);
            Turn(Joint.ForeR, -(8 + 22 * _run) * amount * armSwing, 0, 0);
            Turn(Joint.Hips, 0, -s * (4 + 5 * _run) * amount, c * 1.5f * amount);
            Turn(Joint.Chest, (2 + 11 * _run) * amount, s * (8 + 8 * _run) * amount, 0);
            Turn(Joint.Head, -(1 + 7 * _run) * amount, -s * (4 + 3 * _run) * amount, 0);
        }

        void ApplyAction(ref Vector3 hips, float dt)
        {
            if (_action == null)
            {
                _actionWeight = 0;
                return;
            }
            _actionTime += dt;
            float length = _action[^1].Time;
            if (_actionTime >= length && !_holdLast)
            {
                _action = null;
                _actionWeight = 0;
                return;
            }
            float time = Mathf.Min(_actionTime, length);
            int next = 1;
            while (next < _action.Length - 1 && _action[next].Time < time) next++;
            var a = _action[next - 1];
            var b = _action[next];
            float t = Ease.InOut(Mathf.InverseLerp(a.Time, b.Time, time));
            _actionWeight = Mathf.Clamp01(_actionTime / BlendIn);
            if (!_holdLast) _actionWeight *= Mathf.Clamp01((length - _actionTime) / BlendOut);
            for (int i = 0; i < _target.Length; i++)
            {
                if (!a.Pose.Used[i] && !b.Pose.Used[i]) continue;
                Quaternion from = a.Pose.Used[i] ? a.Pose.Rotations[i] : _target[i];
                Quaternion to = b.Pose.Used[i] ? b.Pose.Rotations[i] : _target[i];
                _target[i] = Quaternion.Slerp(_target[i], Quaternion.Slerp(from, to, t), _actionWeight);
            }
            hips = Vector3.Lerp(hips, Vector3.Lerp(a.Pose.HipOffset, b.Pose.HipOffset, t), _actionWeight);
        }

        void LookAtTarget()
        {
            if (!LookTarget) return;
            Vector3 local = transform.InverseTransformDirection(LookTarget.position - body[Bone.Head].position);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -62, 62);
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25, 25);
            ref var head = ref _facing[(int)Joint.Head];
            head = Quaternion.Slerp(head, Quaternion.Euler(pitch, yaw, 0), 0.75f);
        }

        void Turn(Joint joint, float x, float y, float z) => _target[(int)joint] *= Quaternion.Euler(x, y, z);

        void Blend(Joint joint, Quaternion rotation, float weight) =>
            _target[(int)joint] = Quaternion.Slerp(_target[(int)joint], rotation, weight);
    }
}
