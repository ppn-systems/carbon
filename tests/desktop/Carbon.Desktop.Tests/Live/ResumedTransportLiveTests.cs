// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    private const string Name = "resumer";
    private const string Password = "password123";

    // Signed requests the first link sends before it is cut; the resumed one goes unanswered about as long.
    private const int SentBeforeTheCut = 3;

    [Fact]
    public async Task ResumedTransport_SignsInOnlyOnceItHasSentAsMuchAsTheLinkBeforeIt()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            LoopbackRelay relay = new("127.0.0.95", server.TcpPort);
            await using (relay.ConfigureAwait(true))
            {
                SessionState kept = await SignUpAndCutAsync(relay).ConfigureAwait(true);
                await Eventually.UntilAsync(() => server.ConnectionCount == 0, "the server saw the link go").ConfigureAwait(true);

                using TcpSession resumed = new(Options(relay.Port), kept);
                (await resumed.ConnectWithResumeAsync("127.0.0.1", relay.Port, CancellationToken.None).ConfigureAwait(true))
                    .Should().BeTrue("the server takes the token and the key");

                Func<Task> first = () => SignInAsync(resumed, TimeSpan.FromSeconds(1));

                await first.Should().ThrowAsync<TimeoutException>().ConfigureAwait(true);
                int unanswered = 1 + await UnansweredAsync(resumed).ConfigureAwait(true);
                unanswered.Should().BeGreaterThanOrEqualTo(SentBeforeTheCut, "every frame the first link had sent is one the server takes for seen");
            }
        }
    }

    private static async Task<SessionState> SignUpAndCutAsync(LoopbackRelay relay)
    {
        using TcpSession tcp = new(Options(relay.Port), null);
        _ = await tcp.ConnectWithResumeAsync("127.0.0.1", relay.Port, CancellationToken.None).ConfigureAwait(true);
        using (AuthRegister register = new() { Username = Name, Password = Password, ClientProtocolVersion = WireProtocol.Version })
        {
            using AuthResult account = await tcp.RequestAsync<AuthResult>(register, RequestOptions.Default).ConfigureAwait(true);
            account.Status.Should().Be(AuthStatus.Ok);
        }

        for (int i = 0; i < SentBeforeTheCut; i++)
        {
            using RememberTokenRequest request = new();
            using RememberTokenResult token = await tcp.RequestAsync<RememberTokenResult>(request, RequestOptions.Default).ConfigureAwait(true);
        }

        SessionState kept = new() { SessionToken = tcp.State.SessionToken, Secret = tcp.State.Secret };
        relay.Cut();
        return kept;
    }

    // How many more sign-ins get no answer before one does: the link is alive, only its count is behind.
    private static async Task<int> UnansweredAsync(TcpSession tcp)
    {
        for (int unanswered = 0; unanswered < 4 * SentBeforeTheCut; unanswered++)
        {
            try
            {
                await SignInAsync(tcp, TimeSpan.FromMilliseconds(500)).ConfigureAwait(true);
                return unanswered;
            }
            catch (TimeoutException)
            {
                // Its number was one the server had seen; the next is higher.
            }
        }

        throw new TimeoutException("The resumed transport answered nothing.");
    }

    private static async Task SignInAsync(TcpSession tcp, TimeSpan wait)
    {
        using AuthLogin login = new() { Username = Name, Password = Password, ClientProtocolVersion = WireProtocol.Version };
        using AuthResult result = await tcp.RequestAsync<AuthResult>(login, RequestOptions.Default.WithTimeout((int)wait.TotalMilliseconds)).ConfigureAwait(true);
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
