// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.Contracts.Adventures.Quests.C2S;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Contracts.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.Player.Activities;

/// <summary>The quest chain (ADR-107): the server's last status and the requests that change it.</summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="catalog">The synced quest chain.</param>
/// <param name="npcs">The synced NPCs, for the goal of a talk quest.</param>
/// <param name="feedback">Where a refusal is told.</param>
/// <param name="world">The world the player is in.</param>
/// <param name="avatar">The player.</param>
internal sealed class QuestSession(
    PacketOutbox outbox, SyncedQuestCatalog catalog, SyncedNpcCatalog npcs, SessionFeedback feedback, ReplicatedWorld world, LocalAvatar avatar) : SessionFeature, IQuestSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly SyncedQuestCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly SyncedNpcCatalog _npcs = npcs ?? throw new ArgumentNullException(nameof(npcs));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly QuestGuide _guide = new();
    private Snapshot _quest = new(default);

    /// <summary>Gets the server's last status.</summary>
    public QuestView View => Volatile.Read(ref _quest).View;

    /// <summary>Gets the quest chain.</summary>
    public QuestCatalog Catalog => _catalog.Current;

    /// <summary>Gets whether talking to <paramref name="archetypeId"/> is the current goal.</summary>
    public bool IsGoalNpc(ushort archetypeId) =>
        this.TryGetTalkGoal(out NpcArchetypeSpec npc) && npc.ArchetypeId == archetypeId;

    /// <inheritdoc/>
    public bool TryGetMarker(out QuestMarker marker)
    {
        if (_world.ChunkWorld is not { } world)
        {
            marker = default;
            return false;
        }

        return this.TryGetMarker(world.Generator, _avatar.Position / MathF.Max(1f, world.TileSize), out marker);
    }

    /// <summary>Gets where the accepted quest's unfinished goal is in the world of <paramref name="generator"/>.</summary>
    /// <param name="generator">The terrain generator of the world the player is in.</param>
    /// <param name="playerTile">The player, in tiles.</param>
    /// <param name="marker">The mark.</param>
    public bool TryGetMarker(IWorldGenerator generator, Vector2 playerTile, out QuestMarker marker)
    {
        marker = default;
        QuestView view = this.View;
        QuestCatalog quests = this.Catalog;
        if (!view.Accepted || QuestChainRules.IsOver(quests, view.Completed) || QuestGoalRules.IsReached(quests[view.Completed], view.Progress))
        {
            _guide.Reset();
            return false;
        }

        if (quests[view.Completed].Kind != QuestGoalKind.Talk)
        {
            return _guide.TryGet(generator, quests[view.Completed], playerTile, out marker);
        }

        if (generator is not SkyhavenGenerator || !this.TryGetTalkGoal(out NpcArchetypeSpec npc))
        {
            return false;
        }

        for (int i = 0; i < HandCraftedMapCatalog.Skyhaven.Npcs.Count; i++)
        {
            HandCraftedNpcPlacement placement = HandCraftedMapCatalog.Skyhaven.Npcs[i];
            if (placement.ArchetypeId == npc.ArchetypeId)
            {
                marker = new QuestMarker(placement.TileX, placement.TileY, QuestMarkerKind.Npc);
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public bool TryAccept() => this.Ask<AcceptQuest>(static _ => { }, MutationReplies.AcceptQuest);

    /// <inheritdoc/>
    public bool TryTurnIn(ulong npcNetworkId, byte answer) => this.Ask<TurnInQuest>(
        p =>
        {
            p.NpcNetworkId = npcNetworkId;
            p.Answer = answer;
        },
        MutationReplies.TurnInQuest,
        refused: "quest.error_refused");

    /// <inheritdoc/>
    public bool TryTrack(bool tracked) => this.Ask<TrackQuest>(p => p.Tracked = tracked, MutationReplies.TrackQuest);

    /// <inheritdoc/>
    public bool TrySkip() => this.Ask<SkipQuest>(static _ => { }, MutationReplies.SkipQuest);

    private bool Ask<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        Action<TPacket> fill, Func<MutationResult, bool> reply, string? refused = null)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (_outbox.Ready is not TcpSession { IsConnected: true } tcp)
        {
            return false;
        }

        _ = this.SendAsync<TPacket>(tcp, fill, reply, refused);
        return true;
    }

    /// <summary>Follows the server's status.</summary>
    public void OnStatus(QuestChangedEvent pkt) =>
        Volatile.Write(ref _quest, new Snapshot(new QuestView(
            true, pkt.Completed, pkt.Accepted, pkt.Progress, pkt.Tracked,
            new QuestAnswers(pkt.FirstEmber, pkt.Confession, pkt.Embers, pkt.RootFire))));

    /// <summary>Forgets the status: the character is gone.</summary>
    public void Reset()
    {
        _guide.Reset();
        Volatile.Write(ref _quest, new Snapshot(default));
    }

    private bool TryGetTalkGoal(out NpcArchetypeSpec npc)
    {
        npc = default;
        QuestView view = this.View;
        QuestCatalog quests = this.Catalog;
        return view.Accepted && !QuestChainRules.IsOver(quests, view.Completed) &&
            quests[view.Completed] is { Kind: QuestGoalKind.Talk } quest &&
            _npcs.Current.TryGetByCode(quest.Target, out npc);
    }

    private async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        TcpSession tcp, Action<TPacket> fill, Func<MutationResult, bool> reply, string? refused)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            fill(lease.Value);
            RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using MutationResult answer = await tcp.RequestAsync<MutationResult>(lease.Value, options, reply, CancellationToken.None).ConfigureAwait(false);
            this.Say(RefusalKey(answer.Status, refused));
        }
        catch (RequestRejectedException ex)
        {
            this.Say(RefusalKey(RequestRejections.StatusOf(ex, OpStatus.Invalid), refused));
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException)
        {
            // A lost reply or a closed link says nothing about the request; the status push does.
        }
    }

    private void Say(string? key)
    {
        if (key is not null)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get(key)));
        }
    }

    /// <summary>
    /// The key of what a refusal says, or <see langword="null"/> when there is nothing to say.
    /// </summary>
    /// <param name="status">The server's answer.</param>
    /// <param name="refused">What to say of a request that was found wrong, where the player has to be told.</param>
    internal static string? RefusalKey(OpStatus status, string? refused) => status switch
    {
        OpStatus.InventoryFull => "quest.error_full",
        OpStatus.OutOfRange => "quest.talk_hint",
        OpStatus.Forbidden => "quest.error_forbidden",
        OpStatus.Invalid or OpStatus.Conflict or OpStatus.NotFound => refused,
        OpStatus.RateLimited => RequestRejections.TooFastKey,
        OpStatus.Ok or OpStatus.EnhancementFailed or _ => null,
    };

    private sealed record Snapshot(QuestView View);

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<QuestChangedEvent>(this.OnStatus));
}
