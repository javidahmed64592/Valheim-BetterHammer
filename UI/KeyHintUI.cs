using System.Collections.Generic;

using BetterHammer.Core;
using BetterHammer.History;
using BetterHammer.Patches;
using BetterHammer.Structures;

using HarmonyLib;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace BetterHammer.UI;

/// <summary>
/// <para>
/// Adds this mod's controls to the vanilla build key hints (bottom of the screen while placing
/// pieces), and only while a hammer the mod patches is equipped and the build menu is closed.
/// </para>
/// <para>
/// The hints come in three sections, laid out the same way in BetterHoe and PaintBrush: the modifiers at
/// the left edge just below the hotbar, the mouse buttons along the bottom (the game's own row, see
/// <see cref="BottomRow"/>), and every other key at the bottom right, just above the game's "Rotate"
/// hint, which stays put because the game's row is right-aligned.
/// </para>
/// <para>
/// The hints are dynamic: rather than a row for every key combination, each modifier has a row saying
/// what it's for (Left Alt for selecting, Left Ctrl for moving and the grid, Left Shift for the game's
/// snapping), and the mouse row says what each button does with the modifiers held now. While Alt is
/// held, the modifier rows show what adding Ctrl or Shift does.
/// </para>
/// <para>
/// The rows are built from clones of the vanilla hint pieces (label, boxed key and "+"). A hint that
/// doesn't apply at the moment is hidden but keeps its space, so the others never move.
/// </para>
/// </summary>
internal static class KeyHintUI
{
    /// <summary>Without it, the game's own build hints are shown.</summary>
    internal const string Feature = "Key hints";

    private const string ContainerName = "BetterHammer_KeyHints";

    /// <summary>
    /// Where a hint goes: the left stack or the right stack.
    /// </summary>
    private enum Side { Left = 0, Right = 1 }
    private const string ScrollIcon = "@scroll";

    private const float LabelFontSize = 16f;
    /// <summary>
    /// layout height of the icon: matches a boxed key
    /// </summary>
    private const float IconHeight = 32f;
    /// <summary>
    /// drawn this much bigger than its layout size: the sprite has padding
    /// </summary>
    private const float IconScale = 1.8f;
    /// <summary>
    /// room for the scaled-up icons, which are drawn taller than their layout height
    /// </summary>
    private const float RowSpacing = 16f;

    /// <summary>
    /// The left stack's top left corner, in HUD units from the screen's top left corner: lined up with the
    /// hotbar's left edge, with room for the top-left messages under the hotbar. Fixed rather than
    /// following the health bar, which grows as the player eats.
    /// </summary>
    private static readonly Vector2 LeftStackOffset = new(16f, 190f);

    /// <summary>
    /// The left stack has no scroll icons, so its rows can be closer, leaving more room for the health
    /// bar below it.
    /// </summary>
    private const float LeftRowSpacing = 10f;

    /// <summary>
    /// How far the right stack sits above the vanilla hints, in HUD units, so its scroll icons (drawn
    /// bigger than their rows) don't touch the vanilla "Rotate" icon.
    /// </summary>
    private const float RightStackLift = 12f;

    private enum HintVisibility { Always = 0, AltHeld = 1, SnapOnly = 2, SelectionOnly = 3, CopyOnly = 4, UndoOnly = 5, RedoOnly = 6, SelectionOrReselect = 7 }

    /// <summary>
    /// In a hint's keys, puts the keys either side of it next to each other without the usual "+", as
    /// the vanilla hints show alternatives (Q E).
    /// </summary>
    private const string NoPlus = "@noplus";

    /// <summary>
    /// In a hint's keys, the configured delete and clear selection keys.
    /// </summary>
    private const string DeleteKey = "@delete";
    private const string ClearKey = "@clear";

    /// <summary>
    /// In a hint's keys, the configured undo and redo shortcuts, shown as their keys.
    /// </summary>
    private const string UndoKey = "@undo";
    private const string RedoKey = "@redo";

