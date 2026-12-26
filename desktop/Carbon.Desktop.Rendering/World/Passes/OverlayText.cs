// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Fonts;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>How the plates, names and numbers over the world are written; with no fonts, none are drawn.</summary>
/// <param name="Fonts">The fonts of the client.</param>
/// <param name="CombatNumbers">Whether combat numbers show.</param>
/// <param name="RealmTitles">Whether realm titles show on name plates.</param>
public readonly record struct OverlayText(GameFontSet? Fonts, bool CombatNumbers = true, bool RealmTitles = true);
