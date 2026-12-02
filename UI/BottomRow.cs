using BetterHammer.Core;
using BetterHammer.Patches;
using BetterHammer.Structures;

using TMPro;

using UnityEngine;

namespace BetterHammer.UI;

/// <summary>
/// <para>
/// The vanilla build hints along the bottom of the screen, made to follow the modifier keys held: the
/// mouse hints (Place, Remove, Build Menu) and Rotate say what that button does right now, such as
/// "Select" for the middle button while Alt is held, or "Repair mode" for the right button with Shift.
/// </para>
/// <para>
/// The row only shows the mouse buttons and the scroll wheel. The game's other hints in it (snapping and
/// copying) are hidden: Shift's snapping is in the modifiers panel and cycling snap points in the panel
/// of other keys (see <see cref="KeyHintUI"/>), and Shift's copy shows on the middle button while Shift
/// is held. Everything goes back as it was when the hammer is put away or the key hints are turned off.
/// </para>
/// </summary>
internal static class BottomRow
{
    /// <summary>A vanilla hint: its label, the label's text as the game set it, and whether it's ours now.</summary>
    private sealed class Slot(string path)
    {
        public readonly string Path = path;
        public TextMeshProUGUI Label;
        public string Original;

        /// <summary>Shows `token` (localised), or the game's own text for null.</summary>
        public void Show(string token)
        {
            if (Label == null)
            {
                return;
            }

            if (token == null)
            {
                Restore();
                return;
            }

            Original ??= Label.text;
            string text = Localization.instance.Localize(token);
            if (Label.text != text)
            {
                Label.text = text;
            }
        }

        public void Restore()
        {
            if (Label != null && Original != null)
            {
                Label.text = Original;
            }

            Original = null;
        }
    }

    private static readonly Slot Place = new("Keyboard/Place/Text");
    private static readonly Slot Remove = new("Keyboard/Remove/Text");
    private static readonly Slot BuildMenu = new("Keyboard/BuildMenu/Text");
    private static readonly Slot Rotate = new("Keyboard/rotate/Text");
    private static readonly Slot[] Slots = [Place, Remove, BuildMenu, Rotate];

    /// <summary>The vanilla hints that aren't mouse buttons, hidden while the hammer's hints show.</summary>
    private static readonly string[] HiddenPaths = ["Keyboard/AltPlace", "Keyboard/Snap", "Keyboard/Copy"];

    private static GameObject[] _hidden;
    private static bool _hiding;
    private static TextMeshProUGUI _copyLabel;
    private static string _altPlaceText;
    private static string _snapText;
    private static GameObject _buildHints;

    public static void Update(KeyHints keyHints, Player player, bool show)
    {
        if (keyHints.m_buildHints == null)
        {
            return;
        }

        if (_buildHints != keyHints.m_buildHints)
        {
            Find(keyHints.m_buildHints);
        }

        if (!show)
        {
            RestoreAll();
            return;
        }

        bool alt = BetterHammerPlugin.AltHeld();
        bool ctrl = BetterHammerPlugin.CtrlHeld();
        bool shift = BetterHammerPlugin.ShiftHeld();

        Place.Show(PlaceLabel(alt, shift));
        Remove.Show(RemoveLabel(player, alt, ctrl, shift));
        BuildMenu.Show(BuildMenuLabel(alt, ctrl, shift));
        Rotate.Show(RotateLabel(player, alt, ctrl));
        Hide(true);
    }

    /// <summary>Left-click: with Alt, saves the selection as a copy, or with Shift too cuts it.</summary>
    private static string PlaceLabel(bool alt, bool shift)
    {
        return (alt, shift) switch
        {
            (false, _) => null,
            (true, true) => "$betterhammer_hint_cut_selection",
            _ => "$betterhammer_hint_copy_selection",
        };
    }

