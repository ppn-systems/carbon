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
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The quest chain (ADR-107): the server's last status and the requests that change it.</summary>
/// <param name="tcp">The reliable session once in a world, else <see langword="null"/>.</param>
/// <param name="catalog">The synced quest chain.</param>
/// <param name="npcs">The synced NPCs, for the goal of a talk quest.</param>
/// <param name="feedback">Where a refusal is told.</param>
internal sealed class QuestSession(Func<TcpSession?> tcp, SyncedQuestCatalog catalog, SyncedNpcCatalog npcs, SessionFeedback feedback)
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly SyncedQuestCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly SyncedNpcCatalog _npcs = npcs ?? throw new ArgumentNullException(nameof(npcs));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    private Snapshot _quest = new(default);

    /// <summary>Gets the server's last status.</summary>
    public QuestView View => Volatile.Read(ref _quest).View;

    /// <summary>Gets the quest chain.</summary>
    public QuestCatalog Catalog => _catalog.Current;

    /// <summary>Gets whether talking to <paramref name="archetypeId"/> is the current goal.</summary>
    public bool IsGoalNpc(ushort archetypeId) =>
        this.TryGetTalkGoal(out NpcArchetypeSpec npc) && npc.ArchetypeId == archetypeId;

    /// <summary>Gets the tile of the NPC to talk to, on the map of <paramref name="generatorKind"/>.</summary>
    public bool TryGetMarker(string generatorKind, out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (!string.Equals(generatorKind, "skyhaven", StringComparison.Ordinal) || !this.TryGetTalkGoal(out NpcArchetypeSpec npc))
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

    /// <summary>Sends a quest command; the status push shows what happened.</summary>
    public bool TrySend(QuestAction action, ulong npcNetworkId, bool tracked)
    {
        if (_tcp() is not TcpSession { IsConnected: true } tcp)
        {
            return false;
        }

        _ = this.SendAsync(tcp, action, npcNetworkId, tracked);
        return true;
    }

    /// <summary>Follows the server's status.</summary>
    public void OnStatus(QuestStatus pkt) =>
        Volatile.Write(ref _quest, new Snapshot(new QuestView(true, pkt.Completed, pkt.Accepted, pkt.Progress, pkt.Tracked)));

    /// <summary>Forgets the status: the character is gone.</summary>
    public void Reset() => Volatile.Write(ref _quest, new Snapshot(default));

    private bool TryGetTalkGoal(out NpcArchetypeSpec npc)
    {
        npc = default;
        QuestView view = this.View;
        QuestCatalog quests = this.Catalog;
        return view.Accepted && view.Completed < quests.Count &&
            quests[view.Completed] is { Kind: QuestGoalKind.Talk } quest &&
            _npcs.Current.TryGetByCode(quest.Target, out npc);
    }

    private async Task SendAsync(TcpSession tcp, QuestAction action, ulong npcNetworkId, bool tracked)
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
                _feedback.Notify(HudNotice.Warning(GameText.Get(key)));
            }
        }
        catch (Exception ex) when (ex is RequestRejectedException or TimeoutException or InvalidOperationException)
        {
            // Nothing changed, or the status push will say what did.
        }
    }

    private sealed record Snapshot(QuestView View);
}
