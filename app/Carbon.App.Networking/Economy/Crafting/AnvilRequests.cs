// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.App.Networking.Player.Inventory;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Economy.Enchanting;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.Economy.Crafting;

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

    /// <summary>Sends a series at drilling; the reply is recorded when it arrives.</summary>
    public void SendDrill(ushort slotIndex, byte attempts)
    {
        ushort seq = _numbers.Next();
        _began(PlayerAct.Hammer);
        _ = this.AskAsync<DrillSocket>(
            async (tcp, request, options) =>
            {
                request.SlotIndex = slotIndex;
                request.Attempts = attempts;
                request.SequenceId = seq;
                using DrillSocketReply reply = await tcp.RequestAsync<DrillSocketReply>(
                    request, options, predicate: null, CancellationToken.None).ConfigureAwait(false);
                _results.ApplyDrillReply(reply.Status, new DrillSeriesView(reply.ItemId, reply.Socket, reply.Attempts, reply.Stop, reply.GoldSpent));
            },
            status => _results.ApplyDrillReply(status, DrillSeriesView.None));
    }

    /// <summary>Sends an enchanting; the reply is recorded when it arrives.</summary>
    public void SendEnchant(ushort slotIndex, ushort expectedItemId, ushort scrollItemId)
    {
        ushort seq = this.Start();
        _ = this.EnchantAsync<EnchantItem>(EnchantAction.Enchant, slotIndex, 0, p =>
            (p.SlotIndex, p.ExpectedItemId, p.ScrollItemId, p.SequenceId) = (slotIndex, expectedItemId, scrollItemId, seq));
    }

    /// <summary>Sends a cleanse; the reply is recorded when it arrives.</summary>
    public void SendCleanse(ushort slotIndex, ushort expectedItemId, ushort scrollItemId, byte lineIndex)
    {
        ushort seq = this.Start();
        _ = this.EnchantAsync<CleanseEnchant>(EnchantAction.Cleanse, slotIndex, lineIndex, p =>
            (p.SlotIndex, p.ExpectedItemId, p.ScrollItemId, p.LineIndex, p.SequenceId) =
            (slotIndex, expectedItemId, scrollItemId, lineIndex, seq));
    }

    /// <summary>Sends a reroll; the reply is recorded when it arrives.</summary>
    public void SendReroll(ushort slotIndex, ushort expectedItemId, ushort scrollItemId, byte lineIndex)
    {
        ushort seq = this.Start();
        _ = this.EnchantAsync<RerollEnchant>(EnchantAction.Reroll, slotIndex, lineIndex, p =>
            (p.SlotIndex, p.ExpectedItemId, p.ScrollItemId, p.LineIndex, p.SequenceId) =
            (slotIndex, expectedItemId, scrollItemId, lineIndex, seq));
    }

    /// <summary>Sends the setting of a gem.</summary>
    public void SendSetGem(ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        ushort seq = this.Start();
        _ = this.SocketAsync<SetGem>(MutationReplies.SetGem, p => (p.SlotIndex, p.SocketIndex, p.GemSlotIndex, p.SequenceId) = (slotIndex, socketIndex, gemSlotIndex, seq));
    }

    /// <summary>Sends the removal of a gem.</summary>
    public void SendRemoveGem(ushort slotIndex, byte socketIndex)
    {
        ushort seq = this.Start();
        _ = this.SocketAsync<RemoveGem>(MutationReplies.RemoveGem, p => (p.SlotIndex, p.SocketIndex, p.SequenceId) = (slotIndex, socketIndex, seq));
    }

    /// <summary>Sends the cutting of a rough gem.</summary>
    public void SendCutGem(ushort slotIndex)
    {
        ushort seq = this.Start();
        _ = this.SocketAsync<CutGem>(MutationReplies.CutGem, p => (p.SlotIndex, p.SequenceId) = (slotIndex, seq));
    }

    /// <summary>Sends the combining of gems.</summary>
    public void SendCombineGems(ushort slotIndex)
    {
        ushort seq = this.Start();
        _ = this.SocketAsync<CombineGems>(MutationReplies.CombineGems, p => (p.SlotIndex, p.SequenceId) = (slotIndex, seq));
    }

    /// <summary>Sends the combining of every gem of one kind.</summary>
    public void SendCombineAllGems(GemKind kind)
    {
        ushort seq = this.Start();
        _ = this.SocketAsync<CombineAllGems>(MutationReplies.CombineAllGems, p => (p.Kind, p.SequenceId) = ((byte)kind, seq));
    }

    // The player reaches to the anvil, and the request gets its number.
    private ushort Start()
    {
        _began(PlayerAct.Reach);
        return _numbers.Next();
    }

    private Task EnchantAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TRequest>(
        EnchantAction action, ushort slotIndex, byte lineIndex, Action<TRequest> fill)
        where TRequest : PacketBase<TRequest>, IPacketStaticOpcode, new()
    {
        return this.AskAsync<TRequest>(
            async (tcp, request, options) =>
            {
                fill(request);
                using EnchantItemReply reply = await tcp.RequestAsync<EnchantItemReply>(
                    request, options, predicate: null, CancellationToken.None).ConfigureAwait(false);
                _results.ApplyEnchantReply(Outcome(reply, action), reply.Status);
            },
            status => _results.ApplyEnchantReply(
                new EnchantOutcomeView(EnchantError.InvalidRequest, action, slotIndex, lineIndex, 0, 0), status));
    }

    private Task SocketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TRequest>(
        Func<MutationResult, bool> answers, Action<TRequest> fill)
        where TRequest : PacketBase<TRequest>, IPacketStaticOpcode, new()
    {
        return this.AskAsync<TRequest>(
            async (tcp, request, options) =>
            {
                fill(request);
                using MutationResult reply = await tcp.RequestAsync<MutationResult>(request, options, answers, CancellationToken.None).ConfigureAwait(false);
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
        reply.Materials ?? []);

    private static EnchantOutcomeView Outcome(EnchantItemReply reply, EnchantAction action) => new(
        reply.Status == OpStatus.Ok ? EnchantError.None : reply.Error == EnchantError.None ? EnchantError.InvalidRequest : reply.Error,
        action,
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
