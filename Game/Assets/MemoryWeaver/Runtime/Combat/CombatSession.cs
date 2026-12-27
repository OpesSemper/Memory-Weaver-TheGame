using System;
using System.Runtime.InteropServices;

namespace MemoryWeaver.Combat
{
    /// <summary>One fighter's combo and dodge state. The rules run in the Rust library.</summary>
    public sealed class CombatSession : IDisposable
    {
        public const uint ExpectedAbiVersion = 2;

        readonly CombatHandle _handle;
        readonly CombatConfig _config;

        public CombatSession(in CombatConfig config)
        {
            uint version = NativeAbiVersion;
            if (version != ExpectedAbiVersion)
                throw new InvalidOperationException(
                    $"mw_combat has ABI version {version}, but the game expects {ExpectedAbiVersion}. Rebuild Native/mw_combat.");

            _config = config;
            _handle = Native.mw_combat_new(in _config);
            if (_handle.IsInvalid)
                throw new ArgumentException("The combat config was rejected by mw_combat.", nameof(config));
        }

        public static uint NativeAbiVersion => Native.mw_combat_abi_version();

        /// <summary>Advances one fixed tick. Pass true only on the tick the button went down.</summary>
        public CombatSnapshot Step(bool attackPressed, bool dodgePressed, bool parryPressed = false) =>
            Native.mw_combat_step(_handle, ToByte(attackPressed), ToByte(dodgePressed), ToByte(parryPressed));

        /// <summary>Call once when an enemy's blow reaches the player. A successful parry ends the move at once.</summary>
        public Defence ReceiveBlow() => Native.mw_combat_receive_blow(_handle);

        public HitResult ResolveHit(uint comboStep, bool onWeakLine, CombatTarget target) =>
            Native.mw_combat_resolve_hit(in _config, comboStep, ToByte(onWeakLine), target);

        public void Dispose() => _handle.Dispose();

        static byte ToByte(bool value) => value ? (byte)1 : (byte)0;

        sealed class CombatHandle : SafeHandle
        {
            CombatHandle() : base(IntPtr.Zero, true) { }

            public override bool IsInvalid => handle == IntPtr.Zero;

            protected override bool ReleaseHandle()
            {
                Native.mw_combat_free(handle);
                return true;
            }
        }

        static class Native
        {
            const string Library = "mw_combat";

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern uint mw_combat_abi_version();

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern CombatHandle mw_combat_new(in CombatConfig config);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void mw_combat_free(IntPtr combat);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern CombatSnapshot mw_combat_step(CombatHandle combat, byte attack, byte dodge, byte parry);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Defence mw_combat_receive_blow(CombatHandle combat);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern HitResult mw_combat_resolve_hit(in CombatConfig config, uint comboStep, byte onWeakLine, CombatTarget target);
        }
    }
}
