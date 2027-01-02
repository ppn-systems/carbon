// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Caverns;

namespace Carbon.Application.World;

/// <summary>The way under or out of the ground a journey goes by, when it goes by one.</summary>
/// <param name="Site">The entrance of the mine the way belongs to; none for a journey by no such way.</param>
/// <param name="Structure">What was used: a mouth, a ladder, a shaft or an ascent.</param>
/// <param name="SurfaceWorldId">The surface of the mine one comes up in from below (ADR-227 D4); otherwise none.</param>
internal readonly record struct CaveWay(CaveEntranceSite Site, StructureKind Structure, string? SurfaceWorldId);
