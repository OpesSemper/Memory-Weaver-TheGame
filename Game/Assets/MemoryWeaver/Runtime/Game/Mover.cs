using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Moves a character on fixed ticks and draws it smoothly between them.</summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class Mover : MonoBehaviour
    {
        const float Gravity = -18f;
        // Metres per second lost each second by someone pushed over the floor: always, and per metre per second.
        const float Grip = 14f, Drag = 4f;
        // Kilograms, newtons from the legs at a stand, and the speed at which walking behind a load gives no more force.
        const float Mass = 60f, LegForce = 260f, PushingPace = 2.4f;
        // Metres per second: what a dodge or a lunge counts as when it hits something loose. And what is won back each second after that.
        const float HardestKnock = 6f, Recovery = 12f;
        const float TurnTime = 0.055f;

        [SerializeField] Transform visual;
        [Tooltip("None for a creature, which moves by its clips.")]
        [SerializeField] Figure figure;

        CharacterController _controller;
        Vector3 _from, _to, _slide, _wanted;
        float _yawFrom, _yawTo, _yawShown, _yawSpeed, _fall;
        // Behind a load: the way it is pushed, the speed that is left for that, and the tick of the last touch.
        Vector3 _loadWay;
        float _loadPace = float.MaxValue, _touchedAt = -1;
        Rigidbody _load;

        public Figure Figure => figure;
        public Vector3 Position => _to;
        public Vector3 VisualPosition => visual.position;
        public float Yaw => _yawTo;
        /// <summary>Over the ground, after walls and pushes.</summary>
        public Vector3 Velocity { get; private set; }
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
            float far = (position - _to).magnitude;
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;
            _from = _to = position;
            _yawFrom = _yawTo = _yawShown = yaw;
            _fall = _yawSpeed = 0;
            _slide = Velocity = Vector3.zero;
            _loadPace = float.MaxValue;
            if (figure)
            {
                figure.Velocity = Vector3.zero;
                if (far > 0.5f) figure.Snap(all: far > 2);
            }
            Draw(1f);
        }

        /// <summary>A blow or a shove. Friction with the floor ends it.</summary>
        public void Push(Vector3 velocity)
        {
            velocity.y = 0;
            _slide = velocity;
        }

        /// <summary>Advances one fixed tick.</summary>
        public void Step(Vector3 planarVelocity)
        {
            _from = _to;
            _yawFrom = _yawTo;
            _fall = _controller.isGrounded ? -1f : _fall + Gravity * Time.fixedDeltaTime;
            _wanted = SlowedByLoad(planarVelocity + _slide);
            _controller.Move((_wanted + Vector3.up * _fall) * Time.fixedDeltaTime);
            _slide = Vector3.MoveTowards(_slide, Vector3.zero, (Grip + Drag * _slide.magnitude) * Time.fixedDeltaTime);
            _to = transform.position;
            Vector3 moved = _to - _from;
            moved.y = 0;
            Velocity = moved / Time.fixedDeltaTime;
            if (figure) figure.Velocity = Velocity;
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

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            // The rules may turn someone at once; the body still needs a moment to come around.
            if (Time.deltaTime > 0)
                _yawShown = Mathf.SmoothDampAngle(_yawShown, Mathf.LerpAngle(_yawFrom, _yawTo, t), ref _yawSpeed, TurnTime, float.MaxValue, Time.deltaTime);
            Draw(t);
        }

        void Draw(float t) => visual.SetPositionAndRotation(Vector3.Lerp(_from, _to, t), Quaternion.Euler(0, _yawShown, 0));

        /// <summary>Someone who ran into a thing has given it part of their speed, and gets that back over a few steps.</summary>
        Vector3 SlowedByLoad(Vector3 velocity)
        {
            float ahead = Vector3.Dot(velocity, _loadWay);
            if (ahead <= _loadPace)
            {
                _loadPace = float.MaxValue;
                return velocity;
            }
            velocity -= _loadWay * (ahead - _loadPace);
            if (Time.fixedTime - _touchedAt > 0.1f) _loadPace += Recovery * Time.fixedDeltaTime;
            return velocity;
        }

        /// <summary>
        /// A CharacterController moves nothing by itself, so walking into a loose thing pushes it here: the two share
        /// their momentum, and then the legs push on, with less force the faster it goes.
        /// </summary>
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var thing = hit.rigidbody;
            if (!thing || thing.isKinematic || hit.moveDirection.y < -0.5f) return;
            // One Move can report the same thing more than once, and its speed only changes after the tick.
            if (thing == _load && _touchedAt == Time.fixedTime) return;
            Vector3 way = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z).normalized;
            float pace = Vector3.Dot(_wanted, way), closing = Mathf.Min(pace, HardestKnock) - Vector3.Dot(thing.linearVelocity, way);
            if (closing <= 0) return;
            (_load, _touchedAt, _loadWay) = (thing, Time.fixedTime, way);
            float shared = closing * Mass * thing.mass / (Mass + thing.mass);
            float legs = LegForce * Mathf.Clamp01(1 - pace / PushingPace) * Time.fixedDeltaTime;
            _loadPace = Mathf.Max(0, pace - shared / Mass) + legs / Mass;
            // Legs push low. A push up where the round body touches would only tip the thing over.
            Vector3 at = new(hit.point.x, Mathf.Min(hit.point.y, thing.worldCenterOfMass.y), hit.point.z);
            thing.AddForceAtPosition(way * shared, at, ForceMode.Impulse);
        }
    }
}
