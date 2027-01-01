// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Chat;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Social.Chat;

namespace Carbon.LoadBots;

/// <summary>
/// One account played by the client's own session: it registers, enters, walks around where it arrived, attacks, chats
/// and, now and then, leaves and signs in again. <see cref="Frame"/> runs on one thread; signing in runs beside it.
/// </summary>
internal sealed class Bot : IAsyncDisposable
{
    internal const string Password = "load-bot-password";

    /// <summary>A bot turns back once it is this far from where it arrived, so the run stays in one part of the world.</summary>
    private const float Leash = 480f;

    /// <summary>A sign-in that has not reached the world by then counts as failed: not every client request gives up by itself.</summary>
    private static readonly TimeSpan s_joinDeadline = TimeSpan.FromSeconds(60);

    private readonly int _index;
    private readonly string _name;
    private readonly string _host;
    private readonly ushort _port;
    private readonly string _directory;
    private readonly int _reconnectSeconds;
    private readonly BotTally _tally;
    private readonly SignInPacer _pacer;
    private JoinGate? _gate;
    private readonly Random _random;
    private readonly List<HudNotice> _notices = [];
    private readonly List<ChatLine> _chat = [];
    private MultiplayerSession? _session;
    private Task? _joining;
    private Vector2 _home;
    private Vector2 _heading;
    private double _turnIn;
    private double _attackIn;
    private double _chatIn;
    private double _reconnectIn;
    private bool _signedUp;
    private bool _entered;

    /// <summary>Sign in rather than register: the account exists, or the last registration may have gone through.</summary>
    private bool _login;

    public Bot(int index, string name, string host, ushort port, string directory, int reconnectSeconds, BotTally tally, SignInPacer pacer, JoinGate? gate = null)
    {
        _index = index;
        _name = name;
        _host = host;
        _port = port;
        _directory = directory;
        _reconnectSeconds = reconnectSeconds;
        _tally = tally;
        _pacer = pacer;
        _gate = gate;
        _random = new Random(index);
    }

    /// <summary>Starts signing in.</summary>
    public void Join(CancellationToken ct) => _joining = this.JoinAsync(ct);

    /// <summary>One client frame.</summary>
    public void Frame(double dt, CancellationToken ct)
    {
        if (_joining is { IsCompleted: false })
        {
            return;
        }

        if (_session is not { } session)
        {
            // The last sign-in failed; it is counted, and the bot tries again after a while.
            if (_joining is not null && (_reconnectIn -= dt) <= 0d)
            {
                this.Join(ct);
            }

            return;
        }

        if (!session.IsConnected)
        {
            _tally.Disconnect();
            this.Rejoin(ct);
            return;
        }

        if (_reconnectSeconds > 0 && (_reconnectIn -= dt) <= 0d)
        {
            this.Rejoin(ct);
            return;
        }

        Vector2 position = session.LocalPlayerInterpolatedPosition;
        if ((_turnIn -= dt) <= 0d)
        {
            _turnIn = 1d + (_random.NextDouble() * 3d);
            float angle = (float)(_random.NextDouble() * Math.Tau);
            _heading = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }

        if (Vector2.Distance(position, _home) > Leash)
        {
            _heading = Vector2.Normalize(_home - position);
        }

        session.Update(dt, _heading, sprint: false);

        if ((_attackIn -= dt) <= 0d)
        {
            _attackIn = 1d;
            _ = session.TryTriggerPrimaryAction(position + (_heading * 48f));
            if (session.Pose.SwingTimer > 0f)
            {
                _tally.Attack();
            }
        }

        if ((_chatIn -= dt) <= 0d)
        {
            _chatIn = 15d;
            if (session.Chat.TrySend(ChatChannel.Nearby, string.Empty, "load bot here"))
            {
                _tally.Chat();
            }
        }

        this.Observe(session);
    }

    public async ValueTask DisposeAsync()
    {
        if (_joining is { } joining)
        {
            await joining.ConfigureAwait(false);
        }

        if (_session is not null)
        {
            await this.CloseAsync(_session).ConfigureAwait(false);
            _session = null;
        }
    }

    private void Observe(MultiplayerSession session)
    {
        _notices.Clear();
        session.Events.DrainHudNotifications(_notices);
        foreach (HudNotice notice in _notices)
        {
            if (notice.Tone is NoticeTone.Warning or NoticeTone.Error)
            {
                _tally.Refuse(notice.Text);
            }
        }

        _chat.Clear();
        session.Chat.DrainIncoming(_chat);
        foreach (ChatLine line in _chat)
        {
            if (line.Channel == ChatChannel.Nearby && !string.Equals(line.SenderName, _name, StringComparison.Ordinal))
            {
                _tally.Hear();
            }
        }

        // What the server told this client about the other players.
        IReadOnlyList<RemoteEntityView> others = session.RemoteEntities;
        for (int i = 0; i < others.Count; i++)
        {
            if (others[i].Kind == EntityKind.Player && others[i].Velocity != Vector2.Zero)
            {
                _tally.SeeWalking(_index);
            }
        }
    }

