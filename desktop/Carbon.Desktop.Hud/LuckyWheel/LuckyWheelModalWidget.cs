// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.LuckyWheel;

/// <summary>
/// Centered 16-wedge Celestial Lucky Wheel modal (ADR-082): procedural <see cref="GeometryBatch"/> radial wheel with
/// rarity-tinted segments, 32 marquee rim bulbs, rotating vector item/currency icons, spring-kicked 12-o'clock golden
/// flapper pointer, <c>1x</c> &amp; <c>10x</c> spin controls, celebratory reward showcase overlay, and full hover
/// tooltips directly on every wheel wedge and reward card (without exposing server drop-rate weights).
/// </summary>
internal sealed class LuckyWheelModalWidget
{
    public enum ActionKind : byte
    {
        None = 0,
        SpinSingle = 1,
        SpinMulti = 2,
        SkipAnimation = 3,
        DismissShowcase = 4,
    }

    public const float PanelW = 548f;
    public const float PanelH = 604f;

    private const float CardX = 16f;
    private const float CardY = 48f;
    private const float CardW = PanelW - 32f;
    private const float CardH = PanelH - 64f;

    private const float ResourceStripLocalY = 58f;
    private const float ResourceStripH = 28f;

    private const float WheelCenterLocalX = PanelW * 0.5f;
    private const float WheelCenterLocalY = 290f;
    private const float WheelOuterRadius = 168f;
    private const float WheelBezelRadius = 182f;
    private const float WheelHubRadius = 32f;
    private const float WheelIconRadius = 122f;
    private const float WheelQtyRadius = 84f;
    private const int SubArcSegments = 3;
    private const int MarqueeBulbCount = 32;

    private static readonly ColorRgba s_goldAccent = new(250, 204, 21, 255);
    private static readonly ColorRgba s_diamondAccent = new(115, 222, 255, 255);
    private static readonly ColorRgba s_bezelDark = new(24, 18, 36, 250);
    private static readonly ColorRgba s_bezelRim = new(214, 162, 54, 255);
    private static readonly ColorRgba s_hubDark = new(32, 20, 48, 255);
    private static readonly ColorRgba s_spokeGold = new(234, 179, 64, 235);
    private static readonly ColorRgba s_closeHover = new(158, 46, 52, 245);
    private static readonly ColorRgba s_showcaseBackdrop = new(10, 12, 22, 240);
    private static readonly ColorRgba s_multiBtnFill = new(88, 36, 132, 244);
    private static readonly ColorRgba s_multiBtnHover = new(116, 52, 168, 248);
    private static readonly ColorRgba s_multiBtnBorder = new(216, 158, 255, 255);
    private static readonly ColorRgba s_singleBtnFill = new(32, 68, 108, 242);
    private static readonly ColorRgba s_singleBtnHover = new(46, 92, 142, 248);

    private readonly ItemTooltipBuilder _tooltip = new();
    private readonly List<ItemTooltipLine> _currencyTooltipLines = new(2);
    private int _cachedCurrencyTipWedge = -1;
    private int _cachedCurrencyTipLocale = -1;

    private readonly CachedText _ticketsText = new();
    private readonly CachedLabel<(int Count, bool Creative, int Version)> _ticketsLabel = new();
    private readonly CachedText _spinOneText = new();
    private readonly CachedLabel<(int Cost, int Version)> _spinOneLabel = new();
    private readonly CachedText _spinMultiText = new();
    private readonly CachedLabel<(int Count, int Cost, int Version)> _spinMultiLabel = new();
    private readonly CachedText _statusText = new();
    private readonly CachedText _showcaseTitleText = new();

    private readonly byte[] _activeWedges = new byte[32];
    private int _activeWedgeCount;
    private int _highlightWedgeIndex = -1;

    private uint _observedSerial;
    private bool _serialPrimed;
    private bool _isSpinning;
    private bool _showShowcase;
    private float _spinElapsed;
    private float _spinDuration = 3.2f;
    private float _spinStartAngle;
    private float _spinTargetAngle;
    private float _wheelAngle;
    private float _lastAnimTime = -1f;
    private float _flapperKick;
    private float _errorFlashTimer;
    private LuckyWheelError _activeError;
    private bool _tooFast;
    private int _errorContextValue;
    private int _lastPegIndex = -1;

    // Frame-accurate audio flags drained by WorldGameplayScene.
    private bool _audioPegTick;
    private bool _audioSpinStarted;
    private bool _audioSpinLanded;
    private bool _audioJackpotLanded;
    private bool _audioSpinRefused;

    /// <summary>Gets whether the wheel is currently playing a spin deceleration animation.</summary>
    public bool IsSpinning => _isSpinning;

