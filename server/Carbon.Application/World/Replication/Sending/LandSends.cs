// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>How the news of buildings and land is sent: tiles, plots, the sky.</summary>
internal static class LandSends
{
    public static void LightningWarning(in OutboundLightningWarning m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Lightning.SendLightningWarningEvent(m.ConnectionId, m.X, m.Y, m.StrikeTick);

    public static void PropChange(in OutboundPropChange m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Mutations.SendPropChanged(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount),
            m.TileX,
            m.TileY,
            m.Durability,
            m.IsDestroyed,
            (byte)m.GrowthStage);

    public static void StructureChange(in OutboundStructureChange m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Mutations.SendStructureChanged(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount),
            m.TileX,
            m.TileY,
            m.StructureType,
            m.DoorState,
            m.IsDamaged,
            m.NoRoof);

    public static void BuildRefusal(in (ulong ConnectionId, OpStatus Status) m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Mutations.SendBuildRefusal(m.ConnectionId, m.Status);

    public static void FarmPlot(in OutboundFarmPlot m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Mutations.SendFarmPlot(batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), m.Plot);

    public static void Environment(in (ulong ConnectionId, WorldEnvironmentSnapshot Snapshot) m, OutboundBatch _, WorldSinks sinks)
    {
        WorldEnvironmentSnapshot snapshot = m.Snapshot;
        sinks.Environment.SendWorldEnvironment(m.ConnectionId, in snapshot);
    }

    public static void ConstructionChange(in OutboundConstructionChange m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Mutations.SendConstructionChanged(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount),
            m.TileX,
            m.TileY,
            m.StructureType,
            m.Rotation,
            m.Stage,
            m.Size,
            m.Progress,
            m.IsDeconstruction);
}
