// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.ItemCells.Cards;
using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Crafting.Enchanting;
using Carbon.App.Hud.Crafting.Enhancing;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.App.Rendering.Effects;
using Carbon.App.Ui.Controls;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.App.Hud.Crafting.Forge;

/// <summary>
/// The forge window (<c>[U]</c>), gated by the server's proximity to a blacksmith or a forge anvil: its tabs, the gear
/// grid (<see cref="ForgeGearList"/>), the chosen piece (<see cref="ForgeSelection"/>), the piece in work
/// (<see cref="ForgeWork"/>) and the shown tab.
/// </summary>
internal sealed class ForgeAnvilModalWidget
{
    private readonly ForgeGearList _gear = new();
    private readonly ForgeSelection _selection;
    private readonly ForgeWork _work = new();
    private readonly ForgeWindowPainter _painter;
    private readonly IForgeTab[] _tabs;
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly IWorldInventoryView _inventory;
    private readonly IForgeSession _anvil;
    private readonly IWorldEconomyView _economy;
    private ForgeTab _tab;
    private double _time;

    internal ForgeAnvilModalWidget(IWorldInventoryView inventory, IWorldEconomyView economy, ItemCardFactory cards)
    {
        _painter = new ForgeWindowPainter(cards);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        _inventory = inventory;
        _anvil = economy.Forge;
        this.Enhance = new EnhanceTab(this.Vfx, _work, inventory, economy);
        this.Enchanting = new EnchantTab(inventory, economy);
        this.Sockets = new GemTab(inventory, economy);
        this.Combining = new CombineTab(inventory, economy);
        _economy = economy;
        _selection = new ForgeSelection(this.Enchanting.Show, _work);
        _tabs = [this.Enhance, this.Enchanting, this.Sockets, this.Combining];
    }

    /// <summary>Gets the hammer-on-anvil animation shown in the enhance stage (ADR-024).</summary>
    public ForgeEnhancementVfx Vfx { get; } = new();

    public EnhanceTab Enhance { get; }

    /// <summary>Gets the enchant tab (ADR-052).</summary>
    public EnchantTab Enchanting { get; }

    /// <summary>Gets the gem tab (ADR-093).</summary>
    public GemTab Sockets { get; }

    /// <summary>Gets the combine tab (ADR-226).</summary>
    public CombineTab Combining { get; }

    internal ForgeGearList Gear => _gear;

    internal ForgeWork Work => _work;

    private IForgeTab Shown => _tabs[(int)_tab];

