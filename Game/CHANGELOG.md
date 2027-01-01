# Changelog

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow SemVer.

## [Unreleased]

## [0.6.1] - 2027-01-01

### Changed
- Each version is built into its own folder.

### Fixed
- Eren's rolled cuffs stuck out past the elbow and showed a hole. They now sit above it.
- Dark specks showed at bent knees.
- Threads at the enemy's fingertips were also tied to its shins and stretched across the body.
- The partner's and the villager's sleeves are blunter at a fully bent elbow.

## [0.6.0] - 2027-01-01

### Added
- A village made in Blender: timber houses, layered pines, fence, paved path, hills, red rocks, and grass that
  bends in the wind and under feet.
- A sky with clouds lit toward the moon or the sun, mist, window light, dust in the air and contact shade.
- Shoulders and muscles that move with the joints for every human and human-like character, with a new Eren model.
- Elbows and knees keep their thickness when they bend: a bone at each joint takes half the bend.
- Slashes start in the hips; the hand follows 80 to 98 ms later.
- Picture settings in the menu: resolution, full screen or window, VSync, frame limit, sharpness of the 3D
  picture, shadows, anti-aliasing and bloom. They apply at once.
- Settings are kept in `gamesetting.ini`, next to the game's .exe. The game writes the file on the first start,
  and a text editor can change it. A wrong value falls back to its default.

### Changed
- The village is not drawn while a fight goes on behind the closed door.
- Running into a loose sack costs speed instead of stopping the runner dead. Behind the load, a run slows to a
  walking pace.
- A side cut or a swipe carries loose things to the side of the cut.

### Fixed
- Sound and mouse settings were lost when the game closed or went back to the title.
- Blows hardly turned loose things, so sacks slid upright. Now they rock and tip over.
- People popped up onto a lying sack. Now they push it.
- A dodge or a lunge no longer keeps adding speed to a sack in its way.

## [0.5.0] - 2026-12-28

### Added
- Hair, coat tails and the enemy's threads trail behind the body and settle when it stops.
- The lanterns hang from their hooks on joints. They swing in the draught, and more after a heavy blow or landing.
- Loose sacks of grain in the granary. Walking pushes them, and blades and claws knock them away. Each new try
  puts them back.

### Changed
- Feet stay where they land. Steps follow the ground covered, so walking, running, turning and stopping no
  longer slide.
- Speed builds up and runs out, and the body leans into a start, a stop and a turn.
- Every move runs from the hips to the hand on springs. Blows push the same springs, held poses keep moving a
  little, and the enemy stumbles when it loses its balance.
- Knockback slows down by friction.
- Footstep sounds play when a foot touches the ground.
- Tests and builds without a window make no sound.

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
