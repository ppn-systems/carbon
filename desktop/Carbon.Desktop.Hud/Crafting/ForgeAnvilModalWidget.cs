// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Sockets;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Dedicated Blacksmith Forge Anvil enhancement window (<c>[U]</c>) skinned with <see cref="NineSliceUiSkin"/>,
/// decoupled cleanly from personal backpack storage and gated by server proximity to a Blacksmith NPC or Forge Anvil (SRP).
/// Its Enchant tab hosts the <see cref="EnchantingPanel"/> (ADR-052), so enchanting needs no extra station.
/// </summary>
internal sealed class ForgeAnvilModalWidget
{
    /// <summary>Smallest scale a protection button label shrinks to before it is cut.</summary>
    private const float MinLabelScale = 0.72f;

    private readonly List<ushort> _eligibleScratch = new(24);
    private readonly CachedLabel<(string Name, byte Level)>[] _gearRowLabels = CachedLabel<(string Name, byte Level)>.Rows(ForgeAnvilLayout.MaxVisibleGearRows);
    private readonly CachedLabel<(string Name, byte Level)> _targetTitle = new();
    private readonly CachedLabel<(byte Level, int Now, int Next)> _targetStep = new();
    private readonly CachedLabel<(string Name, int Have, int Need)>[] _materialLabels = CachedLabel<(string Name, int Have, int Need)>.Rows(ForgeAnvilLayout.MaxMaterialRows);
    private readonly CachedText _gearCountText = new();
    private readonly CachedText _outcomeText = new();
    private readonly CachedText _durabilityStep = new();
    private readonly CachedText _feeText = new();
    private readonly CachedText _forgeBtnText = new();
    private readonly CachedText _maxLevelText = new();
    private readonly CachedText[] _slotTags = CachedText.CreateArray(ForgeAnvilLayout.MaxVisibleGearRows);
    private readonly CachedText[] _scrollChoices = CachedText.CreateArray(4);

    private int _selectedSlot = -1;
    private ItemIdentity _selectedItem;
    private int _selectedTwins;
    private bool _picked;

    // True until this opening of the window has suggested an item: a lost item is never replaced by another.
    private bool _maySuggest = true;
    private int _scrollOffset;
    private int _protectionChoice = -1;
    private uint _lastTargetItemId;
    private bool _enchantMode;
    private bool _socketMode;
    private float _animTime;

    /// <summary>Gets the hammer-on-anvil animation shown in the enhance stage (ADR-024).</summary>
    public ForgeEnhancementVfx Vfx { get; } = new();

    /// <summary>Gets the Enchant tab (ADR-052).</summary>
    public EnchantingPanel Enchanting { get; } = new();

    /// <summary>Gets or sets a value indicating whether the Enchant tab is shown instead of Enhance.</summary>
    public bool EnchantMode
    {
        get => _enchantMode;
        set
        {
            if (_enchantMode != value)
            {
                _enchantMode = value;
                _socketMode &= !value;
                this.DropSuggestion();
                _scrollOffset = 0;
            }
        }
    }

    /// <summary>Gets the socket tab (ADR-093).</summary>
    public SocketPanel Sockets { get; } = new();

    /// <summary>Gets or sets a value indicating whether the socket tab is shown instead of Enhance.</summary>
    public bool SocketMode
    {
        get => _socketMode;
        set
        {
            if (_socketMode != value)
            {
                _socketMode = value;
                _enchantMode &= !value;
                this.DropSuggestion();
                _scrollOffset = 0;
            }
        }
    }

