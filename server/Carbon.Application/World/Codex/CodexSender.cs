// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Creatures;

namespace Carbon.Application.World.Codex;

/// <summary>What a player is sent about their codex (ADR-079): the whole of it, and each step of progress.</summary>
internal sealed class CodexSender(Lock gate, ICodexOutboundSink sink, OutboundTickBuffer outbound, CodexCatalogMetadata metadata) : ICodexResend
{
    /// <summary>Sends the codex of a player a new connection took over (ADR-124 D6); a load under way sends it itself.</summary>
    public void Resend(PlayerState player)
    {
        ulong connectionId;
        WorldCodexOutcome snapshot;
        lock (gate)
        {
            if (!player.Codex.IsHydrated)
            {
                return;
            }

            connectionId = player.Session.ConnectionId;
            snapshot = this.BuildSnapshotLocked(player);
        }

        this.Send(connectionId, in snapshot);
    }

    /// <summary>Sends a snapshot built by <see cref="BuildSnapshotLocked"/>, outside the world lock.</summary>
    public void Send(ulong connectionId, in WorldCodexOutcome snapshot) => sink.SendCodexStatus(connectionId, in snapshot);

    /// <summary>Stages a full Codex status refresh for dispatch after the world lock is released (Creative Mode toggle).</summary>
    public void QueueStatusSyncLocked(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);
        outbound.Pending.CodexStatuses.Add((player.Session.ConnectionId, this.BuildSnapshotLocked(player)));
    }

    /// <summary>Stages one step of progress for <paramref name="player"/>.</summary>
    public void QueueProgressLocked(PlayerState player, CodexProgressKind kind, ushort id, uint count, ushort[] unlockedDrops) =>
        outbound.Pending.CodexProgresses.Add(new OutboundCodexProgress(player.Session.ConnectionId, kind, id, count, unlockedDrops));

    /// <summary>Builds the whole codex of <paramref name="player"/> as sent; drops only of the monsters known well enough.</summary>
    public WorldCodexOutcome BuildSnapshotLocked(PlayerState player)
    {
        PlayerCodexState codex = player.Codex;
        bool isCreative = player.IsCreative;
        ReadOnlySpan<uint> killsSpan = codex.KillsByArchetypeSpan;

        int killEntries = 0;
        int dropEntries = 0;
        for (int i = 0; i < killsSpan.Length; i++)
        {
            uint kills = killsSpan[i];
            if (kills > 0U)
            {
                killEntries++;
            }

            if (this.ShownDrops((ushort)i, kills, isCreative) is { } drops)
            {
                dropEntries += drops.Length;
            }
        }

        CodexKillWire[] killRows = killEntries == 0 ? [] : new CodexKillWire[killEntries];
        CodexDropWire[] dropRows = dropEntries == 0 ? [] : new CodexDropWire[dropEntries];

        int kIdx = 0;
        int dIdx = 0;
        for (int i = 0; i < killsSpan.Length; i++)
        {
            uint kills = killsSpan[i];
            if (kills > 0U)
            {
                killRows[kIdx++] = new CodexKillWire { ArchetypeId = (ushort)i, Kills = kills };
            }

            if (this.ShownDrops((ushort)i, kills, isCreative) is { } drops)
            {
                for (int d = 0; d < drops.Length; d++)
                {
                    dropRows[dIdx++] = new CodexDropWire { ArchetypeId = (ushort)i, ItemId = drops[d] };
                }
            }
        }

        CodexFishWire[] fishRows = codex.FishRecords.Count == 0 ? [] : new CodexFishWire[codex.FishRecords.Count];
        int fIdx = 0;
        foreach ((ushort itemId, uint grams) in codex.FishRecords)
        {
            fishRows[fIdx++] = new CodexFishWire { ItemId = itemId, Grams = grams };
        }

        return new WorldCodexOutcome(codex.DiscoveredBiomeMask, killRows, codex.CopyDiscoveredItems(), dropRows, fishRows);
    }

    private ushort[]? ShownDrops(ushort archetypeId, uint kills, bool isCreative) =>
        isCreative || BestiaryTiers.KnowsDrops(kills, metadata.IsBoss(archetypeId)) ? metadata.GetPossibleDrops(archetypeId) : null;
}
