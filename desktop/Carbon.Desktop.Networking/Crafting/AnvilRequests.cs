// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Crafting;

/// <summary>The three requests of the anvil: upgrading (ADR-020), enchanting (ADR-052) and socketing (ADR-093).</summary>
/// <param name="outbox">Where requests are sent from.</param>
/// <param name="results">Takes the answers.</param>
/// <param name="notices">What is told about a socketing refused.</param>
/// <param name="numbers">The numbers of item requests.</param>
/// <param name="began">Starts the player's own act where they stand.</param>
internal sealed class AnvilRequests(
    PacketOutbox outbox, ForgeResults results, ForgeNotices notices, ItemRequestNumbers numbers, Action<PlayerAct> began)
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly ForgeResults _results = results ?? throw new ArgumentNullException(nameof(results));
    private readonly ForgeNotices _notices = notices ?? throw new ArgumentNullException(nameof(notices));
    private readonly ItemRequestNumbers _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly Action<PlayerAct> _began = began ?? throw new ArgumentNullException(nameof(began));

    /// <summary>Sends an upgrade request; the reply is recorded when it arrives.</summary>
    public void SendUpgrade(ushort slotIndex, ushort protectionItemId, byte attempts)
    {
        ushort seq = _numbers.Next();
        _began(PlayerAct.Hammer);
        _ = this.AskAsync<UpgradeInventoryItem>(
            async (tcp, request, options) =>
            {
                request.SlotIndex = slotIndex;
                request.ProtectionItemId = protectionItemId;
                request.Attempts = attempts;
                request.SequenceId = seq;
                using UpgradeInventoryItemReply reply = await tcp.RequestAsync<UpgradeInventoryItemReply>(
                    request, options, predicate: null, CancellationToken.None).ConfigureAwait(false);
                _results.ApplyForgeReply(reply.Status, Series(reply, protectionItemId));
            },
            status => _results.ApplyForgeReply(status, ForgeSeriesView.None));
    }

    /// <summary>Sends an enchant request; the reply is recorded when it arrives.</summary>
    public void SendEnchant(ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex)
    {
        ushort seq = _numbers.Next();
        _began(PlayerAct.Reach);
        _ = this.AskAsync<EnchantItemRequest>(
            async (tcp, request, options) =>
            {
                request.SlotIndex = slotIndex;
                request.ExpectedItemId = expectedItemId;
                request.Action = action;
                request.ScrollItemId = scrollItemId;
                request.LineIndex = lineIndex;
                request.SequenceId = seq;
                using EnchantItemReply reply = await tcp.RequestAsync<EnchantItemReply>(
                    request, options, predicate: null, CancellationToken.None).ConfigureAwait(false);
                _results.ApplyEnchantReply(Outcome(reply), reply.Status);
            },
            status => _results.ApplyEnchantReply(
                new EnchantOutcomeView(EnchantError.InvalidRequest, action, slotIndex, lineIndex, 0, 0), status));
    }

    /// <summary>Sends one socket action; a refusal is told, the slots arrive on their own.</summary>
    public void SendSocket(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        ushort seq = _numbers.Next();
        _began(PlayerAct.Reach);
        _ = this.AskAsync<SocketItemRequest>(
            async (tcp, request, options) =>
            {
                request.Action = action;
                request.SlotIndex = slotIndex;
                request.SocketIndex = socketIndex;
                request.GemSlotIndex = gemSlotIndex;
                request.SequenceId = seq;
                using MutationResult reply = await tcp.RequestAsync<MutationResult>(
                    request, options, MutationReplies.SocketItem, CancellationToken.None).ConfigureAwait(false);
                if (reply.Status != OpStatus.Ok)
                {
                    _notices.OnSocketRefused(reply.Status);
                }
            },
            _notices.OnSocketRefused);
    }

    private static ForgeSeriesView Series(UpgradeInventoryItemReply reply, ushort protectionItemId) => new(
        reply.ItemId,
        reply.Attempts,
        reply.PreviousLevel,
        reply.NewLevel,
        reply.Stop,
        reply.Outcome,
        reply.ProtectionConsumed,
        protectionItemId,
        reply.GoldSpent,
        reply.ScrollsSpent,
        reply.MaterialIds ?? [],
        reply.MaterialCounts ?? []);

    private static EnchantOutcomeView Outcome(EnchantItemReply reply) => new(
        reply.Status == OpStatus.Ok ? EnchantError.None : reply.Error == EnchantError.None ? EnchantError.InvalidRequest : reply.Error,
        reply.Action,
        reply.SlotIndex,
        reply.LineIndex,
        reply.EnchantId,
        reply.Rank);

    // One sending for all three: a rejection is answered with its status, and a transport fault with nothing.
    private async Task AskAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TRequest>(
        Func<TcpSession, TRequest, RequestOptions, Task> exchange, Action<OpStatus> rejected)
        where TRequest : PacketBase<TRequest>, IPacketStaticOpcode, new()
    {
        TcpSession? tcp = _outbox.Current;
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<TRequest> lease = PacketFactory<TRequest>.Acquire();
            await exchange(tcp, lease.Value, reqOpts).ConfigureAwait(false);
        }
        catch (RequestRejectedException ex)
        {
            rejected(RequestRejections.StatusOf(ex, OpStatus.Invalid));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }
}
