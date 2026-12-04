using System.Collections.Generic;

using BetterHammer.BuildMenu;
using BetterHammer.Structures;

namespace BetterHammer.Api;

/// <summary>
/// <para>
/// For other mods, such as PaintBrush and BetterHoe, to work with what BetterHammer knows: the pieces selected for
/// copying and the type of a piece (its build menu category). It only reads, apart from keeping the selection lit.
/// </para>
/// <para>
/// A mod that doesn't want to depend on BetterHammer can find this class by name,
/// <c>BetterHammer.Api.BetterHammerApi, BetterHammer</c>, and call it through reflection when it's there.
/// </para>
/// </summary>
public static class BetterHammerApi
{
    /// <summary>The pieces selected for copying that still exist, in the order they were selected. A copy.</summary>
    public static List<Piece> Selection()
    {
        return MultiCopy.SelectedPieces();
    }

    /// <summary>Whether the piece is selected for copying.</summary>
    public static bool IsSelected(Piece piece)
    {
        return MultiCopy.IsSelected(piece);
    }

    /// <summary>
    /// The piece's type, for acting on pieces of the same type: its build menu category, by the menu's own rules, so
    /// every floor piece is a floor whatever it's made of. Equal numbers mean the same type; the numbers mean nothing
    /// else.
    /// </summary>
    public static int TypeOf(Piece piece)
    {
        return PieceCategories.TypeOf(piece);
    }

    /// <summary>
    /// Whether the hammer's placement ghost is pieces being moved or a saved copy being placed, rather than a new piece
    /// the player is about to build: those keep their own paint.
    /// </summary>
    public static bool IsMovingOrPlacingCopy()
    {
        return PieceMover.Moving || GhostGroup.Active;
    }

    /// <summary>
    /// The build grid's snap distance in metres (0.25 to 4, changed with Ctrl+scroll), so other tools can line things
    /// up with it, such as BetterHoe levelling ground to a height on the grid.
    /// </summary>
    public static float GridSnapDistance()
    {
        return BetterHammerPlugin._gridSize.Value;
    }

    /// <summary>
    /// Keeps the selection glowing for this frame and the next, as it does while a hammer is out. Call it every frame
    /// your own tool should show the selection, such as a brush that paints it.
    /// </summary>
    public static void ShowSelection()
    {
        MultiCopy.KeepHighlighted();
    }
}
