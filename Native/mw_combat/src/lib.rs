//! C ABI around the combat rules, called from Unity through P/Invoke.

mod rules;

use rules::{resolve_hit, Combat, Config, Defence, HitResult, Snapshot, Target};

/// Bump whenever a struct or function below changes; Unity checks it at startup.
pub const ABI_VERSION: u32 = 2;

#[no_mangle]
pub extern "C" fn mw_combat_abi_version() -> u32 {
    ABI_VERSION
}

/// Returns null when `config` is null or unusable.
///
/// # Safety
/// `config` must be null or point to a valid `Config`.
#[no_mangle]
pub unsafe extern "C" fn mw_combat_new(config: *const Config) -> *mut Combat {
    let Some(config) = config.as_ref() else { return std::ptr::null_mut() };
    Combat::new(*config).map_or(std::ptr::null_mut(), |c| Box::into_raw(Box::new(c)))
}

/// # Safety
/// `combat` must be null or come from `mw_combat_new`, and must not be used again.
#[no_mangle]
pub unsafe extern "C" fn mw_combat_free(combat: *mut Combat) {
    if !combat.is_null() {
        drop(Box::from_raw(combat));
    }
}

/// Advances one fixed tick. A null handle returns an idle snapshot.
///
/// # Safety
/// `combat` must be null or a live handle that no other thread is using.
#[no_mangle]
pub unsafe extern "C" fn mw_combat_step(combat: *mut Combat, attack: u8, dodge: u8, parry: u8) -> Snapshot {
    combat.as_mut().map_or_else(Snapshot::default, |c| c.step(attack != 0, dodge != 0, parry != 0))
}

/// Call once when an enemy's blow reaches the player. A null handle is hit.
///
/// # Safety
/// `combat` must be null or a live handle that no other thread is using.
#[no_mangle]
pub unsafe extern "C" fn mw_combat_receive_blow(combat: *mut Combat) -> Defence {
    combat.as_mut().map_or(Defence::Hit, Combat::receive_blow)
}

/// A null config leaves the target unchanged.
///
/// # Safety
/// `config` must be null or point to a valid `Config`.
#[no_mangle]
pub unsafe extern "C" fn mw_combat_resolve_hit(
    config: *const Config,
    combo_step: u32,
    on_weak_line: u8,
    target: Target,
) -> HitResult {
    config.as_ref().map_or(HitResult { target, ..HitResult::default() }, |c| {
        resolve_hit(c, combo_step, on_weak_line != 0, target)
    })
}
