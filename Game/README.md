# Memory Weaver demo (Unity)

A solo demo for trying the sound, the fight and the look. The village around the granary is made of stand-ins.

- Unity 6000.7.1f1 with the Windows IL2CPP module, URP.
- Characters are posed in code: `Poses` holds the moves, `Figure` runs them on springs, and `Footwork` places the
  feet. There are no animation clips.
- Combat rules are in Rust: `Native/mw_combat`. Unity loads the built copy in
  `Assets/MemoryWeaver/Plugins/x86_64/mw_combat.dll`.

## Files that are not in the repository

The story and the trial sounds stay on the developer's machine, because the repository is public.
Without them the game starts and says which file is missing.

- `Assets/StreamingAssets/Local/story.json` and `creator.json`
- `Assets/Local/Resources/DemoAudio/*.wav`
- `Assets/Local/Art/CH_Enemy.fbx`. Without it the enemy wears a dark stand-in body.

## Rust rules

Close the Editor first, because it keeps the DLL open. From `Native/mw_combat`:

```powershell
cargo test
cargo build --release
Copy-Item target/release/mw_combat.dll ../../Game/Assets/MemoryWeaver/Plugins/x86_64/
```

## Menus

- **Memory Weaver > Build Demo Scene** makes the scene, the prefabs, the stand-ins and the materials again from code.
- **Memory Weaver > Build Windows Demo** writes `Build/MemoryWeaverDemo/`. Do not hand out the
  `..._BackUpThisFolder_ButDontShipItWithYourGame` folder inside it.
- **Memory Weaver > Build Windows Demo With Pilot** writes `Build/PilotDemo/`, which plays itself:
  `MemoryWeaverDemo.exe -pilot <Story|NewCharacter|Fight> <choice 0-2> <seconds per line>`.
  Add `-settings` to open the settings page, or `-novsync` to measure the highest frame rate.
  `MemoryWeaverDemo.exe -inputcheck` tries the menus, keys and mouse and writes the result to the player log.

## Tests

**Window > General > Test Runner**, or with the Editor closed:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml
```

Use `PlayMode` for the runs that play the whole demo to each ending. They need the local story file.
