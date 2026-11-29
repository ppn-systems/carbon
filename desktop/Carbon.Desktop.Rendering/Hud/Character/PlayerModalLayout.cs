// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.Hud.Character;

/// <summary>
/// Resolution-scaled immutable frame, tab, and inner-workspace metrics shared identically across every
/// <see cref="PlayerModalTab"/> so switching tabs never resizes or shifts the window.
/// </summary>
internal readonly record struct PlayerModalLayout(
    float Scale,
    float TextScale,
    float TitleScale,
    float Ox,
    float Oy,
    float PanelW,
    float PanelH,
    float ContentX,
    float ContentY,
    float ContentW,
    float ContentH);
