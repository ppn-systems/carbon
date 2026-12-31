// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>
/// What a sign of the title row says when the pointer or the keyboard's focus rests on it: its name, what it does and, where
/// there is something, what waits behind it or why it cannot be used.
/// </summary>
internal sealed class BagSignTips
{
    private readonly CachedLabel<(InventoryButton Button, BagSignState State, int Version)> _text = new();

    /// <summary>Gets the sign <paramref name="mouse"/> rests on; <see langword="null"/> when it is on none.</summary>
    public static InventoryButton? At(in InventoryPage page, Vector2? mouse)
    {
        if (mouse is not { } at)
        {
            return null;
        }

        for (InventoryButton button = InventoryButton.Potentials; button < InventoryButton.Close; button++)
        {
            if (InventoryButtons.Hit(in page, button, at))
            {
                return button;
            }
        }

        return null;
    }

    public string Text(InventoryButton button, BagSignState state) =>
        _text.Get((button, state, GameText.Current.Version), static k => Write(k.Button, k.State));

    private static string Write(InventoryButton button, BagSignState state)
    {
        (string name, string line, string? waiting, string? refused) = button switch
        {
            InventoryButton.Potentials => ("inventory.sign_potential", "inventory.sign_potential_tip", "inventory.sign_potential_ready", null),
            InventoryButton.Skills => ("inventory.sign_skills", "inventory.sign_skills_tip", "inventory.sign_skills_training", "notice.skills_need_class"),
            InventoryButton.QuickStack => ("inventory.quick_stack", "inventory.sign_quick_stack_tip", null, null),
            InventoryButton.Sort or InventoryButton.Close or _ => ("inventory.sort", "inventory.sign_sort_tip", null, null),
        };
        string text = GameText.Get(name) + "\n" + GameText.Get(line);
        string? last = !state.Enabled ? refused : state.Lit ? waiting : null;
        return last is null ? text : text + "\n" + GameText.Get(last);
    }
}
