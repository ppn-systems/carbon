// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Codec.ProtocolFrames;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// Why neither side resumes a transport: the server goes on from the frame count it had accepted, and the new session of
/// the package counts its frames from the start, so its encrypted frames pass for replays and are dropped without an
/// answer. When this test fails, the package has changed and resuming can be looked at again.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class ResumedTransportLiveTests
{
    // Frames the server accepts before the cut, and more than as many after it.
    private const int BeforeTheCut = 2;
    private const int AfterTheResume = 5;

    [Fact]
    public async Task ResumedTransport_ItsFirstEncryptedFramesAreDropped_AndLaterOnesAreAnswered()
    {
        ResumingServer server = await ResumingServer.StartAsync(LiveServer.FreeTcpPort()).ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            LoopbackRelay relay = new("127.0.0.95", server.Port);
            await using (relay.ConfigureAwait(true))
            {
                SessionState kept;
                using (TcpSession first = new(Options(relay.Port), null))
                {
                    ConcurrentQueue<ushort> answers = new();
                    using IDisposable listening = Pongs(first, answers);
                    _ = await first.ConnectWithResumeAsync("127.0.0.1", relay.Port, CancellationToken.None).ConfigureAwait(true);
                    await PingAsync(first, 1, BeforeTheCut).ConfigureAwait(true);
                    await Eventually.UntilAsync(() => answers.Count == BeforeTheCut, "both pings are answered").ConfigureAwait(true);
                    kept = new SessionState { SessionToken = first.State.SessionToken, Secret = first.State.Secret };
                    relay.Cut();
                }

                await Eventually.UntilAsync(() => server.ConnectionCount == 0, "the server saw the link go").ConfigureAwait(true);
                using TcpSession resumed = new(Options(relay.Port), kept);
                ConcurrentQueue<ushort> answered = new();
                using IDisposable hearing = Pongs(resumed, answered);
                (await resumed.ConnectWithResumeAsync("127.0.0.1", relay.Port, CancellationToken.None).ConfigureAwait(true))
                    .Should().BeTrue("the server takes the token and the key");
                await PingAsync(resumed, 11, AfterTheResume).ConfigureAwait(true);

                // One link keeps its order, so once the last answer is there, the ones missing before it never will be.
                await Eventually.UntilAsync(() => answered.Contains((ushort)(10 + AfterTheResume)), "the last one is answered")
                    .ConfigureAwait(true);
                answered.First().Should().BeGreaterThan(11, "the number of the first one is one the server has accepted before");
            }
        }
    }

    private static IDisposable Pongs(TcpSession tcp, ConcurrentQueue<ushort> answers) =>
        tcp.On<TimeSync>(pong => answers.Enqueue(pong.SequenceId));

    private static async Task PingAsync(TcpSession tcp, ushort from, int count)
    {
        for (int i = 0; i < count; i++)
        {
            using TimeSync ping = tcp.NewTimeSync(ControlType.PING).WithSeq((ushort)(from + i)).Build();
            await tcp.SendAsync(ping, encrypt: true, CancellationToken.None).ConfigureAwait(true);
        }
    }

    private static TransportOptions Options(ushort port) => new()
    {
        Address = "127.0.0.1",
        Port = port,
        AllowTofu = true,
        PersistTofuKey = false,
        ResumeEnabled = true,
        ResumeFallbackToHandshake = false,
    };
}
