// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>A tip's subject and the rectangle it hangs beside; <paramref name="Index"/> picks the value or the attribute.</summary>
internal readonly record struct SheetTipTarget(SheetTipKind Kind, int Index, RectangleF Anchor);
