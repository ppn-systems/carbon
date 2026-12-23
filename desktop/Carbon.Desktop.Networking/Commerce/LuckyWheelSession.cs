// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Commerce;

/// <summary>
/// Client-side request coordinator for the Fortune Teller's Lucky Wheel (ADR-082).
/// Prevents overlapping spin submissions while awaiting the server's authoritative <see cref="LuckyWheelSpinResult"/>.
/// </summary>
internal sealed class LuckyWheelSession(Func<TcpSession?> tcp, Lock worldGate)
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Lock _worldGate = worldGate ?? throw new ArgumentNullException(nameof(worldGate));
    private int _pendingFlag;
    private uint _resultSerial;
    private LuckyWheelOutcomeView _lastResult;

    /// <summary>Gets whether a spin request is currently awaiting a reply.</summary>
    public bool IsPending => Volatile.Read(ref _pendingFlag) != 0;

    /// <summary>Gets a monotonically increasing counter incremented on every server reply.</summary>
    public uint ResultSerial => Volatile.Read(ref _resultSerial);

    /// <summary>Gets the most recent server spin outcome (caller holds <c>_worldGate</c>).</summary>
    public LuckyWheelOutcomeView LastResultLocked => _lastResult;

    /// <summary>Clears any pending flag on disconnect or zone transfer.</summary>
    public void ResetLocked() => _ = Interlocked.Exchange(ref _pendingFlag, 0);

    /// <summary>Sends a <see cref="LuckyWheelSpinRequest"/> when no spin is already in flight.</summary>
    public bool TrySendSpin(ulong npcNetworkId, byte spinCount, ushort seq)
    {
        if (Interlocked.CompareExchange(ref _pendingFlag, 1, 0) != 0)
        {
            return false;
        }

        _ = this.ExecuteSpinRequestAsync(npcNetworkId, spinCount, seq);
        return true;
    }

    internal void ApplyReply(LuckyWheelOutcomeView outcome)
    {
        lock (_worldGate)
        {
            _lastResult = outcome;
            _ = Interlocked.Increment(ref _resultSerial);
        }
    }

    private async Task ExecuteSpinRequestAsync(ulong npcNetworkId, byte spinCount, ushort seq)
    {
        try
        {
            TcpSession? session = _tcp();
            if (session is null || !session.IsConnected)
            {
                return;
            }

            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(session.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<LuckyWheelSpinRequest> lease = PacketFactory<LuckyWheelSpinRequest>.Acquire();
            LuckyWheelSpinRequest request = lease.Value;
            request.NpcNetworkId = npcNetworkId;
            request.SpinCount = spinCount;
            request.SequenceId = seq;

            using LuckyWheelSpinResult reply = await session.RequestAsync<LuckyWheelSpinResult>(
                request,
                reqOpts,
                predicate: null,
                CancellationToken.None).ConfigureAwait(false);

            bool ok = reply.Status == OpStatus.Ok && reply.Error == LuckyWheelError.None && reply.SpinCount > 0;
            byte[] wedges = ok && reply.WedgeIndices.Length > 0
                ? reply.WedgeIndices.ToArray()
                : [];
            LuckyWheelError error = ok
                ? LuckyWheelError.None
                : reply.Error == LuckyWheelError.None
                    ? LuckyWheelError.InvalidRequest
                    : reply.Error;
            this.ApplyReply(new LuckyWheelOutcomeView(reply.Status, error, ok ? reply.SpinCount : (byte)0, wedges));
        }
        catch (RequestRejectedException ex)
        {
            this.ApplyReply(new LuckyWheelOutcomeView(RequestRejections.StatusOf(ex, OpStatus.Conflict), LuckyWheelError.InvalidRequest, 0, []));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.ApplyReply(new LuckyWheelOutcomeView(OpStatus.Conflict, LuckyWheelError.InvalidRequest, 0, []));
        }
        finally
        {
            _ = Interlocked.Exchange(ref _pendingFlag, 0);
        }
    }
}
