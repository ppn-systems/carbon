// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The forge window (<c>[U]</c>), gated by the server's proximity to a blacksmith or a forge anvil: its tabs, the gear
/// list (<see cref="ForgeGearList"/>), the chosen piece (<see cref="ForgeSelection"/>) and the work of the shown tab.
/// </summary>
internal sealed class ForgeAnvilModalWidget
{
    private static readonly string[] s_tabKeys = ["enchanting.tab.enhance", "enchanting.tab.enchant", "forge.socket.tab"];

    private readonly ForgeGearList _gear = new();
    private readonly ForgeSelection _selection;
    private readonly EnhanceView _enhanceView;
    private readonly EnchantingView _enchantingView;
    private readonly UiTabStrip _tabs = new();
    private readonly ItemCardPopup _card = new();
    private readonly UiGlyphQueue _signs = new();
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private ForgeTab _tab;
    private double _time;

    public ForgeAnvilModalWidget()
    {
        this.Enhance = new EnhancePanel(this.Vfx);
        _enhanceView = new EnhanceView(this.Enhance, this.Vfx);
        _enchantingView = new EnchantingView(this.Enchanting);
        _selection = new ForgeSelection(this.Enchanting.Show);
    }

    /// <summary>Gets the hammer-on-anvil animation shown in the enhance stage (ADR-024).</summary>
    public ForgeEnhancementVfx Vfx { get; } = new();

    public EnhancePanel Enhance { get; }

    /// <summary>Gets the enchant tab (ADR-052).</summary>
    public EnchantingPanel Enchanting { get; } = new();

    /// <summary>Gets the gem tab (ADR-093).</summary>
    public SocketPanel Sockets { get; } = new();

