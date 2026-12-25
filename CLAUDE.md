# Better Hammer

Find pieces fast in a sectioned build menu, snap to a build grid, copy, move and undo builds, build with nearby materials, and open the build menu without a hammer.

A Valheim mod made with BepInEx, Harmony and Jotunn.

## Before you change something

- The standards and pitfalls for all the mods are in the [ModKit guide](https://github.com/javidahmed64592/Valheim-ModKit/tree/main/docs/source/guide), usually also next to this repository in `../Valheim-ModKit/docs/source/guide/`. Read `standards.rst` before adding code, and `pitfalls.rst` before touching multiplayer, saving, keys or screens.
- [docs/design.md](docs/design.md) says how this mod works and why. Keep it true when you change the mod.
- Look facts about the game up in its files (`modkit`, `../valheim-decompiled`) instead of guessing.

## Commands

```sh
dotnet build -c Release                                # Needs VALHEIM_DIR and BEPINEX_PROFILE_DIR
dotnet format --verify-no-changes                      # A build doesn't report every style error that CI does
dotnet test tests/Tests.csproj                         # Unit tests; they run without the game
devharness --profile Dev check game-checks/building.py # Checks in the real game
```

The `ci-local` skill runs what CI runs.

## Rules

- Files that all mods share, such as `Core/SafePatcher.cs`, are changed in ModKit's `mod-template/` first. CI warns when a copy here differs.
- A patch class without `[Feature]` is core: if it fails, the whole mod turns off.
- Player-facing text is a token in `Translations/English.json`.
- Every change that players notice gets a line under `## Unreleased` in `CHANGELOG.md`.
- Never commit anything from the game: no assets, no decompiled code.
- BetterHoe and PaintBrush call `Api/BetterHammerApi.cs` through reflection, so don't rename or remove anything in it.
- BetterHammer, BetterHoe and PaintBrush share their modifier keys and key hint layout (`building-mods.rst` in the guide). Check a new control against the other two.
- Keep the game's own build menu working with `Sections` turned off.
