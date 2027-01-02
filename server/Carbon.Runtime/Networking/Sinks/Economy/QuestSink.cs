// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Economy;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Progression.Quests;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Runtime.Networking.Sinks.Economy;

/// <summary>A player's own place in the quest chain (ADR-107).</summary>
internal sealed class QuestSink : IQuestSink
{
    private readonly StreamSender _sender;

    public QuestSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendQuestChangedEvent(ulong connectionId, CharacterQuest quest)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchQuestChangedEventAsync(conn, quest, _sender);
        }
    }

    private static async Task DispatchQuestChangedEventAsync(IConnection connection, CharacterQuest quest, StreamSender sender)
    {
        try
        {
            using PacketScope<QuestChangedEvent> lease = PacketFactory<QuestChangedEvent>.Acquire();
            QuestChangedEvent pkt = lease.Value;
            pkt.Completed = (ushort)Math.Clamp(quest.Completed, 0, ushort.MaxValue);
            pkt.Accepted = quest.Accepted;
            pkt.Progress = (uint)Math.Clamp(quest.Progress, 0L, uint.MaxValue);
            pkt.Tracked = !quest.Hidden;
            pkt.FirstEmber = quest.Answers.FirstEmber;
            pkt.Confession = quest.Answers.Confession;
            pkt.Embers = quest.Answers.Embers;
            pkt.RootFire = quest.Answers.RootFire;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(QuestChangedEvent), ex);
        }
    }
}
