// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Abstractions.World.Defence;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Fishing;
using Carbon.Desktop.Abstractions.World.Lightning;
using Carbon.Desktop.Abstractions.World.Treasure;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// The features of a world in which nothing happens, for a double to hand out where its test sets none up. It records
/// nothing and allocates nothing, so a test that counts allocations can draw with it.
/// </summary>
internal sealed class QuietFeatures :
    IFishingSession,
    IFarmingSession,
    ITreasureSession,
    IDefenceSession,
    ILightningSession,
    IWorldBossSession
{
    public static QuietFeatures Instance { get; } = new();

    FishingView IFishingSession.View => default;

    FarmPlotStore? IFarmingSession.Plots => null;

    bool IFarmingSession.TryFarm(FarmActionKind action, int tileX, int tileY) => false;

    TreasureView ITreasureSession.View => default;

    bool ITreasureSession.TryDig() => false;

    bool ITreasureSession.TryGiveUp() => false;

    DefenceView IDefenceSession.View => default;

    int ILightningSession.Copy(Span<LightningView> destination) => 0;

    (uint Count, Vector2 Position) ILightningSession.Landed() => default;

    WorldBossView IWorldBossSession.View => default;
}
