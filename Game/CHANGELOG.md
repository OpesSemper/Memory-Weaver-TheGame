# Changelog

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow SemVer.

## [0.4.0] - 2026-12-27

### Added
- The Blender characters, sword, granary and textures replace the stand-ins. Houses, trees and ground are
  still simple shapes.
- A warm light on the player's face in the character creator.

### Changed
- The enemy's weak line has a dark edge, so it shows on a pale body, and it follows the body when that moves.
- The 3D picture has at most 1200 lines and is scaled up to the screen. Text keeps the full resolution.
- Ambient occlusion runs at half size, and shadows use two steps of detail instead of four.

### Fixed
- Ground in the shade turned almost black near the camera.

## [0.3.0] - 2026-12-27

### Added
- Parry on the right mouse button or the left shoulder button. A press timed to the enemy's blow throws the
  enemy off balance. Until it recovers, every hit counts as one on the weak line.
- A star on the enemy's hand and a note shortly before each blow, as the cue to parry.

### Changed
- The right mouse button no longer dodges. Space still does.
- The Rust library has ABI version 2.

### Fixed
- Each kind of spark was not drawn the first time it was used.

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
