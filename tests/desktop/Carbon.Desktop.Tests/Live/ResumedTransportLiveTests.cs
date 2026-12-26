// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// Why a reconnect never resumes a transport: the server goes on from the frame count it had accepted, and the new session
/// of the package counts its frames from the start, so they pass for replays and are dropped without an answer. When this
/// test fails, the package has changed and resuming can be looked at again.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class ResumedTransportLiveTests
{
    private const string Password = "password123";

    // As many as the server takes at once from one connection; more than the link before the cut had sent.
    private const int SignInsAfterTheResume = 5;

    [Fact]
    public async Task ResumedTransport_ItsFirstSignInsNeverReachAHandler_AndLaterOnesDo()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            LoopbackRelay relay = new("127.0.0.95", server.TcpPort);
            await using (relay.ConfigureAwait(true))
            {
                SessionState kept = await SignUpAndCutAsync(relay).ConfigureAwait(true);
                await Eventually.UntilAsync(() => server.ConnectionCount == 0, "the server saw the link go").ConfigureAwait(true);
                ConcurrentQueue<string> handled = new();
                server.Sent.Arrives = context =>
                {
                    if (context.Packet is AuthLogin login)
                    {
                        handled.Enqueue(login.Username);
                    }

                    return default;
                };

                using TcpSession resumed = new(Options(relay.Port), kept);
                (await resumed.ConnectWithResumeAsync("127.0.0.1", relay.Port, CancellationToken.None).ConfigureAwait(true))
                    .Should().BeTrue("the server takes the token and the key");
                for (int i = 1; i <= SignInsAfterTheResume; i++)
                {
                    using AuthLogin login = new() { Username = $"signin{i}", Password = Password, ClientProtocolVersion = WireProtocol.Version };
                    await resumed.SendAsync(login, encrypt: true, CancellationToken.None).ConfigureAwait(true);
                }

                // One link keeps its order, so once the last one is there, the ones missing before it never will be.
                await Eventually.UntilAsync(() => handled.Contains($"signin{SignInsAfterTheResume}"), "the last one arrives")
                    .ConfigureAwait(true);
                handled.Should().NotContain("signin1", "its number is one the server has accepted before");
            }
        }
    }

    // Registers and asks once more, so that the server has accepted two frames, then cuts the line.
    private static async Task<SessionState> SignUpAndCutAsync(LoopbackRelay relay)
    {
        using TcpSession tcp = new(Options(relay.Port), null);
        _ = await tcp.ConnectWithResumeAsync("127.0.0.1", relay.Port, CancellationToken.None).ConfigureAwait(true);
        using (AuthRegister register = new() { Username = "resumer", Password = Password, ClientProtocolVersion = WireProtocol.Version })
        {
            using AuthResult account = await tcp.RequestAsync<AuthResult>(register, RequestOptions.Default).ConfigureAwait(true);
            account.Status.Should().Be(AuthStatus.Ok);
        }

        using (RememberTokenRequest request = new())
        {
            using RememberTokenResult token = await tcp.RequestAsync<RememberTokenResult>(request, RequestOptions.Default).ConfigureAwait(true);
        }

        SessionState kept = new() { SessionToken = tcp.State.SessionToken, Secret = tcp.State.Secret };
        relay.Cut();
        return kept;
    }

    private static TransportOptions Options(ushort port) => new()
    {
        Address = "127.0.0.1",
        Port = port,
        AllowTofu = true,
        PersistTofuKey = false,
        EncryptRequestsByDefault = true,
        ResumeEnabled = true,
        ResumeFallbackToHandshake = false,
    };
}
