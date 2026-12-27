using System;
using MemoryWeaver.Combat;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Turns input into movement and swings. Combo and dodge timing come from the Rust rules.</summary>
    [RequireComponent(typeof(Mover))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Rules (sent to the Rust library)")]
        [SerializeField] CombatConfig combat = CombatConfig.Default;

        [Header("Movement")]
        [SerializeField] float runSpeed = 5.4f;
        [SerializeField] float walkSpeed = 3.0f;
        [SerializeField] float acceleration = 14f;
        [SerializeField] float turnSpeed = 720f;
        [SerializeField] float dodgeDistance = 4.2f;
        [SerializeField] float[] lungePerSwing = { 0.75f, 0.85f, 1.35f };

        [Header("Aim")]
        [SerializeField] float reach = 2.5f;
        [SerializeField] float swingHalfAngle = 78f;
        [Tooltip("A swing bends toward a visible enemy inside this angle. 0 leaves aiming fully manual.")]
        [SerializeField] float aimAssistAngle = 32f;
        [SerializeField] float stopDistance = 1.25f;

        CombatSession _session;
        CombatSnapshot _snapshot;
        GameInput _input;
        CameraRig _camera;
        Encounter _encounter;
        Vector3 _velocity, _actionDirection;
        uint _lastSwing, _lastHitSwing;
        CombatAction _lastAction;
        float _knockback;
        Vector3 _knockDirection;
        int _stunTicks;

        public event Action<uint> Swung;
        public event Action Dodged;
        public event Action ParryStarted;

        public Mover Mover { get; private set; }
        public Figure Figure => Mover.Figure;
        public CombatSnapshot Snapshot => _snapshot;
        public CombatConfig Config => combat;
        public bool HasControl { get; set; }
        /// <summary>Sword out, attacks and dodges allowed.</summary>
        public bool InCombat { get; private set; }

        public void Initialise(GameInput input, CameraRig cameraRig, Encounter encounter)
        {
            _input = input;
            _camera = cameraRig;
            _encounter = encounter;
        }

        public void SetCombat(bool value)
        {
            InCombat = value;
            Figure.Stance = value ? Poses.Guard : Poses.Calm;
            Figure.WeaponShown = value;
        }

        public void ResetRules()
        {
            _session?.Dispose();
            _session = new CombatSession(combat);
            _snapshot = default;
            _lastSwing = _lastHitSwing = 0;
            _lastAction = CombatAction.Idle;
            _stunTicks = 0;
            _knockback = 0;
            _velocity = Vector3.zero;
            Figure.Stop();
        }

        public HitResult ResolveHit(uint step, bool onWeakLine, CombatTarget target) => _session.ResolveHit(step, onWeakLine, target);

        /// <summary>Asks the rules what a blow does right now, and plays the answer of a parry.</summary>
        public Defence ReceiveBlow()
        {
            var defence = _session.ReceiveBlow();
            if (defence == Defence.Parried) Figure.Play(Poses.Deflect);
            return defence;
        }

        public void TakeHit(Vector3 from, float force)
        {
            _knockDirection = Mover.Position - from;
            _knockDirection.y = 0;
            _knockDirection.Normalize();
            _knockback = force;
            _stunTicks = 20;
            ResetSwing();
            Figure.Play(Poses.Hurt);
        }

        void ResetSwing()
        {
            _session.Dispose();
            _session = new CombatSession(combat);
            _snapshot = default;
            _lastSwing = _lastHitSwing = 0;
            _lastAction = CombatAction.Idle;
        }

        void Awake()
        {
            Mover = GetComponent<Mover>();
            _session = new CombatSession(combat);
        }

        void OnDestroy() => _session?.Dispose();

        void Update()
        {
            if (HasControl) _input?.Collect();
        }

        void FixedUpdate()
        {
            if (_input == null) return;
            if (_encounter.IsHeld)
            {
                Figure.Paused = true;
                Mover.Hold();
                return;
            }
            Figure.Paused = false;

            var (attack, dodge, parry) = _input.TakePresses();
            bool acting = HasControl && InCombat && _stunTicks == 0;
            _snapshot = _session.Step(attack && acting, dodge && acting, parry && acting);
            if (_stunTicks > 0) _stunTicks--;

            Vector3 wish = HasControl && _stunTicks == 0 ? _camera.Flatten(_input.Move) : Vector3.zero;
            if (_snapshot.swingId != _lastSwing) BeginSwing(wish);
            if (_snapshot.action == CombatAction.Dodge && (_lastAction != CombatAction.Dodge || _snapshot.tick == 0)) BeginDodge(wish);
            if (_snapshot.action == CombatAction.Parry && (_lastAction != CombatAction.Parry || _snapshot.tick == 0)) BeginParry();
            _lastAction = _snapshot.action;

            Vector3 velocity = _snapshot.action switch
            {
                CombatAction.Attack => SwingVelocity(),
                CombatAction.Dodge => DodgeVelocity(),
                CombatAction.Parry => _velocity = Vector3.zero,
                _ => RunVelocity(wish),
            };
            if (_knockback > 0.05f)
            {
                velocity += _knockDirection * _knockback;
                _knockback *= 0.86f;
            }
            Mover.Step(velocity);
            if (_snapshot.IsHitActive && _snapshot.swingId != _lastHitSwing) TryHit();
        }

        void BeginSwing(Vector3 wish)
        {
            _lastSwing = _snapshot.swingId;
            Vector3 aim = wish.sqrMagnitude > 0.04f ? wish.normalized : _camera.Forward;
            if (_encounter.EnemyIsTargetable)
            {
                Vector3 toEnemy = _encounter.EnemyPosition - Mover.Position;
                toEnemy.y = 0;
                if (toEnemy.magnitude < reach + 1.6f && Vector3.Angle(aim, toEnemy) < aimAssistAngle) aim = toEnemy.normalized;
            }
            _actionDirection = aim;
            Mover.FaceNow(aim);
            Figure.Play(Poses.Attack(_snapshot.comboStep, combat.Attack(_snapshot.comboStep)));
            Swung?.Invoke(_snapshot.comboStep);
        }

        void BeginDodge(Vector3 wish)
        {
            _actionDirection = wish.sqrMagnitude > 0.04f ? wish.normalized : -Mover.Forward;
            // A back-step keeps facing the enemy; any other dodge turns into its direction.
            if (wish.sqrMagnitude > 0.04f) Mover.FaceNow(_actionDirection);
            Figure.Play(Poses.Dodge(combat.dodgeTicks / 60f));
            Dodged?.Invoke();
        }

        void BeginParry()
        {
            // The guard always turns to the enemy, so the only skill asked for is timing.
            if (_encounter.EnemyIsTargetable) Mover.FaceNow(_encounter.EnemyPosition - Mover.Position);
            Figure.Play(Poses.Parry(combat.parryWindow / 60f, combat.parryTicks / 60f));
            ParryStarted?.Invoke();
        }

        Vector3 SwingVelocity()
        {
            _velocity = Vector3.zero;
            var timing = combat.Attack(_snapshot.comboStep);
            uint moving = timing.startup + timing.active;
            if (_snapshot.tick >= moving) return Vector3.zero;
            if (_encounter.EnemyIsTargetable)
            {
                Vector3 toEnemy = _encounter.EnemyPosition - Mover.Position;
                toEnemy.y = 0;
                if (toEnemy.magnitude < stopDistance && Vector3.Dot(toEnemy, _actionDirection) > 0) return Vector3.zero;
            }
            float t = _snapshot.tick / (float)moving;
            // The step starts slow and lands with the blade; the curve integrates to 1.
            float curve = 3f * t * t;
            return _actionDirection * (lungePerSwing[_snapshot.comboStep] * curve / (moving / 60f));
        }

        Vector3 DodgeVelocity()
        {
            float t = _snapshot.tick / (float)combat.dodgeTicks;
            float curve = 3f * (1 - t) * (1 - t);
            Vector3 velocity = _actionDirection * (dodgeDistance * curve / (combat.dodgeTicks / 60f));
            _velocity = Vector3.ClampMagnitude(velocity, runSpeed);
            return velocity;
        }

        Vector3 RunVelocity(Vector3 wish)
        {
            Vector3 target = wish * (InCombat ? runSpeed : walkSpeed);
            _velocity = Vector3.Lerp(_velocity, target, Ease.Damp(acceleration, Time.fixedDeltaTime));
            if (wish.sqrMagnitude > 0.01f) Mover.TurnToward(wish, turnSpeed);
            return _velocity;
        }

        void TryHit()
        {
            if (!_encounter.EnemyIsTargetable) return;
            Vector3 toEnemy = _encounter.EnemyPosition - Mover.Position;
            toEnemy.y = 0;
            if (toEnemy.magnitude > reach || Vector3.Angle(Mover.Forward, toEnemy) > swingHalfAngle) return;
            _lastHitSwing = _snapshot.swingId;
            _encounter.PlayerHit(_snapshot.comboStep);
        }
    }
}
