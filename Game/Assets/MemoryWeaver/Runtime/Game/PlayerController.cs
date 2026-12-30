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
        [Tooltip("Metres per second, gained and lost each second.")]
        [SerializeField] float acceleration = 26f, braking = 34f;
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
        uint _lastSwing, _lastHitSwing, _lastSweep;
        CombatAction _lastAction;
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
            Figure.RunningStance = value ? Poses.ArmedRun : null;
            Figure.WeaponShown = value;
        }

        public void ResetRules()
        {
            _session?.Dispose();
            _session = new CombatSession(combat);
            _snapshot = default;
            _lastSwing = _lastHitSwing = _lastSweep = 0;
            _lastAction = CombatAction.Idle;
            _stunTicks = 0;
            _velocity = Vector3.zero;
            Figure.Stop();
        }

        public HitResult ResolveHit(uint step, bool onWeakLine, CombatTarget target) => _session.ResolveHit(step, onWeakLine, target);

        /// <summary>Asks the rules what a blow does right now, and plays the answer of a parry.</summary>
        public Defence ReceiveBlow()
        {
            var defence = _session.ReceiveBlow();
            if (defence != Defence.Parried) return defence;
            Figure.Play(Poses.Deflect);
            Figure.Shove(-Mover.Forward, 0.5f);
            Mover.Push(-Mover.Forward * 2.4f);
            return defence;
        }

        public void TakeHit(Vector3 from, float force)
        {
            Vector3 away = Mover.Position - from;
            away.y = 0;
            away.Normalize();
            _velocity = Vector3.zero;
            _stunTicks = 20;
            ResetSwing();
            Mover.Push(away * force);
            Figure.Play(Poses.Hurt);
            Figure.Shove(away, force / 8);
        }

        void ResetSwing()
        {
            _session.Dispose();
            _session = new CombatSession(combat);
            _snapshot = default;
            _lastSwing = _lastHitSwing = _lastSweep = 0;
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
                CombatAction.Parry => Brake(),
                _ => RunVelocity(wish),
            };
            Mover.Step(velocity);
            if (_snapshot.IsHitActive && _snapshot.swingId != _lastSweep)
            {
                _lastSweep = _snapshot.swingId;
                LooseThing.Strike(Mover.Position, Mover.Forward, reach, swingHalfAngle, _snapshot.comboStep == 2 ? 1 : 0.7f, Encounter.CutTwist(_snapshot.comboStep));
                if (_snapshot.comboStep == 2) LooseThing.Shake(Mover.Position + Mover.Forward * 1.2f, 6, 0.3f);
            }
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
            // A run flows into the first swing instead of stopping dead.
            _velocity = aim * Mathf.Max(0, Vector3.Dot(_velocity, aim));
            Mover.FaceNow(aim);
            Figure.Play(Poses.Attack(_snapshot.comboStep, combat.Attack(_snapshot.comboStep)));
            Swung?.Invoke(_snapshot.comboStep);
        }

        void BeginDodge(Vector3 wish)
        {
            _actionDirection = wish.sqrMagnitude > 0.04f ? wish.normalized : -Mover.Forward;
            // A back-step keeps facing the enemy; any other dodge turns into its direction.
            bool isBackStep = wish.sqrMagnitude <= 0.04f;
            if (!isBackStep) Mover.FaceNow(_actionDirection);
            float seconds = combat.dodgeTicks / 60f;
            Figure.Play(Poses.Dodge(seconds, isBackStep), airborne: seconds * 0.62f);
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
            Brake();
            if (_encounter.EnemyIsTargetable)
            {
                Vector3 toEnemy = _encounter.EnemyPosition - Mover.Position;
                toEnemy.y = 0;
                if (toEnemy.magnitude < stopDistance && Vector3.Dot(toEnemy, _actionDirection) > 0) return _velocity = Vector3.zero;
            }
            var timing = combat.Attack(_snapshot.comboStep);
            uint moving = timing.startup + timing.active;
            if (_snapshot.tick >= moving) return _velocity;
            float t = _snapshot.tick / (float)moving;
            // The step starts slow and lands with the blade; the curve integrates to 1.
            float curve = 3f * t * t;
            return _velocity + _actionDirection * (lungePerSwing[_snapshot.comboStep] * curve / (moving / 60f));
        }

        Vector3 DodgeVelocity()
        {
            float t = _snapshot.tick / (float)combat.dodgeTicks;
            // A push-off, a flight at nearly one speed, and a landing. The curve integrates to 1.
            float curve = 1.5f * (1 - t * t);
            Vector3 velocity = _actionDirection * (dodgeDistance * curve / (combat.dodgeTicks / 60f));
            _velocity = Vector3.ClampMagnitude(velocity, runSpeed);
            return velocity;
        }

        Vector3 RunVelocity(Vector3 wish)
        {
            Vector3 target = wish * (InCombat ? runSpeed : walkSpeed);
            // Weight: speed builds up and runs out, and turning around costs both.
            float change = Vector3.Dot(target, _velocity) < 0 ? braking * 1.25f : target.sqrMagnitude < _velocity.sqrMagnitude ? braking : acceleration;
            _velocity = Vector3.MoveTowards(_velocity, target, change * Time.fixedDeltaTime);
            if (wish.sqrMagnitude > 0.01f) Mover.TurnToward(wish, turnSpeed);
            return _velocity;
        }

        Vector3 Brake() => _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, braking * Time.fixedDeltaTime);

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
