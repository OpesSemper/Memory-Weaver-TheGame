using System;
using System.Collections;
using MemoryWeaver.Combat;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Owns the fight: who can hit whom, what a hit does, and when a phase is over.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Encounter : MonoBehaviour
    {
        [SerializeField] int playerMax = 100;
        [SerializeField] int enemyArmour = 130;
        [SerializeField] int enemyHealth = 260;
        [SerializeField] int phaseTwoEndsAt = 120;
        [SerializeField] int[] hitStopTicks = { 3, 3, 7 };
        [SerializeField] Bounds arena = new(Vector3.zero, new Vector3(10.4f, 6f, 16f));

        CombatTarget _enemyTarget;
        int _playerLeft, _hold;
        bool _suspended, _enemyHidden;

        public PlayerController Player { get; private set; }
        public EnemyController Enemy { get; private set; }
        public Companion Companion { get; private set; }

        /// <summary>Step, on the weak line, contact point.</summary>
        public event Action<uint, bool, Vector3> EnemyWasHit;
        public event Action<Vector3> PlayerWasHit;
        public event Action ArmourBroke;
        public event Action WeakLineShown;

        public bool IsHeld => _hold > 0 || _suspended;
        public bool IsFighting { get; private set; }
        public bool EnemyIsTargetable => IsFighting && !_enemyHidden;
        public Vector3 EnemyPosition => Enemy.Mover.Position;
        public Vector3 PlayerPosition => Player.Mover.Position;
        public float PlayerShare => _playerLeft / (float)playerMax;
        public float ArmourShare => _enemyTarget.armour / (float)enemyArmour;
        public float HealthShare => _enemyTarget.health / (float)enemyHealth;
        public bool PlayerForgotten => _playerLeft <= 0;

        public void Initialise(PlayerController player, EnemyController enemy, Companion companion)
        {
            Player = player;
            Enemy = enemy;
            Companion = companion;
            Restore(1);
        }

        /// <summary>Freezes every actor, for choices that stop time.</summary>
        public void Suspend(bool value) => _suspended = value;

        public void Restore(int phase)
        {
            _playerLeft = playerMax;
            _enemyTarget = new CombatTarget { health = enemyHealth, armour = phase == 1 ? enemyArmour : 0 };
            _hold = 0;
            _suspended = false;
            _enemyHidden = false;
        }

        /// <summary>Runs until the phase goal is met or the player is forgotten.</summary>
        public IEnumerator Fight(int phase)
        {
            IsFighting = true;
            Player.SetCombat(true);
            Player.HasControl = true;
            Enemy.Tempo = phase == 1 ? 1f : 1.35f;
            Enemy.SetScripted(false);
            Companion.Following = true;
            Companion.SetSupport(phase == 1);
            while (!PlayerForgotten && !(phase == 1 ? _enemyTarget.armour <= 0 : _enemyTarget.health <= phaseTwoEndsAt))
                yield return null;
            StopFight();
        }

        public void StopFight()
        {
            IsFighting = false;
            Player.HasControl = false;
            Enemy.SetScripted(true);
            Companion.SetSupport(false);
        }

        public void HideEnemy(bool hidden) => _enemyHidden = hidden;

        /// <summary>For verification only: brings the current phase to its goal.</summary>
        public void ForcePhaseGoal()
        {
            if (_enemyTarget.armour > 0) BreakArmour();
            else _enemyTarget.health = phaseTwoEndsAt;
        }

        public void PlayerHit(uint step)
        {
            bool onLine = Enemy.WeakLine.IsHitFrom(PlayerPosition);
            var result = Player.ResolveHit(step, onLine, _enemyTarget);
            _enemyTarget = result.target;
            Vector3 toPlayer = (PlayerPosition - EnemyPosition).normalized;
            Vector3 contact = EnemyPosition + toPlayer * 0.4f + Vector3.up * 1.25f;
            _hold = hitStopTicks[Mathf.Min((int)step, hitStopTicks.Length - 1)] + (onLine ? 2 : 0);
            Enemy.Push(-toPlayer, step == 2 ? 6f : 2.2f);
            if (step == 2 && onLine) Enemy.Stagger(50);
            else Enemy.Flinch();
            EnemyWasHit?.Invoke(step, onLine, contact);
            if (result.BrokeArmour) BreakArmour();
        }

        /// <summary>Returns false when the player dodged through the blow.</summary>
        public bool EnemyHit(int damage, float force)
        {
            if (!IsFighting || Player.IsInvulnerable) return false;
            _playerLeft = Mathf.Max(0, _playerLeft - damage);
            _hold = 4;
            Player.TakeHit(EnemyPosition, force);
            PlayerWasHit?.Invoke(PlayerPosition + Vector3.up * 1.2f);
            return true;
        }

        /// <summary>A scripted blow that always lands but never ends the fight.</summary>
        public void ScriptedHit(int damage)
        {
            _playerLeft = Mathf.Max(1, _playerLeft - damage);
            Player.TakeHit(PlayerPosition - Player.Mover.Forward, 8f);
            PlayerWasHit?.Invoke(PlayerPosition + Vector3.up * 1.2f);
        }

        public void LineRevealed() => WeakLineShown?.Invoke();

        public Vector3 ClampToArena(Vector3 point)
        {
            point.x = Mathf.Clamp(point.x, arena.min.x, arena.max.x);
            point.z = Mathf.Clamp(point.z, arena.min.z, arena.max.z);
            return point;
        }

        void BreakArmour()
        {
            _enemyTarget.armour = 0;
            _hold = 14;
            Enemy.ShoulderMarked = true;
            Enemy.WeakLine.Hide();
            Enemy.Stagger(80);
            ArmourBroke?.Invoke();
        }

        void FixedUpdate()
        {
            // Runs before the actors on every tick.
            if (_hold > 0) _hold--;
        }
    }
}