    /// <summary>Gets or sets the shown tab.</summary>
    public ForgeTab Tab
    {
        get => _tab;
        set
        {
            if (_tab != value)
            {
                _tab = value;
                this.Sockets.Forget();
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
    /// Advances the forge animation and picks up new server results. The sockets are looked at only while the window is
    /// <paramref name="open"/>.
    /// </summary>
    public void Update(float dt, IWorldReadModel world, bool open = true)
    {
        ArgumentNullException.ThrowIfNull(world);
        _time += dt;
        this.Vfx.Update(dt, world.Forge.ForgeResultSerial, world.Forge.LastOutcome);
        this.Enchanting.Update(dt, world);
        if (open && _tab == ForgeTab.Gems)
        {
            this.Sockets.Observe(world, world, this.ResolveTargetSlot(world), _time);
        }
    }

    /// <summary>Forgets the chosen item: the window is closed, and its next opening may suggest one again.</summary>
    public void Forget()
    {
        _selection.Forget();
        this.Sockets.Forget();
    }

    /// <summary>
    /// Returns the slot the forge acts on, or <c>-1</c>: the item the player picked (or this opening suggested) while it
    /// is still in its slot.
    /// </summary>
    public int ResolveTargetSlot(IWorldInventoryView world)
    {
        this.Read(world);

        // Screenshot previews frame the most enhanced item, where every outcome is possible.
        return _selection.Resolve(_slots, _gear.Eligible, preferForged: this.Vfx.IsPreview);
    }

    internal ForgeGearList Gear => _gear;

    public void Scroll(int delta) => _ = _gear.Range.Step(delta);

    /// <summary>A new press, wherever it lands, ends the drag of the gear list.</summary>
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

    public bool TryHitTestForgeButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        return _tab == ForgeTab.Enhance && GetForgeButtonRect(ox, oy).Contains(mousePos);
    }

    /// <summary>Handles a click on a tab, the gear list or a protection scroll.</summary>
    public bool TrySelectGearAt(Vector2 mousePos, IWorldInventoryView world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        int tab = UiTabStrip.HitTest(GetTabsRect(ox, oy), TabCount, mousePos);
        if (tab >= 0)
        {
            this.Tab = (ForgeTab)tab;
            return true;
        }

        this.Read(world);
        if (_gear.HandleScrollBar(mousePos, ox, oy, pressed: true) ||
            (_tab == ForgeTab.Enhance && this.Enhance.HandleClick(mousePos, ox, oy, world.Items.Rules.Enhancement)))
        {
            return true;
        }

        if (_gear.TryHit(mousePos, ox, oy, out int slot))
        {
            _selection.Pick(slot, _slots);
            this.Sockets.Forget();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Handles a click on the enchant tab's card (ADR-052). Returns whether it was consumed; <paramref name="submit"/>
    /// names the request to send when the action button was pressed on a valid action.
    /// </summary>
    public bool TryHandleEnchantClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out EnchantRequest submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = default;
        if (_tab != ForgeTab.Enchant)
        {
            return false;
        }

        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        int slot = this.ResolveTargetSlot(world);
        ItemSlot target = this.Item(slot);
        if (!this.Enchanting.HandleClick(mousePos, ox, oy, world, in target, out bool send))
        {
            return false;
        }

        if (send && slot >= 0)
        {
            submit = new EnchantRequest(
                (ushort)slot,
                this.Enchanting.Action,
                (ushort)this.Enchanting.ResolveScroll(world.Items.Rules),
                (byte)Math.Max(0, this.Enchanting.SelectedLine));
        }

        return true;
    }

    /// <summary>
    /// Handles a click on the gem tab's card. Returns whether it was consumed; <paramref name="submit"/> names the
    /// request to send when the action button was pressed on a valid action.
    /// </summary>
    public bool TryHandleSocketClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out SocketRequest submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = default;
        if (_tab != ForgeTab.Gems)
        {
            return false;
        }

        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        return this.Sockets.HandleClick(mousePos, ox, oy, world, this.ResolveTargetSlot(world), _time, out submit);
    }

    /// <summary>
    /// Gives the protection scroll the next attempt spends (<c>0</c>: none). Returns <see langword="false"/> when the one
    /// picked applies and none is carried: the attempt must not go out unprotected.
    /// </summary>
    public bool TryResolveProtection(IWorldInventoryView world, out ushort scrollItemId)
    {
        ArgumentNullException.ThrowIfNull(world);
        ItemSlot item = this.Item(this.ResolveTargetSlot(world));
        return this.Enhance.TryResolveProtection(world.Items.Rules, _slots, in item, out scrollItemId);
    }

    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(world);
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        for (int tab = 0; tab < TabCount; tab++)
        {
            targets.Add(GetTabRect(ox, oy, tab));
        }

        int slot = this.ResolveTargetSlot(world);
        _gear.CollectFocus(targets, ox, oy);
        ItemSlot item = this.Item(slot);
        switch (_tab)
        {
            case ForgeTab.Enchant:
                this.Enchanting.CollectFocus(targets, world, in item, ox, oy);
                break;
            case ForgeTab.Gems:
                this.Sockets.CollectFocus(targets, world, slot, ox, oy);
                break;
            case ForgeTab.Enhance:
            default:
                this.Enhance.CollectFocus(targets, world, _slots, in item, ox, oy);
                break;
        }

        targets.Add(GetCloseButtonRect(ox, oy));
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown = false,
        float time = 0f,
        bool reduceMotion = false,
        bool reduceFlashes = false)
    {
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        int slot = this.ResolveTargetSlot(inventory);
        ItemSlot item = this.Item(slot);
        RectangleF window = GetWindowRect(ox, oy);
        RectangleF close = GetCloseButtonRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, pointerDown));
        _tabs.Draw(spriteBatch, skin, GetTabsRect(ox, oy), TabCount, (int)_tab, time, reduceMotion);
        _gear.DrawSkin(spriteBatch, skin, inventory, _slots, slot, ox, oy, mouseScreenPos, pointerDown);
        UiSurface.DrawCard(spriteBatch, skin, GetDetailCardRect(ox, oy));
        switch (_tab)
        {
            case ForgeTab.Enchant:
                _enchantingView.DrawSkin(spriteBatch, skin, inventory, economy, in item, ox, oy, mouseScreenPos, pointerDown, reduceMotion, reduceFlashes);
                break;
            case ForgeTab.Gems:
                this.Sockets.DrawSkin(spriteBatch, skin, inventory, economy, slot, ox, oy, mouseScreenPos, pointerDown);
                break;
            case ForgeTab.Enhance:
            default:
                _enhanceView.DrawSkin(spriteBatch, skin, inventory, economy, _slots, in item, ox, oy, mouseScreenPos, pointerDown);
                break;
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        in StageStyle stage,
        float animTime = 0f,
        GraphicsQuality quality = GraphicsQuality.Medium)
    {
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        UiWindowFrame.DrawCloseGlyph(batch, GetWindowRect(ox, oy));
        int slot = this.ResolveTargetSlot(world);
        ItemSlot item = this.Item(slot);
        _gear.DrawGeometry(batch, world, art, _slots, ox, oy, animTime, quality);
        switch (_tab)
        {
            case ForgeTab.Enchant:
                _enchantingView.DrawGeometry(batch, world, art, in item, ox, oy, animTime, quality, stage.ReduceMotion);
                break;
            case ForgeTab.Gems:
                this.Sockets.DrawGeometry(batch, world, art, slot, ox, oy, animTime, quality);
                break;
            case ForgeTab.Enhance:
            default:
                _enhanceView.DrawGeometry(batch, world, art, in item, ox, oy, animTime, quality, in stage);
                break;
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos = null,
        bool pointerDown = false,
        bool reduceMotion = false)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        (float ox, float oy) = ComputeOrigin(viewportWidth, viewportHeight);
        int slot = this.ResolveTargetSlot(inventory);
        ItemSlot item = this.Item(slot);
        _gear.DrawCellText(spriteBatch, skin, fonts, inventory, _slots, ox, oy);
        if (_tab == ForgeTab.Enchant)
        {
            EnchantingView.DrawCellText(spriteBatch, skin, fonts, inventory, in item, ox, oy);
        }
        else if (_tab == ForgeTab.Gems)
        {
            this.Sockets.DrawCellText(spriteBatch, skin, fonts, inventory, ox, oy);
        }

        UiWindowFrame.DrawTitle(
            spriteBatch, fonts.Ui, GameText.Get("forge.title"), ox + UiMetrics.WindowInset, oy, GetCloseButtonRect(ox, oy).X - ox - (UiMetrics.WindowInset * 2f));
        for (int tab = 0; tab < TabCount; tab++)
        {
            UiTabStrip.DrawText(spriteBatch, fonts.Ui, GameText.Get(s_tabKeys[tab]), GetTabsRect(ox, oy), tab, TabCount, tab == (int)_tab);
        }

        _gear.DrawText(spriteBatch, skin, fonts, inventory, _slots, ox, oy);
        switch (_tab)
        {
            case ForgeTab.Enchant:
                _enchantingView.DrawText(spriteBatch, _signs, skin, fonts.Ui, inventory, economy, in item, ox, oy, mouseScreenPos, pointerDown, reduceMotion);
                break;
            case ForgeTab.Gems:
                this.Sockets.DrawText(spriteBatch, _signs, skin, fonts, inventory, economy, slot, ox, oy, mouseScreenPos, pointerDown);
                break;
            case ForgeTab.Enhance:
            default:
                _enhanceView.DrawText(spriteBatch, _signs, skin, fonts, inventory, economy, _slots, in item, ox, oy, mouseScreenPos, pointerDown);
                break;
        }

        _signs.Draw(spriteBatch, skin);
    }

