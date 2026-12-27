using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Particle bursts for hits, broken armour and lost memories.</summary>
    public sealed class Effects : MonoBehaviour
    {
        [SerializeField] Material glow;
        [SerializeField] Material dust;

        ParticleSystem _spark, _shard, _dust, _memory, _star;

        public void Bind(Material glowMaterial, Material dustMaterial)
        {
            glow = glowMaterial;
            dust = dustMaterial;
        }

        public void Hit(Vector3 at, Vector3 away, bool onLine, bool heavy)
        {
            if (onLine)
            {
                Burst(_shard, at, away, heavy ? 34 : 20, heavy ? 9f : 6.5f, Palette.Thread);
                Burst(_spark, at, away, 10, 8f, Palette.Thread);
            }
            else Burst(_spark, at, away, heavy ? 14 : 8, 4.5f, Palette.EnemySpark);
        }

        public void PlayerHurt(Vector3 at) => Burst(_shard, at, Vector3.up, 18, 4f, Palette.Amber);

        /// <summary>Streaks left behind where a blow passed through.</summary>
        public void Evade(Vector3 at, Vector3 forward)
        {
            Burst(_spark, at, -forward, 26, 6f, Palette.Silver);
            Burst(_memory, at, -forward, 8, 1.4f, Palette.Thread);
        }

        /// <summary>Steel on something harder: a bright, wide burst.</summary>
        public void Parry(Vector3 at, Vector3 away)
        {
            Burst(_spark, at, away, 40, 11f, Palette.Amber);
            Burst(_shard, at, away, 14, 7f, Palette.Thread);
        }

        /// <summary>A star on the hand that is about to strike. It is gone when the blow comes, so the player can time a parry by it.</summary>
        public void Glint(Vector3 at, float seconds)
        {
            Ray(0.6f, 0.6f, 0);
            Ray(2.6f, 0.16f, 0);
            Ray(2.6f, 0.16f, 90);
            Ray(1.3f, 0.12f, 45);
            Ray(1.3f, 0.12f, -45);

            void Ray(float length, float width, float angle) => _star.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = Vector3.zero,
                startColor = Palette.Amber,
                startSize3D = new Vector3(length, width, 1),
                rotation = angle,
                startLifetime = seconds,
            }, 1);
        }

        public void ArmourBreak(Vector3 at)
        {
            Burst(_shard, at, Vector3.up, 80, 9f, Palette.Thread);
            Burst(_memory, at, Vector3.up, 30, 2.5f, Palette.Silver);
        }

        public void Dust(Vector3 at, int count) => Burst(_dust, at, Vector3.up, count, 2.2f, Palette.Path);

        /// <summary>Warm motes leaving someone: a memory going.</summary>
        public void Memory(Vector3 at, int count) => Burst(_memory, at, Vector3.up, count, 1.6f, Palette.Amber);

        void Awake()
        {
            _spark = Create("Sparks", glow, 0.28f, 0.05f, 0.11f, 0.4f, stretch: true);
            _shard = Create("Shards", glow, 0.55f, 0.05f, 0.13f, 1.4f, stretch: true);
            _memory = Create("Memory", glow, 1.8f, 0.06f, 0.16f, -0.10f, stretch: false);
            _star = Create("Star", glow, 0.3f, 1, 1, 0, stretch: false);
            _dust = Create("Dust", dust, 0.9f, 0.18f, 0.42f, -0.02f, stretch: false);
        }

        static void Burst(ParticleSystem system, Vector3 at, Vector3 direction, int count, float speed, Color color)
        {
            var main = system.main;
            for (int i = 0; i < count; i++)
            {
                Vector3 velocity = (direction.normalized * 0.7f + Random.insideUnitSphere).normalized * (speed * Random.Range(0.35f, 1f));
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.12f,
                    velocity = velocity,
                    startColor = color,
                    startSize = Random.Range(main.startSize.constantMin, main.startSize.constantMax),
                    startLifetime = main.startLifetime.constant * Random.Range(0.6f, 1.1f),
                }, 1);
            }
        }

        ParticleSystem Create(string label, Material material, float life, float minSize, float maxSize, float gravity, bool stretch)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var system = child.AddComponent<ParticleSystem>();
            system.Stop();
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.gravityModifier = gravity;
            main.maxParticles = 400;
            var emission = system.emission;
            emission.enabled = false;
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 2.4f;
            limit.limit = 100;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            if (stretch)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.045f;
                renderer.lengthScale = 1.2f;
            }
            // Bursts come from code, but a stopped system does not show its first one.
            system.Play();
            return system;
        }
    }
}