    private void Rejoin(CancellationToken ct)
    {
        MultiplayerSession old = _session!;
        _session = null;
        _joining = this.RejoinAsync(old, ct);
    }

    private async Task RejoinAsync(MultiplayerSession old, CancellationToken ct)
    {
        await this.CloseAsync(old).ConfigureAwait(false);
        await this.JoinAsync(ct).ConfigureAwait(false);
    }

    private async Task JoinAsync(CancellationToken ct)
    {
        MultiplayerSession? session = this.NewSession();
        string step = "sign-in";
        bool failed = false;
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        CancellationToken limit = deadline.Token;
        try
        {
            // The queue for a turn is the tool's own, so the join's time starts after it.
            await _pacer.WaitAsync(ct).ConfigureAwait(false);
            deadline.CancelAfter(s_joinDeadline);
            AuthenticationOutcome signIn = _login
                ? await session.LoginAsync(_host, _port, _name, Password, limit).WaitAsync(limit).ConfigureAwait(false)
                : await session.RegisterAsync(_host, _port, _name, Password, limit).WaitAsync(limit).ConfigureAwait(false);
            if (!signIn.Succeeded)
            {
                // A registration whose reply was lost has still made the account, so the next try is the other one.
                if (signIn.Status != AuthenticationStatus.TooFast)
                {
                    _login = _signedUp || !_login;
                }

                failed = this.Fail($"{signIn.Status} {signIn.Reason}");
                return;
            }

            _login = true;
            if (!_signedUp)
            {
                _signedUp = true;
                _tally.Register();
            }

            step = "list characters";
            IReadOnlyList<CharacterRosterEntry> roster = await session.ListCharactersAsync(limit).WaitAsync(limit).ConfigureAwait(false);
            if (roster.Count == 0)
            {
                step = "create character";
                CharacterCreationOutcome created = await session.CreateCharacterAsync(_name, new CharacterLook(1, 0, [0, 0, 0, 0]), limit).WaitAsync(limit).ConfigureAwait(false);
                if (!created.Succeeded)
                {
                    failed = this.Fail($"{created.Status} {created.Reason}");
                    return;
                }

                roster = await session.ListCharactersAsync(limit).WaitAsync(limit).ConfigureAwait(false);
                if (roster.Count == 0)
                {
                    failed = this.Fail("no character in the roster");
                    return;
                }
            }

            if (_gate is { } together)
            {
                // Only the first entry is held, and the wait for the others is not this join's time.
                _gate = null;
                deadline.CancelAfter(Timeout.InfiniteTimeSpan);
                await together.Arrive().WaitAsync(ct).ConfigureAwait(false);
                deadline.CancelAfter(s_joinDeadline);
            }

            step = "enter world";
            (bool inWorld, string refusal) = await session.EnterWorldAsync(roster[0].CharacterId, ct: limit).WaitAsync(limit).ConfigureAwait(false);
            if (!inWorld)
            {
                failed = this.Fail(refusal);
                return;
            }

            _home = session.LocalPlayerInterpolatedPosition;
            _attackIn = _random.NextDouble();
            _chatIn = _random.NextDouble() * 15d;
            // The first leave is spread over one period, so the bots do not all reconnect at once.
            _reconnectIn = _entered ? _reconnectSeconds : _reconnectSeconds * (1d + _random.NextDouble());
            _tally.Enter(_index, _entered);
            _entered = true;
            _session = session;
            session = null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The run is over.
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            failed = this.Fail($"{step} gave no answer within {s_joinDeadline.TotalSeconds:F0} s");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            failed = this.Fail(ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            // A first join that ended before the gate must not keep the others waiting.
            _ = _gate?.Arrive();
            _gate = null;
            if (session is not null)
            {
                _reconnectIn = 5d;
                if (failed && !session.IsConnected)
                {
                    _tally.FailOnClosedConnection();
                }

                await this.CloseAsync(session).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Counts a failed sign-in. Returns <see langword="true"/>.</summary>
    private bool Fail(string reason)
    {
        _tally.FailSignIn(reason);
        return true;
    }

    private async Task CloseAsync(MultiplayerSession session)
    {
        // Counted before closing: the server must see exactly these closes, and every other one is a disconnect.
        if (session.IsConnected)
        {
            _tally.Close();
        }

        try
        {
            await session.DisposeAsync().AsTask().WaitAsync(s_joinDeadline).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _tally.FailSignIn($"closing a session did not finish within {s_joinDeadline.TotalSeconds:F0} s");
        }
    }

    private MultiplayerSession NewSession() => new(
        new ServerOptions { ServerHost = _host, ServerTcpPort = _port, CharacterName = _name },
        new PathOptions(_directory, static set => set)
        {
            AccountFile = Path.Combine(_directory, "account.ini"),
            ConfigCacheDirectory = Path.Combine(_directory, "config"),
            ServerAssetCacheDirectory = Path.Combine(_directory, "assets"),
        });
}
