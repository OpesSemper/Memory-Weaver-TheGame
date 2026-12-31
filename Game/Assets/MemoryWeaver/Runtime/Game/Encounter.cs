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
        [Tooltip("Ticks everyone holds still: glance, normal, critical, devastating.")]
        [SerializeField] int[] hitStopByTier = { 2, 3, 5, 9 };
        [SerializeField] int armourBreakStop = 8;
        [SerializeField] int parryStop = 7;
        [Tooltip("Ticks the enemy stays open after a parry.")]
        [SerializeField] int openTicks = 90;
        [SerializeField] Bounds arena = new(Vector3.zero, new Vector3(10.4f, 6f, 16f));

        CombatTarget _enemyTarget;
        int _playerLeft, _hold;
        bool _suspended, _enemyHidden;

        public PlayerController Player { get; private set; }
        public Foe Enemy { get; private set; }
        public Companion Companion { get; private set; }

        public event Action<HitInfo> EnemyWasHit;
        public event Action<Vector3> PlayerWasHit;
        /// <summary>A blow reached the player during the safe part of a dodge.</summary>
        public event Action<Vector3> PlayerEvaded;
        /// <summary>A blow was turned aside. The argument is where the weapons met.</summary>
        public event Action<Vector3> PlayerParried;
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

        /// <param name="goal">Health at which the last phase is over.</param>
        public void Bind(int goal, Bounds ground)
        {
            phaseTwoEndsAt = goal;
            arena = ground;
        }

        public void Initialise(PlayerController player, Foe enemy, Companion companion)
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

        /// <summary>The first cut comes from the right, the second from the left, and the third straight down.</summary>
        public static float CutTwist(uint step) => step == 0 ? -40 : step == 1 ? 40 : 0;

        public void PlayerHit(uint step)
        {
            bool onLine = Enemy.IsOpen || Enemy.WeakLine && Enemy.WeakLine.IsHitFrom(PlayerPosition);
            bool armoured = _enemyTarget.armour > 0;
            var result = Player.ResolveHit(step, onLine, _enemyTarget);
            _enemyTarget = result.target;
            Vector3 toPlayer = (PlayerPosition - EnemyPosition).normalized;
            Vector3 contact = EnemyPosition + toPlayer * 0.4f + Vector3.up * Enemy.HitHeight;
            var hit = new HitInfo(step, onLine, armoured, result.dealt, contact);
            _hold = hitStopByTier[(int)hit.Tier];
            if (step == 2 && onLine) Enemy.Stagger(50);
            else Enemy.Flinch();
            Enemy.Push(-toPlayer, Mathf.Lerp(1.2f, 6.5f, hit.Force), CutTwist(step));
            EnemyWasHit?.Invoke(hit);
            if (result.BrokeArmour) BreakArmour();
        }

        /// <summary>The enemy's blow reached the player, who takes it, dodges through it or turns it aside.</summary>
        public void EnemyHit(int damage, float force)
        {
            if (!IsFighting) return;
            switch (Player.ReceiveBlow())
            {
                case Defence.Evaded:
                    PlayerEvaded?.Invoke(PlayerPosition + Vector3.up * 1.1f);
                    return;
                case Defence.Parried:
                    Vector3 toEnemy = (EnemyPosition - PlayerPosition).normalized;
                    _hold = parryStop;
                    Enemy.Open(openTicks);
                    Enemy.Push(toEnemy, 4.5f);
                    PlayerParried?.Invoke(PlayerPosition + toEnemy * 0.7f + Vector3.up * 1.35f);
                    return;
            }
            _playerLeft = Mathf.Max(0, _playerLeft - damage);
            _hold = 4;
            Player.TakeHit(EnemyPosition, force);
            PlayerWasHit?.Invoke(PlayerPosition + Vector3.up * 1.2f);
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
            _hold = armourBreakStop;
            Enemy.ShoulderMarked = true;
            if (Enemy.WeakLine) Enemy.WeakLine.Hide();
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
