// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Adventures.LuckyWheel.C2S;
using Carbon.Contracts.Adventures.LuckyWheel.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Items.LuckyWheel;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Commerce;

/// <summary>
/// Client-side request coordinator for the Fortune Teller's Lucky Wheel (ADR-082).
/// Prevents overlapping spin submissions while awaiting the server's authoritative <see cref="SpinLuckyWheelReply"/>.
/// </summary>
internal sealed class LuckyWheelSession(
    Func<TcpSession?> tcp, ReplicatedWorld world, LocalAvatar avatar, SyncedItemCatalog items, ItemRequestNumbers numbers)
    : SessionFeature, ILuckyWheelSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly ItemRequestNumbers _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private int _pendingFlag;
    private uint _resultSerial;
    private LuckyWheelOutcomeView _lastResult;

    /// <inheritdoc/>
    public bool IsPending => Volatile.Read(ref _pendingFlag) != 0;

    /// <inheritdoc/>
    public uint ResultSerial => Volatile.Read(ref _resultSerial);

    /// <inheritdoc/>
    public LuckyWheelOutcomeView LastResult
    {
        get
        {
            lock (_world.Gate)
            {
                return _lastResult;
            }
        }
    }

    /// <inheritdoc/>
    public bool TrySpin(ulong npcNetworkId, byte spinCount)
    {
        if (!_avatar.IsReady || _tcp() is not { IsConnected: true } ||
            npcNetworkId == 0UL ||
            this.IsPending)
        {
            return false;
        }

        lock (_world.Gate)
        {
            LuckyWheelTable table = _items.Rules.LuckyWheel;
            if (!table.TryGetTicketCost(spinCount, out _))
            {
                return false;
            }
        }

        ushort seq = _numbers.Next();
        if (Interlocked.CompareExchange(ref _pendingFlag, 1, 0) != 0)
        {
            return false;
        }

        _ = this.ExecuteSpinRequestAsync(npcNetworkId, spinCount, seq);
        return true;
    }

    /// <summary>Lets go of a spin still waited for, when the hero parts from the world.</summary>
    public void Forget()
    {
        lock (_world.Gate)
        {
            _ = Interlocked.Exchange(ref _pendingFlag, 0);
        }
    }

    internal void ApplyReply(LuckyWheelOutcomeView outcome)
    {
        lock (_world.Gate)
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
            using PacketScope<SpinLuckyWheel> lease = PacketFactory<SpinLuckyWheel>.Acquire();
            SpinLuckyWheel request = lease.Value;
            request.NpcNetworkId = npcNetworkId;
            request.SpinCount = spinCount;
            request.SequenceId = seq;

            using SpinLuckyWheelReply reply = await session.RequestAsync<SpinLuckyWheelReply>(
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
