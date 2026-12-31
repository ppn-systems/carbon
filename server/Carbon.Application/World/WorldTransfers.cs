// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Worlds;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>Moves players between worlds, taking each out of one and into the other in one step (ADR-050).</summary>
internal sealed class WorldTransfers : IWorldJourneys
{
    private readonly WorldSessions _sessions;
    private readonly IReadOnlyDictionary<string, AuthoritativeWorld> _worlds;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<WorldPortalLink>> _portals;
    private readonly Persistence.Characters.CharacterWriteLedger _characterWrites;
    private readonly ILogger? _logger;

    public WorldTransfers(
        WorldSessions sessions,
        IReadOnlyDictionary<string, AuthoritativeWorld> worlds,
        IReadOnlyDictionary<string, IReadOnlyList<WorldPortalLink>> portals,
        Persistence.Characters.CharacterWriteLedger characterWrites,
        ILogger? logger)
    {
        _sessions = sessions;
        _worlds = worlds;
        _portals = portals;
        _characterWrites = characterWrites;
        _logger = logger;
    }

    /// <inheritdoc/>
    public string WorldIdOf(ulong connectionId) => _sessions.WorldOf(connectionId).WorldId;

    /// <inheritdoc/>
    public async ValueTask<WorldTransferOutcome> TravelAsync(WorldJourney journey, CancellationToken ct = default)
    {
        ulong connectionId = journey.ConnectionId;
        WorldTransferPurpose purpose = journey.Purpose;
        string targetWorldId = journey.TargetWorldId;
        Vector2? destinationWorldPosition = journey.Destination;
        // Entering a world revives, so the dead take no journey of their own.
        bool refuseDead = purpose is WorldTransferPurpose.Portal or WorldTransferPurpose.Waystone or WorldTransferPurpose.Recall or WorldTransferPurpose.Balloon;
        // A cave or another exit is answered by a reply to the request; every other move is announced.
        bool notifyOutbound = purpose != WorldTransferPurpose.Portal;

        if (string.IsNullOrWhiteSpace(targetWorldId) || !_worlds.TryGetValue(targetWorldId.Trim(), out AuthoritativeWorld? target))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        AuthoritativeWorld source = _sessions.WorldOf(connectionId);
        // ADR-095: only the Tower Keeper leads into the tower, never a portal, a waystone or an admin move.
        if (target.IsTowerWorld && purpose != WorldTransferPurpose.Tower)
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid) with { Refusal = JourneyRefusal.Tower };
        }

        // ADR-106: likewise only the Rift Keeper's offer leads into a rift.
        if (target.IsRiftWorld && purpose != WorldTransferPurpose.Rift)
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid) with { Refusal = JourneyRefusal.Rift };
        }

        // ADR-097: only the guild war leads onto the battlefield and off it, never a portal, a recall or an admin move.
        if (purpose != WorldTransferPurpose.War && (source.IsWarWorld || target.IsWarWorld))
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid) with { Refusal = JourneyRefusal.War };
        }

        if (ReferenceEquals(source, target) && destinationWorldPosition is null)
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid);
        }

        bool isCaveTransition = source.WorldKind == WorldKind.Dungeon || target.WorldKind == WorldKind.Dungeon;
        Carbon.Maps.Caverns.CaveEntranceSite caveSite = default;
        if (journey.PortalTile is { } portal)
        {
            OpStatus refusal = this.CheckPortal(connectionId, source, target, portal, isCaveTransition, out caveSite);
            if (refusal != OpStatus.Ok)
            {
                return WorldTransferOutcome.Failed(refusal);
            }
        }

        CharacterRecord nextRecord;
        CharacterRecord saved;
        EnterWorldOutcome entered;
        CharacterWrite write;
        lock (_sessions.Gate)
        {
            if (!source.TrySnapshotAndLeaveForTransfer(connectionId, out CharacterRecord? snapshot, out float leaveX, out float leaveY, purpose == WorldTransferPurpose.Operator, refuseDead)
                || snapshot is null)
            {
                return WorldTransferOutcome.Failed(refuseDead && source.IsPlayerDead(connectionId) ? OpStatus.Forbidden : OpStatus.NotFound);
            }

            nextRecord = TransferRecords.Next(source, target, snapshot, new Vector2(leaveX, leaveY), in journey, in caveSite);

            // A war fighter's saved record stays the one from before the war (ADR-097 D5); they enter rested and clean.
            saved = nextRecord;
            if (target.IsWarWorld)
            {
                saved = snapshot;
                target.Features.Warfield.ExpectWarFighter(snapshot, journey.WarMatchId);
                nextRecord = nextRecord with { CurrentHealth = snapshot.MaxHealth, CurrentMana = snapshot.MaxMana, CurrentStamina = snapshot.MaxStamina, StatusEffects = string.Empty };
            }

            // Counted before the player can act in the target world, so a vault commit there waits for this save.
            _characterWrites.Begin(nextRecord.Id);
            write = new CharacterWrite(_characterWrites, nextRecord.Id);
            try
            {
                entered = target.TryEnterWorld(connectionId, nextRecord);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A world that throws takes the player no more than one that refuses: whatever it kept of them goes.
                _logger?.LogError(ex, "Entering world {WorldId} failed for character {CharacterId}.", target.WorldId, snapshot.Id);
                _ = target.EndSessionsOf(snapshot.Id);
                target.HandOn(snapshot.Id);
                entered = new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            }

            if (entered.Status != OpStatus.Ok)
            {
                // Roll back eviction from source so a failed target entry never leaves the player stranded.
                _ = source.Admission.Admit(connectionId, snapshot, look: null, unsaved: true);
                source.RefreshPlayerVisibility(connectionId);
                write.Dispose();
                return WorldTransferOutcome.Failed(entered.Status);
            }

            _sessions.MovedLocked(connectionId, target);
            if (journey.Wearies)
            {
                target.Features.TravelWeariness.Apply(connectionId);
            }

            _sessions.Announcer.Entered(connectionId, nextRecord.Id, nextRecord.Name, entered.PlayerNetworkId, entered.Power, entered.ClassId);
        }

        using CharacterWrite inFlight = write;
        _sessions.Announcer.Tell();
        try
        {
            await source.FlushTransferredPlayerAsync(saved, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The player has arrived, whatever the store says (ADR-138): the next flush writes them.
            target.MarkPlayerDirtyForTransfer(connectionId);
            _logger?.LogError(ex, "Saving character {CharacterId} after the move to world {WorldId} failed.", nextRecord.Id, target.WorldId);
        }

        WorldTransferOutcome transfer = new(
            OpStatus.Ok,
            entered.WorldId,
            entered.WorldKind,
            entered.GeneratorKind,
            entered.WorldSeed,
            entered.TileSize,
            entered.Frequency,
            entered.PositionX,
            entered.PositionY,
            entered.PlayerNetworkId,
            entered.ServerTick);
        if (notifyOutbound)
        {
            target.Features.Sinks.Environment.SendWorldZoneTransferredEvent(connectionId, in transfer);
            target.Features.Sinks.Environment.SendWorldEnvironment(connectionId, target.Features.AdminReads.GetEnvironmentSnapshot());
            target.RefreshPlayerVisibility(connectionId);
        }

        return transfer;
    }

    // A packet names a tile and a target, both chosen by the client: the source world must hold a real exit at that tile,
    // within reach, that leads to that target.
    private OpStatus CheckPortal(
        ulong connectionId,
        AuthoritativeWorld source,
        AuthoritativeWorld target,
        (int X, int Y) tile,
        bool isCaveTransition,
        out Carbon.Maps.Caverns.CaveEntranceSite caveSite)
    {
        caveSite = default;
        if (isCaveTransition)
        {
            // A cave leads between the overworld and the caverns under it, and nowhere else.
            if (source.WorldKind != WorldKind.Overworld && target.WorldKind != WorldKind.Overworld)
            {
                return OpStatus.Invalid;
            }

            return !source.IsNearPortalTile(connectionId, tile.X, tile.Y) ? OpStatus.OutOfRange
                : source.TryResolveCavePortalAt(tile.X, tile.Y, out caveSite) ? OpStatus.Ok
                : OpStatus.NotFound;
        }

        if (!this.HasPortalTo(source.WorldId, target.WorldId))
        {
            return OpStatus.Invalid;
        }

        return source.Features.StationAccess.TryValidateStructureAccess(connectionId, tile.X, tile.Y, StructureKind.AirshipBalloon, out _)
            ? OpStatus.Ok
            : OpStatus.OutOfRange;
    }

    /// <inheritdoc/>
    public OpStatus CheckBalloon(ulong connectionId, string targetWorldId, int tileX, int tileY) =>
        !_worlds.TryGetValue(targetWorldId.Trim(), out AuthoritativeWorld? target) ? OpStatus.NotFound
        : this.CheckPortal(connectionId, _sessions.WorldOf(connectionId), target, (tileX, tileY), isCaveTransition: false, out _);

    private bool HasPortalTo(string sourceWorldId, string targetWorldId)
    {
        if (_portals.TryGetValue(sourceWorldId, out IReadOnlyList<WorldPortalLink>? links))
        {
            for (int i = 0; i < links.Count; i++)
            {
                if (string.Equals(links[i].TargetWorldId, targetWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private readonly struct CharacterWrite(Persistence.Characters.CharacterWriteLedger writes, Guid characterId) : IDisposable
    {
        public void Dispose() => writes.End(characterId);
    }
}
