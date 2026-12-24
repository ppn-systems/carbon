// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using static Carbon.Desktop.Hud.Crafting.EnchantingLayout;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The Enchant tab of the forge window (ADR-052): the selected item's lines, line cap, next gold cost, category budgets
/// and how many enchants can still roll; a scroll picker (Minor, Greater, Ancient, Cleanse, Reroll) and the action
/// button; and a pixel rune effect while the server weaves and when its result arrives. Draws only the right-hand card;
/// the forge window draws the gear list. The server validates, spends and rolls everything.
/// </summary>
internal sealed class EnchantingPanel
{
    private const float ResultSeconds = 1.6f;
    private const float PendingTimeout = 5f;
    private const float ShakeSeconds = 0.45f;

    private int _choice;
    private int _selectedLine = -1;
    private int _shownSlot = -1;
    private uint _seenSerial;
    private bool _serialSeeded;
    private float _pendingTimer;
    private float _resultTimer;
    private float _time;
    private readonly CachedText _wallet = new();
    private readonly CachedLabel<(EnchantDefinition Def, byte Rank, int Version)>[] _lineNames = CachedLabel<(EnchantDefinition Def, byte Rank, int Version)>.Rows(ItemEnchantments.MaxLines);
    private long _walletGold = -1;
    private string _walletGoldText = string.Empty;
    private EnchantOutcomeView _result;
    private Vector2? _mouse;
    private float _shakeTimer;
    private TipKey _tipKey;
    private string[] _tipLines = [];

    /// <summary>Gets a value indicating whether a request is waiting for the server.</summary>
    public bool IsPending => _pendingTimer > 0f;

    /// <summary>Gets the line picked for a cleanse or reroll (<c>-1</c> = none).</summary>
    public int SelectedLine => _selectedLine;

    /// <summary>
    /// Shows another item, or none (<c>-1</c>): the picked line and the running result effects belonged to the one before.
    /// </summary>
    /// <param name="slot">Bag slot of the item now shown.</param>
    public void Show(int slot)
    {
        _shownSlot = slot;
        _selectedLine = -1;
        _resultTimer = 0f;
        _shakeTimer = 0f;
    }

    /// <summary>Gets the action the picked scroll performs.</summary>
    public EnchantAction Action => _choice switch
    {
        3 => EnchantAction.Cleanse,
        4 => EnchantAction.Reroll,
        _ => EnchantAction.Enchant,
    };

    /// <summary>Advances the effects and picks up a new server result.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="economy">Economy view (result serial).</param>
    public void Update(float dt, IWorldEconomyView economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        _time += dt;
        uint serial = economy.EnchantResultSerial;
        if (!_serialSeeded)
        {
            _seenSerial = serial;
            _serialSeeded = true;
        }

        if (serial != _seenSerial)
        {
            _seenSerial = serial;
            _pendingTimer = 0f;
            this.Play(economy.LastEnchantResult);
        }

        _pendingTimer = MathF.Max(0f, _pendingTimer - dt);
        _resultTimer = MathF.Max(0f, _resultTimer - dt);
        _shakeTimer = MathF.Max(0f, _shakeTimer - dt);
    }

    // An answer about an item that is no longer shown plays nothing on the one that is.
    private void Play(EnchantOutcomeView result)
    {
        if (result.SlotIndex != _shownSlot)
        {
            return;
        }

        _result = result;
        _resultTimer = ResultSeconds;
        _shakeTimer = result.Succeeded ? 0f : ShakeSeconds;
        if (result.Succeeded && result.Action == EnchantAction.Cleanse)
        {
            _selectedLine = -1;
        }
    }

    /// <summary>Marks a request as sent (the rune circle spins until the result arrives).</summary>
    public void BeginPending() => _pendingTimer = PendingTimeout;

    /// <summary>Picks scroll choice <paramref name="choice"/>.</summary>
    /// <param name="choice">Choice index.</param>
    public void Pick(int choice) => _choice = Math.Clamp(choice, 0, ChoiceCount - 1);

