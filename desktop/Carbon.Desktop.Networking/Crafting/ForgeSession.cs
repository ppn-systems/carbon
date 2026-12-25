// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Crafting;

/// <summary>
/// Forge (ADR-020 enhancement) and Enchanting (ADR-052) requests and the last server result of each, for the panel
/// effects. Results are recorded under the world lock the session passes in, then handed to the session's callbacks
/// (still under that lock) for the HUD notification and the floating label.
/// </summary>
internal sealed class ForgeSession
{
    private const float FeedbackSeconds = 1.25f;

    private readonly Func<TcpSession?> _tcp;
    private readonly Lock _worldGate;
    private readonly Action<OpStatus, EnhancementOutcome, ushort, byte, bool> _onForgeLocked;
    private readonly Action<EnchantOutcomeView, OpStatus> _onEnchantLocked;
    private readonly Action<PlayerAct> _began;
    private uint _forgeResultSerial;
    private uint _enchantResultSerial;
    private EnchantOutcomeView _lastEnchantResult;

    /// <param name="tcp">Gets the current TCP session, or <see langword="null"/>.</param>
    /// <param name="worldGate">The session's world lock; results are recorded under it.</param>
    /// <param name="onForgeLocked">Runs under <paramref name="worldGate"/> for every forge reply (status, outcome, item, new level, protection consumed).</param>
    /// <param name="onEnchantLocked">Runs under <paramref name="worldGate"/> for every enchant reply, with its status.</param>
    /// <param name="began">Starts the player's own act where they stand.</param>
    public ForgeSession(
        Func<TcpSession?> tcp,
        Lock worldGate,
        Action<OpStatus, EnhancementOutcome, ushort, byte, bool> onForgeLocked,
        Action<EnchantOutcomeView, OpStatus> onEnchantLocked,
        Action<PlayerAct> began)
    {
        _began = began ?? throw new ArgumentNullException(nameof(began));
        _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
        _worldGate = worldGate ?? throw new ArgumentNullException(nameof(worldGate));
        _onForgeLocked = onForgeLocked ?? throw new ArgumentNullException(nameof(onForgeLocked));
        _onEnchantLocked = onEnchantLocked ?? throw new ArgumentNullException(nameof(onEnchantLocked));
    }

    /// <summary>Gets the seconds left on the forge frame pulse; read without the lock, like a HUD poll.</summary>
    public float FeedbackTimer { get; private set; }

    /// <summary>Gets a value indicating whether the last forge result was a success.</summary>
    public bool LastSucceeded { get; private set; }

    /// <summary>Gets the last forge outcome.</summary>
    public EnhancementOutcome LastOutcome { get; private set; }

    /// <summary>Gets the item level after the last forge.</summary>
    public byte LastNewLevel { get; private set; }

    /// <summary>Gets a counter that moves on every successful forge reply.</summary>
    public uint ForgeResultSerial => Volatile.Read(ref _forgeResultSerial);

    /// <summary>Gets a counter that moves on every enchant reply.</summary>
    public uint EnchantResultSerial => Volatile.Read(ref _enchantResultSerial);

    /// <summary>Gets the last enchant result; the caller holds the world lock.</summary>
    public EnchantOutcomeView LastEnchantResultLocked => _lastEnchantResult;

    /// <summary>Sends an upgrade request; the reply is recorded when it arrives.</summary>
    public void SendUpgrade(ushort slotIndex, ushort protectionItemId, ushort seq)
    {
        _began(PlayerAct.Hammer);
        _ = this.ExecuteUpgradeRequestAsync(slotIndex, protectionItemId, seq);
    }

    /// <summary>Sends an enchant request; the reply is recorded when it arrives.</summary>
    public void SendEnchant(ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex, ushort seq)
    {
        _began(PlayerAct.Reach);
        _ = this.ExecuteEnchantRequestAsync(slotIndex, expectedItemId, action, scrollItemId, lineIndex, seq);
    }

    /// <summary>Sends one socket action (ADR-093); <paramref name="onRefused"/> runs for a refusal, the slots arrive on their own.</summary>
    public void SendSocket(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex, ushort seq, Action<OpStatus> onRefused)
    {
        _began(PlayerAct.Reach);
        _ = this.ExecuteSocketRequestAsync(action, slotIndex, socketIndex, gemSlotIndex, seq, onRefused);
    }

    /// <summary>Runs the pulse down; the caller holds the world lock.</summary>
    public void TickLocked(float dt)
    {
        if (this.FeedbackTimer > 0f)
        {
            this.FeedbackTimer = MathF.Max(0f, this.FeedbackTimer - dt);
        }
    }