    /// <summary>Draws the card of the item under the pointer, on top of the window.</summary>
    internal void DrawCard(in HudWindowFrame frame)
    {
        if (frame.Mouse is not { } mouse)
        {
            _card.Hide();
            return;
        }

        (float ox, float oy) = ComputeOrigin(frame.ViewportWidth, frame.ViewportHeight);
        int slot = this.ResolveTargetSlot(frame.World);
        ItemSlot item = this.Item(slot);
        ItemRules rules = frame.World.Items.Rules;
        RectangleF stage = GetStageRect(ox, oy);
        if (_gear.TryGetHovered(mouse, _slots, ox, oy, out ItemSlot hovered, out RectangleF anchor))
        {
            _card.Render(in frame, in hovered, in anchor);
        }
        else if (slot >= 0 && stage.Contains(mouse))
        {
            _card.Render(in frame, in item, in stage);
        }
        else if (this.TryGetHoveredItem(mouse, rules, in item, ox, oy, out uint itemId, out anchor))
        {
            float durability = rules.Items.TryGet(itemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
            ItemSlot shown = new(itemId, 1, Durability: durability);
            _card.Render(in frame, in shown, in anchor);
        }
        else
        {
            _card.Hide();
        }
    }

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

    private bool TryGetHoveredItem(Vector2 mouse, ItemRules rules, in ItemSlot item, float ox, float oy, out uint itemId, out RectangleF anchor) => _tab switch
    {
        ForgeTab.Enchant => EnchantingView.TryGetHovered(mouse, rules, ox, oy, out itemId, out anchor),
        ForgeTab.Gems => this.Sockets.TryGetHovered(mouse, ox, oy, out itemId, out anchor),
        ForgeTab.Enhance or _ => _enhanceView.TryGetHovered(mouse, rules, in item, ox, oy, out itemId, out anchor),
    };

    private ItemSlot Item(int slot) => slot >= 0 && slot < _slots.Length ? _slots[slot] : ItemSlot.Empty;

    private void Read(IWorldInventoryView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.CopyInventorySlots(_slots);
        _gear.Collect(world.Items.Rules, _slots, _tab);
    }
}
