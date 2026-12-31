using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// A four-legged hunter. It circles the player, turns in, and pounces from afar or bites up close.
    /// It only ever walks the way it faces, because its paws cannot step sideways.
    /// </summary>
    public sealed class CreatureController : Foe
    {
        const float BiteRange = 1.65f, PounceNear = 2.4f, PounceFar = 4.3f;
        const float RunsAbove = 2.0f, WalksBelow = 1.6f;

        [SerializeField] CreatureBody body;
        [Tooltip("A body in a Resources folder outside the repository. Without that file the body in the scene stays.")]
        [SerializeField] string localBody = "";
        [SerializeField] float prowlSpeed = 1.3f, runSpeed = 5.2f;
        [SerializeField] float acceleration = 9f;
        [SerializeField] float turnSpeed = 170f;
        [Tooltip("Metres between it and the player while it circles.")]
        [SerializeField] float ring = 4f;
        [SerializeField] int minPause = 80, maxPause = 170;
        [Tooltip("Ticks after a flinch in which light hits do not shake it again.")]
        [SerializeField] int poise = 120;

        readonly System.Random _random = new(13);
        CreatureMoves _move;
        float _speed, _extra;
        int _ticks, _pause, _staggerTicks, _poiseLeft, _circle = 1, _blocked;
        bool _spent, _open;

        public override event Action WindupStarted, Glinted, StrikeStarted;

        public CreatureBody Body => body;
        public override bool IsOpen => _open && State == EnemyState.Stagger;
        public override float HitHeight => 0.8f;
        public override Vector3 StrikingPoint => body.Mouth.position;

        public void Bind(CreatureBody shownBody, string resource)
        {
            body = shownBody;
            localBody = resource;
        }

        public override void SetScripted(bool scripted)
        {
            Enter(scripted ? EnemyState.Scripted : EnemyState.Stalk);
            if (!scripted) return;
            _speed = 0;
            body.Play(CreatureClip.Idle, 0.25f);
        }

        public override void Push(Vector3 direction, float force, float twist = 0)
        {
            // In the air or with its jaws on the way, its own weight carries it on.
            if (State != EnemyState.Strike) Mover.Push(direction.normalized * (force * 0.7f));
        }

        public override void Stagger(int ticks)
        {
            _staggerTicks = ticks;
            _speed = 0;
            _open = false;
            Enter(EnemyState.Stagger);
            // Hit again while it reels, it stays down instead of jumping back to the start of the clip.
            if (body.Clip != CreatureClip.Hurt) body.Play(CreatureClip.Hurt, 0.05f);
        }

        public override void Open(int ticks)
        {
            Stagger(ticks);
            _open = true;
        }

        public override void Flinch()
        {
            if (_poiseLeft > 0 || State is not (EnemyState.Stalk or EnemyState.Recover)) return;
            _poiseLeft = poise;
            Stagger(Mathf.RoundToInt(CreatureMoves.HurtEnd * 60));
        }

        public override void Flash(float strength) => body.Flash(strength);

        protected override void Awake()
        {
            base.Awake();
            if (localBody.Length == 0) return;
            var local = Resources.Load<CreatureBody>(localBody);
            if (!local)
            {
                Debug.LogWarning($"No {localBody} in a Resources folder, so {name} keeps its stand-in body.");
                return;
            }
            var place = body.transform.parent;
            body.gameObject.SetActive(false);
            Destroy(body.gameObject);
            body = Instantiate(local, place);
        }

        void FixedUpdate()
        {
            if (Encounter == null) return;
            if (Encounter.IsHeld)
            {
                body.Hold();
                Mover.Hold();
                return;
            }
            _ticks++;
            if (_poiseLeft > 0) _poiseLeft--;
            Vector3 velocity = State switch
            {
                EnemyState.Stalk => Stalk(),
                EnemyState.Windup or EnemyState.Strike or EnemyState.Recover => Attack(),
                EnemyState.Stagger => Reel(),
                _ => Vector3.zero,
            };
            Mover.Step(velocity);
            body.Step(ClipRate());
        }

        Vector3 Stalk()
        {
            Vector3 toPlayer = ToPlayer(), way = toPlayer;
            float distance = toPlayer.magnitude, pace = prowlSpeed;
            if (_ticks >= _pause / Tempo)
            {
                if (Vector3.Angle(Mover.Forward, toPlayer) < 12)
                {
                    if (distance < BiteRange) return Begin(CreatureMoves.Bite);
                    // It comes out of its run first, because the leap starts from a stand.
                    if (distance > PounceNear && distance < PounceFar && _speed < RunsAbove) return Begin(CreatureMoves.Pounce);
                }
                if (distance > PounceFar) pace = runSpeed;
            }
            else
            {
                Vector3 forward = toPlayer.normalized;
                way = Vector3.Cross(Vector3.up, forward) * _circle + forward * Mathf.Clamp((distance - ring) / 1.5f, -1, 1);
                if (distance > ring + 3) pace = runSpeed;
                TurnBackAtWalls();
            }
            Mover.TurnToward(way, turnSpeed);
            // It slows down for a sharp turn, or it would run a wide curve.
            pace *= Mathf.Lerp(1, 0.4f, Vector3.Angle(Mover.Forward, way) / 90);
            _speed = Mathf.MoveTowards(_speed, pace, acceleration * Time.fixedDeltaTime);
            ShowGait();
            return Mover.Forward * _speed;
        }

        void TurnBackAtWalls()
        {
            _blocked = Mover.Velocity.magnitude < _speed * 0.4f ? _blocked + 1 : 0;
            if (_blocked < 20) return;
            _blocked = 0;
            _circle = -_circle;
        }

        /// <summary>What the paws do. A wall stops them, and a push does not make them run.</summary>
        float Pace => Mathf.Min(_speed, Mover.Velocity.magnitude);

        void ShowGait()
        {
            float speed = Pace;
            bool runs = speed > (body.Clip == CreatureClip.Run ? WalksBelow : RunsAbove);
            var gait = runs ? CreatureClip.Run : speed > 0.15f ? CreatureClip.Walk : CreatureClip.Idle;
            if (body.Clip != gait) body.Play(gait, 0.2f);
        }

        /// <summary>The paws keep up with the ground.</summary>
        float ClipRate()
        {
            if (body.Clip == CreatureClip.Walk) return Pace / CreatureMoves.WalkPace;
            if (body.Clip == CreatureClip.Run) return Pace / CreatureMoves.RunPace;
            if (body.Clip != CreatureClip.Hurt) return 1;
            float rest = (CreatureMoves.HurtEnd - CreatureMoves.ReelAt) * 60;
            return body.ClipTime >= CreatureMoves.ReelAt && _staggerTicks - _ticks > rest ? 0 : 1;
        }

        Vector3 Begin(CreatureMoves move)
        {
            _move = move;
            _spent = false;
            _speed = _extra = 0;
            Enter(EnemyState.Windup);
            body.Play(move.Clip, 0.12f);
            WindupStarted?.Invoke();
            return Vector3.zero;
        }

        Vector3 Attack()
        {
            float dt = Time.fixedDeltaTime, now = _ticks * dt;
            if (_ticks == _move.GlintTick) Glinted?.Invoke();
            // It stops tracking just before the blow, which is the window to dodge.
            if (now < _move.Warn - 0.15f) Mover.TurnToward(ToPlayer(), turnSpeed * 0.5f);
            if (State == EnemyState.Windup && now >= _move.Warn)
            {
                State = EnemyState.Strike;
                _extra = CreatureMoves.ExtraFor(ToPlayer().magnitude);
                StrikeStarted?.Invoke();
            }
            if (State == EnemyState.Strike && !_spent && now >= _move.HitFrom) TryHit();
            if (State == EnemyState.Stagger) return Vector3.zero;     // parried
            if (State == EnemyState.Strike && now > _move.HitTo) State = EnemyState.Recover;
            if (now >= _move.End) Enter(EnemyState.Stalk);
            if (_move != CreatureMoves.Pounce) return Vector3.zero;
            return Mover.Forward * ((CreatureMoves.Travel(now, _extra) - CreatureMoves.Travel(now - dt, _extra)) / dt);
        }

        void TryHit()
        {
            Vector3 toPlayer = ToPlayer();
            if (toPlayer.magnitude > _move.Reach || Vector3.Angle(Mover.Forward, toPlayer) > _move.HalfAngle) return;
            // One blow, one outcome: dodging it is not undone when the safe ticks run out.
            _spent = true;
            Encounter.EnemyHit(_move.Damage, _move.Force);
        }

        Vector3 Reel()
        {
            if (_ticks >= _staggerTicks) Enter(EnemyState.Stalk);
            return Vector3.zero;
        }

        void Enter(EnemyState state)
        {
            State = state;
            _ticks = _blocked = 0;
            if (state != EnemyState.Stalk) return;
            _pause = _random.Next(minPause, maxPause);
            _circle = _random.Next(2) == 0 ? 1 : -1;
        }
    }
}
