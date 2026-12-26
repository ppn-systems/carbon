// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>One entry of the showcase: it sets its own background, draws and saves its own files.</summary>
internal interface IShowcaseSheet
{
    /// <summary>Draws the sheet and saves its pictures.</summary>
    void Draw(SheetSurface surface);
}
