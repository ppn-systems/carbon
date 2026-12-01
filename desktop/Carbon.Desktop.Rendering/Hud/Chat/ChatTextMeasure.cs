// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Hud.Chat;

/// <summary>Measures the drawn width of a span of text.</summary>
/// <param name="text">The text.</param>
/// <returns>Its width in canvas units.</returns>
internal delegate float ChatTextMeasure(ReadOnlySpan<char> text);