    /// <summary>Middle-click: selecting with Alt, moving with Ctrl, and the game's copy with Shift.</summary>
    private static string RemoveLabel(Player player, bool alt, bool ctrl, bool shift)
    {
        if (alt)
        {
            return (ctrl, shift) switch
            {
                (true, true) => "$betterhammer_hint_select_connected_type_build",
                (true, false) => "$betterhammer_hint_select_connected_type",
                (false, true) => "$betterhammer_hint_select_connected",
                _ => "$betterhammer_hint_select",
            };
        }

        if (ctrl)
        {
            return MultiCopy.MovesSelection(player.GetHoveringPiece()) ? "$betterhammer_hint_move_selection" : "$betterhammer_hint_move";
        }

        // The game copies the piece looked at; its own Copy hint says so, and is shown under this one.
        return shift && _copyLabel != null ? _copyLabel.text : null;
    }

    /// <summary>
    /// Right-click: deselecting with Alt, repair mode with Shift, the grid with Ctrl, and aborting a move
    /// without any of them.
    /// </summary>
    private static string BuildMenuLabel(bool alt, bool ctrl, bool shift)
    {
        if (alt)
        {
            return (ctrl, shift) switch
            {
                (true, true) => "$betterhammer_hint_deselect_type_build",
                (true, false) => "$betterhammer_hint_deselect_connected_type",
                (false, true) => "$betterhammer_hint_deselect_connected",
                _ => "$betterhammer_hint_deselect",
            };
        }

        return (shift, ctrl) switch
        {
            (true, _) => "$betterhammer_hint_repair",
            (false, true) when SafePatcher.IsOn(Player_PieceRayTest_Patch.Feature) => "$betterhammer_hint_grid",
            (false, false) when PieceMover.Moving => "$betterhammer_hint_abort",
            _ => null,
        };
    }

    /// <summary>The scroll wheel: zooms with Alt, and sets the grid's distance with Ctrl while the grid is on.</summary>
    private static string RotateLabel(Player player, bool alt, bool ctrl)
    {
        return (alt, ctrl) switch
        {
            (true, _) when SafePatcher.IsOn(Player_CanRotatePiece_Patch.Feature) => "$betterhammer_hint_zoom",
            (false, true) when BetterHammerPlugin.GridActive(player) => "$betterhammer_hint_grid_distance",
            _ => null,
        };
    }

    private static void Hide(bool hide)
    {
        if (hide == _hiding || _hidden == null)
        {
            return;
        }

        _hiding = hide;
        foreach (GameObject hint in _hidden)
        {
            if (hint != null)
            {
                hint.SetActive(!hide);
            }
        }
    }

    private static void RestoreAll()
    {
        foreach (Slot slot in Slots)
        {
            slot.Restore();
        }

        Hide(false);
    }

    private static void Find(GameObject buildHints)
    {
        Reset();
        _buildHints = buildHints;
        Transform root = buildHints.transform;
        foreach (Slot slot in Slots)
        {
            slot.Label = root.Find(slot.Path)?.GetComponent<TextMeshProUGUI>();
        }

        _copyLabel = root.Find("Keyboard/Copy/Text")?.GetComponent<TextMeshProUGUI>();
        _altPlaceText = root.Find("Keyboard/AltPlace/Text")?.GetComponent<TextMeshProUGUI>()?.text;
        _snapText = root.Find("Keyboard/Snap/Text")?.GetComponent<TextMeshProUGUI>()?.text;
        _hidden = new GameObject[HiddenPaths.Length];
        for (int i = 0; i < HiddenPaths.Length; i++)
        {
            _hidden[i] = root.Find(HiddenPaths[i])?.gameObject;
        }
    }

    /// <summary>
    /// The text of a hidden vanilla hint, as the game words it in the player's language: AltPlace (holding
    /// Shift to turn snapping off) or Snap (cycling snap points). Null before the hints are found.
    /// </summary>
    public static string VanillaText(string name)
    {
        return name switch
        {
            "AltPlace" => _altPlaceText,
            "Snap" => _snapText,
            _ => null,
        };
    }

    /// <summary>The hints live under the HUD, which is rebuilt with each world load.</summary>
    public static void Reset()
    {
        if (_buildHints != null)
        {
            RestoreAll();
        }

        foreach (Slot slot in Slots)
        {
            slot.Label = null;
            slot.Original = null;
        }

        _hidden = null;
        _hiding = false;
        _copyLabel = null;
        _altPlaceText = null;
        _snapText = null;
        _buildHints = null;
    }
}