    private sealed class Hint
    {
        /// <summary>
        /// The row's labels: the first unless <see cref="Choose"/> picks another, such as "This type only"
        /// for Left Ctrl while Alt is held. The row is sized for the longest.
        /// </summary>
        public string[] Labels;

        public System.Func<int> Choose;
        public Side Side;
        /// <summary>
        /// localisation tokens or literal key names; ScrollIcon draws the scroll wheel icon and NoPlus
        /// leaves out the "+" between the keys either side of it
        /// </summary>
        public string[] Keys;
        public HintVisibility Visibility;

        public GameObject Item;
        public CanvasGroup Group;
        public TextMeshProUGUI LabelText;
        public int Showing;

        /// <summary>
        /// How many of the row's parts line up with the other rows of its stack. A pair of keys shown
        /// without a "+" (such as Q E) isn't lined up, so its keys keep their own size.
        /// </summary>
        public int AlignedParts = int.MaxValue;
    }

    /// <summary>
    /// Each side is stacked top to bottom.
    /// </summary>
    private static readonly List<Hint> Hints =
    [
        // The modifiers, at the left edge.
        new Hint { Labels = ["$betterhammer_hint_selection_mode"], Side = Side.Left, Keys = ["Left Alt"], Visibility = HintVisibility.Always },
        new Hint
        {
            // Moving and the grid (just moving in repair mode, where the grid doesn't show); while Alt is held, Ctrl
            // narrows a selection to one type of piece.
            Labels = ["$betterhammer_hint_move_mode", "$betterhammer_hint_this_type", "$betterhammer_hint_move_selection"],
            Choose = () => (BetterHammerPlugin.AltHeld(), SafePatcher.IsOn(Player_PieceRayTest_Patch.Feature) && !_repairing) switch
            {
                (true, _) => 1,
                (false, true) => 0,
                _ => 2,
            },
            Side = Side.Left,
            Keys = ["Left Ctrl"],
            Visibility = HintVisibility.Always,
        },
        new Hint
        {
            // The game's snapping toggle, or in repair mode (with nothing to snap) copying and leaving repair mode
            // (just copying with no piece to go back to); while Alt is held, Shift reaches every connected piece,
            // or with Ctrl too the whole build.
            Labels = [VanillaAltPlace, "$betterhammer_hint_connected", "$betterhammer_hint_whole_build", "$betterhammer_hint_copy_and_repair", VanillaCopy],
            Choose = () => (BetterHammerPlugin.AltHeld(), BetterHammerPlugin.CtrlHeld()) switch
            {
                (false, _) when _repairing && !_canToggleRepair => 4,
                (false, _) when _repairing => 3,
                (false, _) => 0,
                (true, false) => 1,
                _ => 2,
            },
            Side = Side.Left,
            Keys = ["Left Shift"],
            Visibility = HintVisibility.Always,
        },

        // Every other key, above the mouse row's right end; the ones used most at the bottom.
        new Hint { Labels = ["$betterhammer_hint_undo"], Side = Side.Right, Keys = [UndoKey], Visibility = HintVisibility.UndoOnly },
        new Hint { Labels = ["$betterhammer_hint_redo"], Side = Side.Right, Keys = [RedoKey], Visibility = HintVisibility.RedoOnly },
        new Hint
        {
            // One row for both, so the key stays put: it clears the selection, or with nothing selected brings
            // the last one back.
            Labels = ["$betterhammer_hint_clear_selection", "$betterhammer_hint_reselect"],
            Choose = () => MultiCopy.CanReselect ? 1 : 0,
            Side = Side.Right,
            Keys = [ClearKey],
            Visibility = HintVisibility.SelectionOrReselect,
        },
        new Hint { Labels = ["$betterhammer_hint_delete_selection"], Side = Side.Right, Keys = [DeleteKey], Visibility = HintVisibility.SelectionOnly },
        new Hint { Labels = ["$betterhammer_hint_copy_piece"], Side = Side.Right, Keys = ["Left Shift", "$KEY_TabLeft", NoPlus, "$KEY_TabRight"], Visibility = HintVisibility.CopyOnly },
        new Hint { Labels = [VanillaSnap], Side = Side.Right, Keys = ["$KEY_TabLeft", NoPlus, "$KEY_TabRight"], Visibility = HintVisibility.SnapOnly },
    ];

