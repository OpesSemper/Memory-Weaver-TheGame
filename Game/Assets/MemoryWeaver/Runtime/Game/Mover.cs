using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Moves a character on fixed ticks and draws it smoothly between them.</summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class Mover : MonoBehaviour
    {
        const float Gravity = -18f;

        [SerializeField] Transform visual;
        [SerializeField] Figure figure;

        CharacterController _controller;
        Vector3 _from, _to;
        float _yawFrom, _yawTo, _fall;

        public Figure Figure => figure;
        public Vector3 Position => _to;
        public Vector3 VisualPosition => visual.position;
        public float Yaw => _yawTo;
        public Vector3 Forward => Quaternion.Euler(0, _yawTo, 0) * Vector3.forward;
        public float Radius => _controller.radius;
        public float Height => _controller.height;

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            Warp(transform.position, transform.eulerAngles.y);
        }

        public void Bind(Transform visualRoot, Figure visualFigure)
        {
            visual = visualRoot;
            figure = visualFigure;
        }

        public void Warp(Vector3 position, float yaw)
        {
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;
            _from = _to = position;
            _yawFrom = _yawTo = yaw;
            _fall = 0;
            Draw(1f);
        }

        /// <summary>Advances one fixed tick.</summary>
        public void Step(Vector3 planarVelocity)
        {
            _from = _to;
            _yawFrom = _yawTo;
            _fall = _controller.isGrounded ? -1f : _fall + Gravity * Time.fixedDeltaTime;
            _controller.Move((planarVelocity + Vector3.up * _fall) * Time.fixedDeltaTime);
            _to = transform.position;
            Vector3 moved = _to - _from;
            moved.y = 0;
            figure.Speed = moved.magnitude / Time.fixedDeltaTime;
        }

        /// <summary>Holds still for a tick, for hit-stop and frozen time.</summary>
        public void Hold()
        {
            _from = _to;
            _yawFrom = _yawTo;
        }

        public void TurnToward(Vector3 direction, float degreesPerSecond)
        {
            direction.y = 0;
            if (direction.sqrMagnitude < 1e-4f) return;
            float target = Quaternion.LookRotation(direction).eulerAngles.y;
            _yawTo = Mathf.MoveTowardsAngle(_yawTo, target, degreesPerSecond * Time.fixedDeltaTime);
        }

        public void FaceNow(Vector3 direction)
        {
            TurnToward(direction, 1e6f);
            _yawFrom = _yawTo;
        }

        public void IgnoreCollisionWith(Mover other) =>
            Physics.IgnoreCollision(GetComponent<CharacterController>(), other.GetComponent<CharacterController>());

        void Update() => Draw(Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime));

        void Draw(float t) => visual.SetPositionAndRotation(
            Vector3.Lerp(_from, _to, t), Quaternion.Euler(0, Mathf.LerpAngle(_yawFrom, _yawTo, t), 0));
    }
}
