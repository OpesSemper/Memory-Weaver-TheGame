using System;
using MemoryWeaver.Game;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    /// <summary>
    /// Plays the demo through the same input path as a person: walks, talks, picks choices, dodges when the
    /// enemy strikes and attacks from the side of the white line.
    /// </summary>
    public sealed class DemoPilot : MonoBehaviour
    {
        /// <summary>In a build with the pilot: -pilot Story|NewCharacter|Fight, last choice, seconds per screen.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartFromCommandLine()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "-pilot");
            if (at < 0) return;
            var pilot = new GameObject("Pilot").AddComponent<DemoPilot>();
            pilot.LastChoice = int.Parse(arguments[at + 2]);
            pilot.Patience = float.Parse(arguments[at + 3], System.Globalization.CultureInfo.InvariantCulture);
            pilot._startMode = Enum.Parse<StartMode>(arguments[at + 1]);
            pilot.gameObject.AddComponent<DemoMeter>();
        }

        StartMode? _startMode;
        GameDirector _director;
        EnemyController _enemy;
        PlayerController _player;
        float _nextAttack, _nextRead;
        int _strikes;

        bool WillParry => _strikes % 2 == 0;

        /// <summary>Which option to take at the last choice of the story.</summary>
        public int LastChoice { get; set; }
        /// <summary>When false the pilot stands still in fights, so the player loses.</summary>
        public bool Fights { get; set; } = true;
        /// <summary>When false the pilot leaves dialogue and choices to someone else.</summary>
        public bool Reads { get; set; } = true;
        /// <summary>Seconds each screen stays up before the pilot moves on, for taking pictures.</summary>
        public float Patience { get; set; }
        public int Hits { get; private set; }
        public int LineHits { get; private set; }
        public int TimesHit { get; private set; }
        public int TimesEvaded { get; private set; }
        public int TimesParried { get; private set; }
        public int TimesForgotten { get; private set; }

        void Start()
        {
            _director = FindAnyObjectByType<GameDirector>();
            _enemy = FindAnyObjectByType<EnemyController>();
            _player = FindAnyObjectByType<PlayerController>();
            _enemy.StrikeStarted += OnStrike;
            _director.Encounter.EnemyWasHit += hit =>
            {
                Hits++;
                if (hit.OnLine) LineHits++;
            };
            _director.Encounter.PlayerWasHit += _ => TimesHit++;
            _director.Encounter.PlayerEvaded += _ => TimesEvaded++;
            _director.Encounter.PlayerParried += _ => TimesParried++;
            if (_startMode is { } mode) StartCoroutine(StartSoon(mode));
        }

        System.Collections.IEnumerator StartSoon(StartMode mode)
        {
            yield return new WaitForSeconds(2);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-settings") >= 0) _director.Hud.ShowPause(true, fromTitle: true);
            else _director.Hud.RequestStart(mode);
        }

        void Update()
        {
            var input = _director.Input;
            input.ScriptedMove = input.ScriptedLook = Vector2.zero;
            if (Reads && Time.time >= _nextRead)
            {
                _nextRead = Time.time + Patience;
                Read();
            }
            if (_director.WalkGoal is { } goal) Walk(goal);
            else if (_director.Encounter.IsFighting && Fights) Fight();
        }

        void Read()
        {
            _director.Hud.Continue();
            if (_director.Creation.Panel.IsOpen) Create();
            var choices = _director.Hud.OpenChoices;
            if (choices.Count == 0 || _director.EndingShown != null) return;
            if (choices.Count == 1 && _director.Encounter.PlayerForgotten) TimesForgotten++;
            bool isLast = _director.Runner.Current.id == "fight3";
            ((Action)choices[Mathf.Min(isLast ? LastChoice : 0, choices.Count - 1)].userData)();
        }

        /// <summary>Takes the last option of every category on screen, then goes on.</summary>
        void Create()
        {
            var panel = _director.Creation.Panel;
            foreach (string category in panel.Open)
                if (category != CharacterOptions.Name) panel.Pick(category, panel.Options[category][^1].id);
            panel.Finish(CreatorStep.Next);
        }

        void Walk(Vector3 goal)
        {
            Vector3 toGoal = Flat(goal - _player.Mover.Position);
            // The bench is reached from the front, so aim at the person, not through things.
            Steer(toGoal);
            LookToward(toGoal);
            if (toGoal.magnitude < 2f) _director.TalkRequested = true;
        }

        void Fight()
        {
            Vector3 enemy = _enemy.Mover.Position;
            Vector3 toEnemy = Flat(enemy - _player.Mover.Position);
            LookToward(toEnemy);
            var line = _enemy.WeakLine;
            bool rightSide = !line.IsRevealed || line.IsHitFrom(_player.Mover.Position);
            if (rightSide && toEnemy.magnitude < 2.2f)
            {
                Steer(toEnemy * 0.2f);
                // A swing cannot be broken off at once, so it waits for the blow like a careful player.
                bool isWaiting = WillParry && _enemy.State == EnemyState.Windup;
                if (isWaiting || Time.time < _nextAttack) return;
                _director.Input.QueueAttack();
                _nextAttack = Time.time + 0.2f;
                return;
            }
            Vector3 stand = line.IsRevealed ? enemy + Flat(line.WorldDirection).normalized * 1.7f : enemy;
            Vector3 toStand = Flat(stand - _player.Mover.Position);
            // Go around the enemy, not through it.
            if (!rightSide && toEnemy.magnitude < 2.6f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, toEnemy.normalized);
                if (Vector3.Dot(side, toStand) < 0) side = -side;
                toStand = side - toEnemy.normalized * (toEnemy.magnitude < 1.6f ? 0.5f : 0);
            }
            Steer(toStand);
        }

        void OnStrike()
        {
            if (!Fights || !_director.Encounter.IsFighting) return;
            // Takes turns, so every run uses both defences.
            if (WillParry) _director.Input.QueueParry();
            else _director.Input.QueueDodge();
            _strikes++;
        }

        void Steer(Vector3 direction)
        {
            Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(_director.CameraRig.Forward)) * direction;
            _director.Input.ScriptedMove = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1);
        }

        void LookToward(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.01f) return;
            float turn = Vector3.SignedAngle(_director.CameraRig.Forward, direction, Vector3.up);
            float most = 260 * Time.deltaTime;
            _director.Input.ScriptedLook = new Vector2(Mathf.Clamp(turn * 6 * Time.deltaTime, -most, most), 0);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
