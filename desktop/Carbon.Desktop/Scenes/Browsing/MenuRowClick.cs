// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>A click on a row of a menu list.</summary>
internal readonly record struct MenuRowClick(int Index, bool IsDouble, RectangleF Row);
