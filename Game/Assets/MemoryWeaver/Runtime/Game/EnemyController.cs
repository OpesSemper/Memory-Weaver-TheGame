using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    public enum EnemyState { Scripted, Stalk, Windup, Strike, Recover, Stagger }

    /// <summary>Stalks the player, telegraphs, then strikes. Every timer counts fixed ticks.</summary>
    [RequireComponent(typeof(Mover))]
    public sealed class EnemyController : MonoBehaviour
    {
        [Serializable]
        sealed class Strike
        {
            public int windup = 36;
            public int active = 8;
            public int recover = 44;
            public float reach = 2.7f;
            public float halfAngle = 80f;
            public float dash;
            public int damage = 16;
            public float force = 7f;
        }

        [SerializeField] float stalkSpeed = 2.3f;
        [SerializeField] float turnSpeed = 260f;
        [SerializeField] float swipeRange = 2.5f;
        [SerializeField] float lungeRange = 7.5f;
        [SerializeField] int minPause = 34;
        [SerializeField] int maxPause = 74;
        [SerializeField] Strike swipe = new();
        [SerializeField] Strike lunge = new() { windup = 42, active = 16, recover = 60, reach = 1.7f, halfAngle = 60, dash = 6.5f, damage = 24, force = 10f };
        [SerializeField] WeakLine weakLine;
        [SerializeField] GameObject shoulderMark;

        /// <summary>How long before the blow the glint shows. Long enough to react, not only to guess.</summary>
        public const int GlintTicks = 16;

        readonly System.Random _random = new(7);
        Encounter _encounter;
        Strike _strike;
        Vector3 _push;
        int _ticks, _pause, _staggerTicks, _circle = 1;
        bool _spent, _open;

        public event Action WindupStarted;
        /// <summary>The moment to get ready for a parry.</summary>
        public event Action Glinted;
        public event Action StrikeStarted;

        public Mover Mover { get; private set; }
        public Figure Figure => Mover.Figure;
        public EnemyState State { get; private set; } = EnemyState.Scripted;
        public WeakLine WeakLine => weakLine;
        /// <summary>Thrown off balance by a parry: until it recovers, every hit counts as one on the weak line.</summary>
        public bool IsOpen => _open && State == EnemyState.Stagger;
        /// <summary>1 is normal. Higher values shorten pauses and windups.</summary>
        public float Tempo { get; set; } = 1f;

        public bool ShoulderMarked
        {
            set => shoulderMark.SetActive(value);
        }

        public void Initialise(Encounter encounter) => _encounter = encounter;

        public void Bind(WeakLine line, GameObject mark)
        {
            weakLine = line;
            shoulderMark = mark;
        }

        public void SetScripted(bool scripted)
        {
            Enter(scripted ? EnemyState.Scripted : EnemyState.Stalk);
            if (scripted) Figure.Speed = 0;
        }

        public void Push(Vector3 direction, float force) => _push = direction.normalized * force;

        public void Stagger(int ticks)
        {
            _staggerTicks = ticks;
            _open = false;
            Enter(EnemyState.Stagger);
            Figure.Play(Poses.Stagger);
        }

        public void Open(int ticks)
        {
            Stagger(ticks);
            _open = true;
        }

        /// <summary>A light hit only shakes the enemy when it is not already committed to a strike.</summary>
        public void Flinch()
        {
            if (State is EnemyState.Stalk or EnemyState.Recover) Figure.Play(Poses.EnemyHurt);
        }

        void Awake()
        {
            Mover = GetComponent<Mover>();
            Figure.Stance = Poses.Looming;
        }

        void FixedUpdate()
        {
            if (_encounter == null) return;
            if (_encounter.IsHeld)
            {
                Figure.Paused = true;
                Mover.Hold();
                return;
            }
            Figure.Paused = false;
            _ticks++;
            Vector3 velocity = State switch
            {
                EnemyState.Stalk => Stalk(),
                EnemyState.Windup => Windup(),
                EnemyState.Strike => StrikeStep(),
                EnemyState.Recover => After(_strike.recover),
                EnemyState.Stagger => After(_staggerTicks),
                _ => Vector3.zero,
            };
            velocity += _push;
            _push *= 0.84f;
            Mover.Step(velocity);
        }

        Vector3 Stalk()
        {
            Vector3 toPlayer = ToPlayer();
            float distance = toPlayer.magnitude;
            Mover.TurnToward(toPlayer, turnSpeed);
            if (_ticks >= _pause / Tempo)
            {
                if (distance < swipeRange) Begin(swipe, Poses.SwipeWindup);
                else if (distance < lungeRange && distance > 3.6f && _ticks > _pause / Tempo + 30) Begin(lunge, Poses.LungeWindup);
            }
            Vector3 forward = toPlayer.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * _circle;
            float close = Mathf.Clamp((distance - swipeRange * 0.85f) / 1.5f, -0.7f, 1f);
            return (forward * close + side * 0.45f) * (stalkSpeed * Mathf.Lerp(1f, 1.25f, Tempo - 1f));
        }

        void Begin(Strike strike, PoseKey[] windup)
        {
            _strike = strike;
            _spent = false;
            Enter(EnemyState.Windup);
            Figure.Play(windup, holdLast: true);
            WindupStarted?.Invoke();
        }

        Vector3 Windup()
        {
            int length = Mathf.RoundToInt(_strike.windup / Mathf.Sqrt(Tempo));
            if (_ticks == length - GlintTicks) Glinted?.Invoke();
            // It stops tracking just before the blow, which is the window to dodge.
            if (_ticks < length - 9) Mover.TurnToward(ToPlayer(), turnSpeed * 0.8f);
            if (_ticks >= length)
            {
                Enter(EnemyState.Strike);
                Figure.Play(_strike == lunge ? Poses.Lunge : Poses.Swipe);
                StrikeStarted?.Invoke();
            }
            return Vector3.zero;
        }

        Vector3 StrikeStep()
        {
            if (!_spent && _ticks > 2)
            {
                Vector3 toPlayer = ToPlayer();
                if (toPlayer.magnitude < _strike.reach && Vector3.Angle(Mover.Forward, toPlayer) < _strike.halfAngle)
                {
                    // One blow, one outcome: dodging it is not undone when the safe ticks run out.
                    _spent = true;
                    _encounter.EnemyHit(_strike.damage, _strike.force);
                    if (State != EnemyState.Strike) return Vector3.zero;     // parried
                }
            }
            if (_ticks >= _strike.active) Enter(EnemyState.Recover);
            float room = ToPlayer().magnitude;
            return _strike.dash > 0 && room > 1.1f ? Mover.Forward * (_strike.dash / (_strike.active / 60f)) : Mover.Forward * 1.5f;
        }

        Vector3 After(int length)
        {
            if (_ticks >= length) Enter(EnemyState.Stalk);
            return Vector3.zero;
        }

        void Enter(EnemyState state)
        {
            State = state;
            _ticks = 0;
            if (state != EnemyState.Stalk) return;
            _pause = _random.Next(minPause, maxPause);
            _circle = _random.Next(2) == 0 ? 1 : -1;
        }

        Vector3 ToPlayer()
        {
            Vector3 v = _encounter.PlayerPosition - Mover.Position;
            v.y = 0;
            return v;
        }
    }
}
