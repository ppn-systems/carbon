// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat.Input;

/// <summary>The input line of the chat panel: its channel label, the typed text, the caret and the World fee badge.</summary>
internal sealed class ChatInputBox
{
    private const float FeeIconSize = 14f;
    private const float FeeBadgeWidth = 34f;
    private const float LettersLeftWidth = 30f;
    private const int FewLetters = 5;

    private readonly ChatPanelState _state;
    private readonly ChatLogPainter _log;
    private readonly CachedText _whisperInputLabel = new();
    private readonly ChatCaretBlink _blink = new();
    private readonly ChatLineWindow _window;

    internal ChatInputBox(ChatPanelState state, ChatLogPainter log)
    {
        _state = state;
        _log = log;
        _window = new ChatLineWindow(log.Measure);
    }

    /// <summary>Gets or sets the skin the caret is filled with, and the size of its art pixel.</summary>
    internal NineSliceUiSkin? Skin { get; set; }

    /// <summary>Gets or sets whether the caret stands without blinking.</summary>
    internal bool ReduceMotion { get; set; }

    /// <summary>Advances the caret's blink.</summary>
    internal void Step(float dt) => _blink.Step(dt, _state.InputLine.KeysTaken);

    /// <summary>Draws the channel pill and the fee icon.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, in RectangleF panel)
    {
        // A typed command names its own channel: the current channel's label would contradict it.
        if (_state.InputLine.IsTyping && panel.Width > 0f && panel.Height > 0f && _log.Font is not null && !_state.Draft.Text.StartsWith('/'))
        {
            RectangleF input = ChatPanelLayout.GetInputRect(in panel);
            ColorRgba channelColor = this.ChannelColor();
            RectangleF pill = new(input.X + 6f, input.Y + 3f, _log.Measure(this.GetChannelLabel()) + 10f, input.Height - 6f);
            batch.FillRectangle(in pill, channelColor.WithAlpha(42));
            batch.DrawRectangle(in pill, channelColor.WithAlpha(180), 1f);
        }

        if (!_state.ShowsWorldFee || art is null || !art.TryGetUiIcon("diamond", out CompiledItemVectorArt? diamond))
        {
            return;
        }

        RectangleF badge = GetFeeBadgeRect(in panel);
        InterfaceArt.Icon(batch, diamond, new Vector2(badge.X + (FeeIconSize * 0.5f), badge.Y + (badge.Height * 0.5f)), FeeIconSize);
    }

    /// <summary>Draws the input line while typing and the fee number.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF panel, long diamonds)
    {
        if (_state.InputLine.IsTyping)
        {
            this.DrawLine(spriteBatch, font, ChatPanelLayout.GetInputRect(in panel));
        }

        if (_state.ShowsWorldFee)
        {
            this.DrawFeeNumber(spriteBatch, font, GetFeeBadgeRect(in panel), diamonds);
        }
    }

    /// <summary>Gets the fee badge (diamond icon and number) at the right end of the input row.</summary>
    internal static RectangleF GetFeeBadgeRect(in RectangleF panel)
    {
        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        return new RectangleF(input.Right - FeeBadgeWidth - 3f, input.Y, FeeBadgeWidth, input.Height);
    }

    private void DrawFeeNumber(SpriteBatch spriteBatch, BitmapFont font, in RectangleF badge, long diamonds)
    {
        Span<char> digits = stackalloc char[NumberText.MaxLength];
        int written = GameText.Numbers.Quantity(_state.Fee.Diamonds, digits);

        // Red while the refusal flashes (blinking) or while the balance cannot pay; diamond cyan otherwise.
        bool flashing = _state.Fee.RefusalSeconds > 0f && ((int)(_state.Fee.RefusalSeconds * 6f) & 1) == 0;
        ColorRgba color = flashing || diamonds < _state.Fee.Diamonds ? UiPalette.DangerText : UiPalette.DiamondText;
        float y = badge.Y + MathF.Floor((badge.Height - (font.LineHeight * ChatPanelWidget.TextScale)) * 0.5f);
        spriteBatch.DrawOutlinedString(font, digits[..written], new Vector2(badge.X + FeeIconSize + 2f, y), color, UiPalette.TextOutline, ChatPanelWidget.TextScale);
    }

