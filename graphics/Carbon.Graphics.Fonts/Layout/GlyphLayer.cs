// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Fonts.Layout;

/// <summary>Which of the two cells of a glyph a layout pass draws.</summary>
public enum GlyphLayer
{
    /// <summary>The letter itself.</summary>
    Face = 0,

    /// <summary>The edge around the letter, drawn for a whole text before any face.</summary>
    Edge = 1
}