    /// <summary>
    /// Handles a click on the socket tab's detail column. Returns whether it was consumed; <paramref name="submit"/> names
    /// the request to send when the action button was pressed on a valid action.
    /// </summary>
    public bool TryHandleSocketClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out SocketRequest submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = default;
        if (!_socketMode)
        {
            return false;
        }

        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        return this.Sockets.HandleClick(mousePos, ox, oy, world, this.ResolveTargetSlot(world), out submit);
    }

    /// <summary>Advances the forge animation and picks up new server results.</summary>
    public void Update(float dt, IWorldEconomyView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _animTime += dt;
        this.Vfx.Update(dt, world.ForgeResultSerial, world.LastForgeOutcome);
        this.Enchanting.Update(dt, world);
    }

    /// <summary>
    /// Handles a click on the Enchant tab's card (ADR-052). Returns whether it was consumed; <paramref name="submit"/>
    /// names the request to send when the action button was pressed on a valid action.
    /// </summary>
    public bool TryHandleEnchantClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out EnchantRequest submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = default;
        if (!_enchantMode)
        {
            return false;
        }

        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        int slot = this.ResolveTargetSlot(world);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        ItemSlot target = slot >= 0 && slot < slots.Length ? slots[slot] : ItemSlot.Empty;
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
    /// Gives the protection scroll the next attempt spends: the one the player picked, where it applies to the chosen
    /// item's step, else <c>0</c>. Returns <see langword="false"/> when that scroll applies and none is carried: the
    /// attempt must not go out unprotected.
    /// </summary>
    public bool TryResolveProtection(IWorldInventoryView world, out ushort scrollItemId)
    {
        ArgumentNullException.ThrowIfNull(world);
        scrollItemId = 0;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int target = this.ResolveTargetSlot(world);
        ItemSlot item = target >= 0 && target < slots.Length ? slots[target] : ItemSlot.Empty;
        if (!ItemEnhancementPolicy.TryGetStep(world.Items.Rules, in item, out EnhancementStep? step) ||
            this.PickedScroll(world.Items.Rules.Enhancement, step) is not { } scroll)
        {
            return true;
        }

        if (CountItemInSpan(slots, scroll.ItemId) <= 0)
        {
            return false;
        }

        scrollItemId = (ushort)scroll.ItemId;
        return true;
    }

    /// <summary>Returns the odds the server rolls for <paramref name="step"/>: with the picked scroll, when it applies and is carried.</summary>
    internal (int Success, int NoChange, int Downgrade, int Destroy) Odds(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots) =>
        EnhancementTable.GetOdds(step, this.PickedScroll(table, step) is { } scroll && CountItemInSpan(slots, scroll.ItemId) > 0 ? scroll : null);

    /// <summary>Gets whether the picked scroll applies to <paramref name="step"/> and none is carried.</summary>
    internal bool IsScrollMissing(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots) =>
        this.PickedScroll(table, step) is { } scroll && CountItemInSpan(slots, scroll.ItemId) <= 0;

    private EnhancementProtection? PickedScroll(EnhancementTable table, EnhancementStep step) =>
        _protectionChoice >= 0 && _protectionChoice < table.Protections.Length && table.Protections[_protectionChoice].AppliesTo(step)
            ? table.Protections[_protectionChoice]
            : null;

    /// <summary>Gets how many gear rows are drawn, and whether the list has its scroll arrows.</summary>
    internal int CountGearRows(IWorldInventoryView world, out bool scrolls)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.CollectEligibleSlots(world.Items.Rules, slots);
        this.ClampScrollOffset();
        scrolls = _eligibleScratch.Count > ForgeAnvilLayout.MaxVisibleGearRows;
        return Math.Min(ForgeAnvilLayout.MaxVisibleGearRows, _eligibleScratch.Count - _scrollOffset);
    }

    /// <summary>Gets the upgrade the forge would work on <paramref name="item"/>, when it can take one.</summary>
    internal static EnhancementStep? NextStep(ItemRules rules, in ItemSlot item) =>
        ItemEnhancementPolicy.TryGetStep(rules, in item, out EnhancementStep? step) ? step : null;

    /// <summary>Gets whether protection button <paramref name="index"/> (-1: no scroll) is drawn enabled for a risky step.</summary>
    internal static bool CanPickProtection(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots, int index) =>
        index < 0 || (table.Protections[index].AppliesTo(step) && CountItemInSpan(slots, table.Protections[index].ItemId) > 0);

    /// <summary>Gets whether the forge button is drawn enabled.</summary>
    internal bool CanForge(EnhancementTable table, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, EnhancementStep? step) =>
        !this.Vfx.IsActive && step is not null && HasMaterials(slots, step) && !this.IsScrollMissing(table, step, slots) &&
        economy.LocalPlayerGold >= step.Gold && economy.IsNearForgeStation();

    public void Scroll(int delta) => _scrollOffset = Math.Max(0, _scrollOffset + delta);

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        return mousePos.X >= ox && mousePos.X <= ox + ForgeAnvilLayout.PanelW && mousePos.Y >= oy && mousePos.Y <= oy + ForgeAnvilLayout.PanelH;
    }

    public bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        return ForgeAnvilLayout.GetCloseButtonRect(ox, oy).Contains(mousePos);
    }

    public bool TryHitTestForgeButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        return !_enchantMode && !_socketMode && ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mousePos);
    }

    public bool TrySelectGearAt(Vector2 mousePos, IWorldInventoryView world, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        for (int tab = 0; tab < ForgeAnvilLayout.TabCount; tab++)
        {
            if (ForgeAnvilLayout.GetTabRect(ox, oy, tab).Contains(mousePos))
            {
                this.EnchantMode = tab == 1;
                this.SocketMode = tab == 2;
                return true;
            }
        }

        if (ForgeAnvilLayout.GetScrollUpRect(ox, oy).Contains(mousePos))
        {
            this.Scroll(-1);
            return true;
        }

        if (ForgeAnvilLayout.GetScrollDownRect(ox, oy).Contains(mousePos))
        {
            this.Scroll(1);
            return true;
        }

        int protections = _enchantMode || _socketMode ? -1 : world.Items.Rules.Enhancement.Protections.Length;
        for (int i = -1; !_socketMode && i < protections; i++)
        {
            if (ForgeAnvilLayout.GetProtectionRect(ox, oy, i, protections).Contains(mousePos))
            {
                _protectionChoice = i;
                return true;
            }
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.CollectEligibleSlots(world.Items.Rules, slots);
        this.ClampScrollOffset();

        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            RectangleF row = ForgeAnvilLayout.GetGearRowRect(ox, oy, i);
            if (row.Contains(mousePos))
            {
                this.Choose(_eligibleScratch[_scrollOffset + i], slots);
                _picked = true;
                return true;
            }
        }

        return false;
    }

    /// <summary>Forgets the chosen item: the window is closed, and its next opening may suggest one again.</summary>
    public void Forget()
    {
        _selectedSlot = -1;
        _picked = false;
        _maySuggest = true;
        this.Enchanting.ClearLine();
    }

    /// <summary>
    /// Returns the slot the forge acts on, or <c>-1</c>. That is the item the player picked (or the one this opening
    /// suggested) while it is still in its slot; once it is gone nothing is chosen until the player picks again.
    /// </summary>
    public int ResolveTargetSlot(IWorldInventoryView world)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.CollectEligibleSlots(world.Items.Rules, slots);

        if (_selectedSlot >= 0 && !this.IsStillThere(slots))
        {
            _selectedSlot = -1;
            this.Enchanting.ClearLine();
        }

        if (_selectedSlot < 0 && _maySuggest && _eligibleScratch.Count > 0)
        {
            int suggested = _eligibleScratch[0];
            if (this.Vfx.IsPreview)
            {
                // Screenshot previews frame the most enhanced item, where every outcome is possible.
                for (int i = 1; i < _eligibleScratch.Count; i++)
                {
                    if (slots[_eligibleScratch[i]].UpgradeLevel > slots[suggested].UpgradeLevel)
                    {
                        suggested = _eligibleScratch[i];
                    }
                }
            }

            this.Choose(suggested, slots);
        }

        // An item the current tab cannot work on stays chosen for the tab that can.
        return _selectedSlot >= 0 && _eligibleScratch.Contains((ushort)_selectedSlot) ? _selectedSlot : -1;
    }

    /// <summary>
    /// Gets whether forging <paramref name="itemId"/> raises only its maximum durability: a tool that neither chops,
    /// mines nor builds (mounts, boats, fishing rods, the watering can) has no stat the level multiplies.
    /// </summary>
    internal static bool TryGetWearOnly(ItemRules rules, uint itemId, out ItemArchetype? item) =>
        rules.Items.TryGet(itemId, out item) && item.Category == ItemCategory.Tool &&
        (item.Capabilities & (ToolCapabilities.ChopFlora | ToolCapabilities.MineMineral | ToolCapabilities.Build)) == 0;

    private void Choose(int slot, ReadOnlySpan<ItemSlot> slots)
    {
        ItemIdentity item = ItemIdentity.Of(in slots[slot]);
        if (slot != _selectedSlot || item != _selectedItem)
        {
            this.Enchanting.ClearLine();
        }

        _selectedSlot = slot;
        _selectedItem = item;
        _selectedTwins = CountTwins(slots, _selectedItem);
        _maySuggest = false;
    }

    // A suggestion the player never touched is made again for the other tab; a pick, or a loss, stands.
    private void DropSuggestion()
    {
        if (!_picked && _selectedSlot >= 0)
        {
            this.Forget();
        }
    }

    // The item in the slot may change in place (the forge's own work), but another item moved there is not it.
    private bool IsStillThere(ReadOnlySpan<ItemSlot> slots)
    {
        ItemSlot now = slots[_selectedSlot];
        if (now.IsEmpty || now.ItemId != _selectedItem.ItemId || now.InstanceId != _selectedItem.InstanceId)
        {
            return false;
        }

        ItemIdentity identity = ItemIdentity.Of(in now);
        if (identity != _selectedItem)
        {
            // Worked in place there is one item fewer like the old one; moved, it is still somewhere.
            if (CountTwins(slots, _selectedItem) >= _selectedTwins)
            {
                return false;
            }

            _selectedItem = identity;
        }

        _selectedTwins = CountTwins(slots, _selectedItem);
        return true;
    }

    private static int CountTwins(ReadOnlySpan<ItemSlot> slots, ItemIdentity item)
    {
        int count = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && ItemIdentity.Of(in slots[i]) == item)
            {
                count++;
            }
        }

        return count;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        this.CollectEligibleSlots(inventory.Items.Rules, slots);
        this.ClampScrollOffset();

        RectangleF closeBtn = ForgeAnvilLayout.GetCloseButtonRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, WindowRect(ox, oy), UiButton.Resolve(in closeBtn, mouseScreenPos, pointerDown));
        UiSurface.DrawCard(spriteBatch, skin, ForgeAnvilLayout.GetListCardRect(ox, oy));
        UiSurface.DrawCard(spriteBatch, skin, ForgeAnvilLayout.GetDetailCardRect(ox, oy));

        if (_eligibleScratch.Count > ForgeAnvilLayout.MaxVisibleGearRows)
        {
            RectangleF upBtn = ForgeAnvilLayout.GetScrollUpRect(ox, oy);
            RectangleF dnBtn = ForgeAnvilLayout.GetScrollDownRect(ox, oy);
            UiButton.Draw(spriteBatch, skin, in upBtn, UiButtonKind.Secondary, UiButton.Resolve(in upBtn, mouseScreenPos, pointerDown));
            UiButton.Draw(spriteBatch, skin, in dnBtn, UiButtonKind.Secondary, UiButton.Resolve(in dnBtn, mouseScreenPos, pointerDown));
        }

        int activeSlot = this.ResolveTargetSlot(inventory);
        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            ushort sIdx = _eligibleScratch[_scrollOffset + i];
            RectangleF row = ForgeAnvilLayout.GetGearRowRect(ox, oy, i);
            bool hover = mouseScreenPos.HasValue && row.Contains(mouseScreenPos.Value);
            UiSurface.DrawSlot(spriteBatch, skin, in row, empty: false, hover, sIdx == activeSlot ? UiPalette.Ember : default);
        }

        for (int tab = 0; tab < ForgeAnvilLayout.TabCount; tab++)
        {
            RectangleF tabRect = ForgeAnvilLayout.GetTabRect(ox, oy, tab);
            bool on = tab == this.ActiveTab;
            UiButton.Draw(spriteBatch, skin, in tabRect, on ? UiButtonKind.Primary : UiButtonKind.Secondary, UiButton.Resolve(in tabRect, mouseScreenPos, pointerDown));
        }

        if (_enchantMode)
        {
            ItemSlot enchantTarget = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
            this.Enchanting.DrawSkin(spriteBatch, skin, inventory, economy, in enchantTarget, ox, oy, mouseScreenPos, pointerDown);
            return;
        }

        if (_socketMode)
        {
            this.Sockets.DrawSkin(spriteBatch, skin, inventory, economy, activeSlot, ox, oy, mouseScreenPos, pointerDown);
            return;
        }

        UiSurface.DrawCard(spriteBatch, skin, ForgeAnvilLayout.GetStageRect(ox, oy));

        ItemSlot target = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
        _ = ItemEnhancementPolicy.TryGetStep(inventory.Items.Rules, in target, out EnhancementStep? step);

        if (step is not null && step.IsRisky)
        {
            EnhancementTable table = inventory.Items.Rules.Enhancement;
            for (int i = -1; i < table.Protections.Length; i++)
            {
                RectangleF btn = ForgeAnvilLayout.GetProtectionRect(ox, oy, i, table.Protections.Length);
                UiButton.Draw(spriteBatch, skin, in btn, this.IsProtectionPicked(i) ? UiButtonKind.Primary : UiButtonKind.Secondary, ProtectionState(table, step, slots, i, in btn, mouseScreenPos, pointerDown));
            }
        }

        RectangleF forgeBtn = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        UiButton.Draw(spriteBatch, skin, in forgeBtn, UiButtonKind.Primary, this.ForgeState(inventory.Items.Rules.Enhancement, economy, slots, step, in forgeBtn, mouseScreenPos, pointerDown));
    }

    private static RectangleF WindowRect(float ox, float oy) => new(ox, oy, ForgeAnvilLayout.PanelW, ForgeAnvilLayout.PanelH);

    private bool IsProtectionPicked(int index) => index == _protectionChoice || (index < 0 && _protectionChoice < 0);

    private static UiButtonState ProtectionState(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots, int index, in RectangleF button, Vector2? mouse, bool pointerDown) =>
        UiButton.Resolve(in button, mouse, pointerDown, CanPickProtection(table, step, slots, index));

    private UiButtonState ForgeState(EnhancementTable table, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, EnhancementStep? step, in RectangleF button, Vector2? mouse, bool pointerDown) =>
        UiButton.Resolve(in button, mouse, pointerDown, this.CanForge(table, economy, slots, step));

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        float animTime = 0f,
        GraphicsQuality quality = GraphicsQuality.Medium,
        long gold = long.MaxValue)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        UiWindowFrame.DrawCloseGlyph(batch, WindowRect(ox, oy));
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.CollectEligibleSlots(world.Items.Rules, slots);
        this.ClampScrollOffset();

        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            ushort sIdx = _eligibleScratch[_scrollOffset + i];
            if (art is not null && art.TryGetItem(slots[sIdx].ItemId, out CompiledItemVectorArt? gearArt))
            {
                EnchantGlow rowGlow = world.Items.Rules.Enchantments.GetGlow(slots[sIdx].Enchantments);
                GearIcon.Draw(batch, gearArt, ForgeAnvilLayout.GetGearIconCenter(ox, oy, i), 28f, ItemEnhancementPolicy.GetUpgradeLevel(in slots[sIdx]), rowGlow, animTime, quality);
            }
        }

        int activeSlot = this.ResolveTargetSlot(world);
        ItemSlot target = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
        if (_enchantMode)
        {
            this.Enchanting.DrawGeometry(batch, world, art, in target, ox, oy, quality, gold);
            return;
        }

        if (_socketMode)
        {
            this.Sockets.DrawGeometry(batch, art, this.ResolveTargetSlot(world), ox, oy);
            return;
        }

        RectangleF stage = ForgeAnvilLayout.GetStageRect(ox, oy);
        Vector2 itemCenter = new(stage.X + (stage.Width * 0.5f), stage.Y + 40f);
        if (!this.Vfx.IsActive && !target.IsEmpty)
        {
            _lastTargetItemId = target.ItemId;
        }

        uint shownItem = this.Vfx.IsActive && _lastTargetItemId != 0U ? _lastTargetItemId : target.ItemId;
        CompiledItemVectorArt? targetArt = null;
        _ = shownItem != 0U && art is not null && art.TryGetItem(shownItem, out targetArt);
        if (art is not null &&
            art.TryGetStructure((byte)StructureKind.ForgeAnvil, out CompiledStructureArt? anvilArt) &&
            anvilArt.Shapes.Length > 0)
        {
            float scale = 64f / 32f;
            Vector2 center = new(itemCenter.X, stage.Bottom - 24f);
            Vector2 origin = center - new Vector2(16f * scale, 16f * scale);
            BonePose pose = BonePose.Identity;
            CompiledVectorShape[] shapes = anvilArt.Shapes;
            for (int s = 0; s < shapes.Length; s++)
            {
                RigShapePainter.DrawShapeAt(batch, in shapes[s], in pose, origin, scale, scale, hitFlash: 0f, alpha: 255);
            }
        }

        this.Vfx.DrawBehind(batch, itemCenter, stage);
        if (targetArt is not null && !this.Vfx.HidesItem)
        {
            EnchantGlow targetGlow = world.Items.Rules.Enchantments.GetGlow(target.Enchantments);
            GearIcon.Draw(batch, targetArt, itemCenter + this.Vfx.GetItemOffset(), 40f, ItemEnhancementPolicy.GetUpgradeLevel(in target), targetGlow, animTime, quality);
        }

        this.Vfx.DrawFront(batch, itemCenter, targetArt?.AccentColor ?? UiPalette.TextMuted);

        if (ItemEnhancementPolicy.TryGetStep(world.Items.Rules, in target, out EnhancementStep? step))
        {
            ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
            for (int i = 0; i < materials.Length && i < ForgeAnvilLayout.MaxMaterialRows; i++)
            {
                if (art is not null && art.TryGetItem(materials[i].ItemId, out CompiledItemVectorArt? matArt))
                {
                    VectorRigRenderer.DrawItemIcon(batch, matArt, new Vector2(ox + ForgeAnvilLayout.ColumnX + 14f, oy + ForgeAnvilLayout.MaterialRowY + 8f + (i * ForgeAnvilLayout.MaterialRowH)), 18f);
                }

                if (CountItemInSpan(slots, materials[i].ItemId) < materials[i].Quantity)
                {
                    UiGlyphs.DrawLacking(batch, new RectangleF(ox + ForgeAnvilLayout.ColumnX + 18f, oy + ForgeAnvilLayout.MaterialRowY + 8f + (i * ForgeAnvilLayout.MaterialRowH), 10f, 10f));
                }
            }

            ForgeOutcomeStyle.DrawOutcomeBar(batch, ForgeAnvilLayout.GetOutcomeBarRect(ox, oy), this.Odds(world.Items.Rules.Enhancement, step, slots));

            if (step.IsRisky && art is not null)
            {
                EnhancementTable table = world.Items.Rules.Enhancement;
                for (int i = 0; i < table.Protections.Length; i++)
                {
                    RectangleF btn = ForgeAnvilLayout.GetProtectionRect(ox, oy, i, table.Protections.Length);
                    if (art.TryGetItem(table.Protections[i].ItemId, out CompiledItemVectorArt? scrollArt))
                    {
                        VectorRigRenderer.DrawItemIcon(batch, scrollArt, new Vector2(btn.X + (btn.Width * 0.5f) - 18f, btn.Y + (btn.Height * 0.5f)), 18f);
                    }
                }
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos = null,
        bool pointerDown = false)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        ColorRgba black = UiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        this.CollectEligibleSlots(inventory.Items.Rules, slots);

        this.DrawHeaderText(spriteBatch, font, economy, ox, oy, black);
        this.DrawGearListText(spriteBatch, font, inventory, slots, ox, oy, black);

        int activeSlot = this.ResolveTargetSlot(inventory);
        ItemSlot target = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
        for (int tab = 0; tab < ForgeAnvilLayout.TabCount; tab++)
        {
            RectangleF tabRect = ForgeAnvilLayout.GetTabRect(ox, oy, tab);
            UiButton.DrawLabel(spriteBatch, font, GameText.Get(tab == 0 ? "enchanting.tab.enhance" : tab == 1 ? "enchanting.tab.enchant" : "forge.socket.tab"), in tabRect, UiButton.Resolve(in tabRect, mouseScreenPos, pointerDown));
        }

        if (_enchantMode)
        {
            this.Enchanting.DrawText(spriteBatch, font, inventory, economy, in target, ox, oy, pointerDown);
            return;
        }

        if (_socketMode)
        {
            this.Sockets.DrawText(spriteBatch, font, inventory, economy, activeSlot, ox, oy, mouseScreenPos, pointerDown);
            return;
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("forge.enhance"), new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.HeadingY), ForgeAnvilLayout.InfoX - ForgeAnvilLayout.ColumnX - 6f, UiPalette.TextWarm, black, UiMetrics.BodyScale);
        this.DrawOutcomeText(spriteBatch, font, inventory, economy, slots, ox, oy, black);
        this.DrawTargetText(spriteBatch, font, inventory, economy, slots, in target, ox, oy, black, mouseScreenPos, pointerDown);
    }

    // Title, station state, close button, gear count and scroll arrows.
    private void DrawHeaderText(SpriteBatch spriteBatch, BitmapFont font, IWorldEconomyView world, float ox, float oy, ColorRgba black)
    {
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("forge.title"), ox + 18f, oy, 210f);
        bool stationNear = world.IsNearForgeStation();
        string station = GameText.Get(stationNear ? "forge.station_active" : "forge.station_missing");
        float stationLeft = ForgeAnvilLayout.GetTabRect(ox, oy, ForgeAnvilLayout.TabCount - 1).Right + UiMetrics.Space3;
        float stationMax = ForgeAnvilLayout.GetCloseButtonRect(ox, oy).X - UiMetrics.Space2 - stationLeft;
        float stationW = MathF.Min(stationMax, font.MeasureString(station, TextLayoutOptions.Default, UiMetrics.BodyScale).Width);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            station,
            new Vector2(stationLeft + stationMax - stationW, oy + 14f),
            stationW + 1f,
            stationNear ? UiPalette.SuccessText : UiPalette.DangerText,
            black,
            UiMetrics.BodyScale);

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _gearCountText.Format("forge.gear_count", new TextArg("count", _eligibleScratch.Count)), new Vector2(ox + 26f, oy + ForgeAnvilLayout.HeadingY), 200f, UiPalette.TextMuted, black, UiMetrics.BodyScale);
        if (_eligibleScratch.Count > ForgeAnvilLayout.MaxVisibleGearRows)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "^", ForgeAnvilLayout.GetScrollUpRect(ox, oy), UiPalette.TextPrimary, black, UiMetrics.BodyScale);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "v", ForgeAnvilLayout.GetScrollDownRect(ox, oy), UiPalette.TextPrimary, black, UiMetrics.BodyScale);
        }
    }

    // One row per eligible item in the scrolled gear list: name, +N badge and where it sits.
    private void DrawGearListText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView world, ReadOnlySpan<ItemSlot> slots, float ox, float oy, ColorRgba black)
    {
        this.ClampScrollOffset();
        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            ushort sIdx = _eligibleScratch[_scrollOffset + i];
            ItemSlot item = slots[sIdx];
            byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
            RectangleF row = ForgeAnvilLayout.GetGearRowRect(ox, oy, i);
            float ry = row.Y + 6f;
            string tag = sIdx >= PlayerInventoryLayout.BagLimit
                ? GameText.Get("forge.tag.equipped")
                : (sIdx < 9 ? _slotTags[i].Format("forge.tag.slot", new TextArg("slot", sIdx + 1)) : GameText.Get("forge.tag.bag"));
            string name = world.Items.GetDisplayName(item.ItemId);
            string rowLabel = upg > 0 ? _gearRowLabels[i].Get((name, upg), static k => $"{k.Name} +{k.Level}") : name;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, rowLabel, new Vector2(row.X + 46f, ry), 190f, UiPalette.TextPrimary, black, UiMetrics.BodyScale);
            float tagX = row.X + 46f;
            if (upg > 0)
            {
                string badge = EnhancementTierStyles.Badge(upg);
                spriteBatch.DrawOutlinedString(font, badge, new Vector2(row.X + 24f, ry + 18f), EnhancementTierStyles.Get(upg).Accent, black, 1, UiMetrics.CaptionScale);
                tagX = MathF.Max(tagX, row.X + 24f + font.MeasureString(badge, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + UiMetrics.Space1);
            }

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, tag, new Vector2(tagX, ry + 20f), row.Right - tagX - 4f, UiPalette.TextMuted, black, UiMetrics.CaptionScale);
        }
    }

    // The caption of the outcome being played or just received.
    private void DrawOutcomeText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, float ox, float oy, ColorRgba black)
    {
        EnhancementOutcome shown = this.Vfx.PlayingOutcome != EnhancementOutcome.None
            ? this.Vfx.PlayingOutcome
            : (economy.ForgeFeedbackTimer > 0f && !this.Vfx.IsActive ? economy.LastForgeOutcome : EnhancementOutcome.None);
        if (shown != EnhancementOutcome.None)
        {
            byte shownLevel = economy.LastForgeNewLevel;
            if (this.Vfx.IsPreview)
            {
                // A preview has no server result: label it with the level the selected item would reach.
                int targetSlot = this.ResolveTargetSlot(inventory);
                byte level = targetSlot >= 0 ? ItemEnhancementPolicy.GetUpgradeLevel(in slots[targetSlot]) : (byte)0;
                shownLevel = shown switch
                {
                    EnhancementOutcome.Success => (byte)(level + 1),
                    EnhancementOutcome.Downgrade => (byte)Math.Max(0, level - 1),
                    EnhancementOutcome.NoChange or EnhancementOutcome.Destroyed or EnhancementOutcome.None => level,
                    _ => level,
                };
            }

            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                ForgeOutcomeStyle.DescribeOutcome(_outcomeText, shown, shownLevel),
                new Vector2(ox + ForgeAnvilLayout.InfoX, oy + ForgeAnvilLayout.HeadingY),
                ForgeAnvilLayout.InfoWidth,
                ForgeOutcomeStyle.OutcomeTextColor(shown),
                black,
                UiMetrics.BodyScale);
        }
    }

    // The selected item: level change, risk, materials, fee, chances, protection picker and the forge button.
    private void DrawTargetText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, in ItemSlot target, float ox, float oy, ColorRgba black, Vector2? mouse, bool pointerDown)
    {
        if (target.IsEmpty)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("forge.no_gear"), new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 106f), ForgeAnvilLayout.InfoWidth, UiPalette.TextMuted, black, UiMetrics.BodyScale);
            return;
        }

        byte curLv = ItemEnhancementPolicy.GetUpgradeLevel(in target);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            _targetTitle.Get((inventory.Items.GetDisplayName(target.ItemId), curLv), static k => $"{k.Name} (+{k.Level})"),
            new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 86f),
            210f,
            UiPalette.TextPrimary,
            black,
            UiMetrics.TitleScale);

        if (ItemEnhancementPolicy.TryGetStep(inventory.Items.Rules, in target, out EnhancementStep? step))
        {
            bool wearOnly = TryGetWearOnly(inventory.Items.Rules, target.ItemId, out ItemArchetype? gear);
            float multNow = ItemEnhancementPolicy.GetStatMultiplier(inventory.Items.Rules, curLv);
            float multNext = ItemEnhancementPolicy.GetStatMultiplier(inventory.Items.Rules, (byte)(curLv + 1));
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                wearOnly
                    ? _durabilityStep.Format(
                        "forge.durability_step",
                        new TextArg("now", (long)MathF.Round(ItemEnhancementPolicy.GetEffectiveMaxDurability(inventory.Items.Rules, gear!, curLv))),
                        new TextArg("next", (long)MathF.Round(ItemEnhancementPolicy.GetEffectiveMaxDurability(inventory.Items.Rules, gear!, (byte)(curLv + 1)))))
                    : _targetStep.Get((curLv, (int)(multNow * 100), (int)(multNext * 100)), static k => $"+{k.Level} -> +{k.Level + 1}  ({k.Now}% -> {k.Next}%)"),
                new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 116f),
                ForgeAnvilLayout.InfoWidth,
                UiPalette.TextMuted,
                black,
                UiMetrics.BodyScale);

            (int success, int noChange, int downgrade, int destroy) = this.Odds(inventory.Items.Rules.Enhancement, step, slots);
            string risk = GameText.Get(destroy > 0 ? "forge.risk.break"
                : downgrade > 0 ? "forge.risk.drop"
                : "forge.risk.safe");
            DrawWrapped(
                spriteBatch,
                font,
                risk,
                new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 140f),
                ForgeAnvilLayout.InfoWidth,
                destroy > 0 ? ForgeOutcomeStyle.Destroy : (downgrade > 0 ? ForgeOutcomeStyle.Downgrade : ForgeOutcomeStyle.Success),
                black);

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("forge.materials"), new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.MaterialRowY - 22f), ForgeAnvilLayout.ColumnW, UiPalette.TextWarm, black, UiMetrics.BodyScale);
            ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
            for (int i = 0; i < materials.Length && i < ForgeAnvilLayout.MaxMaterialRows; i++)
            {
                int have = CountItemInSpan(slots, materials[i].ItemId);
                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    font,
                    _materialLabels[i].Get((inventory.Items.GetDisplayName(materials[i].ItemId), have, materials[i].Quantity), static k => $"{k.Name}: {k.Have}/{k.Need}"),
                    new Vector2(ox + ForgeAnvilLayout.ColumnX + 34f, oy + ForgeAnvilLayout.MaterialRowY + (i * ForgeAnvilLayout.MaterialRowH)),
                    ForgeAnvilLayout.ColumnW - 34f,
                    have >= materials[i].Quantity ? UiPalette.SuccessText : UiPalette.DangerText,
                    black,
                    UiMetrics.BodyScale);
            }

            long fee = step.Gold;
            string feeText = _feeText.Format("forge.fee", new TextArg("gold", fee));
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                feeText,
                new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.OutcomeBarY - 24f),
                ForgeAnvilLayout.ColumnW,
                economy.LocalPlayerGold >= fee ? UiPalette.TextWarm : UiPalette.DangerText,
                black,
                UiMetrics.BodyScale);
            if (economy.LocalPlayerGold < fee)
            {
                // The fee is told as lacking in words too, not by the red alone.
                float after = ox + ForgeAnvilLayout.ColumnX + font.MeasureString(feeText, TextLayoutOptions.Default, UiMetrics.BodyScale).Width + UiMetrics.Space2;
                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    font,
                    GameText.Get("forge.not_enough_gold"),
                    new Vector2(after, oy + ForgeAnvilLayout.OutcomeBarY - 24f),
                    ox + ForgeAnvilLayout.ColumnX + ForgeAnvilLayout.ColumnW - after,
                    UiPalette.DangerText,
                    black,
                    UiMetrics.BodyScale);
            }

            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.success"), success, new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 18f), ForgeOutcomeStyle.Success);
            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.no_change"), noChange, new Vector2(ox + ForgeAnvilLayout.ChanceColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 18f), ForgeOutcomeStyle.NoChange);
            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.downgrade"), downgrade, new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 38f), ForgeOutcomeStyle.Downgrade);
            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.destroy"), destroy, new Vector2(ox + ForgeAnvilLayout.ChanceColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 38f), ForgeOutcomeStyle.Destroy);

            this.DrawProtectionChoicesText(spriteBatch, font, inventory, slots, step, ox, oy, mouse, pointerDown);

            string action = this.Vfx.IsActive && this.Vfx.PlayingOutcome == EnhancementOutcome.None
                ? GameText.Get("forge.forging")
                : this.IsScrollMissing(inventory.Items.Rules.Enhancement, step, slots) ? GameText.Get("forge.no_scroll")
                : _forgeBtnText.Format("forge.button", new TextArg("level", curLv + 1));
            RectangleF forgeBtn = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
            UiButtonState forgeState = this.ForgeState(inventory.Items.Rules.Enhancement, economy, slots, step, in forgeBtn, mouse, pointerDown);
            UiButton.DrawLabel(spriteBatch, font, action, in forgeBtn, this.Vfx.IsActive ? UiButtonState.Normal : forgeState);
        }
        else
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _maxLevelText.Format("forge.max_level", new TextArg("level", inventory.Items.Rules.Enhancement.MaxLevel)), new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 116f), ForgeAnvilLayout.InfoWidth, UiPalette.TextWarm, black, UiMetrics.BodyScale);
        }
    }

    // The "no scroll" choice plus one button per protection scroll, each with the count carried.
    private void DrawProtectionChoicesText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots, EnhancementStep step, float ox, float oy, Vector2? mouse, bool pointerDown)
    {
        if (step.IsRisky)
        {
            EnhancementTable table = inventory.Items.Rules.Enhancement;
            for (int i = -1; i < table.Protections.Length; i++)
            {
                RectangleF btn = ForgeAnvilLayout.GetProtectionRect(ox, oy, i, table.Protections.Length);
                int protCount = i < 0 ? 0 : CountItemInSpan(slots, table.Protections[i].ItemId);
                string label = i < 0
                    ? GameText.Get("forge.scroll.none")
                    : (i < _scrollChoices.Length
                        ? _scrollChoices[i].Format("forge.scroll.choice", new TextArg("count", protCount))
                        : GameText.Format("forge.scroll.choice", new TextArg("count", protCount)));
                UiButtonState state = ProtectionState(table, step, slots, i, in btn, mouse, pointerDown);
                RectangleF at = UiButton.LabelRect(in btn, state);
                RectangleF textRect = i < 0 ? at : new RectangleF(at.X + 16f, at.Y, at.Width - 16f, at.Height);

                // A label wider than its button (Vietnamese "Không dùng cuộn") drops to the caption scale, or just under it, before it is cut.
                float scale = LabelScale(font.MeasureString(label, TextLayoutOptions.Default, 1f).Width, textRect.Width - 8f);
                NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, label, in textRect, textRect.Width - 8f, UiButton.TextColor(state), UiPalette.TextOutline, scale);
            }
        }
    }

    /// <summary>Gets the scale of a protection button label: body, else caption, else just small enough to fit <paramref name="available"/>.</summary>
    internal static float LabelScale(float labelWidth, float available) =>
        labelWidth * UiMetrics.BodyScale <= available ? UiMetrics.BodyScale
        : labelWidth * UiMetrics.CaptionScale <= available ? UiMetrics.CaptionScale
        : Math.Max(MinLabelScale, available / labelWidth);

    /// <summary>Gets where <paramref name="text"/> breaks onto a second line: the last space whose prefix fits <paramref name="width"/>, or the whole length when it fits or no space does.</summary>
    internal static int WrapPoint(BitmapFont font, string text, float width, float scale = 1f)
    {
        if (font.MeasureString(text, TextLayoutOptions.Default, scale).Width <= width)
        {
            return text.Length;
        }

        for (int i = text.LastIndexOf(' '); i > 0; i = text.LastIndexOf(' ', i - 1))
        {
            if (font.MeasureString(text.AsSpan(0, i), TextLayoutOptions.Default, scale).Width <= width)
            {
                return i;
            }
        }

        return text.Length;
    }

    /// <summary>Draws <paramref name="text"/> on one line, or two at <see cref="WrapPoint"/>; slices spans, so a steady frame does not allocate.</summary>
    private static void DrawWrapped(SpriteBatch spriteBatch, BitmapFont font, string text, Vector2 position, float width, ColorRgba color, ColorRgba outline)
    {
        int split = WrapPoint(font, text, width, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text.AsSpan(0, split), position, width + 1f, color, outline, UiMetrics.BodyScale);
        if (split < text.Length)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text.AsSpan(split + 1), position + new Vector2(0f, MathF.Ceiling(font.LineHeight * UiMetrics.BodyScale)), width + 1f, color, outline, UiMetrics.BodyScale);
        }
    }

    private static bool HasMaterials(ReadOnlySpan<ItemSlot> slots, EnhancementStep step)
    {
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length; i++)
        {
            if (CountItemInSpan(slots, materials[i].ItemId) < materials[i].Quantity)
            {
                return false;
            }
        }

        return true;
    }

    private void CollectEligibleSlots(ItemRules rules, ReadOnlySpan<ItemSlot> slots)
    {
        _eligibleScratch.Clear();
        // Order: Equipped Armor (36..39; accessories 40..41 too when enchanting), Hotbar (0..8), Backpack (9..35)
        int lastEquip = _enchantMode ? PlayerInventoryLayout.Accessory2Slot : PlayerInventoryLayout.FeetSlot;
        for (int s = PlayerInventoryLayout.HeadSlot; s <= lastEquip && s < slots.Length; s++)
        {
            if (this.IsEligibleGear(rules, in slots[s]))
            {
                _eligibleScratch.Add((ushort)s);
            }
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit && s < slots.Length; s++)
        {
            if (this.IsEligibleGear(rules, in slots[s]))
            {
                _eligibleScratch.Add((ushort)s);
            }
        }

        // The socket tab also lists what can be cut or combined, after the gear.
        for (int s = 0; _socketMode && s < PlayerInventoryLayout.BagLimit && s < slots.Length; s++)
        {
            Gem gem = Gem.FromItem(slots[s].ItemId);
            if (!slots[s].IsEmpty && (slots[s].ItemId == rules.Gems.RoughGemItemId || (gem.IsValid && gem.Level < Gem.Levels)))
            {
                _eligibleScratch.Add((ushort)s);
            }
        }
    }

    private int ActiveTab => _socketMode ? 2 : _enchantMode ? 1 : 0;

    private bool IsEligibleGear(ItemRules rules, in ItemSlot slot) =>
        !slot.IsEmpty && (_socketMode
            ? rules.Gems.GetSocketCount(slot.ItemId) > 0
            : _enchantMode
            ? rules.Items.TryGet(slot.ItemId, out ItemArchetype? item) && EnchantmentCatalog.GetTargetKind(item) != EnchantTargets.None
            : ItemEnhancementPolicy.IsEnhanceable(rules, slot.ItemId));

    private static int CountItemInSpan(ReadOnlySpan<ItemSlot> slots, uint itemId)
    {
        if (itemId == 0U)
        {
            return 0;
        }

        int total = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].ItemId == itemId)
            {
                total += slots[i].Quantity;
            }
        }

        return total;
    }

    private void ClampScrollOffset()
    {
        int maxScroll = Math.Max(0, _eligibleScratch.Count - ForgeAnvilLayout.MaxVisibleGearRows);
        if (_scrollOffset > maxScroll)
        {
            _scrollOffset = maxScroll;
        }
    }


    // What tells one piece of gear from another; wear and quantity do not.
    private readonly record struct ItemIdentity(uint ItemId, ulong InstanceId, byte UpgradeLevel, ItemEnchantments Enchantments, ItemSockets Sockets)
    {
        public static ItemIdentity Of(in ItemSlot slot) => new(slot.ItemId, slot.InstanceId, slot.UpgradeLevel, slot.Enchantments, slot.Sockets);
    }
}