    /// <summary>Gets the scroll item of the picked choice.</summary>
    /// <param name="rules">Item rules.</param>
    /// <returns>The scroll item id (0 when the config has none).</returns>
    public uint ResolveScroll(ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return ChoiceScroll(rules.Enchantments, _choice);
    }

    /// <summary>
    /// Handles a click inside the right-hand card: a scroll choice or a line pick is consumed; the action button returns
    /// <see langword="true"/> in <paramref name="submit"/> when the picked action can run on the selected item.
    /// </summary>
    /// <param name="mousePos">Canvas mouse position.</param>
    /// <param name="ox">Window origin X.</param>
    /// <param name="oy">Window origin Y.</param>
    /// <param name="world">World view.</param>
    /// <param name="target">Selected item.</param>
    /// <param name="submit">Whether the action button was pressed on a valid action.</param>
    /// <returns>Whether the click was consumed.</returns>
    public bool HandleClick(Vector2 mousePos, float ox, float oy, IWorldReadModel world, in ItemSlot target, out bool submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = false;
        for (int i = 0; i < ChoiceCount; i++)
        {
            if (ChoiceRect(ox, oy, i).Contains(mousePos))
            {
                this.Pick(i);
                return true;
            }
        }

        int lines = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            if (LineRect(ox, oy, i).Contains(mousePos))
            {
                _selectedLine = i < lines ? i : -1;
                return true;
            }
        }

