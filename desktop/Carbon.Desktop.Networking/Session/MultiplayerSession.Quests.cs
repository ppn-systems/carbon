// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>The quest chain (ADR-107): the server's last status and the requests that change it.</summary>
public sealed partial class MultiplayerSession
{
    private readonly SyncedQuestCatalog _questCatalog = new();
    private QuestSnapshot _quest = new(default);

    /// <inheritdoc/>
    public QuestView Quest => Volatile.Read(ref _quest).View;

    /// <inheritdoc/>
    public QuestCatalog Quests => _questCatalog.Current;

    /// <inheritdoc/>
    public bool IsQuestGoalNpc(ushort archetypeId) =>
        this.TryGetTalkGoal(out NpcArchetypeSpec npc) && npc.ArchetypeId == archetypeId;

    /// <inheritdoc/>
    public bool TryGetQuestMarker(out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (!string.Equals(this.GeneratorKind, "skyhaven", StringComparison.Ordinal) || !this.TryGetTalkGoal(out NpcArchetypeSpec npc))
        {
            return false;
        }

        for (int i = 0; i < HandCraftedMapCatalog.Skyhaven.Npcs.Count; i++)
        {
            HandCraftedNpcPlacement placement = HandCraftedMapCatalog.Skyhaven.Npcs[i];
            if (placement.ArchetypeId == npc.ArchetypeId)
            {
                tileX = placement.TileX;
                tileY = placement.TileY;
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public bool TrySendQuestCommand(QuestAction action, ulong npcNetworkId, bool tracked)
    {
        if (!this.IsReady || _connection.Tcp is not TcpSession { IsConnected: true } tcp)
        {
            return false;
        }

        _ = this.SendQuestCommandAsync(tcp, action, npcNetworkId, tracked);
        return true;
    }

    private bool TryGetTalkGoal(out NpcArchetypeSpec npc)
    {
        npc = default;
        QuestView view = this.Quest;
        QuestCatalog quests = this.Quests;
        return view.Accepted && view.Completed < quests.Count &&
            quests[view.Completed] is { Kind: QuestGoalKind.Talk } quest &&
            _npcs.Current.TryGetByCode(quest.Target, out npc);
    }

    private void OnQuestStatus(QuestStatus pkt) =>
        Volatile.Write(ref _quest, new QuestSnapshot(new QuestView(true, pkt.Completed, pkt.Accepted, pkt.Progress, pkt.Tracked)));

    private void ResetQuest() => Volatile.Write(ref _quest, new QuestSnapshot(default));

    private async Task SendQuestCommandAsync(TcpSession tcp, QuestAction action, ulong npcNetworkId, bool tracked)
    {
        try
        {
            using PacketScope<QuestCommand> lease = PacketFactory<QuestCommand>.Acquire();
            lease.Value.Action = action;
            lease.Value.NpcNetworkId = npcNetworkId;
            lease.Value.Tracked = tracked;
            RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using MutationResult answer = await tcp.RequestAsync<MutationResult>(lease.Value, options, MutationReplies.QuestCommand, CancellationToken.None).ConfigureAwait(false);
            string? key = answer.Status switch
            {
                OpStatus.InventoryFull => "quest.error_full",
                OpStatus.OutOfRange => "quest.talk_hint",
                OpStatus.Forbidden => "quest.error_forbidden",
                OpStatus.Ok or OpStatus.NotFound or OpStatus.Invalid or OpStatus.Conflict or OpStatus.RateLimited or
                OpStatus.EnhancementFailed or _ => null,
            };
            if (key is not null)
            {
                lock (_world.Gate)
                {
                    _hudNotifications.Add(HudNotice.Warning(GameText.Get(key)));
                }
            }
        }
        catch (Exception ex) when (ex is RequestRejectedException or TimeoutException or InvalidOperationException)
        {
            // Nothing changed, or the status push will say what did.
        }
    }

    private sealed record QuestSnapshot(QuestView View);
}
