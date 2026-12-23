// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Silk.NET.Input;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// The one table of gameplay key bindings: the desktop input controller polls these keys and the Controls page lists
/// these rows, so a key cannot change in one place without the other.
/// </summary>
public static class ControlBindings
{
    /// <summary>The move binding.</summary>
    public static readonly ControlBinding Move = new(Key.Unknown, "settings.key.move", "settings.action.move");

    /// <summary>The sprint binding.</summary>
    public static readonly ControlBinding Sprint = new(Key.Unknown, "settings.key.sprint", "settings.action.sprint");

    /// <summary>The jump binding.</summary>
    public static readonly ControlBinding Jump = new(Key.Space, "settings.key.jump", "settings.action.jump");

    /// <summary>The attack binding.</summary>
    public static readonly ControlBinding Attack = new(Key.Unknown, "settings.key.attack", "settings.action.attack");

    /// <summary>The select slot binding.</summary>
    public static readonly ControlBinding SelectSlot = new(Key.Unknown, "settings.key.select_slot", "settings.action.select_slot");

    /// <summary>The lock target binding.</summary>
    public static readonly ControlBinding LockTarget = new(Key.Tab, "settings.key.lock_target", "settings.action.lock_target");

    /// <summary>The interact binding.</summary>
    public static readonly ControlBinding Interact = new(Key.F, "settings.key.pickup", "settings.action.pickup");

    /// <summary>The harvest binding.</summary>
    public static readonly ControlBinding Harvest = new(Key.G, "settings.key.harvest", "settings.action.harvest");

    /// <summary>The door binding.</summary>
    public static readonly ControlBinding Door = new(Key.V, "settings.key.door", "settings.action.door");

    /// <summary>The drop binding.</summary>
    public static readonly ControlBinding Drop = new(Key.X, "settings.key.drop", "settings.action.drop");

    /// <summary>The rest binding.</summary>
    public static readonly ControlBinding Rest = new(Key.T, "settings.key.rest", "settings.action.rest");

    /// <summary>The chat binding.</summary>
    public static readonly ControlBinding Chat = new(Key.Slash, "settings.key.chat", "settings.action.chat");

    /// <summary>Submits chat or confirms a dialog and death-screen respawn.</summary>
    public static readonly ControlBinding Confirm = new(Key.Enter, "settings.key.confirm", string.Empty);

    /// <summary>The inventory binding.</summary>
    public static readonly ControlBinding Inventory = new(Key.E, "settings.key.inventory", "settings.action.inventory");

    /// <summary>The craft binding.</summary>
    public static readonly ControlBinding Craft = new(Key.C, "settings.key.craft", "settings.action.craft");

    /// <summary>The forge binding.</summary>
    public static readonly ControlBinding Forge = new(Key.U, "settings.key.forge", "settings.action.forge");

    /// <summary>The repair binding.</summary>
    public static readonly ControlBinding Repair = new(Key.N, "settings.key.repair", "settings.action.repair");

    /// <summary>The build binding.</summary>
    public static readonly ControlBinding Build = new(Key.B, "settings.key.build", "settings.action.build");

    /// <summary>The rotate binding.</summary>
    public static readonly ControlBinding Rotate = new(Key.R, "settings.key.rotate", "settings.action.rotate");

    /// <summary>The demolish binding.</summary>
    public static readonly ControlBinding Demolish = new(Key.Z, "settings.key.demolish", "settings.action.demolish");

    /// <summary>The social binding.</summary>
    public static readonly ControlBinding Social = new(Key.O, "settings.key.social", "settings.action.social");

    /// <summary>The map binding.</summary>
    public static readonly ControlBinding Map = new(Key.M, "settings.key.map", "settings.action.map");

    /// <summary>The codex &amp; wardrobe binding (ADR-079).</summary>
    public static readonly ControlBinding Codex = new(Key.J, "settings.key.codex", "settings.action.codex");

    /// <summary>The pet window binding (ADR-104).</summary>
    public static readonly ControlBinding Pets = new(Key.K, "settings.key.pets", "settings.action.pets");

    /// <summary>Opens or closes the quest book (ADR-107).</summary>
    public static readonly ControlBinding Quests = new(Key.L, "settings.key.quests", "settings.action.quests");

    /// <summary>The hide hud binding.</summary>
    public static readonly ControlBinding HideHud = new(Key.F1, "settings.key.hide_hud", "settings.action.hide_hud");

    /// <summary>The screenshot binding.</summary>
    public static readonly ControlBinding Screenshot = new(Key.F12, "settings.key.screenshot", "settings.action.screenshot");

    /// <summary>The menu binding.</summary>
    public static readonly ControlBinding Menu = new(Key.Escape, "settings.key.menu", "settings.action.menu");

    private static readonly ControlBinding[] s_gameplay =
        [Move, Sprint, Jump, Attack, SelectSlot, LockTarget, Interact, Harvest, Door, Drop, Rest, Chat];

    private static readonly ControlBinding[] s_menus =
        [Inventory, Craft, Forge, Repair, Build, Rotate, Demolish, Social, Map, Codex, Quests, Pets, HideHud, Screenshot, Menu];

    /// <summary>Gets the left column of the Controls page: moving, fighting and acting in the world.</summary>
    public static ReadOnlySpan<ControlBinding> Gameplay => s_gameplay;

    /// <summary>Gets the right column of the Controls page: windows, building and the client.</summary>
    public static ReadOnlySpan<ControlBinding> Menus => s_menus;
}
