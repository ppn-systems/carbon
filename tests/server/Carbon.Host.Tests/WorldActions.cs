// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;

namespace Carbon.Host.Tests;

/// <summary>
/// What tests do to a world without a packet: each call runs on the spot what the tick runs for the queued command, on the
/// class of the feature.
/// </summary>
internal static class WorldActions
{
    public static ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.FishingRequests.SubmitFishingCastAsync(connectionId, tileX, tileY);

    public static ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.FishingRequests.SubmitFishingReelAsync(connectionId);

    public static OpStatus TryFishingCast(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Cast.TryFishingCast(connectionId, tileX, tileY);

    public static OpStatus TryFishingReel(this AuthoritativeWorld world, ulong connectionId) => world.Features.Reel.TryFishingReel(connectionId);


    public static ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(this AuthoritativeWorld world, ulong connectionId, TreasureAction action) =>
        world.Features.TreasureRequests.SubmitTreasureActionAsync(connectionId, action);

    public static OpStatus TryTreasureAction(this AuthoritativeWorld world, ulong connectionId, TreasureAction action) =>
        world.Features.TreasureRequests.TryTreasureAction(connectionId, action);
}
