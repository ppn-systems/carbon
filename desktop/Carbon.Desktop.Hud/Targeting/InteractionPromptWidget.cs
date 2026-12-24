// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using System;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Farming;

namespace Carbon.Desktop.Hud.Targeting;

/// <summary>
/// Draws the interact-key prompt ("[F] Open") above the one target the key acts on. Text comes from the
/// <c>[interact]</c> locale section; nothing is allocated per frame.
/// </summary>
internal sealed class InteractionPromptWidget
{
    private const float Height = 24f;
    private const float StatusHeight = 20f;
    private const float Padding = 6f;
    private const float KeyCapSize = 18f;
    private const float Gap = 6f;

    /// <summary>Gets the locale key of the action label for <paramref name="kind"/>, or <c>null</c> for none.</summary>
    internal static string? LabelKey(InteractionKind kind) => kind switch
    {
        InteractionKind.PickUp => "interact.pick_up",
        InteractionKind.PickUpFull => "interact.bag_full",
        InteractionKind.Trade => "interact.trade",
        InteractionKind.OpenDoor => "interact.open_door",
        InteractionKind.CloseDoor => "interact.close_door",
        InteractionKind.Forge => "interact.forge",
        InteractionKind.Portal => "interact.board_airship",
        InteractionKind.Furnace => "interact.furnace",
        InteractionKind.Chest => "interact.chest",
        InteractionKind.GuildVault => "interact.guild_vault",
        InteractionKind.Auction => "interact.auction",
        InteractionKind.Mailbox => "interact.mailbox",
        InteractionKind.EnterCave => "interact.enter_cave",
        InteractionKind.ExitCave => "interact.exit_cave",
        InteractionKind.Waystone => "interact.waystone",
        InteractionKind.BountyBoard => "interact.bounty_board",
        InteractionKind.SkillMaster => "interact.skill_master",
        InteractionKind.LuckyWheel => "interact.lucky_wheel",
        InteractionKind.Tower => "interact.tower",
        InteractionKind.FarmPlant => "interact.farm_plant",
        InteractionKind.FarmWater => "interact.farm_water",
        InteractionKind.FarmFill => "interact.farm_fill",
        InteractionKind.FarmHarvest => "interact.farm_harvest",
        InteractionKind.FarmClear => "interact.farm_clear",
        InteractionKind.Quest => "interact.quest",
        InteractionKind.Festival => "interact.festival",
        InteractionKind.Rift => "interact.rift",
        InteractionKind.Shrine => "interact.shrine",
        InteractionKind.None => null,
        _ => null,
    };

    /// <summary>Gets the locale key of the line that says how <paramref name="plot"/> is doing.</summary>
    internal static string StatusKey(in FarmPlotView plot)
    {
        if (plot.Crop == CropKind.None)
        {
            return plot.Sprinkled ? "farm.status.sprinkled_empty" : plot.Rained ? "farm.status.rain_empty" : plot.WaterMinutes > 0 ? "farm.status.water" : "farm.status.dry_empty";
        }

        if (plot.Stage == FarmingRules.RipeStage)
        {
            return "farm.status.ripe";
        }

        return plot.Sprinkled ? "farm.status.sprinkled"
            : plot.Rained ? "farm.status.rain"
            : plot.WaterMinutes > 0 ? "farm.status.growing"
            : plot.RoofKeepsRainOff ? "farm.status.stopped_roof"
            : "farm.status.stopped_dry";
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in InteractionPrompt prompt)
    {
        if (this.TryLayoutStatus(font, in prompt, out RectangleF status, out _))
        {
            skin.DrawInset(spriteBatch, in status, UiPalette.WindowFill, UiPalette.BorderOuter);
        }

        if (!this.TryLayout(font, in prompt, out RectangleF box, out RectangleF keyCap, out _, out _))
        {
            return;
        }

        skin.DrawInset(spriteBatch, in box, UiPalette.WindowFill, UiPalette.BorderOuter);
        DrawKeyCap(spriteBatch, skin, in keyCap);
    }

