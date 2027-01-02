// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Codex.Scenery;

/// <summary>A codex picture: the ground of a land and what stands on it, drawn from the game's own art, back to front.</summary>
internal sealed record CodexScene(BiomeKind Ground, params CodexStamp[] Stamps);
