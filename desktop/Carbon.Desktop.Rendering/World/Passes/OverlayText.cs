// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Fonts;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>How the plates, names and numbers over the world are written; with no fonts, none are drawn.</summary>
/// <param name="Fonts">The HUD's fonts, baked at the UI scale.</param>
/// <param name="Numbers">The faces of the combat numbers, baked at the same scale.</param>
/// <param name="UiScale">Window pixels per layout unit.</param>
/// <param name="CombatNumbers">Whether combat numbers show.</param>
/// <param name="RealmTitles">Whether realm titles show on name plates.</param>
public readonly record struct OverlayText(
    GameFontSet? Fonts, NumberFontSet? Numbers = null, float UiScale = 1f, bool CombatNumbers = true, bool RealmTitles = true);
