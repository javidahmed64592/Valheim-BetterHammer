# Better Hammer: Design

What the mod is meant to be, how its parts fit together, and what was decided on the way. How each part works in detail is in the comments of its class.

## Aim

Building should be about the building: find a piece at once, line it up, and change your mind without taking things apart.

It belongs with BetterHoe and PaintBrush. What the three share is in the [ModKit guide](https://github.com/javidahmed64592/Valheim-ModKit/blob/main/docs/source/guide/building-mods.rst).

## How It Works

1. **The build menu** (`BuildMenu/`) is still the game's. The game makes the piece buttons, and `SectionedGrid` moves them into sections after every update. With `Sections` off, the game's menu stays as it is.
2. **Where a piece goes** (`PieceCategories`, `SectionRules`): every piece is in exactly one category, though the game tags many with several. Rules on the prefab name move pieces and split categories into sections. Players can add their own rules.
3. **Selecting, copying and moving** (`Structures/`): `MultiCopy` keeps the selection, `CopyLibrary` the saved copies, and `PieceMover` moves pieces. Both show several ghosts at once with `GhostGroup`. The game's own ghost is one of them, so the game's placement checks, snapping and the grid work as usual.
4. **Connected pieces** are found by what touches what, as the game does for support.
5. **Nearby materials** (`Materials/`) come after your own inventory: from the ground and from chests.
6. **Undo** (`History/`) does the action again by the game's rules, so it can't make materials from nothing.

## Saved Data

| Where | What |
|---|---|
| `BepInEx/config/BetterHammer/build_menu.json` | Closed sections, grouping and sorting, hidden pieces, the order of favourites |
| `BepInEx/config/BetterHammer/build_menu_rules.json` | The player's own rules. The built-in ones are written next to it at every start. |
| `BepInEx/config/BetterHammer/copies.json` | Saved copies |
| The character | Favourites and their categories, the way the game saves them |

All files are shared by every character and world on the computer. Nothing is saved to the world, so the mod isn't required (`NotEnforced`).

## Decisions

### Build Menu

- **Vanilla pieces are in one section only.** Pieces from other mods are in the section they fit and in a Modded section at the bottom, under the mod's name.
- **Crafting has a section per station**, with its upgrades.
- **Materials are in biome order**, from a hand-made list in the rules file.
- **Sorting by cost was dropped.** Sort never offers what the menu is already grouped by.
- **What a tab looks like is remembered per tab**, for all characters.
- **The panel with the chosen piece always sits just above the key hints**, so it doesn't move when the menu opens.

### Building

- **A piece's type is its menu category**, so floors made of different pieces are one type.
- **Selecting one type has two reaches:** only through touching pieces of that type, such as one staircase, or through the whole connected build, such as every staircase in a house.
- **Moving is free and keeps what is inside**, such as a chest's contents. Wards and workbenches count as usual.
- **Undo does all or nothing.** If one piece can't be handled, nothing happens.
- **`B` takes out a hammer** that isn't in the inventory.

## Other Mods

- **`Api/BetterHammerApi.cs`** lets other mods read the selection, types and grid. BetterHoe and PaintBrush find it through BepInEx's plugin list and reflection, so neither side needs the other.
- **PaintBrush:** `Core/PaintBridge.cs` keeps the paint of pieces that are copied, moved or built again by undo.
- **BetterCamera:** nearby materials are looked for around the camera in its photo mode.
- **Jotunn** keeps a record of which mod added which piece (`ModQuery`), which the Modded section uses. It patches the methods that register items, so this mod must never patch those: see *Safe patching* in the guide.

## Good to Know

- The game's fonts have no "×", so small symbols are drawn (`MenuSprites`, `ClearButton`).
- The game pools its piece buttons and counts on their order in several places. Move them only after its own update.
- Two biomes in the materials list are guesses: Bloodgold in the Deep North and Mechanical Spring in the Mistlands.

## Ideas, Not Planned

- Testing with a gamepad
