// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Fonts;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>One line of an item tooltip with its semantic color and font role.</summary>
internal readonly record struct ItemTooltipLine(string Text, ColorRgba Color, GameFontRole FontRole = GameFontRole.Ui);
