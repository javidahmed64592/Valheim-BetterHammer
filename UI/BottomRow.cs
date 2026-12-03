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
    /// <summary>In place of a label: the button does nothing right now, so its hint is hidden.</summary>
    private const string Nothing = "@nothing";

    /// <summary>A vanilla hint: its label, the label's text as the game set it, and whether it's ours now.</summary>
    private sealed class Slot(string path)
    {
        public readonly string Path = path;
        public TextMeshProUGUI Label;
        public string Original;

        /// <summary>
        /// Whether this class hid the hint, so only it is shown again: other mods (BetterHoe, PaintBrush) hide the
        /// same hints for their own tools, and showing them every frame would undo that.
        /// </summary>
        public bool HiddenByUs;

        /// <summary>The whole hint (label and key), hidden for <see cref="Nothing"/>.</summary>
        private GameObject Item => Label != null ? Label.transform.parent.gameObject : null;

        /// <summary>Shows `token` (localised), the game's own text for null, or hides the hint for <see cref="Nothing"/>.</summary>
        public void Show(string token)
        {
            if (Label == null)
            {
                return;
            }

            bool shown = token != Nothing;
            if (Item.activeSelf != shown)
            {
                Item.SetActive(shown);
                HiddenByUs = !shown;
            }

            if (token is null or Nothing)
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

        /// <summary>Puts the hint back as the game had it: shown, with its own text.</summary>
        public void RestoreAll()
        {
            Restore();
            if (HiddenByUs && Item != null)
            {
                Item.SetActive(true);
            }

            HiddenByUs = false;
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
    private static string _copyText;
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

        Place.Show(PlaceLabel(player, alt, shift));
        Remove.Show(RemoveLabel(player, alt, ctrl, shift));
        BuildMenu.Show(BuildMenuLabel(player, alt, ctrl, shift));
        Rotate.Show(RotateLabel(player, alt, ctrl));
        Hide(true);
    }

    /// <summary>
    /// Left-click: with Alt, saves the selection as a copy, or with Shift too cuts it (nothing without a selection);
    /// in repair mode it repairs; otherwise it places, as the game says.
    /// </summary>
    private static string PlaceLabel(Player player, bool alt, bool shift)
    {
        return (alt, shift) switch
        {
            (true, _) when !MultiCopy.HasSelection => Nothing,
            (true, true) => "$betterhammer_hint_cut_selection",
            (true, false) => "$betterhammer_hint_copy_selection",
            _ when player.InRepairMode() => "$betterhammer_hint_repair_piece",
            _ => null,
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
    private static string BuildMenuLabel(Player player, bool alt, bool ctrl, bool shift)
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
            (true, _) when BetterHammerPlugin.CanToggleRepairMode(player) => "$betterhammer_hint_repair",

            // Any modifier keeps the build menu shut, so Shift+right-click does nothing without a piece to go back to.
            (true, _) => Nothing,
            (false, true) when SafePatcher.IsOn(Player_PieceRayTest_Patch.Feature) && !player.InRepairMode() => "$betterhammer_hint_grid",

            // Any modifier keeps the build menu shut (see Player_UpdateBuildGuiInput_Patch), so Ctrl+right-click
            // does nothing without the grid.
            (false, true) => Nothing,
            (false, false) when PieceMover.Moving => "$betterhammer_hint_abort",
            _ => null,
        };
    }

    /// <summary>
    /// The scroll wheel: zooms with Alt, and sets the grid's distance with Ctrl while the grid is on. Otherwise it
    /// rotates the piece, or zooms the camera when there's nothing to rotate, as the game's camera decides.
    /// </summary>
    private static string RotateLabel(Player player, bool alt, bool ctrl)
    {
        return (alt, ctrl) switch
        {
            (true, _) when SafePatcher.IsOn(Player_CanRotatePiece_Patch.Feature) => "$betterhammer_hint_zoom",
            (false, true) when BetterHammerPlugin.GridActive(player) => "$betterhammer_hint_grid_distance",
            _ when CameraZooms(player) => "$betterhammer_hint_zoom",
            _ => null,
        };
    }

    /// <summary>
    /// Whether the scroll wheel moves the camera rather than rotating the piece: in repair mode, with a piece that
    /// can't rotate, or aiming at nothing (the game's own test, in GameCamera.UpdateCamera).
    /// </summary>
    internal static bool CameraZooms(Player player)
    {
        return player.InRepairMode() || !player.CanRotatePiece() || player.GetPlacementStatus() == Player.PlacementStatus.NoRayHits;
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
            slot.RestoreAll();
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
        _copyText = _copyLabel != null ? _copyLabel.text : null;
        _snapText = root.Find("Keyboard/Snap/Text")?.GetComponent<TextMeshProUGUI>()?.text;
        _hidden = new GameObject[HiddenPaths.Length];
        for (int i = 0; i < HiddenPaths.Length; i++)
        {
            _hidden[i] = root.Find(HiddenPaths[i])?.gameObject;
        }
    }

    /// <summary>
    /// The text of a hidden vanilla hint, as the game words it in the player's language: AltPlace (holding
    /// Shift to turn snapping off), Snap (cycling snap points) or Copy. Null before the hints are found.
    /// </summary>
    public static string VanillaText(string name)
    {
        return name switch
        {
            "AltPlace" => _altPlaceText,
            "Copy" => _copyText,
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
            slot.HiddenByUs = false;
        }

        _hidden = null;
        _hiding = false;
        _copyLabel = null;
        _altPlaceText = null;
        _copyText = null;
        _snapText = null;
        _buildHints = null;
    }
}