    /// <summary>Draws the cap a key's name stands on.</summary>
    internal static void DrawKeyCap(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF cap) =>
        skin.DrawInset(spriteBatch, in cap, UiPalette.SlotSelectedFill, UiPalette.BorderActive);

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in InteractionPrompt prompt)
    {
        if (this.TryLayoutStatus(font, in prompt, out RectangleF status, out string line))
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, line, in status, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        if (!this.TryLayout(font, in prompt, out _, out RectangleF keyCap, out RectangleF labelBounds, out string label))
        {
            return;
        }

        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, _cachedKeyName, in keyCap, UiPalette.TextWarm, UiPalette.TextOutline);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in labelBounds, UiPalette.TextPrimary, UiPalette.TextOutline);
    }

    private BitmapFont? _statusFont;
    private FarmPlotView _statusPlot;
    private int _statusLocaleVersion = -1;
    private string _status = string.Empty;
    private float _statusWidth;

    // The line sits above the action box, or where the box would be when the key has nothing to do.
    private bool TryLayoutStatus(BitmapFont font, in InteractionPrompt prompt, out RectangleF box, out string line)
    {
        if (prompt.Plot is not { } plot)
        {
            box = default;
            line = string.Empty;
            return false;
        }

        int version = GameText.Current.Version;
        if (!ReferenceEquals(_statusFont, font) || _statusPlot != plot || _statusLocaleVersion != version)
        {
            _statusFont = font;
            _statusPlot = plot;
            _statusLocaleVersion = version;
            _status = GameText.Format(StatusKey(in plot), new TextArg("time", plot.MinutesToHarvest), new TextArg("water", plot.WaterMinutes));
            _statusWidth = font.MeasureString(_status, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + (Padding * 2f);
        }

        line = _status;
        float bottom = prompt.ScreenAnchor.Y - (LabelKey(prompt.Kind) is null ? 0f : Height + 2f);
        box = new RectangleF(prompt.ScreenAnchor.X - (_statusWidth * 0.5f), bottom - StatusHeight, _statusWidth, StatusHeight);
        return true;
    }

    private BitmapFont? _cachedFont;
    private string? _cachedKey;
    private int _cachedLocaleVersion = -1;
    private string _cachedLabel = string.Empty;
    private float _cachedLabelWidth;
    private string _cachedKeyName = string.Empty;
    private float _cachedKeyCapWidth = KeyCapSize;

    private bool TryLayout(BitmapFont font, in InteractionPrompt prompt, out RectangleF box, out RectangleF keyCap, out RectangleF labelBounds, out string label)
    {
        string? key = LabelKey(prompt.Kind);
        if (key is null)
        {
            box = keyCap = labelBounds = default;
            label = string.Empty;
            return false;
        }

        int version = GameText.Current.Version;
        if (!ReferenceEquals(_cachedFont, font) || !string.Equals(_cachedKey, key, StringComparison.Ordinal) || _cachedLocaleVersion != version)
        {
            _cachedFont = font;
            _cachedKey = key;
            _cachedLocaleVersion = version;
            _cachedLabel = GameText.Get(key);
            _cachedLabelWidth = font.MeasureString(_cachedLabel, TextLayoutOptions.Default, 1f).Width;
            _cachedKeyName = GameText.KeyName(GameAction.Interact);
            _cachedKeyCapWidth = MathF.Max(KeyCapSize, font.MeasureString(_cachedKeyName, TextLayoutOptions.Default, 1f).Width + 8f);
        }

        label = _cachedLabel;
        float labelWidth = _cachedLabelWidth;
        float width = Padding + _cachedKeyCapWidth + Gap + labelWidth + Padding;
        float x = prompt.ScreenAnchor.X - (width * 0.5f);
        float y = prompt.ScreenAnchor.Y - Height;
        box = new RectangleF(x, y, width, Height);
        keyCap = new RectangleF(x + Padding, y + ((Height - KeyCapSize) * 0.5f), _cachedKeyCapWidth, KeyCapSize);
        labelBounds = new RectangleF(keyCap.Right + Gap, y, labelWidth, Height);
        return true;
    }
}
