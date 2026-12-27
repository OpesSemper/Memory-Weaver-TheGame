# Changelog

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow SemVer.

## [0.2.0] - 2026-12-27

### Added
- Hit flash, and hit-stop, knockback and camera shake that grow with the damage dealt.
- Damage numbers in four tiers. The tier follows from aim and combo step, never from chance.
- Combo counter with new tiers at 10, 25 and 50 hits. It changes no damage.
- Feedback for dodging through a blow: short slow motion, sound and streaks.
- Bars that show the lost part before it drains.
- Entrance shots and titles for the first two fight phases.
- Footsteps on wood, stone and earth.

### Changed
- A blow that was dodged is spent. Before, a long lunge could still hit when the safe part of the dodge ran out.

## [0.1.0] - 2026-12-27

### Added
- First playable demo: character creator, granary story, three-phase fight and two endings.
- Combat rules in Rust, called from Unity.
