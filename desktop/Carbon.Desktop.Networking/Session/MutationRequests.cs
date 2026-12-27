// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Sends a request whose answer is a <see cref="MutationResultEvent"/> and whose effect arrives as a push.</summary>
internal static class MutationRequests
{
    /// <summary>
    /// Sends <paramref name="packet"/> and returns the server's answer. Offline and a lost reply count as
    /// <see cref="OpStatus.Ok"/>: they say nothing about the request, and the push does.
    /// </summary>
    public static async Task<OpStatus> SendAsync<TPacket>(TcpSession? tcp, TPacket packet, Func<MutationResultEvent, bool> reply)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (tcp is null)
        {
            return OpStatus.Ok;
        }

        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        try
        {
            using MutationResultEvent answer = await tcp.RequestAsync<MutationResultEvent>(packet, options, reply, CancellationToken.None).ConfigureAwait(false);
            return answer.Status;
        }
        catch (RequestRejectedException ex)
        {
            return RequestRejections.StatusOf(ex, OpStatus.Invalid);
        }
        catch (TimeoutException)
        {
            return OpStatus.Ok; // A lost reply says nothing about the request; the status push does.
        }
    }
}
