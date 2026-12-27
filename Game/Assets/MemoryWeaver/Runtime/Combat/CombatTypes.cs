using System;
using System.Runtime.InteropServices;

namespace MemoryWeaver.Combat
{
    // These structs mirror Native/mw_combat/src/rules.rs field for field.
    // Change both sides together and bump ABI_VERSION.

    [Serializable, StructLayout(LayoutKind.Sequential)]
    public struct AttackConfig
    {
        public uint startup;
        public uint active;
        public uint recovery;
        public uint chainFrom;
        public uint dodgeFrom;
        public int damage;

        public readonly uint Total => startup + active + recovery;
    }

    [Serializable, StructLayout(LayoutKind.Sequential)]
    public struct CombatConfig
    {
        public AttackConfig attack1;
        public AttackConfig attack2;
        public AttackConfig attack3;
        public uint dodgeTicks;
        public uint dodgeSafeTicks;
        public uint dodgeCooldown;
        public uint parryTicks;
        public uint parryWindow;
        public uint bufferTicks;
        public int offLinePercent;

        public readonly AttackConfig Attack(uint step) => step switch
        {
            0 => attack1,
            1 => attack2,
            _ => attack3,
        };

        /// <summary>First tuning pass for 60 ticks per second.</summary>
        public static CombatConfig Default => new()
        {
            attack1 = new AttackConfig { startup = 8, active = 4, recovery = 18, chainFrom = 16, dodgeFrom = 12, damage = 12 },
            attack2 = new AttackConfig { startup = 8, active = 4, recovery = 20, chainFrom = 17, dodgeFrom = 12, damage = 14 },
            attack3 = new AttackConfig { startup = 15, active = 5, recovery = 28, chainFrom = 42, dodgeFrom = 24, damage = 28 },
            dodgeTicks = 26,
            dodgeSafeTicks = 16,
            dodgeCooldown = 34,
            parryTicks = 34,
            parryWindow = 12,
            bufferTicks = 12,
            offLinePercent = 25,
        };
    }

    public enum CombatAction : uint
    {
        Idle = 0,
        Attack = 1,
        Dodge = 2,
        Parry = 3,
    }

    /// <summary>What a blow does to the player at this moment.</summary>
    public enum Defence : uint
    {
        Hit = 0,
        Evaded = 1,
        Parried = 2,
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CombatSnapshot
    {
        public CombatAction action;
        public uint comboStep;
        public uint tick;
        public uint swingId;
        public uint dodgeCooldown;
        public byte hitActive;
        public byte invulnerable;

        public readonly bool IsHitActive => hitActive != 0;
        public readonly bool IsInvulnerable => invulnerable != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CombatTarget
    {
        public int health;
        public int armour;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HitResult
    {
        public CombatTarget target;
        public int dealt;
        public byte armourBroken;
        public byte defeated;

        public readonly bool BrokeArmour => armourBroken != 0;
        public readonly bool Defeated => defeated != 0;
    }
}