    /// <summary>Whether the hammer is in repair mode, for the modifier rows' labels this frame.</summary>
    private static bool _repairing;
    private static bool _canToggleRepair;

    /// <summary>
    /// Labels that are the text of the game's own hints, hidden from the mouse row (see <see cref="BottomRow"/>),
    /// so they read as the game words them.
    /// </summary>
    private const string VanillaAltPlace = "@vanilla:AltPlace";
    private const string VanillaSnap = "@vanilla:Snap";
    private const string VanillaCopy = "@vanilla:Copy";

    /// <summary>A label's text: a translation token, or one of the game's own hint texts.</summary>
    private static string LabelText(string token)
    {
        return token switch
        {
            VanillaAltPlace => BottomRow.VanillaText("AltPlace") ?? "",
            VanillaSnap => BottomRow.VanillaText("Snap") ?? "",
            VanillaCopy => BottomRow.VanillaText("Copy") ?? "",
            _ => Localization.instance.Localize(token),
        };
    }

    /// <summary>
    /// Holds the stacks, so they're shown and hidden together.
    /// </summary>
    private static GameObject _container;
    private static RectTransform[] _stacks;

    /// <summary>
    /// One of the right stack's scroll icons, to line them up with the vanilla "Rotate" icon.
    /// </summary>
    private static RectTransform _rightScrollIcon;
    private static RectTransform _screen;
    private static RectTransform _rotateAnchor;
    private static RectTransform _rotateIcon;
    private static Image _rotateIconImage;
    private static bool _createFailed;
    private static bool _layoutDirty;

    public static void Update(KeyHints keyHints, Player player)
    {
        bool show = keyHints.m_buildHints != null
            && keyHints.m_buildHints.activeInHierarchy
            && player != null
            && player.InPlaceMode()
            && !ZInput.IsGamepadActive()
            && !Hud.IsPieceSelectionVisible()
            && BetterHammerPlugin.IsHammerEquipped(player);

        BottomRow.Update(keyHints, player, show);
        if (!show)
        {
            if (_container != null && _container.activeSelf)
            {
                _container.SetActive(false);
            }

            return;
        }

        if (_container == null && (_createFailed || !Create(keyHints)))
        {
            return;
        }

        bool alt = BetterHammerPlugin.AltHeld();
        _repairing = player.InRepairMode();
        _canToggleRepair = BetterHammerPlugin.CanToggleRepairMode(player);
        bool snaps = !_repairing && player.m_placementGhost != null;
        foreach (Hint hint in Hints)
        {
            // A hidden hint keeps its space, so the hints around it stay where they are.
            bool shown = hint.Visibility switch
            {
                HintVisibility.AltHeld => alt,
                HintVisibility.SnapOnly => snaps,
                HintVisibility.SelectionOnly => MultiCopy.HasSelection,
                HintVisibility.SelectionOrReselect => MultiCopy.HasSelection || MultiCopy.CanReselect,
                HintVisibility.CopyOnly => GhostGroup.Active,
                HintVisibility.UndoOnly => UndoHistory.CanUndo,
                HintVisibility.RedoOnly => UndoHistory.CanRedo,
                _ => true,
            };
            hint.Group.alpha = shown ? 1f : 0f;

            int label = hint.Choose != null ? Mathf.Clamp(hint.Choose(), 0, hint.Labels.Length - 1) : 0;
            if (label != hint.Showing)
            {
                hint.Showing = label;
                hint.LabelText.text = LabelText(hint.Labels[label]);
            }
        }

        if (!_container.activeSelf)
        {
            _container.SetActive(true);
            _layoutDirty = true;
        }

        if (_layoutDirty)
        {
            foreach (RectTransform stack in _stacks)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(stack);
            }

            _layoutDirty = false;
        }

