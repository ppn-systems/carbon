// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>Measures a card: its height and where each row starts, relative to its top left corner.</summary>
internal sealed class ItemCardLayout
{
    public const float Width = 320f;
    public const float SidePad = 12f;
    public const float Well = 48f;
    public const float IconSide = 40f;
    public const float RowHeight = 20f;
    public const float DeltaWidth = 56f;
    public const float RuleHeight = 17f;
    public const float LineGap = 4f;
    public const float CapGap = 6f;

    private const float FootPad = 10f;

    private readonly List<float> _tops = new(24);
    private readonly List<(float X, float Y, float Width, float LabelX, float LabelWidth)> _caps = new(3);
    private ItemCardContent? _content;
    private GameFontSet? _fonts;
    private int _version = -1;

    /// <summary>Gets where the rows start, in their order.</summary>
    public IReadOnlyList<float> Tops => _tops;

    /// <summary>Gets where each key cap and its words go.</summary>
    public IReadOnlyList<(float X, float Y, float Width, float LabelX, float LabelWidth)> Caps => _caps;

    /// <summary>Gets the top of the hairline above the caps, or 0 without one.</summary>
    public float CapsRule { get; private set; }

    public float NameWidth => Width - (SidePad * 2f) - Well - UiMetrics.Space2;

    public float NameHeight { get; private set; }

    public float Height { get; private set; }

    public void Measure(ItemCardContent content, GameFontSet fonts)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fonts);
        if (ReferenceEquals(content, _content) && ReferenceEquals(fonts, _fonts) && content.Version == _version)
        {
            return;
        }

        _content = content;
        _fonts = fonts;
        _version = content.Version;
        _tops.Clear();
        _caps.Clear();
        this.CapsRule = 0f;

        BitmapFont font = fonts.Ui;
        float line = font.LineHeight * UiMetrics.TitleScale;
        this.NameHeight = MathF.Min(
            MathF.Ceiling(font.MeasureString(content.Name, this.NameWidth, wordWrap: true, UiMetrics.TitleScale).Height), MathF.Ceiling(line * 2f));
        float kind = MathF.Ceiling(font.MeasureString(content.Kind, this.NameWidth, wordWrap: true, UiMetrics.CaptionScale).Height);
        float y = SidePad + MathF.Max(Well, this.NameHeight + 2f + kind);

        for (int i = 0; i < content.Rows.Count; i++)
        {
            ItemCardRow row = content.Rows[i];
            _tops.Add(y);
            y += row.Kind switch
            {
                ItemCardRowKind.Rule => RuleHeight,
                ItemCardRowKind.Stat => RowHeight,
                ItemCardRowKind.Note => Wrapped(font, row.Text, UiMetrics.CaptionScale),
                ItemCardRowKind.Text or _ => Wrapped(font, row.Text, UiMetrics.BodyScale),
            };
        }

        if (content.Actions.Count > 0)
        {
            this.CapsRule = y;
            y += RuleHeight;
            float x = SidePad;
            for (int i = 0; i < content.Actions.Count; i++)
            {
                (string key, string label) = content.Actions[i];
                float cap = UiKeyCap.Measure(font, key);
                float words = MathF.Ceiling(font.MeasureString(label, float.MaxValue, wordWrap: false, UiMetrics.CaptionScale).Width);
                if (x > SidePad && x + cap + LineGap + words > Width - SidePad)
                {
                    x = SidePad;
                    y += UiKeyCap.Height + LineGap;
                }

                _caps.Add((x, y, cap, x + cap + LineGap, words));
                x += cap + LineGap + words + (CapGap * 2f);
            }

            y += UiKeyCap.Height;
        }

        this.Height = y + FootPad;
    }

    private static float Wrapped(BitmapFont font, string text, float scale) =>
        MathF.Ceiling(font.MeasureString(text, Width - (SidePad * 2f), wordWrap: true, scale).Height) + LineGap;
}
