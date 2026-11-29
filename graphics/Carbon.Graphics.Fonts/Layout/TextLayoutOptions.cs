// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Fonts.Layout;

/// <summary>
/// Specifies layout and formatting constraints for measuring and rendering text blocks.
/// </summary>
public readonly record struct TextLayoutOptions
{
    /// <summary>
    /// Gets the maximum allowed line width in pixels. If zero or negative, wrapping is disabled.
    /// </summary>
    public float MaxWidth { get; }

    /// <summary>
    /// Gets a value indicating whether text should automatically break into new lines when exceeding <see cref="MaxWidth"/>.
    /// </summary>
    public bool IsWordWrapEnabled { get; }

    /// <summary>
    /// Gets the horizontal alignment of text lines (Left, Center, Right).
    /// </summary>
    public TextAlignment Alignment { get; }

    /// <summary>
    /// Gets additional vertical spacing in pixels added between consecutive lines.
    /// </summary>
    public float LineSpacing { get; }

    /// <summary>
    /// Gets additional horizontal spacing in pixels added between consecutive characters.
    /// </summary>
    public float LetterSpacing { get; }

    /// <summary>
    /// Default single-line left-aligned layout options with no extra spacing.
    /// </summary>
    public static readonly TextLayoutOptions Default;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextLayoutOptions"/> struct.
    /// </summary>
    /// <param name="maxWidth">Maximum line width before wrapping.</param>
    /// <param name="wordWrap">Whether word wrapping is enabled.</param>
    /// <param name="alignment">Horizontal text alignment.</param>
    /// <param name="lineSpacing">Additional vertical line spacing.</param>
    /// <param name="letterSpacing">Additional horizontal character spacing.</param>
    public TextLayoutOptions(
        float maxWidth = 0f,
        bool wordWrap = false,
        TextAlignment alignment = TextAlignment.Left,
        float lineSpacing = 0f,
        float letterSpacing = 0f)
    {
        this.MaxWidth = maxWidth;
        this.IsWordWrapEnabled = wordWrap;
        this.Alignment = alignment;
        this.LineSpacing = lineSpacing;
        this.LetterSpacing = letterSpacing;
    }
}