        AlignStacks();
    }

    /// <summary>
    /// The right stack sits on top of the vanilla hints, its right edge lined up with the right edge of
    /// the vanilla "Rotate" icon as drawn (the icon's rect is wider than the sprite inside it). The left
    /// stack is at a fixed place near the screen's top left corner.
    /// </summary>
    private static void AlignStacks()
    {
        Vector3[] corners = new Vector3[4];
        _rotateAnchor.GetWorldCorners(corners); // 0 = bottom left, 1 = top left, 2 = top right, 3 = bottom right
        float top = corners[2].y;
        float z = corners[2].z;

        Rect iconRect = _rotateIcon.rect;
        float drawnWidth = Mathf.Min(iconRect.width, iconRect.height * SpriteAspect(_rotateIconImage));
        Vector3 iconCentre = _rotateIcon.TransformPoint(iconRect.center);
        float right = iconCentre.x + (drawnWidth / 2f * _rotateIcon.lossyScale.x);
        RectTransform rightStack = _stacks[(int)Side.Right];
        rightStack.position = new Vector3(right, top + (RightStackLift * rightStack.lossyScale.y), z);

        // Then line the stack's scroll icons up with the vanilla one.
        if (_rightScrollIcon != null)
        {
            float offset = iconCentre.x - _rightScrollIcon.TransformPoint(_rightScrollIcon.rect.center).x;
            rightStack.position += new Vector3(offset, 0f, 0f);
        }

        _screen.GetWorldCorners(corners);
        Vector3 scale = _screen.lossyScale;
        _stacks[(int)Side.Left].position = new Vector3(corners[1].x + (LeftStackOffset.x * scale.x), corners[1].y - (LeftStackOffset.y * scale.y), z);
    }

    private static bool Create(KeyHints keyHints)
    {
        Transform keyboard = keyHints.m_buildHints.transform.Find("Keyboard");
        Transform copy = keyboard != null ? keyboard.Find("Copy") : null;
        Transform rotate = keyboard != null ? keyboard.Find("rotate") : null;
        Transform labelTemplate = copy != null ? copy.Find("Text") : null;
        Transform plusTemplate = copy != null ? copy.Find("Text (1)") : null;
        Transform keyTemplate = copy != null ? copy.Find("key_bkg") : null;
        Transform iconTemplate = rotate != null ? rotate.Find("mousew_icon") : null;
        HorizontalLayoutGroup keyboardLayout = keyboard != null ? keyboard.GetComponent<HorizontalLayoutGroup>() : null;

        if (labelTemplate == null || plusTemplate == null || keyTemplate == null || iconTemplate == null || keyboardLayout == null)
        {
            _createFailed = true;
            Debug.LogWarning("BetterHammer: vanilla build key hints layout not as expected, not adding key hints.");
            return false;
        }

        RectTransform rect = new GameObject(ContainerName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(keyHints.m_buildHints.transform, false);

        RectTransform[] stacks = [CreateStack(rect, Side.Left), CreateStack(rect, Side.Right)];

        foreach (Hint hint in Hints)
        {
            // Start from a vanilla multi-key hint (for its row settings), then rebuild its contents.
            GameObject item = Object.Instantiate(copy.gameObject, stacks[(int)hint.Side], false);
            item.name = "BetterHammer_Hint_" + hint.Labels[0].TrimStart('$');
            item.SetActive(true);
            for (int i = item.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(item.transform.GetChild(i).gameObject);
            }

            // Sized with the longer of its labels, so switching label doesn't move the keys.
            hint.LabelText = AddText(labelTemplate, item.transform, LongestLabel(hint));
            hint.Showing = 0;

            hint.Keys = ExpandShortcuts(hint.Keys);
            for (int i = 0; i < hint.Keys.Length; i++)
            {
                if (hint.Keys[i] == NoPlus)
                {
                    // The key before it starts the pair: only the parts before that key line up.
                    hint.AlignedParts = Mathf.Min(hint.AlignedParts, item.transform.childCount - 1);
                    continue;
                }

                if (i > 0 && hint.Keys[i - 1] != NoPlus)
                {
                    _ = AddText(plusTemplate, item.transform, "+");
                }

                if (hint.Keys[i] == ScrollIcon)
                {
                    GameObject icon = Object.Instantiate(iconTemplate.gameObject, item.transform, false);
                    icon.SetActive(true);
                    if (hint.Side == Side.Right)
                    {
                        _rightScrollIcon = (RectTransform)icon.transform;
                    }


                    // Without this the layout sizes the icon from its sprite's native size. Its layout
                    // size is that of a key box, with a width that keeps the sprite's aspect ratio. The
                    // sprite is padded, so it is drawn bigger than that (scaling doesn't affect layout).
                    Image image = icon.GetComponent<Image>();
                    image.preserveAspect = true;
                    float aspect = SpriteAspect(image);
                    LayoutElement iconLayout = icon.GetComponent<LayoutElement>() ?? icon.AddComponent<LayoutElement>();
                    iconLayout.minWidth = iconLayout.preferredWidth = IconHeight * aspect * IconScale;
                    iconLayout.minHeight = iconLayout.preferredHeight = IconHeight;
                    iconLayout.flexibleWidth = iconLayout.flexibleHeight = 0f;
                    icon.transform.localScale = new Vector3(IconScale, IconScale, 1f);
                }
                else
                {
                    GameObject key = Object.Instantiate(keyTemplate.gameObject, item.transform, false);
                    key.SetActive(true);
                    key.GetComponentInChildren<TextMeshProUGUI>().text = KeyText(hint.Keys[i]);
                }
            }

            hint.Item = item;
            hint.Group = item.GetComponent<CanvasGroup>() ?? item.AddComponent<CanvasGroup>();
        }

        // Give matching parts (label, key, "+", key or icon) of a stack's hints the same width, so the
        // keys line up between its rows. All items are active here, so they have a layout to measure.
        foreach (RectTransform stack in stacks)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(stack);
        }

        EqualiseWidths(Side.Left);
        EqualiseWidths(Side.Right);

        // Measured with the longest label; each row starts on its first.
        foreach (Hint hint in Hints)
        {
            hint.LabelText.text = LabelText(hint.Labels[0]);
        }

        _stacks = stacks;
        _screen = (RectTransform)keyHints.GetComponentInParent<Canvas>().rootCanvas.transform;
        _rotateAnchor = (RectTransform)rotate;
        _rotateIcon = (RectTransform)iconTemplate;
        _rotateIconImage = iconTemplate.GetComponent<Image>();
        _container = rect.gameObject;
        _layoutDirty = true;
        return true;
    }

    /// <summary>
    /// One stack of hints: the left stack hangs down from its top left corner, and the others grow
    /// upwards from their bottom right corner.
    /// </summary>
    private static RectTransform CreateStack(RectTransform parent, Side side)
    {
        RectTransform stack = new GameObject(ContainerName + "_" + side, typeof(RectTransform)).GetComponent<RectTransform>();
        stack.SetParent(parent, false);
        stack.pivot = side == Side.Left ? new Vector2(0f, 1f) : new Vector2(1f, 0f);

        VerticalLayoutGroup layout = stack.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = side == Side.Left ? LeftRowSpacing : RowSpacing;
        layout.childAlignment = side == Side.Left ? TextAnchor.UpperLeft : TextAnchor.LowerRight;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = stack.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return stack;
    }

    private static string LongestLabel(Hint hint)
    {
        string longest = "";
        foreach (string token in hint.Labels)
        {
            string label = LabelText(token);
            if (label.Length > longest.Length)
            {
                longest = label;
            }
        }

        return longest;
    }

    private static void EqualiseWidths(Side side)
    {
        // The columns every row has line up. A row with a key pair (see Hint.AlignedParts) doesn't count
        // towards that, and only lines up the parts before its pair.
        int parts = int.MaxValue;
        foreach (Hint hint in Hints)
        {
            if (hint.Side == side && hint.AlignedParts == int.MaxValue)
            {
                parts = Mathf.Min(parts, hint.Item.transform.childCount);
            }
        }

        List<(Transform Item, int Parts)> rows = [];
        foreach (Hint hint in Hints)
        {
            if (hint.Side == side)
            {
                rows.Add((hint.Item.transform, Mathf.Min(Mathf.Min(parts, hint.Item.transform.childCount), hint.AlignedParts)));
            }
        }

        for (int part = 0; part < parts; part++)
        {
            float width = 0f;
            foreach ((Transform item, int count) in rows)
            {
                if (part < count)
                {
                    width = Mathf.Max(width, ((RectTransform)item.GetChild(part)).rect.width);
                }
            }

            foreach ((Transform item, int count) in rows)
            {
                if (part < count)
                {
                    GameObject child = item.GetChild(part).gameObject;
                    LayoutElement layout = child.GetComponent<LayoutElement>() ?? child.AddComponent<LayoutElement>();
                    layout.minWidth = width;
                }
            }
        }
    }

    /// <summary>
    /// The configured keybinds (undo, redo, delete and clear selection) as their modifier and key, named as the
    /// vanilla hints name them.
    /// </summary>
    private static string[] ExpandShortcuts(string[] keys)
    {
        List<string> expanded = [];
        foreach (string key in keys)
        {
            KeyBinding binding = key switch
            {
                UndoKey => UndoHistory.UndoKey,
                RedoKey => UndoHistory.RedoKey,
                DeleteKey => CopyLibrary.DeleteKey,
                ClearKey => MultiCopy.ClearKey,
                _ => null,
            };
            if (binding == null)
            {
                expanded.Add(key);
            }
            else
            {
                expanded.AddRange(binding.HintKeys());
            }
        }

        return [.. expanded];
    }

    private static string KeyText(string key)
    {
        return Localization.instance.Localize(key);
    }

    private static float SpriteAspect(Image image)
    {
        return image.sprite != null ? image.sprite.rect.width / image.sprite.rect.height : 0.6f;
    }

    private static TextMeshProUGUI AddText(Transform template, Transform parent, string text)
    {
        GameObject clone = Object.Instantiate(template.gameObject, parent, false);
        clone.SetActive(true);

        // Vanilla labels can have a fixed width sized for their own text.
        LayoutElement fixedSize = clone.GetComponent<LayoutElement>();
        if (fixedSize != null)
        {
            Object.DestroyImmediate(fixedSize);
        }

        TextMeshProUGUI label = clone.GetComponent<TextMeshProUGUI>();
        label.enableAutoSizing = false;
        label.fontSize = LabelFontSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.text = text;
        return label;
    }

    /// <summary>
    /// The hints live under the HUD, which is rebuilt with each world load.
    /// </summary>
    public static void Reset()
    {
        _container = null;
        _stacks = null;
        _rightScrollIcon = null;
        _screen = null;
        _rotateAnchor = null;
        _rotateIcon = null;
        _rotateIconImage = null;
        _createFailed = false;
        BottomRow.Reset();
        foreach (Hint hint in Hints)
        {
            hint.Item = null;
            hint.Group = null;
        }
    }

    [HarmonyPatch(typeof(KeyHints), "UpdateHints")]
    [Feature(Feature)]
    private static class KeyHints_UpdateHints_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(KeyHints __instance)
        {
            // Drop stale references if the HUD (and our container with it) was destroyed.
            if (!ReferenceEquals(_container, null) && _container == null)
            {
                Reset();
            }

            Update(__instance, Player.m_localPlayer);
        }
    }
}
