// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.ScreenshotTool.Sheets;

internal sealed class InlineSheet(Action<SheetSurface> draw) : IShowcaseSheet
{
    public void Draw(SheetSurface surface) => draw(surface);
}