    /// <summary>Gets whether the post-spin reward showcase card is open over the wheel.</summary>
    public bool IsShowcaseOpen => _showShowcase;

    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f));

    public static RectangleF CloseRect(float ox, float oy) => new(ox + PanelW - 40f, oy + 10f, 28f, 28f);

    public static bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(mousePos);
    }

    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return CloseRect(ox, oy).Contains(mousePos);
    }

    /// <summary>Resets transient showcase/error state when the player opens the Fortune Teller's wheel.</summary>
    public void OnOpened(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _observedSerial = world.LuckyWheelResultSerial;
        _serialPrimed = true;
        _isSpinning = false;
        _showShowcase = false;
        _activeError = LuckyWheelError.None;
        _errorFlashTimer = 0f;
        _flapperKick = 0f;
        _lastAnimTime = -1f;
    }

    /// <summary>Skips an active spin animation (or dismisses the reward showcase) on Escape; returns <see langword="true"/> when consumed.</summary>
    public bool HandleEscape(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_isSpinning)
        {
            this.FinishSpinImmediate(world.Items.Rules.LuckyWheel);
            return true;
        }

        if (_showShowcase)
        {
            _showShowcase = false;
            return true;
        }

        return false;
    }

    /// <summary>Drains one-shot audio flags produced since the last frame.</summary>
    public void ConsumeAudioFlags(
        out bool pegTick,
        out bool spinStarted,
        out bool spinLanded,
        out bool jackpotLanded,
        out bool spinRefused)
    {
        pegTick = _audioPegTick;
        spinStarted = _audioSpinStarted;
        spinLanded = _audioSpinLanded;
        jackpotLanded = _audioJackpotLanded;
        spinRefused = _audioSpinRefused;
        _audioPegTick = false;
        _audioSpinStarted = false;
        _audioSpinLanded = false;
        _audioJackpotLanded = false;
        _audioSpinRefused = false;
    }

    public ActionKind TryHandleClick(
        IWorldReadModel world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        out byte requestedSpinCount)
    {
        ArgumentNullException.ThrowIfNull(world);
        requestedSpinCount = 0;

        LuckyWheelTable table = world.Items.Rules.LuckyWheel;
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);

        if (_isSpinning)
        {
            if (GetCenterActionButtonRect(ox, oy).Contains(mousePos))
            {
                this.FinishSpinImmediate(table);
                return ActionKind.SkipAnimation;
            }

            return ActionKind.None;
        }

        if (_showShowcase && GetShowcaseDismissRect(ox, oy).Contains(mousePos))
        {
            _showShowcase = false;
            return ActionKind.DismissShowcase;
        }

        if (!table.IsConfigured || world.IsLuckyWheelSpinPending)
        {
            return ActionKind.None;
        }

        int ownedTickets = CountTickets(world, table.TicketItemId);
        int freeSlots = CountFreeBagSlots(world);
        bool creative = world.IsLocalPlayerCreative;

        if (GetSingleSpinButtonRect(ox, oy).Contains(mousePos))
        {
            if (!creative && ownedTickets < table.SingleSpinCost)
            {
                this.SetLocalRefusal(LuckyWheelError.InsufficientTickets, table.SingleSpinCost);
                return ActionKind.None;
            }

            if (freeSlots < 1 && (creative || !WillFreeTicketSlot(world, table.TicketItemId, table.SingleSpinCost)))
            {
                this.SetLocalRefusal(LuckyWheelError.InventoryFull, 1);
                return ActionKind.None;
            }

            _showShowcase = false;
            _activeError = LuckyWheelError.None;
            requestedSpinCount = 1;
            return ActionKind.SpinSingle;
        }

        if (GetMultiSpinButtonRect(ox, oy).Contains(mousePos))
        {
            byte multi = (byte)Math.Clamp(table.MultiSpinCount, 2, 32);
            if (!creative && ownedTickets < table.MultiSpinCost)
            {
                this.SetLocalRefusal(LuckyWheelError.InsufficientTickets, table.MultiSpinCost);
                return ActionKind.None;
            }

            int freed = creative ? 0 : CountSlotsFreedByRemoving(world, table.TicketItemId, table.MultiSpinCost);
            if (freeSlots + freed < multi)
            {
                this.SetLocalRefusal(LuckyWheelError.InventoryFull, multi);
                return ActionKind.None;
            }

            _showShowcase = false;
            _activeError = LuckyWheelError.None;
            requestedSpinCount = multi;
            return ActionKind.SpinMulti;
        }

        return ActionKind.None;
    }

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin uiSkin,
        GameFontSet hudFonts,
        IVectorArtLibrary? art,
        in Matrix4x4 screenProj,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(uiSkin);
        ArgumentNullException.ThrowIfNull(hudFonts);
        ArgumentNullException.ThrowIfNull(world);

        LuckyWheelTable table = world.Items.Rules.LuckyWheel;
        float dt = _lastAnimTime < 0f ? 0f : Math.Clamp(animTime - _lastAnimTime, 0f, 0.1f);
        _lastAnimTime = animTime;

        this.SyncServerOutcome(world, table);
        this.StepAnimation(dt, table);

        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        BitmapFont font = hudFonts.Ui;
        int ownedTickets = CountTickets(world, table.TicketItemId);
        bool creative = world.IsLocalPlayerCreative;

        // Pass 1: Nine-slice window chrome, inner card, resource strip, status bar, and spin buttons.
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawSkinPass(spriteBatch, uiSkin, table, ox, oy, ownedTickets, creative, world.IsLuckyWheelSpinPending, mouseScreenPos);
        spriteBatch.End();

        // Pass 2: Procedural 16-wedge radial wheel, marquee lights, icons, flapper, and reward showcase cards.
        geometryBatch.Begin(screenProj);
        int hoveredWedgeIndex = this.DrawGeometryPass(geometryBatch, art, table, ox, oy, animTime, mouseScreenPos);
        geometryBatch.End();

        // Pass 3: Outlined typography for header, resource strip, wheel quantities, buttons, and showcase.
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawTextPass(spriteBatch, font, world, table, ox, oy, ownedTickets, creative, world.IsLuckyWheelSpinPending);
        spriteBatch.End();

        // Pass 4 & 5: Top-most hover tooltip when inspecting any wheel wedge or reward showcase card.
        if ((uint)hoveredWedgeIndex < (uint)table.Wedges.Length && mouseScreenPos is Vector2 tipMouse)
        {
            LuckyWheelWedge hovered = table.Wedges[hoveredWedgeIndex];
            IReadOnlyList<ItemTooltipLine>? tipLines = this.ResolveHoverTooltip(world, hovered, out ColorRgba frameColor);
            if (tipLines is { Count: > 0 })
            {
                RectangleF tipRect = TooltipRenderer.Place(tipLines, hudFonts, new RectangleF(tipMouse.X - 12f, tipMouse.Y - 12f, 24f, 24f), default, viewportWidth, viewportHeight);

                geometryBatch.Begin(screenProj);
                TooltipRenderer.DrawPanel(geometryBatch, in tipRect, frameColor);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                TooltipRenderer.DrawLines(spriteBatch, hudFonts, tipLines, in tipRect);
                spriteBatch.End();
            }
        }
    }

    private IReadOnlyList<ItemTooltipLine>? ResolveHoverTooltip(
        IWorldReadModel world,
        LuckyWheelWedge wedge,
        out ColorRgba frameColor)
    {
        ItemRules rules = world.Items.Rules;
        if (wedge.RewardKind == LuckyWheelRewardKind.Item && wedge.ItemId != 0U)
        {
            float maxDur = rules.Items.TryGet(wedge.ItemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
            ItemSlot previewSlot = new(wedge.ItemId, Math.Max(1, wedge.Amount), Durability: maxDur);
            Span<ItemSlot> carried = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            world.CopyInventorySlots(carried);
            _ = _tooltip.Update(world.Items, slotIndex: -1, in previewSlot, ushort.MaxValue, world.Foods, carried);
            frameColor = ItemRarityColors.GetBorder(ItemRarityColors.GetRarity(rules, wedge.ItemId));
            return _tooltip.Lines;
        }

        frameColor = ItemRarityColors.GetBorder(wedge.Rarity);
        int localeVer = GameText.Current.Version;
        if (_cachedCurrencyTipWedge != wedge.Index || _cachedCurrencyTipLocale != localeVer)
        {
            _cachedCurrencyTipWedge = wedge.Index;
            _cachedCurrencyTipLocale = localeVer;
            _currencyTooltipLines.Clear();
            string title = string.Concat(
                ResolvePrizeName(world, wedge),
                " x",
                wedge.Amount.ToString("N0", CultureInfo.InvariantCulture));
            _currencyTooltipLines.Add(new ItemTooltipLine(title, ItemRarityColors.GetTitle(wedge.Rarity)));
            _currencyTooltipLines.Add(new ItemTooltipLine(ItemRarityColors.GetName(wedge.Rarity), UiPalette.TextMuted));
        }

        return _currencyTooltipLines;
    }

    private void SyncServerOutcome(IWorldReadModel world, LuckyWheelTable table)
    {
        uint serial = world.LuckyWheelResultSerial;
        if (!_serialPrimed)
        {
            _observedSerial = serial;
            _serialPrimed = true;
            return;
        }

        if (serial == _observedSerial)
        {
            return;
        }

        _observedSerial = serial;
        LuckyWheelOutcomeView outcome = world.LastLuckyWheelResult;
        if (!outcome.Succeeded || !table.IsConfigured || table.Wedges.Length == 0)
        {
            _isSpinning = false;
            _showShowcase = false;
            _activeError = outcome.Error == LuckyWheelError.None ? LuckyWheelError.InvalidRequest : outcome.Error;
            _tooFast = outcome.Status == OpStatus.RateLimited;
            _errorContextValue = outcome.Error == LuckyWheelError.InsufficientTickets ? table.SingleSpinCost : 1;
            _errorFlashTimer = 2.4f;
            _audioSpinRefused = true;
            return;
        }

        ReadOnlySpan<byte> rolled = outcome.Wedges;
        int copyCount = Math.Min(rolled.Length, _activeWedges.Length);
        if (copyCount <= 0)
        {
            return;
        }

        int bestWedge = rolled[0] % table.Wedges.Length;
        ItemRarity bestRarity = table.Wedges[bestWedge].Rarity;
        for (int i = 0; i < copyCount; i++)
        {
            byte clamped = (byte)(rolled[i] % table.Wedges.Length);
            _activeWedges[i] = clamped;
            ItemRarity r = table.Wedges[clamped].Rarity;
            if (r > bestRarity)
            {
                bestRarity = r;
                bestWedge = clamped;
            }
        }

        _activeWedgeCount = copyCount;
        _highlightWedgeIndex = bestWedge;
        _activeError = LuckyWheelError.None;
        _showShowcase = false;

        // Calculate clockwise target angle so bestWedge lands centered under 12-o'clock (-PI / 2).
        int n = table.Wedges.Length;
        float wedgeSpan = MathF.Tau / n;
        float desiredMod = (n - bestWedge) % n * wedgeSpan;
        float jitterSign = (serial & 1U) == 0U ? 1f : -1f;
        float jitter = jitterSign * ((serial % 5U) + 1U) * 0.032f * wedgeSpan;
        desiredMod = NormalizeAngle(desiredMod + jitter);

        float currentNorm = NormalizeAngle(_wheelAngle);
        float deltaMod = NormalizeAngle(desiredMod - currentNorm);
        int extraTurns = copyCount > 1 ? 6 : 5;

        _spinStartAngle = currentNorm;
        _wheelAngle = currentNorm;
        _spinTargetAngle = currentNorm + (extraTurns * MathF.Tau) + deltaMod;
        _spinElapsed = 0f;
        _spinDuration = copyCount > 1 ? 3.55f : 3.15f;
        _isSpinning = true;
        _lastPegIndex = ComputePegIndex(_wheelAngle, n);
        _audioSpinStarted = true;
    }

    private void StepAnimation(float dt, LuckyWheelTable table)
    {
        if (_errorFlashTimer > 0f)
        {
            _errorFlashTimer = MathF.Max(0f, _errorFlashTimer - dt);
        }

        if (_flapperKick > 0f)
        {
            _flapperKick = MathF.Max(0f, _flapperKick - (dt * 8.5f));
        }

        if (!_isSpinning)
        {
            return;
        }

        if (!table.IsConfigured || table.Wedges.Length == 0)
        {
            _isSpinning = false;
            return;
        }

        _spinElapsed += dt;
        float t = Math.Clamp(_spinElapsed / _spinDuration, 0f, 1f);
        // Quintic ease-out: brisk casino launch followed by suspenseful rim-crawling deceleration.
        float inv = 1f - t;
        float eased = 1f - (inv * inv * inv * inv * inv);
        _wheelAngle = _spinStartAngle + ((_spinTargetAngle - _spinStartAngle) * eased);

        int pegIndex = ComputePegIndex(_wheelAngle, table.Wedges.Length);
        if (pegIndex != _lastPegIndex)
        {
            _lastPegIndex = pegIndex;
            _flapperKick = 1f;
            _audioPegTick = true;
        }

        if (t >= 1f)
        {
            this.FinishSpinImmediate(table);
        }
    }

    private void FinishSpinImmediate(LuckyWheelTable table)
    {
        _wheelAngle = NormalizeAngle(_spinTargetAngle);
        _isSpinning = false;
        _showShowcase = _activeWedgeCount > 0;
        _flapperKick = 0.65f;
        _audioSpinLanded = true;

        bool jackpot = false;
        if (table.IsConfigured)
        {
            for (int i = 0; i < _activeWedgeCount; i++)
            {
                int idx = _activeWedges[i];
                if ((uint)idx < (uint)table.Wedges.Length && (table.Wedges[idx].IsJackpot || table.Wedges[idx].Rarity >= ItemRarity.Epic))
                {
                    jackpot = true;
                    break;
                }
            }
        }

        _audioJackpotLanded = jackpot;
    }

    private void SetLocalRefusal(LuckyWheelError error, int contextValue)
    {
        _tooFast = false;
        _activeError = error;
        _errorContextValue = contextValue;
        _errorFlashTimer = 2.4f;
        _audioSpinRefused = true;
    }

    private void DrawSkinPass(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        LuckyWheelTable table,
        float ox,
        float oy,
        int ownedTickets,
        bool creative,
        bool pending,
        Vector2? mouse)
    {
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, PanelW, PanelH), UiPalette.BorderOuter, bodyAlpha: 246);
        skin.DrawCard(spriteBatch, new RectangleF(ox + CardX, oy + CardY, CardW, CardH), UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF close = CloseRect(ox, oy);
        skin.DrawButton(spriteBatch, in close, Hover(mouse, close) ? s_closeHover : UiPalette.DangerFill, UiPalette.DangerBorder);

        // Top resource strip inside the wheel card (tickets, gold, diamonds).
        RectangleF resourceStrip = GetResourceStripRect(ox, oy);
        skin.DrawInset(spriteBatch, in resourceStrip, UiPalette.SlotFill, UiPalette.BorderSubtle);

        // Status banner inset above the spin buttons.
        RectangleF statusBox = GetStatusBannerRect(ox, oy);
        ColorRgba statusBorder = _activeError != LuckyWheelError.None && _errorFlashTimer > 0f
            ? UiPalette.DangerBorder
            : _showShowcase
                ? s_goldAccent
                : UiPalette.BorderSubtle;
        skin.DrawInset(spriteBatch, in statusBox, UiPalette.SlotFill, statusBorder);

        // Spin action buttons.
        if (_isSpinning)
        {
            RectangleF skipRect = GetCenterActionButtonRect(ox, oy);
            bool hoverSkip = Hover(mouse, skipRect);
            skin.DrawButton(
                spriteBatch,
                in skipRect,
                hoverSkip ? UiPalette.SlotHoverFill : UiPalette.SlotSelectedFill,
                s_goldAccent);
        }
        else
        {
            RectangleF singleRect = GetSingleSpinButtonRect(ox, oy);
            bool canSpinOne = table.IsConfigured && !pending && (creative || ownedTickets >= table.SingleSpinCost);
            bool hoverOne = canSpinOne && Hover(mouse, singleRect);
            skin.DrawButton(
                spriteBatch,
                in singleRect,
                !canSpinOne ? UiPalette.SlotFill : hoverOne ? s_singleBtnHover : s_singleBtnFill,
                canSpinOne ? UiPalette.BorderActive : UiPalette.BorderSubtle);

            RectangleF multiRect = GetMultiSpinButtonRect(ox, oy);
            bool canSpinMulti = table.IsConfigured && !pending && (creative || ownedTickets >= table.MultiSpinCost);
            bool hoverMulti = canSpinMulti && Hover(mouse, multiRect);
            skin.DrawButton(
                spriteBatch,
                in multiRect,
                !canSpinMulti ? UiPalette.SlotFill : hoverMulti ? s_multiBtnHover : s_multiBtnFill,
                canSpinMulti ? s_multiBtnBorder : UiPalette.BorderSubtle);
        }
    }

    private int DrawGeometryPass(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        LuckyWheelTable table,
        float ox,
        float oy,
        float animTime,
        Vector2? mouse)
    {
        int hoveredWedgeIndex = -1;

        // Top resource strip icons.
        this.DrawResourceStripIcons(batch, art, table, ox, oy);

        Vector2 wheelCenter = new(ox + WheelCenterLocalX, oy + WheelCenterLocalY);
        int wedgeCount = table.Wedges.Length;

        // Outer golden rim & dark bezel.
        batch.FillCircle(wheelCenter, WheelBezelRadius + 3f, s_bezelRim, 48);
        batch.FillCircle(wheelCenter, WheelBezelRadius, s_bezelDark, 48);

        if (wedgeCount > 0)
        {
            float wedgeSpan = MathF.Tau / wedgeCount;
            int wheelHover = !_showShowcase && mouse is Vector2 mPos
                ? HitTestWheelWedge(mPos, wheelCenter, wedgeCount, _wheelAngle)
                : -1;
            hoveredWedgeIndex = wheelHover;

            Span<Vector2> tri = stackalloc Vector2[3];
            for (int i = 0; i < wedgeCount; i++)
            {
                LuckyWheelWedge wedge = table.Wedges[i];
                float centerAngle = _wheelAngle + (i * wedgeSpan) - (MathF.PI * 0.5f);
                float startAngle = centerAngle - (wedgeSpan * 0.5f);
                bool isWinner = !_isSpinning && _highlightWedgeIndex == i && _activeWedgeCount > 0;
                bool isHover = wheelHover == i;

                ColorRgba baseFill = GetWedgeFill(wedge.Rarity, (i & 1) != 0, isWinner, isHover);
                float subStep = wedgeSpan / SubArcSegments;
                for (int s = 0; s < SubArcSegments; s++)
                {
                    float a0 = startAngle + (s * subStep);
                    float a1 = a0 + subStep;
                    tri[0] = wheelCenter;
                    tri[1] = wheelCenter + new Vector2(MathF.Cos(a0) * WheelOuterRadius, MathF.Sin(a0) * WheelOuterRadius);
                    tri[2] = wheelCenter + new Vector2(MathF.Cos(a1) * WheelOuterRadius, MathF.Sin(a1) * WheelOuterRadius);
                    batch.FillConvexPolygon(tri, baseFill);
                }

                // Outer rarity accent arc strip along the outer 8px of each wedge.
                ColorRgba rarityAccent = ItemRarityColors.GetBorder(wedge.Rarity);
                ColorRgba bandColor = new(rarityAccent.R, rarityAccent.G, rarityAccent.B, isWinner ? (byte)245 : (byte)175);
                for (int s = 0; s < SubArcSegments; s++)
                {
                    float a0 = startAngle + (s * subStep);
                    float a1 = a0 + subStep;
                    Vector2 p0In = wheelCenter + new Vector2(MathF.Cos(a0) * (WheelOuterRadius - 8f), MathF.Sin(a0) * (WheelOuterRadius - 8f));
                    Vector2 p1In = wheelCenter + new Vector2(MathF.Cos(a1) * (WheelOuterRadius - 8f), MathF.Sin(a1) * (WheelOuterRadius - 8f));
                    Vector2 p1Out = wheelCenter + new Vector2(MathF.Cos(a1) * WheelOuterRadius, MathF.Sin(a1) * WheelOuterRadius);
                    Vector2 p0Out = wheelCenter + new Vector2(MathF.Cos(a0) * WheelOuterRadius, MathF.Sin(a0) * WheelOuterRadius);
                    Span<Vector2> quad = [p0In, p0Out, p1Out, p1In];
                    batch.FillConvexPolygon(quad, bandColor);
                }
            }

            // Spokes, brass rim pegs, and rotating prize icons on each wedge.
            for (int i = 0; i < wedgeCount; i++)
            {
                LuckyWheelWedge wedge = table.Wedges[i];
                float centerAngle = _wheelAngle + (i * wedgeSpan) - (MathF.PI * 0.5f);
                float boundaryAngle = centerAngle - (wedgeSpan * 0.5f);
                Vector2 dir = new(MathF.Cos(boundaryAngle), MathF.Sin(boundaryAngle));
                batch.DrawLine(
                    wheelCenter + (dir * WheelHubRadius),
                    wheelCenter + (dir * WheelOuterRadius),
                    s_spokeGold,
                    1.6f);

                Vector2 pegPos = wheelCenter + (dir * (WheelOuterRadius - 4f));
                batch.FillCircle(pegPos, 3f, s_goldAccent, 10);

                Vector2 iconPos = wheelCenter + new Vector2(MathF.Cos(centerAngle) * WheelIconRadius, MathF.Sin(centerAngle) * WheelIconRadius);
                ColorRgba badgeBorder = ItemRarityColors.GetBorder(wedge.Rarity);
                batch.FillCircle(iconPos, 15.5f, new ColorRgba(12, 14, 24, 210), 16);
                batch.FillCircle(iconPos, 13.5f, new ColorRgba(badgeBorder.R, badgeBorder.G, badgeBorder.B, 52), 16);
                DrawPrizeIcon(batch, art, wedge, iconPos, 20f);
            }
        }

        // 32 marquee carnival bulbs around the bezel.
        float bulbSpeed = _isSpinning ? 14f : 3.2f;
        int activeChase = (int)(animTime * bulbSpeed) % MarqueeBulbCount;
        for (int b = 0; b < MarqueeBulbCount; b++)
        {
            float angle = (b * MathF.Tau / MarqueeBulbCount) - (MathF.PI * 0.5f);
            Vector2 bulbPos = wheelCenter + new Vector2(MathF.Cos(angle) * 175f, MathF.Sin(angle) * 175f);
            bool lit = ((b + activeChase) & 1) == 0;
            ColorRgba bulbColor = lit
                ? new ColorRgba(254, 240, 138, 255)
                : new ColorRgba(180, 83, 9, 190);
            batch.FillCircle(bulbPos, lit ? 3.4f : 2.5f, bulbColor, 10);
        }

        // Ornate center hub.
        batch.FillCircle(wheelCenter, WheelHubRadius + 3f, s_bezelRim, 28);
        batch.FillCircle(wheelCenter, WheelHubRadius, s_hubDark, 28);
        batch.FillCircle(wheelCenter, WheelHubRadius - 7f, new ColorRgba(58, 28, 88, 255), 24);
        BountyTierPalette.DrawDiamondPip(batch, wheelCenter, 10f, s_goldAccent);
        BountyTierPalette.DrawDiamondPip(batch, wheelCenter, 5f, s_diamondAccent);

        // 12-o'clock spring-kicked golden pointer flapper.
        Vector2 pivot = new(wheelCenter.X, wheelCenter.Y - WheelBezelRadius - 6f);
        float kickAngle = _flapperKick * 0.42f;
        Vector2 tipOffset = new(MathF.Sin(kickAngle) * 24f, MathF.Cos(kickAngle) * 24f);
        Vector2 leftShoulder = pivot + new Vector2(-10f, -6f);
        Vector2 rightShoulder = pivot + new Vector2(10f, -6f);
        Vector2 pointerTip = pivot + tipOffset;
        Span<Vector2> pointerPoly = [leftShoulder, rightShoulder, pointerTip];
        batch.FillConvexPolygon(pointerPoly, s_goldAccent);
        batch.FillCircle(pivot, 6f, s_bezelRim, 14);
        batch.FillCircle(pivot, 3f, new ColorRgba(255, 251, 235, 255), 10);

        // Celebratory post-spin reward showcase overlay over the wheel pane.
        if (_showShowcase && _activeWedgeCount > 0 && table.IsConfigured)
        {
            int showcaseHover = this.DrawShowcaseGeometry(batch, art, table, ox, oy, mouse);
            if (showcaseHover >= 0)
            {
                hoveredWedgeIndex = showcaseHover;
            }
        }

        return hoveredWedgeIndex;
    }

    private int DrawShowcaseGeometry(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        LuckyWheelTable table,
        float ox,
        float oy,
        Vector2? mouse)
    {
        int hoveredWedgeIndex = -1;

        RectangleF card = GetShowcaseCardRect(ox, oy);
        batch.FillRectangle(card, s_showcaseBackdrop);
        batch.DrawRectangle(card, s_goldAccent, 2f);
        batch.FillRectangle(new RectangleF(card.X, card.Y, card.Width, 3f), s_goldAccent);

        if (_activeWedgeCount == 1)
        {
            int idx = _activeWedges[0];
            if ((uint)idx < (uint)table.Wedges.Length)
            {
                LuckyWheelWedge wedge = table.Wedges[idx];
                ColorRgba rarityColor = ItemRarityColors.GetBorder(wedge.Rarity);
                RectangleF slotBox = new(card.X + ((card.Width - 84f) * 0.5f), card.Y + 54f, 84f, 84f);
                batch.FillRectangle(slotBox, new ColorRgba(18, 22, 34, 245));
                batch.DrawRectangle(slotBox, rarityColor, 2f);
                DrawPrizeIcon(batch, art, wedge, new Vector2(slotBox.X + 42f, slotBox.Y + 42f), 46f);

                if (mouse is Vector2 m && slotBox.Contains(m))
                {
                    hoveredWedgeIndex = idx;
                }
            }
        }
        else
        {
            for (int i = 0; i < _activeWedgeCount && i < 10; i++)
            {
                int idx = _activeWedges[i];
                if ((uint)idx >= (uint)table.Wedges.Length)
                {
                    continue;
                }

                LuckyWheelWedge wedge = table.Wedges[idx];
                RectangleF cell = GetShowcaseGridCellRect(card, i);
                ColorRgba rarityColor = ItemRarityColors.GetBorder(wedge.Rarity);
                bool hover = Hover(mouse, cell);
                batch.FillRectangle(cell, hover ? new ColorRgba(28, 34, 52, 248) : new ColorRgba(16, 20, 32, 242));
                batch.DrawRectangle(cell, rarityColor, hover ? 2f : 1.5f);
                DrawPrizeIcon(batch, art, wedge, new Vector2(cell.X + (cell.Width * 0.5f), cell.Y + 30f), 28f);

                if (hover)
                {
                    hoveredWedgeIndex = idx;
                }
            }
        }

        RectangleF dismiss = GetShowcaseDismissRect(ox, oy);
        bool hoverDismiss = Hover(mouse, dismiss);
        batch.FillRectangle(dismiss, hoverDismiss ? UiPalette.SlotHoverFill : UiPalette.SlotSelectedFill);
        batch.DrawRectangle(dismiss, s_goldAccent, 1.5f);
        return hoveredWedgeIndex;
    }

    private void DrawResourceStripIcons(GeometryBatch batch, IVectorArtLibrary? art, LuckyWheelTable table, float ox, float oy)
    {
        RectangleF strip = GetResourceStripRect(ox, oy);
        float centerY = strip.Y + (strip.Height * 0.5f);

        Vector2 ticketIconPos = new(strip.X + 18f, centerY);
        if (table.TicketItemId != 0U && art is not null && art.TryGetItem(table.TicketItemId, out CompiledItemVectorArt? ticketArt))
        {
            VectorRigRenderer.DrawItemIcon(batch, ticketArt, ticketIconPos, 18f);
        }
        else
        {
            BountyTierPalette.DrawTicketIcon(batch, ticketIconPos, dimmed: false);
        }

        BountyTierPalette.DrawGoldCoin(batch, new Vector2(strip.X + 206f, centerY), 6.5f, dimmed: false);
        BountyTierPalette.DrawDiamondPip(batch, new Vector2(strip.X + 366f, centerY), 6.5f, s_diamondAccent);
    }

    private void DrawTextPass(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        LuckyWheelTable table,
        float ox,
        float oy,
        int ownedTickets,
        bool creative,
        bool pending)
    {
        ColorRgba outline = UiPalette.TextOutline;
        int localeVer = GameText.Current.Version;

        // Window title & close button glyph (clean header, zero collisions).
        spriteBatch.DrawOutlinedString(font, GameText.Get("lucky_wheel.title"), new Vector2(ox + 18f, oy + 15f), UiPalette.TextWarm, outline, 1, 1f);
        RectangleF closeRect = CloseRect(ox, oy);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "X", in closeRect, UiPalette.TextPrimary, outline);

        // Top resource strip inside the card: Tickets, Gold, Diamonds.
        RectangleF strip = GetResourceStripRect(ox, oy);
        float stripTextY = strip.Y + 6f;
        string ticketsStr = _ticketsLabel.Get(
            (ownedTickets, creative, localeVer),
            k => k.Creative
                ? GameText.Get("lucky_wheel.tickets_creative")
                : _ticketsText.Format("lucky_wheel.tickets_owned", new TextArg("count", k.Count)));
        spriteBatch.DrawOutlinedString(font, ticketsStr, new Vector2(strip.X + 32f, stripTextY), s_goldAccent, outline, 1, 0.88f);

        Span<char> numBuf = stackalloc char[32];
        if (world.LocalPlayerGold.TryFormat(numBuf, out int goldChars, "N0", CultureInfo.InvariantCulture))
        {
            spriteBatch.DrawOutlinedString(font, numBuf[..goldChars], new Vector2(strip.X + 218f, stripTextY), UiPalette.TextPrimary, outline, 1, 0.88f);
        }

        if (world.LocalPlayerDiamonds.TryFormat(numBuf, out int diaChars, "N0", CultureInfo.InvariantCulture))
        {
            spriteBatch.DrawOutlinedString(font, numBuf[..diaChars], new Vector2(strip.X + 378f, stripTextY), s_diamondAccent, outline, 1, 0.88f);
        }

        // Compact quantity labels rotating inside each wheel wedge (hidden under showcase overlay).
        if (!_showShowcase && table.Wedges.Length > 0)
        {
            Vector2 wheelCenter = new(ox + WheelCenterLocalX, oy + WheelCenterLocalY);
            float wedgeSpan = MathF.Tau / table.Wedges.Length;
            for (int i = 0; i < table.Wedges.Length; i++)
            {
                LuckyWheelWedge wedge = table.Wedges[i];
                float centerAngle = _wheelAngle + (i * wedgeSpan) - (MathF.PI * 0.5f);
                Vector2 qtyPos = wheelCenter + new Vector2(MathF.Cos(centerAngle) * WheelQtyRadius, MathF.Sin(centerAngle) * WheelQtyRadius);
                int len = FormatCompactAmount(wedge.Amount, wedge.RewardKind, numBuf);
                ReadOnlySpan<char> qtySpan = numBuf[..len];
                float w = font.MeasureString(qtySpan, TextLayoutOptions.Default, 0.78f).Width;
                spriteBatch.DrawOutlinedString(
                    font,
                    qtySpan,
                    new Vector2(qtyPos.X - (w * 0.5f), qtyPos.Y - 7f),
                    UiPalette.TextPrimary,
                    outline,
                    1,
                    0.78f);
            }
        }

        // Auto-fit centered status banner so long localized item names never overflow the box.
        RectangleF statusBox = GetStatusBannerRect(ox, oy);
        (string statusLine, ColorRgba statusColor) = this.ResolveStatusBanner(world, table, pending);
        float maxStatusW = statusBox.Width - 18f;
        float measuredStatusW = font.MeasureString(statusLine, TextLayoutOptions.Default, 0.88f).Width;
        float statusScale = measuredStatusW > maxStatusW && measuredStatusW > 1f
            ? MathF.Max(0.68f, 0.88f * (maxStatusW / measuredStatusW))
            : 0.88f;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, statusLine, in statusBox, statusColor, outline, statusScale);

        // Action button labels.
        if (_isSpinning)
        {
            RectangleF skipRect = GetCenterActionButtonRect(ox, oy);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("lucky_wheel.skip_spin"), in skipRect, s_goldAccent, outline);
        }
        else
        {
            RectangleF singleRect = GetSingleSpinButtonRect(ox, oy);
            bool canOne = table.IsConfigured && !pending && (creative || ownedTickets >= table.SingleSpinCost);
            string spinOne = _spinOneLabel.Get(
                (table.SingleSpinCost, localeVer),
                k => _spinOneText.Format("lucky_wheel.spin_one", new TextArg("cost", k.Cost)));
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                spinOne,
                in singleRect,
                canOne ? UiPalette.TextPrimary : UiPalette.TextMuted,
                outline,
                0.92f);

            RectangleF multiRect = GetMultiSpinButtonRect(ox, oy);
            bool canMulti = table.IsConfigured && !pending && (creative || ownedTickets >= table.MultiSpinCost);
            string spinMulti = _spinMultiLabel.Get(
                (table.MultiSpinCount, table.MultiSpinCost, localeVer),
                k => _spinMultiText.Format("lucky_wheel.spin_multi", new TextArg("count", k.Count), new TextArg("cost", k.Cost)));
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                spinMulti,
                in multiRect,
                canMulti ? s_goldAccent : UiPalette.TextMuted,
                outline,
                0.92f);
        }

        // Showcase overlay typography.
        if (_showShowcase && _activeWedgeCount > 0 && table.IsConfigured)
        {
            this.DrawShowcaseText(spriteBatch, font, world, table, ox, oy);
        }
    }

    private void DrawShowcaseText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        LuckyWheelTable table,
        float ox,
        float oy)
    {
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF card = GetShowcaseCardRect(ox, oy);
        string header = _activeWedgeCount == 1
            ? GameText.Get("lucky_wheel.reward_title_one")
            : _showcaseTitleText.Format("lucky_wheel.reward_title_multi", new TextArg("count", _activeWedgeCount));
        RectangleF headerBand = new(card.X, card.Y + 10f, card.Width, 26f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, header, in headerBand, s_goldAccent, outline, 1f);

        Span<char> numBuf = stackalloc char[24];
        if (_activeWedgeCount == 1)
        {
            int idx = _activeWedges[0];
            if ((uint)idx < (uint)table.Wedges.Length)
            {
                LuckyWheelWedge wedge = table.Wedges[idx];
                string prizeName = ResolvePrizeName(world, wedge);
                RectangleF nameBand = new(card.X + 12f, card.Y + 152f, card.Width - 24f, 24f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, prizeName, in nameBand, ItemRarityColors.GetTitle(wedge.Rarity), outline, 1f);

                numBuf[0] = 'x';
                if (wedge.Amount.TryFormat(numBuf[1..], out int amtChars, "N0", CultureInfo.InvariantCulture))
                {
                    ReadOnlySpan<char> amtSpan = numBuf[..(1 + amtChars)];
                    float amtW = font.MeasureString(amtSpan, TextLayoutOptions.Default, 0.95f).Width;
                    spriteBatch.DrawOutlinedString(font, amtSpan, new Vector2(card.X + ((card.Width - amtW) * 0.5f), card.Y + 180f), UiPalette.TextWarm, outline, 1, 0.95f);
                }

                RectangleF rarityBand = new(card.X + 12f, card.Y + 206f, card.Width - 24f, 22f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, ItemRarityColors.GetName(wedge.Rarity), in rarityBand, UiPalette.TextMuted, outline, 0.86f);
            }
        }
        else
        {
            for (int i = 0; i < _activeWedgeCount && i < 10; i++)
            {
                int idx = _activeWedges[i];
                if ((uint)idx >= (uint)table.Wedges.Length)
                {
                    continue;
                }

                LuckyWheelWedge wedge = table.Wedges[idx];
                RectangleF cell = GetShowcaseGridCellRect(card, i);
                numBuf[0] = 'x';
                if (wedge.Amount.TryFormat(numBuf[1..], out int amtChars, "N0", CultureInfo.InvariantCulture))
                {
                    ReadOnlySpan<char> amtSpan = numBuf[..(1 + amtChars)];
                    float w = font.MeasureString(amtSpan, TextLayoutOptions.Default, 0.82f).Width;
                    spriteBatch.DrawOutlinedString(font, amtSpan, new Vector2(cell.X + ((cell.Width - w) * 0.5f), cell.Bottom - 22f), UiPalette.TextWarm, outline, 1, 0.82f);
                }
            }
        }

        RectangleF dismiss = GetShowcaseDismissRect(ox, oy);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("lucky_wheel.continue"), in dismiss, s_goldAccent, outline, 0.92f);
    }

    private (string Text, ColorRgba Color) ResolveStatusBanner(IWorldReadModel world, LuckyWheelTable table, bool pending)
    {
        if (_activeError != LuckyWheelError.None && _errorFlashTimer > 0f)
        {
            string err = _activeError switch
            {
                _ when _tooFast => GameText.Get("net.rate_limited"),
                LuckyWheelError.InsufficientTickets => _statusText.Format("lucky_wheel.err_insufficient_tickets", new TextArg("cost", Math.Max(1, _errorContextValue))),
                LuckyWheelError.InventoryFull => _statusText.Format("lucky_wheel.err_inventory_full", new TextArg("slots", Math.Max(1, _errorContextValue))),
                LuckyWheelError.BagFrozen => GameText.Get("lucky_wheel.err_bag_frozen"),
                LuckyWheelError.OutOfRange => GameText.Get("lucky_wheel.err_out_of_range"),
                LuckyWheelError.WalletCapReached => GameText.Get("lucky_wheel.err_wallet_cap"),
                LuckyWheelError.None or LuckyWheelError.InvalidRequest or LuckyWheelError.NotConfigured or _ => GameText.Get("lucky_wheel.err_generic"),
            };
            return (err, new ColorRgba(252, 165, 165, 255));
        }

        if (_isSpinning)
        {
            return (GameText.Get("lucky_wheel.status_spinning"), s_goldAccent);
        }

        if (pending)
        {
            return (GameText.Get("lucky_wheel.status_pending"), s_diamondAccent);
        }

        if (_activeWedgeCount == 1 && table.IsConfigured && _activeWedges[0] < table.Wedges.Length)
        {
            LuckyWheelWedge won = table.Wedges[_activeWedges[0]];
            string line = _statusText.Format(
                "lucky_wheel.status_won_one",
                new TextArg("prize", ResolvePrizeName(world, won)),
                new TextArg("amount", won.Amount));
            return (line, ItemRarityColors.GetTitle(won.Rarity));
        }

        if (_activeWedgeCount > 1)
        {
            return (_statusText.Format("lucky_wheel.status_won_multi", new TextArg("count", _activeWedgeCount)), s_goldAccent);
        }

        return (GameText.Get("lucky_wheel.status_idle"), UiPalette.TextMuted);
    }

    private static string ResolvePrizeName(IWorldReadModel world, LuckyWheelWedge wedge) => wedge.RewardKind switch
    {
        LuckyWheelRewardKind.Gold => GameText.Get("lucky_wheel.reward_gold"),
        LuckyWheelRewardKind.Diamond => GameText.Get("lucky_wheel.reward_diamonds"),
        LuckyWheelRewardKind.Item or _ => world.Items.GetDisplayName(wedge.ItemId),
    };

    private static void DrawPrizeIcon(GeometryBatch batch, IVectorArtLibrary? art, LuckyWheelWedge wedge, Vector2 center, float size)
    {
        switch (wedge.RewardKind)
        {
            case LuckyWheelRewardKind.Gold:
                if (art is not null && art.TryGetUiIcon("coin", out CompiledItemVectorArt? coinArt))
                {
                    VectorRigRenderer.DrawItemIcon(batch, coinArt, center, size * 0.85f);
                }
                else
                {
                    BountyTierPalette.DrawGoldCoin(batch, center, size * 0.4f, dimmed: false);
                }

                break;

            case LuckyWheelRewardKind.Diamond:
                BountyTierPalette.DrawDiamondPip(batch, center, size * 0.42f, s_diamondAccent);
                BountyTierPalette.DrawDiamondPip(batch, center, size * 0.2f, new ColorRgba(240, 249, 255, 255));
                break;

            case LuckyWheelRewardKind.Item:
            default:
                if (art is not null && art.TryGetItem(wedge.ItemId, out CompiledItemVectorArt? itemArt))
                {
                    VectorRigRenderer.DrawItemIcon(batch, itemArt, center, size);
                }
                else
                {
                    BountyTierPalette.DrawDiamondPip(batch, center, size * 0.35f, ItemRarityColors.GetBorder(wedge.Rarity));
                }

                break;
        }
    }

    private static ColorRgba GetWedgeFill(ItemRarity rarity, bool alternate, bool winner, bool hover)
    {
        ColorRgba c = rarity switch
        {
            ItemRarity.Legendary => alternate ? new ColorRgba(118, 44, 24, 246) : new ColorRgba(138, 56, 22, 246),
            ItemRarity.Epic => alternate ? new ColorRgba(64, 28, 102, 244) : new ColorRgba(78, 36, 120, 244),
            ItemRarity.Rare => alternate ? new ColorRgba(22, 54, 98, 244) : new ColorRgba(28, 66, 118, 244),
            ItemRarity.Uncommon or ItemRarity.Common or _ => alternate ? new ColorRgba(22, 62, 48, 244) : new ColorRgba(28, 76, 58, 244),
        };

        if (winner)
        {
            return new ColorRgba(
                (byte)Math.Min(255, c.R + 58),
                (byte)Math.Min(255, c.G + 52),
                (byte)Math.Min(255, c.B + 36),
                255);
        }

        if (hover)
        {
            return new ColorRgba(
                (byte)Math.Min(255, c.R + 28),
                (byte)Math.Min(255, c.G + 28),
                (byte)Math.Min(255, c.B + 28),
                250);
        }

        return c;
    }

    private static int FormatCompactAmount(int amount, LuckyWheelRewardKind kind, Span<char> dest)
    {
        if (kind == LuckyWheelRewardKind.Gold && amount >= 1000 && (amount % 1000) == 0)
        {
            if ((amount / 1000).TryFormat(dest, out int kChars, default, CultureInfo.InvariantCulture))
            {
                dest[kChars] = 'K';
                return kChars + 1;
            }
        }

        dest[0] = 'x';
        return amount.TryFormat(dest[1..], out int chars, default, CultureInfo.InvariantCulture) ? 1 + chars : 1;
    }

    private static int HitTestWheelWedge(Vector2 mouse, Vector2 center, int wedgeCount, float wheelAngle)
    {
        Vector2 d = mouse - center;
        float distSq = d.LengthSquared();
        if (distSq < (WheelHubRadius * WheelHubRadius) || distSq > (WheelOuterRadius * WheelOuterRadius))
        {
            return -1;
        }

        float wedgeSpan = MathF.Tau / wedgeCount;
        float pointerRel = NormalizeAngle(MathF.Atan2(d.Y, d.X) + (MathF.PI * 0.5f) - wheelAngle + (wedgeSpan * 0.5f));
        int idx = (int)MathF.Floor(pointerRel / wedgeSpan) % wedgeCount;
        return idx >= 0 && idx < wedgeCount ? idx : -1;
    }

    private static int ComputePegIndex(float wheelAngle, int wedgeCount)
    {
        float wedgeSpan = MathF.Tau / Math.Max(1, wedgeCount);
        return (int)MathF.Floor((wheelAngle + (wedgeSpan * 0.5f)) / wedgeSpan);
    }

    private static float NormalizeAngle(float radians)
    {
        float m = radians % MathF.Tau;
        return m < 0f ? m + MathF.Tau : m;
    }

    private static int CountTickets(IWorldReadModel world, uint ticketItemId)
    {
        if (ticketItemId == 0U)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int total = 0;
        int limit = Math.Min(PlayerInventoryLayout.BagLimit, slots.Length);
        for (int i = 0; i < limit; i++)
        {
            if (slots[i].ItemId == ticketItemId && slots[i].Quantity > 0 && slots[i].UpgradeLevel == 0)
            {
                total += slots[i].Quantity;
            }
        }

        return total;
    }

    private static int CountFreeBagSlots(IWorldReadModel world)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int free = 0;
        int limit = Math.Min(PlayerInventoryLayout.BagLimit, slots.Length);
        for (int i = 0; i < limit; i++)
        {
            if (slots[i].IsEmpty)
            {
                free++;
            }
        }

        return free;
    }

    private static bool WillFreeTicketSlot(IWorldReadModel world, uint ticketItemId, int cost) =>
        CountSlotsFreedByRemoving(world, ticketItemId, cost) > 0;

    private static int CountSlotsFreedByRemoving(IWorldReadModel world, uint ticketItemId, int cost)
    {
        if (ticketItemId == 0U || cost <= 0)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int needed = cost;
        int freed = 0;
        int limit = Math.Min(PlayerInventoryLayout.BagLimit, slots.Length);
        for (int i = 0; i < limit && needed > 0; i++)
        {
            ItemSlot s = slots[i];
            if (s.ItemId != ticketItemId || s.Quantity <= 0 || s.UpgradeLevel != 0)
            {
                continue;
            }

            if (s.Quantity <= needed)
            {
                freed++;
                needed -= s.Quantity;
            }
            else
            {
                needed = 0;
            }
        }

        return freed;
    }

    public static RectangleF GetResourceStripRect(float ox, float oy) =>
        new(ox + CardX + 14f, oy + ResourceStripLocalY, CardW - 28f, ResourceStripH);

    public static RectangleF GetStatusBannerRect(float ox, float oy) =>
        new(ox + CardX + 14f, oy + 486f, CardW - 28f, 32f);

    public static RectangleF GetSingleSpinButtonRect(float ox, float oy) =>
        new(ox + CardX + 14f, oy + 526f, 236f, 46f);

    public static RectangleF GetMultiSpinButtonRect(float ox, float oy) =>
        new(ox + CardX + 266f, oy + 526f, 236f, 46f);

    public static RectangleF GetCenterActionButtonRect(float ox, float oy) =>
        new(ox + ((PanelW - 240f) * 0.5f), oy + 526f, 240f, 46f);

    public static RectangleF GetShowcaseCardRect(float ox, float oy) =>
        new(ox + CardX + 22f, oy + 132f, CardW - 44f, 328f);

    public static RectangleF GetShowcaseDismissRect(float ox, float oy)
    {
        RectangleF card = GetShowcaseCardRect(ox, oy);
        return new RectangleF(card.X + ((card.Width - 168f) * 0.5f), card.Bottom - 44f, 168f, 34f);
    }

    private static RectangleF GetShowcaseGridCellRect(in RectangleF card, int index)
    {
        int col = index % 5;
        int row = index / 5;
        const float CellW = 78f;
        const float CellH = 88f;
        const float GapX = 8f;
        const float GapY = 10f;
        float totalW = (5 * CellW) + (4 * GapX);
        float startX = card.X + ((card.Width - totalW) * 0.5f);
        float startY = card.Y + 52f;
        return new RectangleF(startX + (col * (CellW + GapX)), startY + (row * (CellH + GapY)), CellW, CellH);
    }

    private static bool Hover(Vector2? mouse, in RectangleF rect) => mouse is Vector2 p && rect.Contains(p);
}
