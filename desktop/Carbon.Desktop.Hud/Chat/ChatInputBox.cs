// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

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
    private float _blink;

    internal ChatInputBox(ChatPanelState state, ChatLogPainter log)
    {
        _state = state;
        _log = log;
    }

    /// <summary>Advances the caret's blink.</summary>
    internal void Step(float dt) => _blink += dt;

    /// <summary>Draws the channel pill, the caret and the fee icon.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, in RectangleF panel)
    {
        if (_state.InputLine.IsTyping && panel.Width > 0f && panel.Height > 0f && _log.Font is { } font)
        {
            RectangleF input = ChatPanelLayout.GetInputRect(in panel);
            float textX = input.X + 6f;
            if (!_state.Draft.Text.StartsWith('/'))
            {
                string label = this.GetChannelLabel();
                ColorRgba channelColor = ChatLineFormatter.ColorOf(_state.Address.Channel == ChatChannel.None ? ChatChannel.Nearby : _state.Address.Channel);
                float labelW = _log.Measure(label);
                RectangleF pill = new(textX, input.Y + 3f, labelW + 10f, input.Height - 6f);
                batch.FillRectangle(in pill, channelColor.WithAlpha(42));
                batch.DrawRectangle(in pill, channelColor.WithAlpha(180), 1f);
                textX = pill.Right + 6f;
            }

            if (((int)(_blink * 2f) & 1) == 0)
            {
                float available = input.Right - textX - 8f - this.TrailingWidth();
                ReadOnlySpan<char> shown = this.SliceVisibleTail(_state.Draft.Text.AsSpan(), available);
                float caretX = textX + _log.Measure(shown) + 1.5f;
                float caretH = MathF.Max(10f, font.LineHeight * ChatPanelWidget.TextScale);
                float caretY = input.Y + MathF.Floor((input.Height - caretH) * 0.5f);
                batch.FillRectangle(new RectangleF(caretX, caretY, 1.5f, caretH), UiPalette.TextWarm);
            }
        }

        if (!_state.ShowsWorldFee || art is null || !art.TryGetUiIcon("diamond", out CompiledItemVectorArt? diamond))
        {
            return;
        }

        RectangleF badge = GetFeeBadgeRect(in panel);
        VectorRigRenderer.DrawItemIcon(batch, diamond, new Vector2(badge.X + (FeeIconSize * 0.5f), badge.Y + (badge.Height * 0.5f)), FeeIconSize);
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
        Span<char> digits = stackalloc char[6];
        if (!_state.Fee.Diamonds.TryFormat(digits, out int written, provider: System.Globalization.CultureInfo.InvariantCulture))
        {
            return;
        }

        // Red while the refusal flashes (blinking) or while the balance cannot pay; diamond cyan otherwise.
        bool flashing = _state.Fee.RefusalSeconds > 0f && ((int)(_state.Fee.RefusalSeconds * 6f) & 1) == 0;
        ColorRgba color = flashing || diamonds < _state.Fee.Diamonds ? UiPalette.DangerText : UiPalette.DiamondText;
        float y = badge.Y + MathF.Floor((badge.Height - (font.LineHeight * ChatPanelWidget.TextScale)) * 0.5f);
        spriteBatch.DrawOutlinedString(font, digits[..written], new Vector2(badge.X + FeeIconSize + 2f, y), color, UiPalette.TextOutline, 1, ChatPanelWidget.TextScale);
    }

    private void DrawLine(SpriteBatch spriteBatch, BitmapFont font, in RectangleF input)
    {
        float y = input.Y + MathF.Floor((input.Height - (font.LineHeight * ChatPanelWidget.TextScale)) * 0.5f);
        float x = input.X + 6f;

        // A typed command names its own channel: the current channel's label would contradict it.
        if (!_state.Draft.Text.StartsWith('/'))
        {
            string label = this.GetChannelLabel();
            ColorRgba labelColor = ChatLineFormatter.ColorOf(_state.Address.Channel == ChatChannel.None ? ChatChannel.Nearby : _state.Address.Channel);
            float labelW = _log.Measure(label);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(x + 5f, y), labelColor, UiPalette.TextOutline, 1, ChatPanelWidget.TextScale);
            x += labelW + 16f;
        }

        // Show the end of a line longer than the box, so the caret stays visible.
        float available = input.Right - x - 8f - this.TrailingWidth();
        ReadOnlySpan<char> shown = this.SliceVisibleTail(_state.Draft.Text.AsSpan(), available);
        spriteBatch.DrawOutlinedString(font, shown, new Vector2(x, y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, ChatPanelWidget.TextScale);
        this.DrawLettersLeft(spriteBatch, font, in input, y);
    }

    // At the right end of the line, left of the fee badge.
    private void DrawLettersLeft(SpriteBatch spriteBatch, BitmapFont font, in RectangleF input, float y)
    {
        Span<char> digits = stackalloc char[6];
        if (_state.Draft.LettersLeft is not { } left ||
            !left.TryFormat(digits, out int written, provider: System.Globalization.CultureInfo.InvariantCulture))
        {
            return;
        }

        float right = input.Right - 6f - (_state.ShowsWorldFee ? FeeBadgeWidth : 0f);
        ColorRgba color = left <= FewLetters ? UiPalette.DangerText : UiPalette.TextMuted;
        spriteBatch.DrawOutlinedString(font, digits[..written], new Vector2(right - _log.Measure(digits[..written]), y), color, UiPalette.TextOutline, 1, ChatPanelWidget.TextScale);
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

    private ReadOnlySpan<char> SliceVisibleTail(ReadOnlySpan<char> text, float available)
    {
        if (_log.Measure(text) <= available)
        {
            return text;
        }

        // Smallest start whose tail fits; tail widths only shrink as the start moves right.
        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (_log.Measure(text[mid..]) <= available)
            {
                hi = mid;
            }
            else
            {
                lo = mid + 1;
            }
        }

        int start = lo < text.Length && char.IsLowSurrogate(text[lo]) ? lo + 1 : lo;
        return text[start..];
    }
}
