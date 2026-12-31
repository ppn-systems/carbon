// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>One character's running treasure hunt (ADR-088 D9). Guards and digs are never saved.</summary>
/// <param name="CharacterId">Owner.</param>
/// <param name="Tier">Map tier.</param>
/// <param name="WorldId">World the treasure lies in.</param>
/// <param name="TileX">Secret treasure tile X.</param>
/// <param name="TileY">Secret treasure tile Y.</param>
/// <param name="CentreX">Circle centre X, the only position a client sees.</param>
/// <param name="CentreY">Circle centre Y.</param>
public sealed record TreasureHuntRecord(Guid CharacterId, byte Tier, string WorldId, int TileX, int TileY, int CentreX, int CentreY);
