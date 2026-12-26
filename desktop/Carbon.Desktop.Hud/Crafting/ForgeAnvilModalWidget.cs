// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The forge window (<c>[U]</c>), gated by the server's proximity to a blacksmith or a forge anvil: its tabs, the gear
/// grid (<see cref="ForgeGearList"/>), the chosen piece (<see cref="ForgeSelection"/>), the piece in work
/// (<see cref="ForgeWork"/>) and the shown tab.
/// </summary>
internal sealed class ForgeAnvilModalWidget
{
    private static readonly string[] s_tabKeys = ["enchanting.tab.enhance", "enchanting.tab.enchant", "forge.socket.tab"];

    private readonly ForgeGearList _gear = new();
    private readonly ForgeSelection _selection;
    private readonly ForgeWork _work = new();
    private readonly IForgeTab[] _tabs;
    private readonly UiTabStrip _strip = new();
    private readonly ItemCardPopup _card = new();
    private readonly UiGlyphQueue _signs = new();
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private ForgeTab _tab;
    private double _time;

    public ForgeAnvilModalWidget()
    {
        this.Enhance = new EnhanceTab(this.Vfx, _work);
        _selection = new ForgeSelection(this.Enchanting.Show);
        _tabs = [this.Enhance, this.Enchanting, this.Sockets];
    }

    /// <summary>Gets the hammer-on-anvil animation shown in the enhance stage (ADR-024).</summary>
    public ForgeEnhancementVfx Vfx { get; } = new();

    public EnhanceTab Enhance { get; }

    /// <summary>Gets the enchant tab (ADR-052).</summary>
    public EnchantTab Enchanting { get; } = new();

    /// <summary>Gets the gem tab (ADR-093).</summary>
    public GemTab Sockets { get; } = new();

    internal ForgeGearList Gear => _gear;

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
    public void Update(float dt, IWorldReadModel world, bool open = true, bool reduceMotion = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        _time += dt;
        this.Vfx.Update(dt, world.Forge.ForgeResultSerial, world.Forge.LastOutcome);
        this.Enchanting.Observe(dt, world);
        _work.Follow(this.Vfx.IsActive, this.Vfx.PlayingOutcome);
        if (open)
        {
            ForgeContext context = this.Context(world, 0f, 0f);
            this.Shown.Step(dt, in context, reduceMotion);
        }
    }

    /// <summary>Forgets the chosen item: the window is closed, and its next opening may suggest one again.</summary>
    public void Forget()
    {
        _selection.Forget();
        _work.Forget();
        foreach (IForgeTab tab in _tabs)
        {
            tab.Forget();
        }
    }

    /// <summary>
    /// Returns the slot the forge acts on, or <c>-1</c>: the piece in work, else the item the player picked (or this
    /// opening suggested) while it is still in its slot. After a piece broke none is chosen until the player picks.
    /// </summary>
    public int ResolveTargetSlot(IWorldInventoryView world)
    {
        this.Read(world);

        // Screenshot previews frame the most enhanced item, where every outcome is possible.
        int chosen = _selection.Resolve(_slots, _gear.Eligible, preferForged: this.Vfx.IsPreview);
        if (_tab != ForgeTab.Enhance)
        {
            return chosen;
        }

        return _work.IsHeld ? _work.Slot : _work.Broken.IsEmpty ? chosen : -1;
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
    public IForgeRequest? Click(Vector2 mouse, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        int tab = UiTabStrip.HitTest(GetTabsRect(ox, oy), TabCount, mouse);
        if (tab >= 0)
        {
            this.Tab = (ForgeTab)tab;
            return null;
        }

        ForgeContext context = this.Context(world, ox, oy);
        if (_gear.HandleScrollBar(mouse, ox, oy, pressed: true))
        {
            return null;
        }

        if (_gear.TryHit(mouse, ox, oy, out int slot))
        {
            _selection.Pick(slot, _slots);
            _work.Chosen(slot);
            this.Shown.Forget();
            return null;
        }

        return this.Shown.Click(mouse, in context);
    }

    /// <summary>Takes that the request <see cref="Click"/> gave went out.</summary>
    public void Sent() => this.Shown.Sent();

    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(world);
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        for (int tab = 0; tab < TabCount; tab++)
        {
            targets.Add(GetTabRect(ox, oy, tab));
        }

        ForgeContext context = this.Context(world, ox, oy);
        _gear.CollectFocus(targets, ox, oy);
        this.Shown.CollectFocus(targets, in context);
        targets.Add(GetCloseButtonRect(ox, oy));
    }