        if (ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mousePos))
        {
            submit = this.CanAct(world, world, in target);
            return true;
        }

        return false;
    }

    // The button's rule, for the click, the drawing and the keyboard focus.
    internal bool CanAct(IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target) =>
        !this.IsPending && this.CanSubmit(inventory, economy, in target);

    /// <summary>Gets whether the picked action can run on <paramref name="target"/> (the server re-checks).</summary>
    /// <param name="inventory">Inventory view.</param>
    /// <param name="economy">Economy view.</param>
    /// <param name="target">Selected item.</param>
    /// <returns><see langword="true"/> when every local check passes.</returns>
    public bool CanSubmit(IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ItemRules rules = inventory.Items.Rules;
        if (target.IsEmpty || !rules.Items.TryGet(target.ItemId, out ItemArchetype? item) || !economy.IsNearForgeStation())
        {
            return false;
        }

        EnchantmentCatalog catalog = rules.Enchantments;
        uint scroll = this.ResolveScroll(rules);
        if (scroll == 0U || Carried(inventory, scroll) < 1)
        {
            return false;
        }

        int tier = rules.GetItemTier(target.ItemId);
        ItemEnchantments lines = target.Enchantments;
        if (this.Action != EnchantAction.Enchant)
        {
            return _selectedLine >= 0 && _selectedLine < lines.Count && economy.LocalPlayerGold >= catalog.GetServiceGold(tier, lines.AppliedCount);
        }

        return catalog.ScrollReachesTier(scroll, tier) &&
            lines.Count < catalog.GetMaxLines(tier) &&
            catalog.PoolWeight(item, tier, in lines) > 0 &&
            economy.LocalPlayerGold >= catalog.GetEnchantGold(tier, lines.AppliedCount);
    }

    /// <summary>Draws the slots, line rows, scroll picker and button (skin pass); remembers the mouse for hover tips.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target, float ox, float oy, Vector2? mouse, bool pointerDown = false)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(inventory);
        _mouse = mouse;
        UiSurface.DrawCard(spriteBatch, skin, ForgeAnvilLayout.GetStageRect(ox, oy));
        UiSurface.DrawSlot(spriteBatch, skin, ScrollSlotRect(ox, oy), empty: false, hover: false);

        ItemRules rules = inventory.Items.Rules;
        int tier = rules.GetItemTier(target.ItemId);
        int cap = target.IsEmpty ? 0 : rules.Enchantments.GetMaxLines(tier);
        int count = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            RectangleF row = LineRect(ox, oy, i);
            bool selected = i == _selectedLine && i < count && this.Action != EnchantAction.Enchant;
            if (i < cap || i < count)
            {
                UiSurface.DrawSlot(spriteBatch, skin, in row, empty: i >= count, hover: false, selected ? UiPalette.Ember : default);
            }
            else
            {
                UiSurface.DrawCard(spriteBatch, skin, in row);
            }
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            RectangleF btn = ChoiceRect(ox, oy, i);
            UiButton.Draw(spriteBatch, skin, in btn, i == _choice ? UiButtonKind.Primary : UiButtonKind.Secondary, UiButton.Resolve(in btn, mouse, pointerDown));
        }

        RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        UiButton.Draw(spriteBatch, skin, in action, UiButtonKind.Primary, this.ActionState(inventory, economy, in target, in action, pointerDown));
    }

    private UiButtonState ActionState(IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target, in RectangleF action, bool pointerDown) =>
        UiButton.Resolve(in action, _mouse, pointerDown, this.CanAct(inventory, economy, in target));

    /// <summary>Draws the item, scroll, line pips, coins, glint, rune circle and hover tip box (geometry pass).</summary>
    public void DrawGeometry(GeometryBatch batch, IWorldInventoryView inventory, IVectorArtLibrary? art, in ItemSlot target, float ox, float oy, GraphicsQuality quality, long gold = long.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(inventory);
        ItemRules rules = inventory.Items.Rules;
        EnchantmentCatalog catalog = rules.Enchantments;
        RectangleF stage = ForgeAnvilLayout.GetStageRect(ox, oy);
        Vector2 center = new(stage.X + (stage.Width * 0.5f), stage.Y + (stage.Height * 0.5f));
        this.DrawRuneCircle(batch, center, quality);

        EnchantGlow glow = catalog.GetGlow(target.Enchantments);
        if (!target.IsEmpty && art is not null && art.TryGetItem(target.ItemId, out CompiledItemVectorArt? itemArt))
        {
            GearIcon.Draw(batch, itemArt, center + new Vector2(this.ShakeX, 0f), 52f, target.UpgradeLevel, glow, _time, quality);
        }

        // Line pips: one diamond per line the item may hold, filled for each line it has.
        int count = target.Enchantments.Count;
        int cap = target.IsEmpty ? 0 : catalog.GetMaxLines(rules.GetItemTier(target.ItemId));
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            DrawPip(batch, PipCenter(ox, oy, i), i < count ? 2 : i < cap ? 1 : 0);
        }

        if (art is not null)
        {
            uint scroll = this.ResolveScroll(rules);
            RectangleF slot = ScrollSlotRect(ox, oy);
            if (scroll != 0U && art.TryGetItem(scroll, out CompiledItemVectorArt? pickedArt))
            {
                VectorRigRenderer.DrawItemIcon(batch, pickedArt, new Vector2(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f)), 30f, alpha: Carried(inventory, scroll) > 0 ? (byte)255 : (byte)110);
            }

            if (!target.IsEmpty && art.TryGetUiIcon("coin", out CompiledItemVectorArt? coin))
            {
                VectorRigRenderer.DrawItemIcon(batch, coin, CostAnchor(ox, oy) + new Vector2(8f, 9f), 16f);
                VectorRigRenderer.DrawItemIcon(batch, coin, ActionCoinAnchor(ox, oy), 16f);
            }

            for (int i = 0; i < ChoiceCount; i++)
            {
                uint choiceScroll = ChoiceScroll(catalog, i);
                RectangleF btn = ChoiceRect(ox, oy, i);
                if (choiceScroll != 0U && art.TryGetItem(choiceScroll, out CompiledItemVectorArt? scrollArt))
                {
                    VectorRigRenderer.DrawItemIcon(batch, scrollArt, new Vector2(btn.X + 20f, btn.Y + (btn.Height * 0.5f)), 24f);
                }
            }
        }

        // What cannot be paid or reached carries a mark beside its red figure.
        if (!target.IsEmpty)
        {
            int tier = rules.GetItemTier(target.ItemId);
            if (gold < this.Cost(catalog, tier, target.Enchantments))
            {
                Vector2 at = CostAnchor(ox, oy);
                UiGlyphs.DrawLacking(batch, new RectangleF(at.X + 10f, at.Y + 10f, 10f, 10f));
            }

            for (int i = 0; i <= 2; i++)
            {
                if (!catalog.ScrollReachesTier(ChoiceScroll(catalog, i), tier))
                {
                    RectangleF btn = ChoiceRect(ox, oy, i);
                    UiGlyphs.DrawLacking(batch, new RectangleF(btn.Right - 12f, btn.Y + 2f, 10f, 10f));
                }
            }
        }

        // The line that just changed flashes and a burst flies out of the item, both in the item's aura colour (red sparks
        // for a refusal).
        if (_resultTimer > 0f)
        {
            float k = _resultTimer / ResultSeconds;
            ColorRgba aura = glow.Lines > 0 ? EnchantAuraStyles.GetColour(glow.Kind, _time) : EnchantGlint.Violet;
            if (_result.Succeeded && _result.Action != EnchantAction.Cleanse && _result.LineIndex < ItemEnchantments.MaxLines)
            {
                RectangleF row = LineRect(ox, oy, _result.LineIndex);
                batch.DrawRectangle(new RectangleF(row.X - 2f, row.Y - 2f, row.Width + 4f, row.Height + 4f), aura.WithAlphaFactor(k), 2f);
            }

            this.DrawResultBurst(batch, center, k, aura);
        }

        if (_shakeTimer > 0f)
        {
            RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
            batch.DrawRectangle(new RectangleF(action.X + this.ShakeX - 2f, action.Y - 2f, action.Width + 4f, action.Height + 4f), UiPalette.DangerText.WithAlphaFactor(_shakeTimer / ShakeSeconds), 2f);
        }

        if (this.TryGetHoverTip(inventory, in target, ox, oy, out RectangleF tipBox, out _))
        {
            batch.FillRectangle(tipBox, UiPalette.GlassWindow);
            batch.DrawRectangle(tipBox, UiPalette.Hairline, 1f);
        }
    }

    /// <summary>Draws names, numbers and the hover tip (text pass). No explanatory sentences: details live in the tip.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target, float ox, float oy, bool pointerDown = false)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ColorRgba black = UiPalette.TextOutline;
        ItemRules rules = inventory.Items.Rules;
        EnchantmentCatalog catalog = rules.Enchantments;
        bool hasTip = this.TryGetHoverTip(inventory, in target, ox, oy, out RectangleF tipBox, out string[] tip);
        if (target.IsEmpty)
        {
            this.DrawTip(spriteBatch, font, hasTip, tipBox, tip);
            return;
        }

        int tier = rules.GetItemTier(target.ItemId);
        ItemEnchantments lines = target.Enchantments;
        int count = lines.Count;
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, inventory.Items.GetDisplayName(target.ItemId), new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 80f), 210f, UiPalette.TextPrimary, black, UiMetrics.TitleScale);

        Span<char> numBuf = stackalloc char[32];
        uint scroll = this.ResolveScroll(rules);
        int owned = Carried(inventory, scroll);
        RectangleF slot = ScrollSlotRect(ox, oy);
        if (!Overlaps(hasTip, tipBox, slot))
        {
            _ = owned.TryFormat(numBuf, out int ownedLen, provider: CultureInfo.InvariantCulture);
            spriteBatch.DrawOutlinedString(font, numBuf[..ownedLen], new Vector2(slot.Right - 14f, slot.Bottom - 16f), owned > 0 ? UiPalette.TextPrimary : UiPalette.DangerText, black, 1, UiMetrics.BodyScale);
        }

        long gold = this.Cost(catalog, tier, in lines);
        Span<char> goldBuf = stackalloc char[32];
        _ = gold.TryFormat(goldBuf, out int goldLen, "N0", CultureInfo.InvariantCulture);
        ReadOnlySpan<char> goldTextSpan = goldBuf[..goldLen];
        ColorRgba goldColor = economy.LocalPlayerGold >= gold ? UiPalette.GoldText : UiPalette.DangerText;
        if (!Overlaps(hasTip, tipBox, new RectangleF(CostAnchor(ox, oy).X, CostAnchor(ox, oy).Y, 120f, 20f)))
        {
            spriteBatch.DrawOutlinedString(font, goldTextSpan, CostAnchor(ox, oy) + new Vector2(20f, 0f), goldColor, black, 1, UiMetrics.TitleScale);
        }

        // The purse under the cost, so the price reads against what the player has (re-formatted only when it changes).
        if (economy.LocalPlayerGold != _walletGold)
        {
            _walletGold = economy.LocalPlayerGold;
            _walletGoldText = _walletGold.ToString("N0", CultureInfo.InvariantCulture);
        }

        Vector2 walletAt = CostAnchor(ox, oy) + new Vector2(0f, 24f);
        if (!Overlaps(hasTip, tipBox, new RectangleF(walletAt.X, walletAt.Y, 140f, 16f)))
        {
            spriteBatch.DrawOutlinedString(font, _wallet.Format("enchanting.wallet", new TextArg("gold", _walletGoldText)), walletAt, UiPalette.TextMuted, black, 1, UiMetrics.CaptionScale);
        }

        int capLines = catalog.GetMaxLines(tier);
        for (int i = count; i < capLines && i < ItemEnchantments.MaxLines; i++)
        {
            RectangleF empty = LineRect(ox, oy, i);
            if (!Overlaps(hasTip, tipBox, empty))
            {
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("enchanting.empty_line"), new Vector2(empty.X + 8f, empty.Y + 4f), empty.Width - 16f, UiPalette.TextDisabled, black, UiMetrics.BodyScale);
            }
        }

        for (int i = 0; i < count; i++)
        {
            RectangleF row = LineRect(ox, oy, i);
            if (Overlaps(hasTip, tipBox, row) || !catalog.TryGet(lines[i].EnchantId, out EnchantDefinition def))
            {
                continue;
            }

            string lineName = _lineNames[i].Get((def, lines[i].Rank, GameText.Current.Version), static k => EnchantLineText.Name(k.Def, k.Rank));
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, lineName, new Vector2(row.X + 8f, row.Y + 4f), row.Width - 16f, RankColor(lines[i].Rank), black, UiMetrics.BodyScale);
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            RectangleF btn = ChoiceRect(ox, oy, i);
            if (Overlaps(hasTip, tipBox, btn))
            {
                continue;
            }

            int have = Carried(inventory, ChoiceScroll(catalog, i));
            bool reaches = i > 2 || catalog.ScrollReachesTier(ChoiceScroll(catalog, i), tier);
            _ = have.TryFormat(numBuf, out int haveLen, provider: CultureInfo.InvariantCulture);
            spriteBatch.DrawOutlinedString(font, numBuf[..haveLen], new Vector2(btn.X + 38f, btn.Y + 12f), !reaches ? UiPalette.DangerText : have > 0 ? UiPalette.TextPrimary : UiPalette.TextMuted, black, 1, UiMetrics.BodyScale);
        }

        RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        if (!Overlaps(hasTip, tipBox, action))
        {
            string label = GameText.Get(this.Action switch
            {
                EnchantAction.Cleanse => "enchanting.button.cleanse",
                EnchantAction.Reroll => "enchanting.button.reroll",
                EnchantAction.Enchant => "enchanting.button.enchant",
                _ => "enchanting.button.enchant",
            });
            UiButtonState state = this.ActionState(inventory, economy, in target, in action, pointerDown);
            RectangleF at = UiButton.LabelRect(in action, state);
            UiButton.DrawLabel(spriteBatch, font, label, new RectangleF(action.X, action.Y, action.Width - 90f, action.Height), state);
            spriteBatch.DrawOutlinedString(font, goldTextSpan, ActionCoinAnchor(ox, oy) + new Vector2(12f, -8f + at.Y - action.Y), goldColor, black, 1, UiMetrics.BodyScale);
        }

        this.DrawTip(spriteBatch, font, hasTip, tipBox, tip);
    }

    // Hover tips carry every detail the card no longer prints: line count and budgets on the item or pips, the scroll's
    // name and reach on a scroll, and why the button is off on the button.
    private bool TryGetHoverTip(IWorldInventoryView inventory, in ItemSlot target, float ox, float oy, out RectangleF box, out string[] lines)
    {
        box = default;
        lines = [];
        if (_mouse is not Vector2 mouse)
        {
            return false;
        }

        // Tips are rebuilt only when what is hovered (or its data, or the language) changes: no per-frame allocation.
        TipKey key = new(HoverRegion(mouse, ox, oy), target.ItemId, target.Enchantments, _choice, _selectedLine, GameText.Current.Version);
        if (key != _tipKey)
        {
            _tipKey = key;
            _tipLines = key.Region == 0 ? [] : this.BuildHoverTip(inventory, in target, ox, oy, mouse);
        }

        lines = _tipLines;
        if (lines.Length == 0)
        {
            return false;
        }

        const float LineHeight = 18f;
        Vector2 size = new(300f, 8f + (lines.Length * LineHeight));
        RectangleF window = new(ox, oy, ForgeAnvilLayout.PanelW, ForgeAnvilLayout.PanelH);
        // The window is centred, so the canvas follows from its origin.
        box = TooltipPlacement.Place(size, HoverRect(key.Region, ox, oy), in window, (int)((ox * 2f) + ForgeAnvilLayout.PanelW), (int)((oy * 2f) + ForgeAnvilLayout.PanelH));
        return true;
    }

    private static RectangleF HoverRect(int region, float ox, float oy) => region switch
    {
        1 => ForgeAnvilLayout.GetStageRect(ox, oy),
        2 => ScrollSlotRect(ox, oy),
        3 => PipsRect(ox, oy),
        30 => ForgeAnvilLayout.GetForgeButtonRect(ox, oy),
        >= 20 => LineRect(ox, oy, region - 20),
        _ => ChoiceRect(ox, oy, region - 10),
    };

    private long Cost(EnchantmentCatalog catalog, int tier, in ItemEnchantments lines) =>
        this.Action == EnchantAction.Enchant ? catalog.GetEnchantGold(tier, lines.AppliedCount) : catalog.GetServiceGold(tier, lines.AppliedCount);

    private float ShakeX => _shakeTimer > 0f ? MathF.Round(MathF.Sin(_shakeTimer * 70f) * 3f * (_shakeTimer / ShakeSeconds)) : 0f;

    private static int? LineIndexAt(Vector2 mouse, float ox, float oy)
    {
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            if (LineRect(ox, oy, i).Contains(mouse))
            {
                return i;
            }
        }

        return null;
    }

    private static int HoverRegion(Vector2 mouse, float ox, float oy)
    {
        RectangleF pips = PipsRect(ox, oy);
        if (pips.Contains(mouse))
        {
            return 3;
        }

        if (ForgeAnvilLayout.GetStageRect(ox, oy).Contains(mouse))
        {
            return 1;
        }

        if (ScrollSlotRect(ox, oy).Contains(mouse))
        {
            return 2;
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            if (ChoiceRect(ox, oy, i).Contains(mouse))
            {
                return 10 + i;
            }
        }

        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            if (LineRect(ox, oy, i).Contains(mouse))
            {
                return 20 + i;
            }
        }

        return ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mouse) ? 30 : 0;
    }

    private string[] BuildHoverTip(IWorldInventoryView inventory, in ItemSlot target, float ox, float oy, Vector2 mouse)
    {
        string[] lines = [];

        ItemRules rules = inventory.Items.Rules;
        EnchantmentCatalog catalog = rules.Enchantments;
        int tier = rules.GetItemTier(target.ItemId);
        ItemEnchantments enchantments = target.Enchantments;
        int cap = target.IsEmpty ? 0 : catalog.GetMaxLines(tier);
        RectangleF pips = PipsRect(ox, oy);
        if (!target.IsEmpty && rules.Items.TryGet(target.ItemId, out ItemArchetype? item) &&
            (pips.Contains(mouse) || ForgeAnvilLayout.GetStageRect(ox, oy).Contains(mouse)))
        {
            int pool = CountPool(catalog, item, tier, in enchantments);
            lines =
            [
                GameText.Format("enchanting.tier", new TextArg("tier", tier)) + "   " + GameText.Format("enchanting.lines", new TextArg("count", enchantments.Count), new TextArg("max", cap)),
                GameText.Format(
                    "enchanting.budget",
                    new TextArg("offense", (int)MathF.Round(catalog.GetUsedBudget(in enchantments, EnchantCategory.Offense))),
                    new TextArg("offense_max", (int)catalog.OffenseBudget),
                    new TextArg("defense", (int)MathF.Round(catalog.GetUsedBudget(in enchantments, EnchantCategory.Defense))),
                    new TextArg("defense_max", (int)catalog.DefenseBudget),
                    new TextArg("utility", (int)MathF.Round(catalog.GetUsedBudget(in enchantments, EnchantCategory.Utility))),
                    new TextArg("utility_max", (int)catalog.UtilityBudget)),
                enchantments.Count >= cap ? GameText.Get("enchanting.cap_reached")
                    : pool > 0 ? GameText.Format("enchanting.pool", new TextArg("count", pool)) : GameText.Get("enchanting.pool_empty"),
                GameText.Format("enchanting.service_cost", new TextArg("gold", catalog.GetServiceGold(tier, enchantments.AppliedCount))),
            ];
        }
        else if (LineIndexAt(mouse, ox, oy) is int line && line < enchantments.Count && catalog.TryGet(enchantments[line].EnchantId, out EnchantDefinition lineDef))
        {
            lines = [EnchantLineText.Name(lineDef, enchantments[line].Rank), EnchantLineText.Effect(rules, target.ItemId, lineDef, enchantments[line].Rank)];
        }
        else if (ScrollSlotRect(ox, oy).Contains(mouse))
        {
            lines = [inventory.Items.GetDisplayName(this.ResolveScroll(rules))];
        }
        else
        {
            for (int i = 0; i < ChoiceCount && lines.Length == 0; i++)
            {
                if (ChoiceRect(ox, oy, i).Contains(mouse))
                {
                    uint scroll = ChoiceScroll(catalog, i);
                    lines = i <= 2 && !target.IsEmpty && !catalog.ScrollReachesTier(scroll, tier)
                        ? [inventory.Items.GetDisplayName(scroll), GameText.Format("enchanting.scroll.too_weak", new TextArg("tier", tier))]
                        : [inventory.Items.GetDisplayName(scroll)];
                }
            }

            if (lines.Length == 0 && ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mouse) && !target.IsEmpty &&
                this.Action == EnchantAction.Enchant && enchantments.Count >= cap)
            {
                lines = [GameText.Get("enchanting.cap_reached")];
            }
            else if (lines.Length == 0 && ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mouse) &&
                this.Action != EnchantAction.Enchant && _selectedLine < 0)
            {
                lines = [GameText.Get("enchanting.pick_line")];
            }
        }

        return lines;
    }

    private void DrawTip(SpriteBatch spriteBatch, BitmapFont font, bool hasTip, RectangleF box, string[] lines)
    {
        if (!hasTip)
        {
            return;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            spriteBatch.DrawOutlinedString(
                font,
                NineSliceUiSkin.TruncateToWidth(font, lines[i], box.Width - 12f, UiMetrics.BodyScale),
                new Vector2(box.X + 6f, box.Y + 4f + (i * 18f)),
                i == 0 ? EnchantGlint.Lavender : UiPalette.TextPrimary,
                UiPalette.TextOutline,
                1,
                UiMetrics.BodyScale);
        }
    }

    private static bool Overlaps(bool hasTip, RectangleF tip, RectangleF rect) =>
        hasTip && tip.X < rect.Right && rect.X < tip.Right && tip.Y < rect.Bottom && rect.Y < tip.Bottom;

    // A crisp pixel diamond: 2 = filled (a line), 1 = empty (room for a line), 0 = locked (beyond the cap).
    private static void DrawPip(GeometryBatch batch, Vector2 center, int state)
    {
        float cx = MathF.Floor(center.X);
        float cy = MathF.Floor(center.Y);
        ColorRgba edge = state == 0 ? UiPalette.BorderSubtle : EnchantGlint.Violet;
        for (int r = 0; r < 5; r++)
        {
            int half = r <= 2 ? r : 4 - r;
            float y = cy - 5f + (r * 2f);
            batch.FillRectangle(new RectangleF(cx - 1f - (half * 2f), y, 2f, 2f), edge);
            batch.FillRectangle(new RectangleF(cx - 1f + (half * 2f), y, 2f, 2f), edge);
            if (state == 2 && half > 0)
            {
                batch.FillRectangle(new RectangleF(cx + 1f - (half * 2f), y, (half * 4f) - 4f, 2f), r == 1 ? EnchantGlint.Core : EnchantGlint.Deep);
            }
        }

        if (state == 2)
        {
            batch.FillRectangle(new RectangleF(cx - 1f, cy - 1f, 2f, 2f), EnchantGlint.Deep);
        }
    }

    private static int Carried(IWorldInventoryView inventory, uint itemId)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        return InventoryContainer.CountItem(slots[..PlayerInventoryLayout.BagLimit], itemId);
    }

    private static uint ChoiceScroll(EnchantmentCatalog catalog, int choice) => choice switch
    {
        0 => catalog.GetScrollItemId(ScrollGrade.Minor),
        1 => catalog.GetScrollItemId(ScrollGrade.Greater),
        2 => catalog.GetScrollItemId(ScrollGrade.Ancient),
        3 => catalog.CleansingScrollId,
        4 => catalog.RerollScrollId,
        _ => 0U,
    };

    private static int CountPool(EnchantmentCatalog catalog, ItemArchetype item, int tier, in ItemEnchantments lines)
    {
        int count = 0;
        foreach (EnchantDefinition def in catalog.All)
        {
            if (def.Weight > 0 && EnchantmentCatalog.FitsItem(def, item, tier) && catalog.CanAdd(def, in lines))
            {
                count++;
            }
        }

        return count;
    }

    private static ColorRgba RankColor(byte rank) => rank switch
    {
        5 => UiPalette.GoldText,
        4 => new ColorRgba(244, 114, 182, 255),
        3 => EnchantGlint.Lavender,
        2 => new ColorRgba(147, 197, 253, 255),
        _ => new ColorRgba(203, 213, 225, 255),
    };

    // Eight rune blocks orbit the item: slowly at rest, fast while the server weaves.
    private void DrawRuneCircle(GeometryBatch batch, Vector2 center, GraphicsQuality quality)
    {
        float speed = this.IsPending ? 4.2f : 0.6f;
        float radius = this.IsPending ? 40f + (2f * MathF.Sin(_time * 9f)) : 42f;
        int runes = quality == GraphicsQuality.Low ? 4 : 8;
        float px = 3f;
        for (int i = 0; i < runes; i++)
        {
            float a = (_time * speed) + (i * MathF.Tau / runes);
            float x = MathF.Floor(center.X + (MathF.Cos(a) * radius) - (px * 0.5f));
            float y = MathF.Floor(center.Y + (MathF.Sin(a) * radius * 0.9f) - (px * 0.5f));
            ColorRgba c = (i % 2) == 0 ? EnchantGlint.Violet : EnchantGlint.Deep;
            batch.FillRectangle(new RectangleF(x, y, px, px), c.WithAlphaFactor(this.IsPending ? 1f : 0.65f));
            if (quality == GraphicsQuality.High && (i % 2) == 0)
            {
                batch.FillRectangle(new RectangleF(x + px, y, 1f, px), EnchantGlint.Core.WithAlphaFactor(0.5f));
            }
        }
    }

    // A result bursts pixel stars outwards from the item (red sparks for a refusal).
    private void DrawResultBurst(GeometryBatch batch, Vector2 center, float k, ColorRgba aura)
    {
        if (_result.Succeeded)
        {
            EnchantAura.DrawBurst(batch, center, aura, 2f, 60f, 1f - k);
            return;
        }

        float radius = 14f + ((1f - k) * 46f);
        for (int i = 0; i < 10; i++)
        {
            float a = (i * MathF.Tau / 10f) + 0.3f;
            Vector2 at = center + new Vector2(MathF.Cos(a) * radius, MathF.Sin(a) * radius * 0.85f);
            batch.FillRectangle(new RectangleF(MathF.Floor(at.X), MathF.Floor(at.Y), 2f, 2f), UiPalette.DangerText.WithAlphaFactor(k));
        }
    }

    private readonly record struct TipKey(int Region, uint ItemId, ItemEnchantments Lines, int Choice, int SelectedLine, int LanguageVersion);
}
