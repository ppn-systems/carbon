// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Ui.Fonts;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// The pointer on the UI-scale canvas a window is laid out on (docs/art/menu-ui.md rule 21), with that canvas's size:
/// what a window's controller hit tests and drags with.
/// </summary>
internal readonly record struct CanvasPointer(Vector2 Mouse, int Width, int Height)
{
    public static CanvasPointer Of(HudOverlayRenderer hud, Vector2 mouse, int windowWidth, int windowHeight)
    {
        UiScaleState ui = hud.UiScale;
        ui.Resize(windowWidth, windowHeight);
        return new CanvasPointer(ui.ToCanvas(mouse), ui.CanvasWidth, ui.CanvasHeight);
    }
}
