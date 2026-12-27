using MemoryWeaver.Combat;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Everything the player sees, hears and feels when something happens in a fight.
    /// It only listens to the rules and never changes a result.
    /// </summary>
    public sealed class FightFeedback : MonoBehaviour
    {
        static readonly float[] FlashByTier = { 0.2f, 0.45f, 0.6f, 0.75f };

        readonly ComboCounter _combo = new();
        PlayerController _player;
        EnemyController _enemy;
        Companion _companion;
        Encounter _encounter;
        CameraRig _camera;
        AudioDirector _sound;
        Effects _effects;
        Hud _hud;
        float _stepDistance, _slowLeft, _normalSpeed;
        Vector3 _lastStep;

        public ComboCounter Combo => _combo;

        public void Initialise(PlayerController player, EnemyController enemy, Companion companion, Encounter encounter,
            CameraRig cameraRig, AudioDirector sound, Effects effects, Hud hud)
        {
            _player = player;
            _enemy = enemy;
            _companion = companion;
            _encounter = encounter;
            _camera = cameraRig;
            _sound = sound;
            _effects = effects;
            _hud = hud;
            player.Swung += OnSwing;
            player.Dodged += () => sound.Play("sfx_player_move_dodge", Bus.Sfx, player.Mover.Position, 1, 0.03f);
            player.ParryStarted += () => sound.Play("sfx_weapon_sword_swing", Bus.Sfx, player.Mover.Position, 0.5f, 0.03f);
            enemy.WindupStarted += OnEnemyWindup;
            enemy.Glinted += OnGlint;
            enemy.StrikeStarted += () => sound.Play("sfx_enemy_body_attack", Bus.Sfx, enemy.Mover.Position);
            companion.Casting += OnCast;
            encounter.EnemyWasHit += OnEnemyHit;
            encounter.PlayerWasHit += OnPlayerHit;
            encounter.PlayerEvaded += OnEvaded;
            encounter.PlayerParried += OnParried;
            encounter.ArmourBroke += OnArmourBroke;
        }

        /// <summary>
        /// Slows the whole game for a moment, measured in real seconds.
        /// Only for solo play: in Co-Op every player's clock has to stay the same.
        /// </summary>
        public void Slow(float speed, float seconds)
        {
            if (Time.timeScale <= 0) return;
            if (_slowLeft <= 0) _normalSpeed = Time.timeScale;
            Time.timeScale = _normalSpeed * speed;
            _slowLeft = seconds;
        }

        /// <summary>Ends slow motion at once, so that pausing always starts from normal speed.</summary>
        public void EndSlow()
        {
            if (_slowLeft <= 0) return;
            _slowLeft = 0;
            Time.timeScale = _normalSpeed;
        }

        void Update()
        {
            if (_slowLeft > 0 && (_slowLeft -= Time.unscaledDeltaTime) <= 0)
            {
                _slowLeft = 0;
                Time.timeScale = _normalSpeed;
            }
            if (_encounter.IsFighting) _combo.Tick(Time.deltaTime);
            else _combo.Break();
            _hud.SetCombo(_combo.Count, _combo.Tier);
            Footsteps();
        }

        void OnSwing(uint step) =>
            _sound.Play(step == 2 ? "sfx_weapon_sword_finisher" : "sfx_weapon_sword_swing", Bus.Sfx, _player.Mover.Position, 1, 0.03f);

        void OnEnemyWindup()
        {
            _sound.Play("sfx_enemy_body_warn", Bus.Sfx, _enemy.Mover.Position);
            _sound.Duck(Bus.Ambience, -8, 0.6f);
            _sound.Duck(Bus.Music, -8, 0.6f);
        }

        void OnCast()
        {
            _sound.Play("sfx_eren_spell_cast", Bus.Sfx, _companion.Mover.Position);
            _sound.Play("vo_eren_a_effort", Bus.Voice, _companion.Mover.Position);
            _sound.Duck(Bus.Ambience, -12, 1.2f);
        }

        void OnEnemyHit(HitInfo hit)
        {
            Vector3 away = hit.At - (_player.Mover.Position + Vector3.up);
            _effects.Hit(hit.At, away, hit.OnLine, hit.Step == 2);
            _enemy.Figure.Flash(FlashByTier[(int)hit.Tier]);
            _hud.Damage(hit);
            _sound.Play("sfx_weapon_sword_hit", Bus.Sfx, hit.At, hit.Tier == HitTier.Glance ? 0.6f : 1, 0.03f);
            if (hit.OnLine) _sound.Play("syn_line_cut", Bus.Sfx, hit.At, 0.8f, 0.05f);
            if (hit.Step == 2) _sound.Play("sfx_enemy_body_hurt", Bus.Sfx, hit.At);
            _camera.Shake(Mathf.Lerp(0.06f, 0.55f, hit.Force));
            if (_combo.Hit()) _sound.Play("syn_combo_" + _combo.Tier, Bus.Ui, 0.8f);
        }

        void OnPlayerHit(Vector3 at)
        {
            _combo.Break();
            _effects.PlayerHurt(at);
            _effects.Memory(at, 12);
            _player.Figure.Flash(0.6f);
            _sound.Play("sfx_weapon_sword_hit", Bus.Sfx, at, 0.8f);
            _sound.Play("vo_eren_a_surprise", Bus.Voice, _companion.Mover.Position, 0.8f);
            _camera.Shake(0.7f);
        }

        void OnEvaded(Vector3 at)
        {
            _effects.Evade(at, _player.Mover.Forward);
            _player.Figure.Flash(0.35f);
            _sound.Play("syn_evade", Bus.Sfx, at);
            _hud.CallOut("หลบพ้น", 0.7f);
            Slow(0.3f, 0.28f);
        }

        void OnGlint()
        {
            Vector3 hand = _enemy.Figure.StrikingHand;
            _effects.Glint(hand, EnemyController.GlintTicks * Time.fixedDeltaTime);
            _sound.Play("syn_glint", Bus.Sfx, hand);
        }

        void OnParried(Vector3 at)
        {
            _effects.Parry(at, at - _player.Mover.Position);
            _enemy.Figure.Flash(0.6f);
            _sound.Play("syn_parry", Bus.Sfx, at, 1, 0.02f);
            _sound.Play("sfx_enemy_body_hurt", Bus.Sfx, at, 0.7f);
            _camera.Shake(0.4f);
            _hud.CallOut("ปัดสำเร็จ สวนกลับได้", 1.2f);
            Slow(0.3f, 0.35f);
        }

        void OnArmourBroke()
        {
            Vector3 at = _enemy.Mover.Position + Vector3.up * 1.4f;
            _effects.ArmourBreak(at);
            _enemy.Figure.Flash(0.75f);
            _sound.Play("syn_shatter", Bus.Sfx, at);
            _sound.Play("sfx_enemy_body_hurt", Bus.Sfx, at);
            _camera.Shake(1.1f);
            _hud.FlashScreen(0.2f);
            _hud.CallOut("เกราะแตกแล้ว", 1.6f);
            Slow(0.3f, 0.6f);
        }

        void Footsteps()
        {
            Vector3 position = _player.Mover.Position;
            Vector3 moved = position - _lastStep;
            moved.y = 0;
            _stepDistance += moved.magnitude;
            _lastStep = position;
            if (_player.Snapshot.action != CombatAction.Idle || _player.Figure.Speed < 0.6f) _stepDistance = 0;
            if (_stepDistance < (_player.InCombat ? 1.25f : 1.05f)) return;
            _stepDistance = 0;
            string name = Ground.Under(position) switch
            {
                Surface.Wood => "syn_foot_wood",
                Surface.Stone => "sfx_player_foot_stone",
                _ => "sfx_player_foot_dirt",
            };
            _sound.Play(name, Bus.Sfx, position, 0.7f, 0.03f);
        }
    }
}
