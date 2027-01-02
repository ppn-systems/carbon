// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Connection.Auth;
using Carbon.App.Networking.Core.Transport;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.S2C;
using Nalix.Abstractions.Exceptions;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.App.Networking.Connection.Transport;

/// <summary>
/// The connection's half of a reconnect: a fresh link within the deadline, the remembered sign-in, what the answer means,
/// and the teardown when the hero did not get back in. Starts on the frame thread and continues on the pool, under the
/// connect gate. It handles its own errors.
/// </summary>
/// <param name="links">The two links.</param>
/// <param name="state">The connection's state.</param>
/// <param name="signIn">The sign-in to repeat.</param>
/// <param name="time">The clock the deadline is on.</param>
/// <param name="notify">Tells the player.</param>
/// <param name="shutdown">Cancelled when the session is over.</param>
internal sealed class LinkReconnect(
    TransportLinks links,
    ConnectionState state,
    RememberedSignIn signIn,
    TimeProvider time,
    Action<HudNotice> notify,
    CancellationToken shutdown)
{
    private static readonly TimeSpan s_deadline = TimeSpan.FromSeconds(6);

    private readonly TransportLinks _links = links ?? throw new ArgumentNullException(nameof(links));
    private readonly ConnectionState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly RememberedSignIn _signIn = signIn ?? throw new ArgumentNullException(nameof(signIn));
    private readonly Action<HudNotice> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly DatagramBinder _datagrams = new(links, state);

    /// <summary>Runs one reconnect.</summary>
    public async Task RunAsync(HeroRejoin hero)
    {
        ArgumentNullException.ThrowIfNull(hero);
        try
        {
            if (shutdown.IsCancellationRequested)
            {
                return;
            }

            TcpSession? restored;
            using (await _links.HoldAsync(shutdown).ConfigureAwait(false))
            {
                if (_state.Phase != ConnectionPhase.Reconnecting || !hero.IsPossible() || !_signIn.CanReconnect)
                {
                    return;
                }

                restored = await this.AttemptAsync(hero).ConfigureAwait(false);
            }

            if (restored is not null)
            {
                await _datagrams.BindNowAsync(restored, _links.Tcp.OperationsToken).ConfigureAwait(false);
                _notify(HudNotice.Success(GameText.Get("net.reconnected")));
            }
        }
        catch (ServerBusyException busy)
        {
            _notify(HudNotice.Warning(busy.Message));
        }
        catch (OperationCanceledException)
        {
            // Session disposed or timed out during reconnect.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The next try comes after its wait.
        }
    }

    // Returns the link the hero is back on, or null after closing what did not get it there.
    private async Task<TcpSession?> AttemptAsync(HeroRejoin hero)
    {
        bool rejoined = false;
        try
        {
            using CancellationTokenSource deadline = new(s_deadline, time);
            TcpSession tcp = await _links.OpenAsync(_signIn.Host, _signIn.Port, deadline.Token).ConfigureAwait(false);
            _ = _state.Linked();
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);

            using SignInReply answer = await _signIn.SignInAsync(tcp, reqOpts, deadline.Token).ConfigureAwait(false);
            if (answer.Status is AuthStatus.InvalidCredentials or AuthStatus.Locked or AuthStatus.ProtocolMismatch)
            {
                _ = _state.GiveUp();
                _notify(HudNotice.Error(GameText.Get("net.reconnect_auth_rejected")));
                return null;
            }

            if (answer.Status != AuthStatus.Ok)
            {
                return null; // not now: the next try asks again
            }

            rejoined = await hero.RejoinAsync(tcp, reqOpts, deadline.Token).ConfigureAwait(false) && _state.Rejoined();
            if (!rejoined)
            {
                return null;
            }

            _links.Tcp.HeroInWorld(true);
            return tcp;
        }
        catch (ServerIdentityException ex)
        {
            // Not a lost line, so no further try: someone answers in the server's place, or its key was replaced.
            await Console.Error.WriteLineAsync($"[Auth] Reconnect stopped: {ex.Message}").ConfigureAwait(false);
            _ = _state.GiveUp();
            _notify(HudNotice.Error(GameText.Get("auth.server_unreachable")));
            return null;
        }
        finally
        {
            if (!rejoined)
            {
                await _links.CloseAsync().ConfigureAwait(false);
            }
        }
    }
}
