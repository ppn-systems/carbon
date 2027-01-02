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
using Carbon.Contracts.Maps.Building;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>Moves players between worlds, taking each out of one and into the other in one step (ADR-050).</summary>
internal sealed class WorldTransfers : IWorldJourneys
{
    private readonly WorldSessions _sessions;
    private readonly IReadOnlyDictionary<string, AuthoritativeWorld> _worlds;
    private readonly WorldPassages _passages;
    private readonly Persistence.Characters.CharacterWriteLedger _characterWrites;
    private readonly ILogger? _logger;

    public WorldTransfers(
        WorldSessions sessions,
        IReadOnlyDictionary<string, AuthoritativeWorld> worlds,
        WorldPassages passages,
        Persistence.Characters.CharacterWriteLedger characterWrites,
        ILogger? logger)
    {
        _sessions = sessions;
        _worlds = worlds;
        _passages = passages;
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

        Carbon.Maps.Caverns.CaveEntranceSite caveSite = default;
        StructureKind way = default;
        if (journey.PortalTile is { } portal)
        {
            OpStatus refusal = this.CheckPassage(connectionId, source, target, portal, out caveSite, out way);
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
            // Asked again under the gate: whoever stepped away while it was waited for stays where they are.
            if (journey.PortalTile is { } held)
            {
                OpStatus refusal = this.CheckPassage(connectionId, source, target, held, out caveSite, out way);
                if (refusal != OpStatus.Ok)
                {
                    return WorldTransferOutcome.Failed(refusal);
                }
            }

            if (!source.TrySnapshotAndLeaveForTransfer(connectionId, out CharacterRecord? snapshot, out float leaveX, out float leaveY, purpose == WorldTransferPurpose.Operator, refuseDead)
                || snapshot is null)
            {
                return WorldTransferOutcome.Failed(refuseDead && source.IsPlayerDead(connectionId) ? OpStatus.Forbidden : OpStatus.NotFound);
            }

            // ADR-227 D4: whoever comes up into a mine has that mine's mouth as their place on the surface.
            string? surface = way == StructureKind.DeepAscent && _passages.TryFindSurface(target.WorldId, out string above) ? above : null;
            nextRecord = TransferRecords.Next(
                source, target, snapshot, new Vector2(leaveX, leaveY), in journey, new CaveWay(caveSite, way, surface));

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
            if (way == StructureKind.DeepShaft)
            {
                target.CountDescent(connectionId);
            }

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

    // A packet names a tile and a target, both chosen by the client: the source world must list a way to that target, and the
    // tile must hold what the way is used by, within reach.
    private OpStatus CheckPassage(
        ulong connectionId,
        AuthoritativeWorld source,
        AuthoritativeWorld target,
        (int X, int Y) tile,
        out Carbon.Maps.Caverns.CaveEntranceSite caveSite,
        out StructureKind way)
    {
        caveSite = default;
        way = default;
        if (!_passages.TryFind(source.WorldId, target.WorldId, out WorldPassage passage))
        {
            return OpStatus.Invalid;
        }

        if (passage.Structure == StructureKind.AirshipBalloon)
        {
            return source.Features.StationAccess.TryValidateStructureAccess(connectionId, tile.X, tile.Y, passage.Structure, out _)
                ? OpStatus.Ok
                : OpStatus.OutOfRange;
        }

        way = passage.Structure;
        bool deep = way is StructureKind.DeepShaft or StructureKind.DeepAscent;
        return !source.IsNearPortalTile(connectionId, tile.X, tile.Y) ? OpStatus.OutOfRange
            : (deep ? source.TryResolveDeepWayAt(tile.X, tile.Y, out caveSite) : source.TryResolveCavePortalAt(tile.X, tile.Y, out caveSite))
                ? OpStatus.Ok
                : OpStatus.NotFound;
    }

    /// <inheritdoc/>
    public OpStatus CheckBalloon(ulong connectionId, string targetWorldId, int tileX, int tileY) =>
        !_worlds.TryGetValue(targetWorldId.Trim(), out AuthoritativeWorld? target) ? OpStatus.NotFound
        : this.CheckPassage(connectionId, _sessions.WorldOf(connectionId), target, (tileX, tileY), out _, out _);

    private readonly struct CharacterWrite(Persistence.Characters.CharacterWriteLedger writes, Guid characterId) : IDisposable
    {
        public void Dispose() => writes.End(characterId);
    }
}
