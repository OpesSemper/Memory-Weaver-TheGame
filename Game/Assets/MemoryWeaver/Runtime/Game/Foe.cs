using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    public enum EnemyState { Scripted, Stalk, Windup, Strike, Recover, Stagger }

    /// <summary>Someone the player fights: what the rules, the companion and the feedback need to know of any opponent.</summary>
    [RequireComponent(typeof(Mover))]
    public abstract class Foe : MonoBehaviour
    {
        /// <summary>How long before the blow the glint shows. Long enough to react, not only to guess.</summary>
        public const int GlintTicks = 16;

        public abstract event Action WindupStarted;
        /// <summary>The moment to get ready for a parry.</summary>
        public abstract event Action Glinted;
        public abstract event Action StrikeStarted;

        protected Encounter Encounter { get; private set; }
        public Mover Mover { get; private set; }
        public EnemyState State { get; protected set; } = EnemyState.Scripted;
        /// <summary>Null for a foe that the companion cannot mark.</summary>
        public virtual WeakLine WeakLine => null;
        /// <summary>Thrown off balance by a parry: until it recovers, every hit counts as one on the weak line.</summary>
        public abstract bool IsOpen { get; }
        /// <summary>1 is normal. Higher values shorten pauses and windups.</summary>
        public float Tempo { get; set; } = 1f;
        /// <summary>Shows where the armour broke.</summary>
        public virtual bool ShoulderMarked { set { } }
        /// <summary>Metres above the ground at which a blade meets the body.</summary>
        public abstract float HitHeight { get; }
        /// <summary>The hand or mouth that the next blow comes from.</summary>
        public abstract Vector3 StrikingPoint { get; }

        public void Initialise(Encounter encounter) => Encounter = encounter;

        public abstract void SetScripted(bool scripted);

        /// <param name="twist">Degrees to the side that the blow turns the body, from the way the blade came.</param>
        public abstract void Push(Vector3 direction, float force, float twist = 0);

        public abstract void Stagger(int ticks);

        public abstract void Open(int ticks);

        /// <summary>A light hit, which never interrupts a strike.</summary>
        public abstract void Flinch();

        /// <summary>Lights the whole body for a moment after a hit.</summary>
        public abstract void Flash(float strength);

        protected virtual void Awake() => Mover = GetComponent<Mover>();

        protected Vector3 ToPlayer()
        {
            Vector3 v = Encounter.PlayerPosition - Mover.Position;
            v.y = 0;
            return v;
        }
    }
}