    private void DrawLine(SpriteBatch spriteBatch, BitmapFont font, in RectangleF input)
    {
        float y = input.Y + MathF.Floor((input.Height - (font.LineHeight * ChatPanelWidget.TextScale)) * 0.5f);
        float x = input.X + 6f;

        if (!_state.Draft.Text.StartsWith('/'))
        {
            string label = this.GetChannelLabel();
            spriteBatch.DrawOutlinedString(font, label, new Vector2(x + 5f, y), this.ChannelColor(), UiPalette.TextOutline, ChatPanelWidget.TextScale);
            x += _log.Measure(label) + 16f;
        }

        // A line longer than the box shows the part that holds the caret.
        string text = _state.Draft.Text;
        int caret = _state.Draft.Caret;
        _window.Fit(text, caret, input.Right - x - 8f - this.TrailingWidth(), font);
        ReadOnlySpan<char> shown = text.AsSpan(_window.Start, _window.End - _window.Start);
        spriteBatch.DrawOutlinedString(font, shown, new Vector2(x, y), UiPalette.TextPrimary, UiPalette.TextOutline, ChatPanelWidget.TextScale);
        this.DrawCaret(spriteBatch, font, x + _log.Measure(text.AsSpan(_window.Start, caret - _window.Start)), y);
        this.DrawLettersLeft(spriteBatch, font, in input, y);
    }

    // Over the letters, so their outlines do not cover it: one art pixel wide, as tall as they are.
    private void DrawCaret(SpriteBatch spriteBatch, BitmapFont font, float x, float y)
    {
        if (this.Skin is not { } skin || !_blink.IsLit(this.ReduceMotion))
        {
            return;
        }

        skin.DrawFill(spriteBatch, CaretRect(font, x, y, skin.PixelScale), UiPalette.Ember);
    }

    /// <summary>
    /// Gets where the caret stands in a line drawn at <paramref name="y"/>: one art pixel wide, from the top of a capital to the
    /// foot of a descender.
    /// </summary>
    internal static RectangleF CaretRect(BitmapFont font, float x, float y, float pixelScale)
    {
        float top = y;
        float bottom = y + (font.LineHeight * ChatPanelWidget.TextScale);
        if (font.Atlas.TryGetGlyph('H', out FontGlyph capital) && font.Atlas.TryGetGlyph('p', out FontGlyph descender))
        {
            // A glyph's offset is in layout units, its bounds in atlas texels.
            top = y + (capital.YOffset * ChatPanelWidget.TextScale);
            bottom = y + ((descender.YOffset + (descender.Bounds.Height / font.TexelsPerUnit)) * ChatPanelWidget.TextScale);
        }

        float left = MathF.Floor(x * pixelScale) / pixelScale;
        return new RectangleF(left, MathF.Round(top), UiPixelGrid.CornerScale(pixelScale), MathF.Round(bottom - top));
    }

    private ColorRgba ChannelColor() =>
        ChatLineFormatter.ColorOf(_state.Address.Channel == ChatChannel.None ? ChatChannel.Nearby : _state.Address.Channel);

    // At the right end of the line, left of the fee badge.
    private void DrawLettersLeft(SpriteBatch spriteBatch, BitmapFont font, in RectangleF input, float y)
    {
        Span<char> digits = stackalloc char[NumberText.MaxLength];
        if (_state.Draft.LettersLeft is not { } left)
        {
            return;
        }

        int written = GameText.Numbers.Quantity(left, digits);

        float right = input.Right - 6f - (_state.ShowsWorldFee ? FeeBadgeWidth : 0f);
        ColorRgba color = left <= FewLetters ? UiPalette.DangerText : UiPalette.TextMuted;
        spriteBatch.DrawOutlinedString(font, digits[..written], new Vector2(right - _log.Measure(digits[..written]), y), color, UiPalette.TextOutline, ChatPanelWidget.TextScale);
    }

    // What stands at the right end of the input row and takes room from the text.
    private float TrailingWidth() =>
        (_state.ShowsWorldFee ? FeeBadgeWidth : 0f) + (_state.Draft.LettersLeft is null ? 0f : LettersLeftWidth);

    internal string GetChannelLabel()
    {
        if (_state.Address.Channel != ChatChannel.Whisper)
        {
            return ChatLineFormatter.InputLabel(_state.Address.Channel, _state.Address.WhisperTarget);
        }

        return _state.Address.WhisperTarget.Length == 0
            ? GameText.Get("chat.channel.whisper_none")
            : _whisperInputLabel.Format("chat.channel.whisper", new TextArg("name", _state.Address.WhisperTarget));
    }
}
