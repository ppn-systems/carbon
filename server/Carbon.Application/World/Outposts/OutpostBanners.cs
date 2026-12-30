// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Outposts;

/// <summary>A player's blow on a war banner (ADR-205 D5). Call under the world lock.</summary>
internal sealed class OutpostBanners(
    OutpostGarrisons garrisons,
    OutpostFall fall,
    ChunkWorld2D chunkWorld,
    WorldChatService notices,
    IWorldClock clock,
    ushort tickRate) : IBannerStrikes
{
    private const int RefusalQuietSeconds = 4;

    /// <summary>Strikes the banner on the tile. <see langword="false"/> when the blow did nothing.</summary>
    public bool Strike(StructureStrikes strikes, PlayerState state, int tileX, int tileY, float damage)
    {
        if (!garrisons.TryGet(tileX, tileY, out OutpostPlace? place) || !place!.State.BannerIsOpen)
        {
            this.Refuse(state);
            return false;
        }

        _ = place.Fighters.Add(state.SourceCharacter.Id);
        if (damage <= 0f || !strikes.ByWorldRule(tileX, tileY, damage))
        {
            return false;
        }

        if (!chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile banner) || !banner.IsOccupied)
        {
            fall.Bring(place);
        }

        return true;
    }

    private void Refuse(PlayerState state)
    {
        ulong tick = clock.CurrentTick;
        if (tick >= state.BannerRefusalQuietUntilTick)
        {
            state.BannerRefusalQuietUntilTick = tick + SimulationTicks.CutOff(RefusalQuietSeconds, tickRate);
            notices.QueueSystemNoticeLocked(state.Session.ConnectionId, SystemNoticeKind.BannerStillHeld, []);
        }
    }
}
