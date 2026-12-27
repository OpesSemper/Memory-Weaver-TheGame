//! Deterministic combat rules, advanced in fixed ticks so that a host and a replay
//! reach the same result. All tuning values come from the caller.

pub const COMBO_STEPS: usize = 3;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct AttackConfig {
    pub startup: u32,
    pub active: u32,
    pub recovery: u32,
    /// First tick at which the next attack may replace this one.
    pub chain_from: u32,
    /// First tick at which a dodge may replace this one.
    pub dodge_from: u32,
    pub damage: i32,
}

impl AttackConfig {
    fn total(&self) -> u32 {
        self.startup.saturating_add(self.active).saturating_add(self.recovery)
    }
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Config {
    pub attacks: [AttackConfig; COMBO_STEPS],
    pub dodge_ticks: u32,
    /// The player cannot be hit during the first ticks of a dodge.
    pub dodge_safe_ticks: u32,
    pub dodge_cooldown: u32,
    pub parry_ticks: u32,
    /// A blow is turned aside during the first ticks of a parry. The rest is the price of a miss.
    pub parry_window: u32,
    /// How long a press is remembered while it cannot be acted on yet.
    pub buffer_ticks: u32,
    /// Percent of damage that reaches armour when the weak line is missed.
    pub off_line_percent: i32,
}

impl Config {
    pub fn is_valid(&self) -> bool {
        self.attacks.iter().all(|a| {
            a.active > 0 && a.damage > 0 && a.chain_from <= a.total() && a.dodge_from <= a.total()
        }) && self.dodge_ticks > 0
            && self.dodge_safe_ticks <= self.dodge_ticks
            && self.parry_ticks > 0
            && self.parry_window <= self.parry_ticks
            && (0..=100).contains(&self.off_line_percent)
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Action {
    Idle,
    Attack { step: usize, tick: u32 },
    Dodge { tick: u32 },
    Parry { tick: u32 },
}

/// What a blow does to the player at this moment.
#[repr(u32)]
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Defence {
    Hit = 0,
    Evaded = 1,
    Parried = 2,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Snapshot {
    /// 0 idle, 1 attack, 2 dodge, 3 parry.
    pub action: u32,
    pub combo_step: u32,
    pub tick: u32,
    /// Changes with every swing, so one swing hits a target only once.
    pub swing_id: u32,
    pub dodge_cooldown: u32,
    pub hit_active: u8,
    pub invulnerable: u8,
}

pub struct Combat {
    config: Config,
    action: Action,
    swing_id: u32,
    dodge_cooldown: u32,
    attack_buffer: u32,
    dodge_buffer: u32,
    parry_buffer: u32,
}

impl Combat {
    pub fn new(config: Config) -> Option<Self> {
        config.is_valid().then_some(Self {
            config,
            action: Action::Idle,
            swing_id: 0,
            dodge_cooldown: 0,
            attack_buffer: 0,
            dodge_buffer: 0,
            parry_buffer: 0,
        })
    }

    /// Advances one tick. The flags are true only on the tick the button went down.
    pub fn step(&mut self, attack_pressed: bool, dodge_pressed: bool, parry_pressed: bool) -> Snapshot {
        self.dodge_cooldown = self.dodge_cooldown.saturating_sub(1);
        self.attack_buffer = refresh(self.attack_buffer, attack_pressed, self.config.buffer_ticks);
        self.dodge_buffer = refresh(self.dodge_buffer, dodge_pressed, self.config.buffer_ticks);
        self.parry_buffer = refresh(self.parry_buffer, parry_pressed, self.config.buffer_ticks);

        self.advance();
        if self.dodge_buffer > 0 && self.dodge_cooldown == 0 && self.can_defend() {
            self.clear_buffers();
            self.dodge_cooldown = self.config.dodge_cooldown;
            self.action = Action::Dodge { tick: 0 };
        } else if self.parry_buffer > 0 && self.can_defend() {
            self.clear_buffers();
            self.action = Action::Parry { tick: 0 };
        } else if self.attack_buffer > 0 {
            if let Some(step) = self.next_attack() {
                self.attack_buffer = 0;
                self.swing_id = self.swing_id.wrapping_add(1);
                self.action = Action::Attack { step, tick: 0 };
            }
        }
        self.snapshot()
    }

    /// Decides what a blow does that reaches the player now. A successful parry frees the
    /// player at once, so the counterattack does not wait for the rest of the move.
    pub fn receive_blow(&mut self) -> Defence {
        match self.action {
            Action::Dodge { tick } if tick < self.config.dodge_safe_ticks => Defence::Evaded,
            Action::Parry { tick } if tick < self.config.parry_window => {
                self.action = Action::Idle;
                Defence::Parried
            }
            _ => Defence::Hit,
        }
    }

    fn clear_buffers(&mut self) {
        self.attack_buffer = 0;
        self.dodge_buffer = 0;
        self.parry_buffer = 0;
    }

    fn attack(&self, step: usize) -> AttackConfig {
        self.config.attacks.get(step).copied().unwrap_or_default()
    }

    fn advance(&mut self) {
        self.action = match self.action {
            Action::Idle => Action::Idle,
            Action::Attack { step, tick } if tick + 1 < self.attack(step).total() => {
                Action::Attack { step, tick: tick + 1 }
            }
            Action::Dodge { tick } if tick + 1 < self.config.dodge_ticks => {
                Action::Dodge { tick: tick + 1 }
            }
            Action::Parry { tick } if tick + 1 < self.config.parry_ticks => {
                Action::Parry { tick: tick + 1 }
            }
            _ => Action::Idle,
        };
    }

    fn can_defend(&self) -> bool {
        match self.action {
            Action::Idle => true,
            Action::Attack { step, tick } => tick >= self.attack(step).dodge_from,
            Action::Dodge { .. } | Action::Parry { .. } => false,
        }
    }

    fn next_attack(&self) -> Option<usize> {
        match self.action {
            Action::Idle => Some(0),
            Action::Attack { step, tick } => {
                (tick >= self.attack(step).chain_from).then_some((step + 1) % COMBO_STEPS)
            }
            Action::Dodge { .. } | Action::Parry { .. } => None,
        }
    }

    pub fn snapshot(&self) -> Snapshot {
        let mut out = Snapshot {
            swing_id: self.swing_id,
            dodge_cooldown: self.dodge_cooldown,
            ..Snapshot::default()
        };
        match self.action {
            Action::Idle => {}
            Action::Attack { step, tick } => {
                let a = self.attack(step);
                out.action = 1;
                out.combo_step = step as u32;
                out.tick = tick;
                out.hit_active = u8::from(tick >= a.startup && tick < a.startup + a.active);
            }
            Action::Dodge { tick } => {
                out.action = 2;
                out.tick = tick;
                out.invulnerable = u8::from(tick < self.config.dodge_safe_ticks);
            }
            Action::Parry { tick } => {
                out.action = 3;
                out.tick = tick;
            }
        }
        out
    }
}

fn refresh(left: u32, pressed: bool, ticks: u32) -> u32 {
    if pressed { ticks.saturating_add(1) } else { left.saturating_sub(1) }
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Target {
    pub health: i32,
    pub armour: i32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct HitResult {
    pub target: Target,
    pub dealt: i32,
    pub armour_broken: u8,
    pub defeated: u8,
}

/// Armour absorbs the whole hit; the hit that breaks it does not spill into health.
pub fn resolve_hit(config: &Config, step: u32, on_weak_line: bool, target: Target) -> HitResult {
    let health = target.health.max(0);
    let armour = target.armour.max(0);
    let damage = config.attacks.get(step as usize).map_or(0, |a| a.damage);
    if health == 0 || damage == 0 {
        let target = Target { health, armour };
        return HitResult { target, defeated: u8::from(health == 0), ..HitResult::default() };
    }
    if armour > 0 {
        let percent = if on_weak_line { 100 } else { config.off_line_percent };
        let scaled = (i64::from(damage) * i64::from(percent) / 100) as i32;
        let dealt = scaled.min(armour);
        return HitResult {
            target: Target { health, armour: armour - dealt },
            dealt,
            armour_broken: u8::from(dealt == armour),
            defeated: 0,
        };
    }
    let dealt = damage.min(health);
    HitResult {
        target: Target { health: health - dealt, armour: 0 },
        dealt,
        armour_broken: 0,
        defeated: u8::from(dealt == health),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn config() -> Config {
        let attack = |damage| AttackConfig {
            startup: 3, active: 2, recovery: 6, chain_from: 6, dodge_from: 4, damage,
        };
        Config {
            attacks: [attack(10), attack(12), attack(20)],
            dodge_ticks: 8, dodge_safe_ticks: 5, dodge_cooldown: 20,
            parry_ticks: 10, parry_window: 4,
            buffer_ticks: 4, off_line_percent: 20,
        }
    }

    fn combat() -> Combat {
        Combat::new(config()).unwrap_or_else(|| unreachable!())
    }

    #[test]
    fn attack_hits_only_in_active_ticks() {
        let mut c = combat();
        let hits: Vec<u8> = (0..11).map(|i| c.step(i == 0, false, false).hit_active).collect();
        assert_eq!(hits, [0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0]);
        assert_eq!(c.step(false, false, false).action, 0);
    }

    #[test]
    fn buffered_press_chains_all_three_steps_then_wraps() {
        let mut c = combat();
        let mut steps = Vec::new();
        let mut last = 0;
        for i in 0..30 {
            let s = c.step(i % 3 == 0, false, false);
            if s.swing_id != last {
                last = s.swing_id;
                steps.push(s.combo_step);
            }
        }
        assert_eq!(steps.get(..4), Some(&[0, 1, 2, 0][..]));
    }

    #[test]
    fn stale_press_is_forgotten() {
        let mut c = combat();
        c.step(true, false, false);
        c.step(true, false, false); // Too early: expires before the chain window opens.
        let swings = (0..20).map(|_| c.step(false, false, false).swing_id).max();
        assert_eq!(swings, Some(1));
    }

    #[test]
    fn dodge_cancels_attack_only_once_allowed() {
        let mut c = combat();
        c.step(true, false, false);
        assert_eq!(c.step(false, true, false).action, 1);
        assert_eq!(c.step(false, false, false).action, 1);
        assert_eq!(c.step(false, false, false).action, 1);
        assert_eq!(c.step(false, false, false).action, 2);
    }

    #[test]
    fn dodge_is_safe_at_the_start_and_then_cools_down() {
        let mut c = combat();
        let safe: Vec<u8> = (0..8).map(|i| c.step(false, i == 0, false).invulnerable).collect();
        assert_eq!(safe, [1, 1, 1, 1, 1, 0, 0, 0]);
        assert_eq!(c.step(false, true, false).action, 0);
    }

    #[test]
    fn parry_turns_a_blow_only_inside_its_window() {
        for delay in 0..10 {
            let mut c = combat();
            assert_eq!(c.step(false, false, true).action, 3);
            for _ in 0..delay {
                c.step(false, false, false);
            }
            let expected = if delay < 4 { Defence::Parried } else { Defence::Hit };
            assert_eq!(c.receive_blow(), expected, "delay {delay}");
        }
    }

    #[test]
    fn parry_frees_the_player_to_counter_at_once() {
        let mut c = combat();
        c.step(false, false, true);
        assert_eq!(c.receive_blow(), Defence::Parried);
        assert_eq!(c.receive_blow(), Defence::Hit); // One parry, one blow.
        assert_eq!(c.step(true, false, false).action, 1);
    }

    #[test]
    fn missed_parry_holds_the_player_until_it_ends() {
        let mut c = combat();
        c.step(false, false, true);
        for _ in 0..9 {
            assert_eq!(c.step(true, true, true).action, 3);
        }
        assert_ne!(c.step(false, false, false).action, 3);
    }

    #[test]
    fn parry_cancels_an_attack_only_once_allowed() {
        let mut c = combat();
        c.step(true, false, false);
        assert_eq!(c.step(false, false, true).action, 1);
        assert_eq!(c.step(false, false, false).action, 1);
        assert_eq!(c.step(false, false, false).action, 1);
        assert_eq!(c.step(false, false, false).action, 3);
    }

    #[test]
    fn dodge_evades_only_while_it_is_safe() {
        let mut c = combat();
        c.step(false, true, false);
        assert_eq!(c.receive_blow(), Defence::Evaded);
        for _ in 0..5 {
            c.step(false, false, false);
        }
        assert_eq!(c.receive_blow(), Defence::Hit);
        assert_eq!(combat().receive_blow(), Defence::Hit);
    }

    #[test]
    fn armour_absorbs_and_breaks_without_spilling() {
        let start = Target { health: 50, armour: 15 };
        let first = resolve_hit(&config(), 0, true, start);
        assert_eq!((first.target.armour, first.armour_broken), (5, 0));
        let second = resolve_hit(&config(), 2, true, first.target);
        assert_eq!(second.target, Target { health: 50, armour: 0 });
        assert_eq!(second.armour_broken, 1);
    }

    #[test]
    fn missing_the_weak_line_barely_scratches_armour() {
        let hit = resolve_hit(&config(), 0, false, Target { health: 50, armour: 15 });
        assert_eq!(hit.dealt, 2);
    }

    #[test]
    fn health_never_goes_below_zero() {
        let hit = resolve_hit(&config(), 2, true, Target { health: 5, armour: 0 });
        assert_eq!((hit.target.health, hit.dealt, hit.defeated), (0, 5, 1));
        let after = resolve_hit(&config(), 2, true, hit.target);
        assert_eq!((after.dealt, after.defeated), (0, 1));
    }

    #[test]
    fn rejects_unusable_config() {
        assert!(Combat::new(Config::default()).is_none());
        let mut c = config();
        c.dodge_safe_ticks = 99;
        assert!(Combat::new(c).is_none());
        let mut c = config();
        c.parry_window = 99;
        assert!(Combat::new(c).is_none());
    }
}
