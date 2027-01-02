// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World;

/// <summary>One way out of a world (ADR-227 D3): what stands on its tile and the world it leads to.</summary>
/// <param name="Structure">The kind of structure one uses.</param>
/// <param name="TargetWorldId">The world it leads to.</param>
internal readonly record struct WorldPassage(StructureKind Structure, string TargetWorldId);
