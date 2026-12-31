// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Windows.PlayerTabs;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Crafting;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The unified tabbed player window.</summary>
public sealed class PlayerWindow : HudWindow
{
    private readonly HudPlayerTab[] _tabs; // indexed by PlayerModalTab
    private readonly InventoryTab _inventory;
    private readonly CraftingTab _crafting;
    private readonly CharacterTab _character;
    private readonly List<SkillDefinition> _skillScratch = new(8);
    private PlayerModalTab _activeTab = PlayerModalTab.Inventory;

    internal PlayerWindow(InventoryTab inventory, CharacterTab character, CraftingTab crafting, SkillsTab skills)
    {
        _inventory = inventory;
        _crafting = crafting;
        _character = character;
        _tabs = [inventory, character, crafting, skills];
        foreach (HudPlayerTab tab in _tabs)
        {
            tab.Window = this;
        }
    }

    /// <summary>Gets or sets the tab the window shows.</summary>
    public PlayerModalTab ActiveTab
    {
        get => _activeTab;
        set
        {
            _activeTab = value;
            this.Active.OnActivated();
        }
    }

    /// <summary>Gets or sets whether closing the Character or Skills page returns to Inventory instead of closing the window.</summary>
    public bool ReturnToInventoryOnClose { get; set; }

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.Active.IsCapturingText;

    /// <summary>Puts a stack carried over the bag back without a request.</summary>
    public void PutDown() => _inventory.PutDown();

    // The bag's page takes its own frame: a drag, a question, the catalog. The other pages hear it as any window does.
    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.ActiveTab == PlayerModalTab.Inventory)
        {
            _inventory.HandleInput(session, session, session.Bag, session.Storage, in input);
        }
        else
        {
            base.HandleInput(session, in input);
        }
    }

    // The bag's question, then a focused search box.
    internal override bool TryEscapeBeforeDetails()
    {
        if (_inventory.Question.IsOpen)
        {
            _inventory.Question.Close();
        }
        else if (_crafting.IsCapturingText)
        {
            _crafting.Search.IsFocused = false;
        }
        else if (_inventory.IsCapturingText)
        {
            _inventory.Creative.SearchInput.IsFocused = false;
        }
        else
        {
            return false;
        }

        return true;
    }

    // The character sheet's questions, then a page opened from the bag goes back to it.
    internal override bool HandleEscape(IWorldSession session)
    {
        if (this.ActiveTab == PlayerModalTab.Character && (_character.IsCharacterRespecPopupOpen || _character.IsCharacterUpgradePopupOpen))
        {
            _character.CloseCharacterRespecPopup();
            _character.CloseCharacterUpgradePopup();
            return true;
        }

        if (this.ActiveTab is PlayerModalTab.Character or PlayerModalTab.Skills && this.ReturnToInventoryOnClose)
        {
            this.ReturnToInventoryOnClose = false;
            this.ActiveTab = PlayerModalTab.Inventory;
            return true;
        }

        return false;
    }

    internal override bool IsCarryingStack => _inventory.CarriedSlot >= 0 || _inventory.Creative.CarriedItemId != 0;

    internal override int FocusPage => ((int)this.ActiveTab << 4) | this.Active.FocusPage;

    private HudPlayerTab Active => _tabs[(int)this.ActiveTab];

    /// <summary>Returns whether <paramref name="world"/> currently has at least one accessible class skill.</summary>
    public bool HasAccessibleClassSkills(IWorldCombatView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return PlayerModalTabs.HasClassSkills(world, _skillScratch);
    }

    /// <summary>
    /// Opens or switches to <paramref name="tab"/>, or closes the window if it already shows <paramref name="tab"/>.
    /// Returns <see langword="false"/> if <paramref name="tab"/> is <see cref="PlayerModalTab.Skills"/> and the character has no class skills.
    /// </summary>
    public bool OpenOrToggle(IWorldCombatView world, PlayerModalTab tab)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (tab == PlayerModalTab.Skills && !this.HasAccessibleClassSkills(world))
        {
            return false;
        }

        // A reopened window does not take the keyboard by itself, and the key or a tab always lists every recipe.
        _crafting.Search.IsFocused = false;
        if (tab == PlayerModalTab.Crafting)
        {
            _crafting.ShowStation(null);
        }

        if (this.IsOpen && this.ActiveTab == tab)
        {
            this.Registry.Close(this);
            _inventory.Creative.SearchInput.IsFocused = false;
            _inventory.Creative.ClearCarried();
            return true;
        }

        this.ReturnToInventoryOnClose = false;
        this.Registry.CloseOthers(this);
        this.Registry.Open(this);
        this.ActiveTab = tab;
        if (tab != PlayerModalTab.Inventory)
        {
            this.PutDown();
        }

        return true;
    }

    /// <summary>
    /// Opens the crafting page, listing only what <paramref name="station"/> makes, or everything for
    /// <see langword="null"/>. An open page only changes what it lists.
    /// </summary>
    public void OpenCraftingAt(IWorldCombatView world, CraftingStation? station)
    {
        if (!this.IsOpen || this.ActiveTab != PlayerModalTab.Crafting)
        {
            _ = this.OpenOrToggle(world, PlayerModalTab.Crafting);
        }

        _crafting.ShowStation(station);
    }

    /// <summary>Leaves a page opened from the inventory back to it; closes the window otherwise.</summary>
    public void CloseOrReturnFromPopupTab()
    {
        if (this.ReturnToInventoryOnClose)
        {
            this.ReturnToInventoryOnClose = false;
            this.ActiveTab = PlayerModalTab.Inventory;
        }
        else
        {
            this.Registry.Close(this);
        }
    }

    internal override void OnClosed()
    {
        this.ReturnToInventoryOnClose = false;
        this.PutDown();
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        this.Active.Render(in f);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => this.Active.HitCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => this.Active.Contains(mouse, width, height);

    internal override TextFieldBuffer? TextField => this.Active.TextField;

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p) => this.Active.HandlePointer(session, in p);

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches) => this.Active.HandleWheel(session, in p, notches);

    internal override void HandleDrag(IWorldSession session, in HudWindowInput p) => this.Active.HandleDrag(session, in p);

    internal override void HandleConfirm(IWorldSession session, in HudWindowInput p) => this.Active.HandleConfirm(session, in p);

    internal override void CycleTextFields() => this.Active.CycleTextFields();

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        this.Active.CollectFocus(targets, world, width, height);
}
