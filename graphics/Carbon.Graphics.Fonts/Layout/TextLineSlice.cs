// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Fonts.Layout;

/// <summary>
/// Describes the character index span and measured pixel width of a single laid-out text line.
/// </summary>
internal readonly record struct TextLineSlice(
    int StartIndex,
    int EndIndex,
    int NextStartIndex,
    float Width,
    bool EndsWithNewline);
