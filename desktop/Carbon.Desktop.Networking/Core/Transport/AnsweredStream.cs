// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.ProtocolFrames;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Core.Transport;

/// <summary>
/// A streamed request that always ends. The SDK's <c>StreamAsync</c> neither reads the FAIL directive of a refused
/// request nor applies <see cref="RequestOptions.TimeoutMs"/>, so a request the server refused or never answered keeps
/// its caller waiting for ever (issue 476). Every stream of the client goes through here.
/// </summary>
internal static class AnsweredStream
{
    /// <summary>
    /// Sends <paramref name="request"/> and yields the reply's parts. <see cref="RequestOptions.TimeoutMs"/> is the
    /// longest silence allowed before the first part and between parts.
    /// </summary>
    /// <exception cref="RequestRejectedException">The server refused the request.</exception>
    /// <exception cref="TimeoutException">The server stayed silent too long.</exception>
    public static async IAsyncEnumerable<TResponse> StreamAnsweredAsync<TResponse>(
        this TcpSession tcp,
        IPacket request,
        RequestOptions options,
        [EnumeratorCancellation] CancellationToken ct = default)
        where TResponse : class, IPacket, IPacketStaticOpcode, IPacketStreamable
    {
        ArgumentNullException.ThrowIfNull(tcp);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);

        // Assigned here, not by the SDK, so the refusal that names it can be recognised.
        ushort sequenceId = tcp.NextSequenceId();
        PacketHeader header = request.Header;
        header.SequenceId = sequenceId;
        request.Header = header;

        using CancellationTokenSource refused = CancellationTokenSource.CreateLinkedTokenSource(ct);
        RequestRejectedException? refusal = null;
        using IDisposable directives = tcp.On<Directive>(directive =>
        {
            if (directive.Type == ControlType.FAIL && directive.Header.SequenceId == sequenceId)
            {
                refusal = new RequestRejectedException(
                    directive.Reason, directive.Action, (ushort)directive.Arg0, sequenceId,
                    directive.Arg1 == 0 ? null : TimeSpan.FromMilliseconds(directive.Arg1));
                refused.Cancel();
            }
        });

        IAsyncEnumerator<TResponse> parts = tcp
            .StreamAsync<TResponse>(request, options, refused.Token, options.TimeoutMs)
            .GetAsyncEnumerator(CancellationToken.None);
        await using ConfiguredAsyncDisposable scope = parts.ConfigureAwait(false);
        while (true)
        {
            try
            {
                if (!await parts.MoveNextAsync().ConfigureAwait(false))
                {
                    break;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException && refusal is not null && !ct.IsCancellationRequested)
            {
                throw refusal;
            }

            yield return parts.Current;
        }
    }
}
