// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>Cells of one colour side by side in a row of a cloud; one quad.</summary>
internal readonly record struct CloudRun(byte Column, byte Row, byte Length, bool Lit);
