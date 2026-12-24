// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities.S2C;
using Carbon.Host.Networking;
using Carbon.Host.Networking.Columns;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Exceptions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Security;
using Nalix.Codec.DataFrames;
using Nalix.Environment.Datagrams;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// How a tick's entity delta is cut into datagrams, what that costs, and how a datagram too large to send is reported.
/// The delivery itself is proven over the real transport in <see cref="EntityDeltaDatagramTests"/>.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class EntityDeltaSliceTests(ITestOutputHelper output) : IDisposable
{
    private readonly ObjectPoolManager _packets = Configure();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(32)]
    public void SendEntityDeltaSlices_BatchThatFits_IsOneDatagramWithUnchangedBytes(int rows)
    {
        DeltaColumns columns = Columns(rows);
        using EntityDeltaBatch whole = new();
        WorldOutboundSink.PopulateEntityDeltaBatch(whole, 9UL, 4U, 1f, 2f, columns);
        byte[] expected = new byte[whole.Length];
        _ = whole.Serialize(expected);
        CapturingTransport transport = new();

        Send(transport, columns);

        transport.Payloads.Should().ContainSingle().Which.Should().Equal(expected);
    }

    [Theory]
    [InlineData(33, 2)]
    [InlineData(50, 2)]
    [InlineData(60, 2)]
    [InlineData(200, 7)]
    public void SendEntityDeltaSlices_LargeBatch_FillsDatagramsUpToTheTransportLimit(int rows, int datagrams)
    {
        CapturingTransport transport = new();

        Send(transport, Columns(rows));

        transport.Payloads.Should().HaveCount(datagrams);
        transport.Payloads.Should().OnlyContain(p => p.Length <= DatagramEngine.MaxUnfragmentedMessageSize);
        int rowBytes = sizeof(ulong) + (6 * sizeof(float)) + sizeof(ushort);
        transport.Payloads[0].Length.Should().BeGreaterThan(DatagramEngine.MaxUnfragmentedMessageSize - rowBytes, "a slice is as full as it can be");

        int bytes = 0;
        foreach (byte[] payload in transport.Payloads)
        {
            bytes += payload.Length;
        }

        output.WriteLine($"{rows} movers: {transport.Payloads.Count} datagrams, {bytes} message bytes per tick");
    }

    [Fact]
    public void SendEntityDeltaSlices_SeveralSlicesInSteadyState_AllocatesNothing()
    {
        DeltaColumns columns = Columns(200);
        CapturingTransport transport = new() { Capture = false };
        DatagramSender sender = new(NullLogger.Instance, TimeProvider.System);

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, _ =>
        {
            ValueTask send = WorldOutboundSink.SendEntityDeltaSlicesAsync(sender, transport, 1UL, 1U, 0f, 0f, columns, null);
            if (!send.IsCompletedSuccessfully)
            {
                throw new InvalidOperationException("The capturing transport completes every send at once.");
            }
        });

        (transport.Sends % 7).Should().Be(0, "every iteration sends seven slices");
        transport.Sends.Should().BeGreaterThanOrEqualTo(14_000);
        window.Bytes.Should().Be(0, $"one delta per observer per tick is a hot path ({window})");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DatagramSender_OversizeSend_WarnsOncePerPacketTypeAndMinute(bool failsLater)
    {
        ManualTime time = new();
        WarningLogger logger = new();
        DatagramSender sender = new(logger, time);
        CapturingTransport transport = new() { Failure = new NetworkException("too large"), FailsLater = failsLater };
        byte[] oversize = new byte[DatagramEngine.MaxUnfragmentedMessageSize + 1];
        ValueTask Send(string packet) => sender.SendAsync(transport, oversize, DeliveryMethod.UnreliableSequenced, 1, packet);

        await Send("A").ConfigureAwait(true);
        await Send("A").ConfigureAwait(true);
        time.Advance(TimeSpan.FromSeconds(59));
        await Send("A").ConfigureAwait(true);
        logger.Warnings.Should().Be(1);

        await Send("B").ConfigureAwait(true);
        logger.Warnings.Should().Be(2, "another packet type has its own minute");

        time.Advance(TimeSpan.FromSeconds(1));
        await Send("A").ConfigureAwait(true);
        logger.Warnings.Should().Be(3);
    }

    [Theory]
    [InlineData(DeliveryMethod.UnreliableSequenced, 0)]
    [InlineData(DeliveryMethod.ReliableUnordered, 1)]
    public async Task DatagramSender_FailureThatIsNotForSize_DoesNotWarn(DeliveryMethod method, int overLimit)
    {
        WarningLogger logger = new();
        DatagramSender sender = new(logger, new ManualTime());
        CapturingTransport transport = new() { Failure = new NetworkException("queue full") };
        byte[] payload = new byte[DatagramEngine.MaxUnfragmentedMessageSize + overLimit];

        await sender.SendAsync(transport, payload, method, 1, "A").ConfigureAwait(true);

        logger.Warnings.Should().Be(0);
    }

    public void Dispose()
    {
        PacketRegistry.Configure(null);
        _packets.Dispose();
    }

    private static ObjectPoolManager Configure()
    {
        ObjectPoolManager packets = new();
        PacketRegistry.Configure(packets);
        return packets;
    }

    private static DeltaColumns Columns(int rows)
    {
        EntityDeltaEntry[] entries = new EntityDeltaEntry[rows];
        for (int i = 0; i < rows; i++)
        {
            entries[i] = new EntityDeltaEntry((ulong)i + 1, i, 2f, 3f, 4f, 5f, 6f, (ushort)i);
        }

        DeltaColumns columns = new();
        columns.CopyFrom(entries);
        return columns;
    }

    private static void Send(CapturingTransport transport, DeltaColumns columns) =>
        Completed(WorldOutboundSink.SendEntityDeltaSlicesAsync(
            new DatagramSender(NullLogger.Instance, TimeProvider.System), transport, 9UL, 4U, 1f, 2f, columns, null));

    // The capturing transport completes every send at once, so there is never anything to wait for.
    private static void Completed(ValueTask send) => send.IsCompletedSuccessfully.Should().BeTrue();

    private sealed class CapturingTransport : IDatagramTransport
    {
        public List<byte[]> Payloads { get; } = [];

        public bool Capture { get; init; } = true;

        public Exception? Failure { get; init; }

        public bool FailsLater { get; init; }

        public int Sends { get; private set; }

        public ValueTask SendAsync(ReadOnlyMemory<byte> message, DeliveryMethod method, byte channel, CancellationToken cancellationToken = default)
        {
            this.Sends++;
            if (this.Failure is not null)
            {
                return this.FailsLater ? ValueTask.FromException(this.Failure) : throw this.Failure;
            }

            if (this.Capture)
            {
                this.Payloads.Add(message.ToArray());
            }

            return ValueTask.CompletedTask;
        }

        // The members below belong to the stream side of a transport, which a delta never uses.
        public TransportFraming Framing => throw Unused();

        public ISequenceCounter SendSequence => throw Unused();

        public ISequenceCounter ReceiveSequence => throw Unused();

        public uint CurrentSendSequence => throw Unused();

        public uint CurrentReceiveSequence => throw Unused();

        public IConnection.ITransport WithDelivery(DeliveryMethod method, byte channel) => throw Unused();

        public void Send(ReadOnlySpan<byte> message) => throw Unused();

        public ValueTask SendAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken) => throw Unused();

        public void BeginReceive(CancellationToken cancellationToken) => throw Unused();

        public void UseFraming(TransportFraming framing) => throw Unused();

        public uint NextSendSequence() => throw Unused();

        public uint NextReceiveSequence() => throw Unused();

        private static NotSupportedException Unused() => new("A delta send does not use this member.");
    }

    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan by) => _ticks += by.Ticks;
    }

    private sealed class WarningLogger : ILogger
    {
        public int Warnings { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                this.Warnings++;
            }
        }
    }
}
