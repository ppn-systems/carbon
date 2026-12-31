// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>One wrapped line of a <see cref="UiLineCard"/>.</summary>
internal readonly record struct UiTextLine(string Text, ColorRgba Color, GameFontRole FontRole = GameFontRole.Ui);
