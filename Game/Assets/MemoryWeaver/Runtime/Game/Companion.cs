using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Eren stays behind the player, away from the enemy, and reveals weak lines with magic.</summary>
    [RequireComponent(typeof(Mover))]
    public sealed class Companion : MonoBehaviour
    {
        [SerializeField] float followDistance = 2.4f;
        [SerializeField] float combatDistance = 4.6f;
        [SerializeField] float speed = 5f;
        [SerializeField] float acceleration = 15f;
        [SerializeField] int castTicks = 22;
        [SerializeField] int lineTicks = 300;
        [SerializeField] int restTicks = 120;
        [SerializeField] LineRenderer thread;

        static readonly float[] Sides = { -70f, 70f, 0f, -110f, 110f };

        readonly System.Random _random = new(11);
        Encounter _encounter;
        Vector3 _velocity;
        int _ticks, _lastSide = -1;
        bool _supporting, _lineUp, _catchingUp;
        float _threadLife;

        public event Action Casting;

        public Mover Mover { get; private set; }
        public Figure Figure => Mover.Figure;
        /// <summary>Walks after the player when true; stands where it was placed when false.</summary>
        public bool Following { get; set; }

        public void Initialise(Encounter encounter) => _encounter = encounter;

        public void Bind(LineRenderer castThread) => thread = castThread;

        public void SetSupport(bool value)
        {
            _supporting = value;
            _ticks = restTicks - 40;
            _lineUp = false;
            if (_encounter.Enemy.WeakLine) _encounter.Enemy.WeakLine.Hide();
        }

        public void PlayCast()
        {
            Figure.Play(Poses.Cast);
            Casting?.Invoke();
        }

        void Awake() => Mover = GetComponent<Mover>();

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
            _velocity = Vector3.MoveTowards(_velocity, Following ? FollowVelocity() : Vector3.zero, acceleration * Time.fixedDeltaTime);
            Mover.Step(_velocity);
            if (_supporting) Support();
        }

        void Update()
        {
            _threadLife = Mathf.MoveTowards(_threadLife, 0, Time.deltaTime * 1.6f);
            thread.enabled = _threadLife > 0.01f;
            if (!thread.enabled) return;
            thread.widthMultiplier = 0.10f * _threadLife;
            Vector3 from = Figure.HandPosition;
            Vector3 to = _encounter.Enemy.Mover.VisualPosition + Vector3.up * 1.3f;
            for (int i = 0; i < thread.positionCount; i++)
            {
                float t = i / (thread.positionCount - 1f);
                float sway = Mathf.Sin(t * Mathf.PI) * 0.35f;
                thread.SetPosition(i, Vector3.Lerp(from, to, t) + new Vector3(
                    Mathf.Sin(t * 9 + Time.time * 11) * sway, Mathf.Cos(t * 7 + Time.time * 8) * sway, 0));
            }
        }

        Vector3 FollowVelocity()
        {
            Vector3 player = _encounter.PlayerPosition;
            Vector3 goal;
            if (_encounter.IsFighting)
            {
                Vector3 away = player - _encounter.EnemyPosition;
                away.y = 0;
                goal = player + away.normalized * combatDistance;
                goal = _encounter.ClampToArena(goal);
                Mover.TurnToward(_encounter.EnemyPosition - Mover.Position, 420);
            }
            else
            {
                Vector3 back = Mover.Position - player;
                back.y = 0;
                goal = player + back.normalized * followDistance;
                if (back.magnitude > followDistance + 0.4f) Mover.TurnToward(-back, 420);
            }
            Vector3 toGoal = goal - Mover.Position;
            toGoal.y = 0;
            // Walks up to the place, and then waits until there is a few steps' way to go again.
            _catchingUp = toGoal.magnitude > (_catchingUp ? 0.25f : 0.9f);
            return _catchingUp ? Vector3.ClampMagnitude(toGoal * 2.2f, speed) : Vector3.zero;
        }

        void Support()
        {
            _ticks++;
            var line = _encounter.Enemy.WeakLine;
            if (!_lineUp)
            {
                if (_ticks == restTicks) PlayCast();
                if (_ticks < restTicks + castTicks) return;
                int side;
                do side = _random.Next(Sides.Length); while (side == _lastSide);
                _lastSide = side;
                line.Reveal(Sides[side]);
                _threadLife = 1;
                _lineUp = true;
                _ticks = 0;
                _encounter.LineRevealed();
            }
            else if (_ticks >= lineTicks)
            {
                line.Hide();
                _lineUp = false;
                _ticks = 0;
            }
        }
    }
}