    /// <summary>Builds what one drawn frame of the window works from.</summary>
    internal ForgeFrame Frame(in HudWindowFrame window, bool pointerDown, bool reduceFlashes, GraphicsQuality sheen)
    {
        (float ox, float oy) = ComputeOrigin(window.ViewportWidth, window.ViewportHeight);
        return new ForgeFrame(window, this.Context(window.World, ox, oy), pointerDown, reduceFlashes, sheen);
    }

    public void DrawSkin(in ForgeFrame frame)
    {
        ForgeContext forge = frame.Forge;
        RectangleF window = GetWindowRect(forge.Ox, forge.Oy);
        RectangleF close = GetCloseButtonRect(forge.Ox, forge.Oy);
        UiWindowFrame.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in window, UiButton.Resolve(in close, frame.Window.Mouse, frame.PointerDown));
        _strip.Draw(
            frame.Window.SpriteBatch, frame.Window.Skin, GetTabsRect(forge.Ox, forge.Oy), TabCount, (int)_tab, frame.Window.AnimTime, frame.Window.ReduceMotion);
        _gear.DrawSkin(in frame);
        UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, GetDetailCardRect(forge.Ox, forge.Oy));
        this.Shown.DrawSkin(in frame);
    }

    public void DrawGeometry(in ForgeFrame frame)
    {
        UiWindowFrame.DrawCloseGlyph(frame.Window.Geometry, GetWindowRect(frame.Forge.Ox, frame.Forge.Oy));
        _gear.DrawGeometry(in frame);
        this.Shown.DrawGeometry(in frame);
    }

    public void DrawText(in ForgeFrame frame)
    {
        ForgeContext forge = frame.Forge;
        _gear.DrawCellText(in frame);
        this.Shown.DrawCellText(in frame);
        UiWindowFrame.DrawTitle(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            GameText.Get("forge.title"),
            forge.Ox + UiMetrics.WindowInset,
            forge.Oy,
            GetCloseButtonRect(forge.Ox, forge.Oy).X - forge.Ox - (UiMetrics.WindowInset * 2f));
        for (int tab = 0; tab < TabCount; tab++)
        {
            UiTabStrip.DrawText(
                frame.Window.SpriteBatch, frame.Window.Font, GameText.Get(s_tabKeys[tab]), GetTabsRect(forge.Ox, forge.Oy), tab, TabCount, tab == (int)_tab);
        }

        _gear.DrawText(in frame);
        this.Shown.DrawText(in frame, _signs);
        _signs.Draw(frame.Window.SpriteBatch, frame.Window.Skin);
    }

    /// <summary>Draws the card of the item under the pointer, on top of the window.</summary>
    internal void DrawCard(in ForgeFrame frame)
    {
        if (frame.Window.Mouse is not { } mouse)
        {
            _card.Hide();
            return;
        }

        ForgeContext forge = frame.Forge;
        HudWindowFrame window = frame.Window;
        RectangleF stage = GetStageRect(forge.Ox, forge.Oy);
        if (_gear.TryGetHovered(mouse, forge.Slots, forge.Ox, forge.Oy, out ItemSlot item, out RectangleF anchor) ||
            this.Shown.TryHover(mouse, in forge, out item, out anchor))
        {
            _card.Render(in window, in item, in anchor);
        }
        else if (forge.Slot >= 0 && stage.Contains(mouse))
        {
            _card.Render(in window, forge.Item, in stage);
        }
        else
        {
            _card.Hide();
        }
    }

    private ForgeContext Context(IWorldReadModel world, float ox, float oy) => new(world, _slots, this.ResolveTargetSlot(world), ox, oy, _time);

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

    // While a piece is in work the enhance tab shows the bag with it as it was.
    private void Read(IWorldInventoryView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.CopyInventorySlots(_slots);
        if (_tab == ForgeTab.Enhance)
        {
            _work.Overlay(_slots);
        }

        _gear.Collect(world.Items.Rules, _slots, _tab);
    }
}