    /// <summary>Gets or sets the shown tab.</summary>
    public ForgeTab Tab
    {
        get => _tab;
        set
        {
            if (_tab != value)
            {
                this.Shown.Forget();
                _tab = value;
                _selection.DropSuggestion();
                _gear.Top();
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether the enchant tab is shown; the HUD's capture hooks open it so.</summary>
    public bool EnchantMode
    {
        get => _tab == ForgeTab.Enchant;
        set => this.Show(ForgeTab.Enchant, value);
    }

    /// <summary>Gets or sets a value indicating whether the gem tab is shown; the HUD's capture hooks open it so.</summary>
    public bool SocketMode
    {
        get => _tab == ForgeTab.Gems;
        set => this.Show(ForgeTab.Gems, value);
    }

    /// <summary>
    /// Advances the forge animation, picks up new server results and ends the work when the hammer stops. The shown tab
    /// moves only while the window is <paramref name="open"/>.
    /// </summary>
    public void Update(float dt, bool open = true, bool reduceMotion = false)
    {
        _time += dt;
        this.Vfx.Update(dt, _anvil.ForgeResultSerial, _anvil.LastOutcome, _anvil.LastNewLevel);
        this.Enchanting.Observe(dt);
        _work.Follow(this.Vfx.IsActive, this.Vfx.PlayingOutcome);
        if (open)
        {
            ForgeContext context = this.Context(0f, 0f);
            this.Shown.Step(dt, in context, reduceMotion);
        }
    }

    /// <summary>Forgets the chosen item: the window is closed, and its next opening may suggest one again.</summary>
    public void Forget()
    {
        _selection.Forget();
        _work.Forget();
        this.Enhance.Close();
        this.Sockets.Drill.Close();
        foreach (IForgeTab tab in _tabs)
        {
            tab.Forget();
        }
    }

    /// <summary>
    /// Returns the slot the forge acts on, or <c>-1</c>: the piece in work, else the item the player picked (or this
    /// opening suggested) while it is still in its slot. After a piece broke none is chosen until the player picks.
    /// </summary>
    public int ResolveTargetSlot()
    {
        this.Read();

        // Screenshot previews frame the most enhanced item, where every outcome is possible.
        int chosen = _selection.Resolve(_slots, _gear.Eligible, preferForged: this.Vfx.IsPreview);
        if (_tab != ForgeTab.Enhance)
        {
            return chosen;
        }

        return _work.IsHeld ? _work.Slot : _work.Broken.IsEmpty ? chosen : -1;
    }

    /// <summary>Picks the first piece with <paramref name="itemId"/> that the shown tab lists, if any.</summary>
    public void Choose(uint itemId)
    {
        this.Read();
        foreach (ushort slot in _gear.Eligible)
        {
            if (_slots[slot].ItemId == itemId)
            {
                _selection.Pick(slot, _slots);
                _work.Chosen(slot);
                return;
            }
        }
    }

    public void Scroll(int rows) => _ = _gear.Range.Step(rows);

    /// <summary>A new press, wherever it lands, ends the drag of the gear grid.</summary>
    public void BeginPress() => _gear.ReleaseScrollBar();

    /// <summary>Follows a held scroll bar.</summary>
    public void Drag(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        _ = _gear.HandleScrollBar(mouse, ox, oy, pressed: false);
    }

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        return GetWindowRect(ox, oy).Contains(mousePos);
    }

    public bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        return GetCloseButtonRect(ox, oy).Contains(mousePos);
    }

    /// <summary>Takes a press inside the window, and gives what it asks the server for, if anything.</summary>
    public IForgeRequest? Click(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        int tab = UiTabStrip.HitTest(GetTabsRect(ox, oy), TabCount, mouse);
        if (tab >= 0)
        {
            this.Tab = (ForgeTab)tab;
            return null;
        }

        ForgeContext context = this.Context(ox, oy);
        if (this.Shown.WholeWidth)
        {
            return this.Shown.Click(mouse, in context);
        }

        if (_gear.HandleScrollBar(mouse, ox, oy, pressed: true))
        {
            return null;
        }

        if (_gear.TryHit(mouse, ox, oy, out int slot))
        {
            _selection.Pick(slot, _slots);
            _work.Chosen(slot);

            // The odds bar glides from one piece to the next; the other tabs start over.
            if (_tab != ForgeTab.Enhance)
            {
                this.Shown.Forget();
            }

            return null;
        }

        IForgeRequest? request = this.Shown.Click(mouse, in context);

        // The socket tab offers the way to the combine tab for the gem it shows.
        if (this.Sockets.TryTakeCombine(out Gem gem))
        {
            this.Tab = ForgeTab.Combine;
            this.Combining.Choose(gem);
        }

        return request;
    }

    /// <summary>Takes that the request <see cref="Click"/> gave went out.</summary>
    public void Sent() => this.Shown.Sent();

    public void CollectFocus(FocusTargets targets, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(targets);
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        for (int tab = 0; tab < TabCount; tab++)
        {
            targets.Add(GetTabRect(ox, oy, tab));
        }

        ForgeContext context = this.Context(ox, oy);
        if (!this.Shown.WholeWidth)
        {
            _gear.CollectFocus(targets, ox, oy);
        }

        this.Shown.CollectFocus(targets, in context);
        targets.Add(GetCloseButtonRect(ox, oy));
    }

    /// <summary>Builds what one drawn frame of the window works from.</summary>
    internal ForgeFrame Frame(in WindowFrame window, bool pointerDown, bool reduceFlashes, GraphicsQuality sheen)
    {
        (float ox, float oy) = ComputeOrigin(window.ViewportWidth, window.ViewportHeight);
        return new ForgeFrame(window, this.Context(ox, oy), pointerDown, reduceFlashes, sheen);
    }

    public void DrawSkin(in ForgeFrame frame) => _painter.DrawSkin(
        in frame, _tab, _gear, this.Shown, CombineBag.CanCombineSomething(frame.Forge.Rules, frame.Forge.Slots, _economy.LocalPlayerGold));

    public void DrawGeometry(in ForgeFrame frame) => ForgeWindowPainter.DrawGeometry(in frame, _gear, this.Shown);

    public void DrawText(in ForgeFrame frame) => _painter.DrawText(in frame, _tab, _gear, this.Shown);

    /// <summary>Draws the card of the item under the pointer, on top of the window.</summary>
    internal void DrawCard(in ForgeFrame frame) => _painter.DrawCard(in frame, _gear, this.Shown);

    private ForgeContext Context(float ox, float oy) => new(_inventory.Items.Rules, _slots, this.ResolveTargetSlot(), ox, oy, _time);

    // Leaving a tab that is not shown changes nothing.
    private void Show(ForgeTab tab, bool shown)
    {
        if (shown)
        {
            this.Tab = tab;
        }
        else if (_tab == tab)
        {
            this.Tab = ForgeTab.Enhance;
        }
    }

    // While a piece is in work every tab shows the bag with it as it was.
    private void Read()
    {
        _inventory.CopyInventorySlots(_slots);
        _work.Overlay(_slots);
        _gear.Collect(_inventory.Items.Rules, _slots, _tab);
    }
}