    /// <summary>Clears the pulse on world entry or disconnect; outcome, level and serials stay. The caller holds the world lock.</summary>
    public void ResetLocked()
    {
        this.FeedbackTimer = 0f;
        this.LastSucceeded = false;
    }

    internal void ApplyForgeReply(OpStatus status, EnhancementOutcome outcome, ushort itemId, byte newLevel, bool protectionConsumed)
    {
        lock (_worldGate)
        {
            if (status == OpStatus.Ok)
            {
                this.FeedbackTimer = FeedbackSeconds;
                this.LastSucceeded = outcome == EnhancementOutcome.Success;
                this.LastOutcome = outcome;
                this.LastNewLevel = newLevel;
                _ = Interlocked.Increment(ref _forgeResultSerial);
            }

            _onForgeLocked(status, outcome, itemId, newLevel, protectionConsumed);
        }
    }

    internal void ApplyEnchantReply(EnchantOutcomeView result, OpStatus status)
    {
        lock (_worldGate)
        {
            _lastEnchantResult = result;
            _ = Interlocked.Increment(ref _enchantResultSerial);
            _onEnchantLocked(result, status);
        }
    }

    private async Task ExecuteUpgradeRequestAsync(ushort slotIndex, ushort protectionItemId, ushort seq)
    {
        TcpSession? tcp = _tcp();
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<UpgradeInventoryItem> lease = PacketFactory<UpgradeInventoryItem>.Acquire();
            lease.Value.SlotIndex = slotIndex;
            lease.Value.ProtectionItemId = protectionItemId;
            lease.Value.SequenceId = seq;

            using EnhancementResult reply = await tcp.RequestAsync<EnhancementResult>(
                lease.Value,
                reqOpts,
                predicate: null,
                CancellationToken.None).ConfigureAwait(false);
            this.ApplyForgeReply(reply.Status, reply.Outcome, reply.ItemId, reply.NewLevel, reply.ProtectionConsumed);
        }
        catch (RequestRejectedException ex)
        {
            this.ApplyForgeReply(RequestRejections.StatusOf(ex, OpStatus.Invalid), EnhancementOutcome.None, 0, 0, protectionConsumed: false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }

    private async Task ExecuteEnchantRequestAsync(ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex, ushort seq)
    {
        TcpSession? tcp = _tcp();
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<EnchantItemRequest> lease = PacketFactory<EnchantItemRequest>.Acquire();
            EnchantItemRequest request = lease.Value;
            request.SlotIndex = slotIndex;
            request.ExpectedItemId = expectedItemId;
            request.Action = action;
            request.ScrollItemId = scrollItemId;
            request.LineIndex = lineIndex;
            request.SequenceId = seq;

            using EnchantItemResult reply = await tcp.RequestAsync<EnchantItemResult>(
                request,
                reqOpts,
                predicate: null,
                CancellationToken.None).ConfigureAwait(false);
            this.ApplyEnchantReply(new EnchantOutcomeView(
                reply.Status == OpStatus.Ok ? EnchantError.None : reply.Error == EnchantError.None ? EnchantError.InvalidRequest : reply.Error,
                reply.Action,
                reply.SlotIndex,
                reply.LineIndex,
                reply.EnchantId,
                reply.Rank), reply.Status);
        }
        catch (RequestRejectedException ex)
        {
            this.ApplyEnchantReply(
                new EnchantOutcomeView(EnchantError.InvalidRequest, action, slotIndex, lineIndex, 0, 0),
                RequestRejections.StatusOf(ex, OpStatus.Invalid));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }

    private async Task ExecuteSocketRequestAsync(
        SocketAction action,
        ushort slotIndex,
        byte socketIndex,
        ushort gemSlotIndex,
        ushort seq,
        Action<OpStatus> onRefused)
    {
        TcpSession? tcp = _tcp();
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<SocketItemRequest> lease = PacketFactory<SocketItemRequest>.Acquire();
            SocketItemRequest request = lease.Value;
            request.Action = action;
            request.SlotIndex = slotIndex;
            request.SocketIndex = socketIndex;
            request.GemSlotIndex = gemSlotIndex;
            request.SequenceId = seq;

            using MutationResult reply = await tcp.RequestAsync<MutationResult>(
                request,
                reqOpts,
                MutationReplies.SocketItem,
                CancellationToken.None).ConfigureAwait(false);
            if (reply.Status != OpStatus.Ok)
            {
                onRefused(reply.Status);
            }
        }
        catch (RequestRejectedException ex)
        {
            onRefused(RequestRejections.StatusOf(ex, OpStatus.Invalid));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }
}
