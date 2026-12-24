// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Targeting;

/// <summary>
/// Draws the interact-key prompt ("[E] Open") above the one target the key acts on. Text comes from the
/// <c>[interact]</c> locale section; nothing is allocated per frame.
/// </summary>
internal sealed class InteractionPromptWidget
{
    private const float Height = 24f;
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
        InteractionKind.None => null,
        _ => null,
    };

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in InteractionPrompt prompt)
    {
        if (!this.TryLayout(font, in prompt, out RectangleF box, out RectangleF keyCap, out _, out _))
        {
            return;
        }

        skin.DrawInset(spriteBatch, in box, UiPalette.WindowFill, UiPalette.BorderOuter);
        skin.DrawInset(spriteBatch, in keyCap, UiPalette.SlotSelectedFill, UiPalette.BorderActive);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in InteractionPrompt prompt)
    {
        if (!this.TryLayout(font, in prompt, out _, out RectangleF keyCap, out RectangleF labelBounds, out string label))
        {
            return;
        }

        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("interact.key"), in keyCap, UiPalette.TextWarm, UiPalette.TextOutline);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in labelBounds, UiPalette.TextPrimary, UiPalette.TextOutline);
    }

    private BitmapFont? _cachedFont;
    private string? _cachedKey;
    private int _cachedLocaleVersion = -1;
    private string _cachedLabel = string.Empty;
    private float _cachedLabelWidth;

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
        }

        label = _cachedLabel;
        float labelWidth = _cachedLabelWidth;
        float width = Padding + KeyCapSize + Gap + labelWidth + Padding;
        float x = prompt.ScreenAnchor.X - (width * 0.5f);
        float y = prompt.ScreenAnchor.Y - Height;
        box = new RectangleF(x, y, width, Height);
        keyCap = new RectangleF(x + Padding, y + ((Height - KeyCapSize) * 0.5f), KeyCapSize, KeyCapSize);
        labelBounds = new RectangleF(keyCap.Right + Gap, y, labelWidth, Height);
        return true;
    }
}
