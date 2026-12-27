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
    /// Stand-in body made of simple parts and posed in code. The Blender characters replace it,
    /// so the rest of the game only uses the public members below.
    /// </summary>
    public sealed class Figure : MonoBehaviour
    {
        const float BlendIn = 0.05f, BlendOut = 0.16f;

        [SerializeField] Transform[] joints;
        [SerializeField] float legLength = 0.9f;
        [SerializeField] float strideLength = 2.3f;
        [SerializeField] float armSwing = 1f;
        [SerializeField] float hunch;
        [SerializeField] Renderer[] renderers;
        [SerializeField] GameObject weapon;
        [SerializeField] Transform blade;

        readonly Quaternion[] _current = new Quaternion[Pose.JointCount];
        readonly Quaternion[] _target = new Quaternion[Pose.JointCount];
        MaterialPropertyBlock _block;
        Vector3 _hipHome, _hipOffset;
        PoseKey[] _action;
        float _actionTime, _actionWeight, _gait, _speed, _clock, _vanish, _flash;
        bool _holdLast;

        static readonly int VanishId = Shader.PropertyToID("_Vanish");
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        public float Speed { get; set; }
        public bool Paused { get; set; }
        public Pose Stance { get; set; } = Poses.Calm;
        public Transform LookTarget { get; set; }
        public Transform Blade => blade;
        public Vector3 HandPosition => this[Joint.HandL].position;
        public Vector3 StrikingHand => this[Joint.HandR].position;

        Transform this[Joint joint] => joints[(int)joint];

        /// <summary>0 is solid, 1 is gone.</summary>
        public float Vanish
        {
            get => _vanish;
            set
            {
                _vanish = value;
                _block ??= new MaterialPropertyBlock();
                foreach (var part in renderers)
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
                if (weapon) weapon.SetActive(value);
            }
        }

        public void Bind(Transform[] jointTransforms, float leg, float stride, float swing, float bend,
            Renderer[] parts, GameObject heldWeapon, Transform bladeTip)
        {
            joints = jointTransforms;
            legLength = leg;
            strideLength = stride;
            armSwing = swing;
            hunch = bend;
            renderers = parts;
            weapon = heldWeapon;
            blade = bladeTip;
        }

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
            _hipHome = this[Joint.Hips].localPosition;
            for (int i = 0; i < _current.Length; i++) _current[i] = Quaternion.identity;
        }

        void SetFlash(float value)
        {
            _flash = value;
            _block ??= new MaterialPropertyBlock();
            foreach (var part in renderers)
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
                if (Paused) this[Joint.Hips].localPosition = _hipHome + _hipOffset * legLength + Vector3.right * (Mathf.Sin(Time.time * 190) * 0.05f * _flash);
            }
            float dt = Paused ? 0 : Time.deltaTime;
            if (dt <= 0) return;
            _clock += dt;
            _speed = Mathf.Lerp(_speed, Speed, Ease.Damp(14, dt));
            _gait += _speed / strideLength * dt * Mathf.PI * 2;

            Vector3 hips = Vector3.zero;
            ApplyStance(ref hips);
            ApplyGait(ref hips);
            float blend = Ease.Damp(22, dt);
            ApplyAction(ref hips, dt);
            for (int i = 0; i < _current.Length; i++)
            {
                // Actions are authored to the tick, so they drive joints directly; the rest is damped.
                bool driven = _action != null && _actionWeight > 0.98f;
                _current[i] = driven ? _target[i] : Quaternion.Slerp(_current[i], _target[i], blend);
                joints[i].localRotation = _current[i];
            }
            _hipOffset = Vector3.Lerp(_hipOffset, hips, _action != null ? Ease.Damp(40, dt) : blend);
            this[Joint.Hips].localPosition = _hipHome + _hipOffset * legLength;
            LookAtTarget();
        }

        void ApplyStance(ref Vector3 hips)
        {
            float breath = Mathf.Sin(_clock * 2.1f);
            for (int i = 0; i < _target.Length; i++)
                _target[i] = Stance.Used[i] ? Stance.Rotations[i] : Quaternion.identity;
            hips = Stance.HipOffset + Vector3.up * (breath * 0.006f);
            Turn(Joint.Chest, breath * 1.2f + hunch, 0, 0);
            Turn(Joint.ArmR, 0, 0, breath * 1.5f);
            Turn(Joint.ArmL, 0, 0, -breath * 1.5f);
            Turn(Joint.Head, -hunch * 0.6f, 0, 0);
        }

        void ApplyGait(ref Vector3 hips)
        {
            float amount = Mathf.Clamp01(_speed / 1.2f);
            if (amount < 0.02f) return;
            float run = Mathf.Clamp01((_speed - 2f) / 3f);
            float s = Mathf.Sin(_gait), c = Mathf.Cos(_gait);
            float swing = Mathf.Lerp(24, 46, run);
            Blend(Joint.LegR, Quaternion.Euler(-s * swing, 0, 0), amount);
            Blend(Joint.LegL, Quaternion.Euler(s * swing, 0, 0), amount);
            Blend(Joint.ShinR, Quaternion.Euler(Mathf.Max(0, c) * Mathf.Lerp(38, 88, run) + 6, 0, 0), amount);
            Blend(Joint.ShinL, Quaternion.Euler(Mathf.Max(0, -c) * Mathf.Lerp(38, 88, run) + 6, 0, 0), amount);
            Turn(Joint.ArmL, -s * swing * 0.9f * armSwing * amount, 0, 0);
            Turn(Joint.ArmR, s * swing * 0.55f * armSwing * amount, 0, 0);
            Turn(Joint.ForeL, -Mathf.Lerp(12, 62, run) * amount * armSwing, 0, 0);
            Turn(Joint.Chest, Mathf.Lerp(2, 11, run) * amount, s * 7 * amount, 0);
            hips += Vector3.up * ((Mathf.Abs(c) - 0.6f) * Mathf.Lerp(0.02f, 0.055f, run) * amount);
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
            var head = this[Joint.Head];
            Vector3 local = transform.InverseTransformDirection(LookTarget.position - head.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -62, 62);
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25, 25);
            var look = transform.rotation * Quaternion.Euler(pitch, yaw, 0);
            head.rotation = Quaternion.Slerp(head.rotation, look, 0.75f);
        }

        void Turn(Joint joint, float x, float y, float z) => _target[(int)joint] *= Quaternion.Euler(x, y, z);

        void Blend(Joint joint, Quaternion rotation, float weight) =>
            _target[(int)joint] = Quaternion.Slerp(_target[(int)joint], rotation, weight);
    }
}
