"""Building with the grid, undo and redo, moving, selecting, and the build menu without a hammer.

    devharness --profile Dev check game-checks/building.py --use bin/Release/BetterHammer.dll
"""

import math
import time

from valheim_devharness.game import plain

MODS = ["BetterHammer"]

# Flat, open ground in the test world.
SITE = (-283, 283)
LEFTOVERS = ("wood_floor",)
PIECE = "wood_floor"


def before_each(game):
    """Start at noon on open ground, unnoticed, able to build everything, with the hammer from B in hand."""
    game.console("tod 0.5")
    game.console("env Clear")
    game.cheat("god", True)
    game.cheat("ghost", True)
    if not game.state()["takesInput"]:
        game.press("Escape")
    game.wait_until(lambda: game.state()["takesInput"], "the windows to close")
    if math.dist(game.state()["position"][::2], SITE) > 50:
        game.console(f"goto {SITE[0]} {SITE[1]}")
        game.wait_until(lambda: arrived(game), "the character to arrive", timeout=60)
        # The ground takes a moment to load around it.
        time.sleep(5)
    for prefab in LEFTOVERS:
        for left in game.find(prefab, radius=60):
            game.remove(left)
    game.move([SITE[0], 600, SITE[1]])
    game.console("nocost on")
    if not game.state()["piece"]:
        game.press("B")
        game.wait_until(lambda: game.state()["piece"], "a hammer to be in hand")
    game.select(PIECE)
    aim(game)


def arrived(game):
    """Whether the character is standing still at the site, after the teleport."""
    before = game.state()["position"]
    time.sleep(0.5)
    after = game.state()["position"]
    return math.dist(after[::2], SITE) < 5 and math.dist(before, after) < 0.01 and after[1] > 31


def menu_is_open(game):
    """Whether the build menu, with the mod's own options, is on the screen."""
    return any("Group by" in plain(text["text"]) for text in game.windows()["texts"])


def aim(game, side=0):
    """Aim at the ground 3 m to the east, or beside that."""
    x, y, z = game.state()["position"]
    game.look_at([x + 3, y, z + side])
    time.sleep(0.5)


def build(game):
    """Build the piece, and return it."""
    before = len(game.find(PIECE))
    game.controls.click("left")
    game.wait_until(lambda: len(game.find(PIECE)) > before, "the piece to be built")
    time.sleep(0.5)
    return game.find(PIECE)[0]


def click(game, keys, button):
    """Click with keys held."""
    with game.controls.held(keys):
        time.sleep(0.15)
        game.controls.click(button)
        time.sleep(0.15)


def check_b_takes_out_a_hammer_that_is_not_carried(game):
    """B gives a hammer without one in the inventory, its menu has the mod's options, and B puts it away."""
    game.expect(not any(item["prefab"] == "Hammer" for item in game.state()["inventory"]), "no hammer to be carried")
    game.expect(game.state()["piece"] == PIECE, f"the piece to be in hand, not {game.state()['piece']}")
    game.controls.click("right")
    game.wait_until(lambda: menu_is_open(game), "the build menu to open")
    time.sleep(0.5)
    game.press("Escape")
    game.wait_until(lambda: game.state()["takesInput"], "the build menu to close")
    game.press("B")
    game.wait_until(lambda: not game.state()["piece"], "B to put the hammer away")


def check_undo_and_redo(game):
    """Ctrl+Z takes a built piece away, and Ctrl+Y puts it back in the same place."""
    built = build(game)
    game.press("Ctrl+Z")
    game.wait_until(lambda: not game.find(PIECE), "undo to take the piece away")
    game.press("Ctrl+Y")
    again = game.wait_until(lambda: game.find(PIECE), "redo to put the piece back")[0]
    moved = math.dist(built["position"], again["position"])
    game.expect(moved < 0.01, f"the piece to be back in its place; it's {moved:.2f} m off")


def check_grid(game):
    """Ctrl+Right-Click turns the grid off and on, and pieces built on it stand on whole steps of it."""
    since = game.now()
    click(game, "Ctrl", "right")
    said = game.wait_for_message("Build grid", since)
    if said.endswith("off"):
        since = game.now()
        click(game, "Ctrl", "right")
        game.wait_for_message("Build grid on", since)
    aim(game, -1.3)
    first = build(game)
    aim(game, 2.1)
    second = build(game)
    for axis in (0, 2):
        steps = abs(first["position"][axis] - second["position"][axis]) / 0.25
        game.expect(abs(steps - round(steps)) < 0.05, f"the pieces to be on the grid; they're {steps:.2f} steps apart")


def check_move(game):
    """Ctrl+Middle-Click picks a piece up, and a click puts it down elsewhere."""
    built = build(game)
    game.look_at(built)
    since = game.now()
    click(game, "Ctrl", "middle")
    time.sleep(0.5)
    aim(game, 3)
    game.controls.click("left")
    game.wait_for_message("Moved", since)
    pieces = game.find(PIECE)
    game.expect(len(pieces) == 1, f"one piece after moving it, not {len(pieces)}")
    game.expect(math.dist(built["position"], pieces[0]["position"]) > 1, "the piece to be somewhere else")


def check_select(game):
    """Alt+Middle-Click selects a piece, and Backspace clears the selection."""
    game.look_at(build(game))
    since = game.now()
    click(game, "Alt", "middle")
    game.wait_for_message("(1 selected)", since)
    since = game.now()
    game.press("Backspace")
    game.wait_for_message("lear", since)
