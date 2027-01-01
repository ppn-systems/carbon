// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Environment.Datagrams;

namespace Carbon.Runtime.Networking;

/// <summary>
/// Sends datagrams and reports a failed send. An unreliable message above the transport's size limit can never be
/// delivered, which is a programming error: it is logged as a warning, at most once per packet type and minute.
/// </summary>
internal sealed class DatagramSender
{
    private static readonly TimeSpan s_warningInterval = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, long> _lastWarningByPacket = new(StringComparer.Ordinal);
    private readonly ILogger _logger;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="DatagramSender"/> class.</summary>
    /// <param name="logger">Send failures.</param>
    /// <param name="time">Clock of the warning interval.</param>
    public DatagramSender(ILogger logger, TimeProvider time)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>
    /// Hands <paramref name="payload"/> to the transport, which copies it before this call returns, so the caller may
    /// reuse the buffer at once. Messages sent in turn keep their order. Never throws for a failed send.
    /// </summary>
    public ValueTask SendAsync(
        IDatagramTransport transport,
        ReadOnlyMemory<byte> payload,
        DeliveryMethod method,
        byte channel,
        string packetName)
    {
        try
        {
            ValueTask send = transport.SendAsync(payload, method, channel, CancellationToken.None);
            return send.IsCompletedSuccessfully
                ? ValueTask.CompletedTask
                : this.AwaitAsync(send, payload.Length, method, packetName);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.LogFailure(payload.Length, method, packetName, ex);
            return ValueTask.CompletedTask;
        }
    }

    private async ValueTask AwaitAsync(ValueTask send, int length, DeliveryMethod method, string packetName)
    {
        try
        {
            await send.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.LogFailure(length, method, packetName, ex);
        }
    }

    // The transport reports an oversize message and a full send queue with the same exception, so the size decides.
    private void LogFailure(int length, DeliveryMethod method, string packetName, Exception ex)
    {
        bool fragments = method is DeliveryMethod.ReliableOrdered or DeliveryMethod.ReliableUnordered or DeliveryMethod.ReliableSequenced;
        if (fragments || length <= DatagramEngine.MaxUnfragmentedMessageSize)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug(ex, "Outbound push failed for {PacketType}", packetName);
            }

            return;
        }

        long now = _time.GetTimestamp();
        if (_lastWarningByPacket.TryGetValue(packetName, out long last))
        {
            if (_time.GetElapsedTime(last, now) < s_warningInterval || !_lastWarningByPacket.TryUpdate(packetName, now, last))
            {
                return;
            }
        }
        else if (!_lastWarningByPacket.TryAdd(packetName, now))
        {
            return;
        }

        _logger.LogWarning(
            ex,
            "{PacketType} of {Length} bytes is above the {Limit} byte limit of an unfragmented datagram and was not sent",
            packetName,
            length,
            DatagramEngine.MaxUnfragmentedMessageSize);
    }
}
