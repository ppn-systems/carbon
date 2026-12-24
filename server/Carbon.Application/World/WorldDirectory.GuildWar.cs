// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.World.War;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Maps.Generators;
using Carbon.Maps.War;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>Routes guild war requests to the battlefield and moves its fighters there and back (ADR-097).</summary>
public sealed partial class WorldDirectory : IWorldGuildWarService
{
    private AuthoritativeWorld? _warWorld;
    private ILogger? _warLogger;

    /// <summary>Starts guild wars (boot, after the guilds are loaded). Without a battlefield world there are none.</summary>
    public async Task AttachGuildWarAsync(IGuildWarRoster roster, IGuildWarStore? store, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(roster);
        _warLogger = logger;
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsWarWorld)
            {
                _warWorld = _worldList[i];
                await _warWorld.AttachGuildWarAsync(roster, store, move => _ = this.RunWarMoveAsync(move)).ConfigureAwait(false);
                _warWorld.War!.Unfit = connectionId => this.ResolveForConnection(connectionId).IsInCreativeOrGodMode(connectionId);
                _warWorld.War!.IsReady = this.CanGoToWar;
            }
        }
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitGuildWarCommandAsync(ulong connectionId, GuildWarAction action, string targetTag) =>
        _warWorld?.War is { } war
            ? war.SubmitAsync(connectionId, action, targetTag)
            : ValueTask.FromResult(new WorldMutationOutcome(OpStatus.NotFound, 0));

    private async Task RunWarMoveAsync(GuildWarMove move)
    {
        AuthoritativeWorld battlefield = _warWorld!;
        bool arrived = false;
        try
        {
            AuthoritativeWorld source = this.ResolveForConnection(move.ConnectionId);
            if (move.Home is { } home)
            {
                if (ReferenceEquals(source, battlefield))
                {
                    _ = await this.ExecuteWorldTransferAsync(
                        move.ConnectionId,
                        home.WorldId,
                        requirePortalTile: null,
                        new Vector2(home.PositionX, home.PositionY),
                        notifyOutbound: true,
                        CancellationToken.None,
                        war: true).ConfigureAwait(false);
                }

                return;
            }

            if (this.CanGoToWar(move.ConnectionId))
            {
                (int x, int y) = WarfieldLayout.GetCampTile(move.Arena, move.Side);
                Vector2 camp = new((x + 0.5f) * battlefield.TileSize, (y + 0.5f) * battlefield.TileSize);
                WorldTransferOutcome transfer = await this.ExecuteWorldTransferAsync(
                    move.ConnectionId,
                    battlefield.WorldId,
                    requirePortalTile: null,
                    camp,
                    notifyOutbound: true,
                    CancellationToken.None,
                    war: true,
                    warMatchId: move.MatchId).ConfigureAwait(false);
                arrived = transfer.Status == OpStatus.Ok;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The player has moved or stayed; only the save failed, and the next flush retries it.
            _warLogger?.LogWarning(ex, "A guild war move of character {CharacterId} failed.", move.CharacterId);
        }
        finally
        {
            if (move.Home is null && !arrived)
            {
                battlefield.WarArrivalFailed(move.MatchId, move.CharacterId, move.ConnectionId);
            }
        }
    }

    // Only from the lasting worlds: a tower run or another instance keeps its player.
    private bool CanGoToWar(ulong connectionId)
    {
        AuthoritativeWorld source = this.ResolveForConnection(connectionId);
        return !_shutdownDoors.IsClosed && !ReferenceEquals(source, _warWorld) && IsLasting(source) && source.IsFreeForWar(connectionId);
    }

    private static bool IsLasting(AuthoritativeWorld world) =>
        string.Equals(world.GeneratorKind, WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(world.GeneratorKind, "procedural", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(world.GeneratorKind, WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase);
}
