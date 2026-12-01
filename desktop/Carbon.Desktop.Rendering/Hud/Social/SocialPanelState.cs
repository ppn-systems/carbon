// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Hud.Social;

/// <summary>
/// The Social panel's state (ADR-060): open or closed, the tab on screen, the scroll position, the hovered row, the
/// name menu and the two-click confirmation of Leave and Disband. The scene drives it; the widget draws it.
/// </summary>
public sealed class SocialPanelState
{
    /// <summary>Seconds a Leave or Disband button waits for its confirming second click.</summary>
    public const float ConfirmSeconds = 3f;

    private readonly List<SocialMenuAction> _menuItems = new(8);

    /// <summary>Gets whether the panel is open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Gets the tab on screen.</summary>
    public SocialTab ActiveTab { get; private set; }

    /// <summary>Gets or sets how many rows the list is scrolled down.</summary>
    public int ScrollRows { get; set; }

    /// <summary>Gets or sets the row under the mouse (-1 when none).</summary>
    public int HoverRow { get; set; } = -1;

    /// <summary>Gets the name the menu acts on (empty when closed).</summary>
    public string MenuName { get; private set; } = string.Empty;

    /// <summary>Gets the menu's top-left corner.</summary>
    public Vector2 MenuAnchor { get; private set; }

    /// <summary>Gets the menu's entries.</summary>
    public List<SocialMenuAction> MenuItems => _menuItems;

    /// <summary>Gets whether the name menu is open.</summary>
    public bool IsMenuOpen => this.MenuName.Length > 0;

    /// <summary>Gets the seconds left in which a second click on the armed footer button confirms it (0 when none is armed).</summary>
    public float ConfirmLeft { get; private set; }

    /// <summary>Opens or closes the panel.</summary>
    public void Toggle()
    {
        if (this.IsOpen)
        {
            this.Close();
        }
        else
        {
            this.Open(this.ActiveTab);
        }
    }

    /// <summary>Opens the panel on a tab.</summary>
    /// <param name="tab">The tab.</param>
    public void Open(SocialTab tab)
    {
        this.IsOpen = true;
        this.SelectTab(tab);
    }

    /// <summary>Closes the panel and its menu.</summary>
    public void Close()
    {
        this.IsOpen = false;
        this.CloseMenu();
        this.ConfirmLeft = 0f;
        this.HoverRow = -1;
    }

    /// <summary>Shows a tab from the top.</summary>
    /// <param name="tab">The tab.</param>
    public void SelectTab(SocialTab tab)
    {
        this.ActiveTab = tab;
        this.ScrollRows = 0;
        this.ConfirmLeft = 0f;
        this.CloseMenu();
    }

    /// <summary>Opens the name menu.</summary>
    /// <param name="name">The player the menu acts on.</param>
    /// <param name="anchor">The menu's top-left corner.</param>
    /// <param name="items">The entries (at least one).</param>
    public void OpenMenu(string name, Vector2 anchor, ReadOnlySpan<SocialMenuAction> items)
    {
        _menuItems.Clear();
        foreach (SocialMenuAction item in items)
        {
            _menuItems.Add(item);
        }

        this.MenuName = _menuItems.Count > 0 ? name ?? string.Empty : string.Empty;
        this.MenuAnchor = anchor;
    }

    /// <summary>Closes the name menu.</summary>
    public void CloseMenu()
    {
        this.MenuName = string.Empty;
        _menuItems.Clear();
    }

    /// <summary>Arms a footer button, or confirms it when it is already armed.</summary>
    /// <returns><see langword="true"/> when this click confirmed the armed button.</returns>
    public bool ArmOrConfirm()
    {
        if (this.ConfirmLeft > 0f)
        {
            this.ConfirmLeft = 0f;
            return true;
        }

        this.ConfirmLeft = ConfirmSeconds;
        return false;
    }

    /// <summary>Counts down the confirmation window.</summary>
    /// <param name="dt">Frame seconds.</param>
    public void Step(float dt) => this.ConfirmLeft = Math.Max(0f, this.ConfirmLeft - Math.Max(0f, dt));
}
