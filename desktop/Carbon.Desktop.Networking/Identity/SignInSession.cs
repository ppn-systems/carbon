// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Races;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>
/// The account and its characters: profile checks, sign-in by password or remembered token, registration, the roster
/// and character creation. Uses only the connection.
/// </summary>
/// <param name="connection">The session's connection, which also keeps the credentials for a reconnect.</param>
/// <param name="onNewConnection">Drops the old world before a new connection is used.</param>
/// <param name="lookChosen">Told the look of a character just created.</param>
internal sealed class SignInSession(SessionTransport connection, Action onNewConnection, Action<CharacterLook> lookChosen) : SessionFeature
{
    // Longer than the server works on a sign-in or a registration (10 s, passwords hashed in a queue): a client that gives
    // up first tears the link down and never hears that the account now exists.
    private const int SignInTimeoutMs = 12_000;

    private readonly SessionTransport _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly Action _onNewConnection = onNewConnection ?? throw new ArgumentNullException(nameof(onNewConnection));
    private readonly Action<CharacterLook> _lookChosen = lookChosen ?? throw new ArgumentNullException(nameof(lookChosen));
    private readonly ConcurrentDictionary<Guid, string> _characterNames = new();

    /// <summary>Gets the name a listed character has, when the roster has been read.</summary>
    public bool TryGetCharacterName(Guid characterId, [NotNullWhen(true)] out string? name) => _characterNames.TryGetValue(characterId, out name);

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<ProfileStatusOutcome> CheckProfileStatusAsync(
        string host,
        ushort tcpPort,
        string profileName,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new ProfileStatusOutcome(false, ProfileAvailability.Locked, GameText.Get("auth.invalid_endpoint"));
        }

        string trimmedName = profileName?.Trim() ?? string.Empty;
        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

            using PacketScope<ProfileStatusRequest> lease = PacketFactory<ProfileStatusRequest>.Acquire();
            lease.Value.ProfileName = trimmedName;
            lease.Value.ClientProtocolVersion = WireProtocol.Version;

            using ProfileStatusReply reply = await tcp.RequestAsync<ProfileStatusReply>(
                lease.Value,
                reqOpts,
                predicate: null,
                ct).ConfigureAwait(false);

            return new ProfileStatusOutcome(
                Reachable: true,
                Availability: reply.Availability,
                Message: FormatProfileAvailability(reply.Availability, trimmedName),
                WorldSeed: reply.WorldSeed,
                TileSize: reply.TileSize,
                Frequency: reply.Frequency,
                SpawnX: reply.SpawnX,
                SpawnY: reply.SpawnY);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            // The server answered, so the link stays up.
            return new ProfileStatusOutcome(false, ProfileAvailability.Locked, await DescribeSignInRejectionAsync(ex).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await this.DropFailedConnectionAsync(ex).ConfigureAwait(false);
            string message = ex is ServerBusyException ? ex.Message : GameText.Get("auth.server_unreachable");
            return new ProfileStatusOutcome(false, ProfileAvailability.Locked, message);
        }
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<AuthenticationOutcome> LoginAsync(
        string host,
        ushort tcpPort,
        string username,
        string password,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new AuthenticationOutcome(AuthenticationStatus.InvalidEndpoint);
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return new AuthenticationOutcome(AuthenticationStatus.CredentialsRequired);
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(SignInTimeoutMs).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

            using AuthResult result = await RequestPasswordSignInAsync(tcp, reqOpts, username.Trim(), password, ct).ConfigureAwait(false);

            if (result.Status == AuthStatus.Ok)
            {
                _connection.IsSignedIn = true;
                _connection.RememberPasswordSignIn(host.Trim(), tcpPort, username.Trim(), password);
                return new AuthenticationOutcome(AuthenticationStatus.SignedIn, result.AccountId);
            }

            return Answered(result.Status);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            return await RejectedAsync(ex).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return await this.FailedSignInAsync(ex).ConfigureAwait(false);
        }
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<AuthenticationOutcome> RegisterAsync(
        string host,
        ushort tcpPort,
        string username,
        string password,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new AuthenticationOutcome(AuthenticationStatus.InvalidEndpoint);
        }

        string trimmedUser = username?.Trim() ?? string.Empty;
        if (trimmedUser.Length < CharacterNameRules.MinLength || trimmedUser.Length > 24)
        {
            return new AuthenticationOutcome(AuthenticationStatus.UsernameLength);
        }

        if (string.IsNullOrEmpty(password) || password.Length < 6 || password.Length > 128)
        {
            return new AuthenticationOutcome(AuthenticationStatus.PasswordLength);
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(SignInTimeoutMs).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

            using PacketScope<AuthRegister> lease = PacketFactory<AuthRegister>.Acquire();
            lease.Value.Username = trimmedUser;
            lease.Value.Password = password;
            lease.Value.ClientProtocolVersion = WireProtocol.Version;

            using AuthResult result = await tcp.RequestAsync<AuthResult>(
                lease.Value,
                reqOpts,
                predicate: null,
                ct).ConfigureAwait(false);

            if (result.Status == AuthStatus.Ok)
            {
                _connection.IsSignedIn = true;
                _connection.RememberPasswordSignIn(host.Trim(), tcpPort, trimmedUser, password);
                return new AuthenticationOutcome(AuthenticationStatus.Registered, result.AccountId);
            }

            return Answered(result.Status);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            return await RejectedAsync(ex).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return await this.FailedSignInAsync(ex).ConfigureAwait(false);
        }
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<AuthenticationOutcome> LoginWithTokenAsync(
        string host,
        ushort tcpPort,
        Bytes32 token,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new AuthenticationOutcome(AuthenticationStatus.InvalidEndpoint);
        }

        if (token.IsZero)
        {
            return new AuthenticationOutcome(AuthenticationStatus.InvalidCredentials);
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(SignInTimeoutMs).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using AuthResult result = await RequestTokenSignInAsync(tcp, reqOpts, token, ct).ConfigureAwait(false);

            if (result.Status == AuthStatus.Ok)
            {
                _connection.IsSignedIn = true;
                _connection.RememberTokenSignIn(host.Trim(), tcpPort, token);
                return new AuthenticationOutcome(AuthenticationStatus.SignedIn, result.AccountId);
            }

            return Answered(result.Status);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            return await RejectedAsync(ex).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return await this.FailedSignInAsync(ex).ConfigureAwait(false);
        }
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<RememberTokenGrant?> RequestRememberTokenAsync(CancellationToken ct = default)
    {
        TcpSession tcp = this.RequireAuthenticatedTcpSession();
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        using PacketScope<RememberTokenRequest> lease = PacketFactory<RememberTokenRequest>.Acquire();
        using RememberTokenResult reply = await tcp.RequestAsync<RememberTokenResult>(
            lease.Value,
            reqOpts,
            predicate: null,
            ct).ConfigureAwait(false);

        RememberTokenGrant? grant = reply.Status == OpStatus.Ok && !reply.Token.IsZero
            ? new RememberTokenGrant(reply.Token, DateTimeOffset.FromUnixTimeSeconds(reply.ExpiresAtUnixSeconds))
            : null;
        reply.Token = Bytes32.Zero; // the pooled reply must not keep the secret
        return grant;
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<PasswordChangeOutcome> ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        string? rememberedUsername,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(currentPassword);
        ArgumentNullException.ThrowIfNull(newPassword);
        PasswordChangeCode code;
        try
        {
            TcpSession tcp = this.RequireAuthenticatedTcpSession();
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(10000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<PasswordChangeRequest> lease = PacketFactory<PasswordChangeRequest>.Acquire();
            lease.Value.CurrentPassword = currentPassword;
            lease.Value.NewPassword = newPassword;
            try
            {
                using PasswordChangeResult reply = await tcp.RequestAsync<PasswordChangeResult>(
                    lease.Value,
                    reqOpts,
                    predicate: null,
                    ct).ConfigureAwait(false);
                code = reply.Code;
            }
            finally
            {
                // The pooled request must not keep the passwords.
                lease.Value.CurrentPassword = string.Empty;
                lease.Value.NewPassword = string.Empty;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[Auth] Password change got no answer: {ex.Message}").ConfigureAwait(false);
            return new PasswordChangeOutcome(null);
        }

        if (code != PasswordChangeCode.Ok)
        {
            return new PasswordChangeOutcome(code);
        }

        // A typed sign-in reconnects with the password, a token one with its token, which the server has just revoked.
        bool byPassword = _connection.LastPassword.Length > 0;
        if (byPassword && newPassword.Length > 0)
        {
            _connection.RememberPasswordSignIn(_connection.ReconnectHost, _connection.ReconnectPort, _connection.LastUsername, newPassword);
        }

        bool byToken = !byPassword && !_connection.LastToken.IsZero;
        if (!byToken && !string.Equals(rememberedUsername, _connection.LastUsername, StringComparison.OrdinalIgnoreCase))
        {
            return new PasswordChangeOutcome(code);
        }

        RememberTokenGrant? grant = null;
        try
        {
            grant = await this.RequestRememberTokenAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException && !ct.IsCancellationRequested)
        {
            // The password is changed all the same; the next start asks for it.
            await Console.Error.WriteLineAsync($"[Auth] No new remembered sign-in: {ex.Message}").ConfigureAwait(false);
        }

        if (byToken && grant is { } issued)
        {
            _connection.RememberTokenSignIn(_connection.ReconnectHost, _connection.ReconnectPort, issued.Token);
        }

        return new PasswordChangeOutcome(code, grant);
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task RevokeRememberTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0 || token.IsZero)
        {
            return;
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(3000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<RememberTokenRevoke> lease = PacketFactory<RememberTokenRevoke>.Acquire();
            lease.Value.Token = token;
            try
            {
                using MutationResult _ = await tcp.RequestAsync<MutationResult>(lease.Value, reqOpts, MutationReplies.RememberTokenRevoke, ct).ConfigureAwait(false);
            }
            finally
            {
                lease.Value.Token = Bytes32.Zero; // the pooled request must not keep the secret
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Best effort: the local copy is deleted regardless, and the token expires on the server by itself.
            await Console.Error.WriteLineAsync($"[Auth] Could not revoke the remembered sign-in: {ex.Message}").ConfigureAwait(false);
        }
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default)
    {
        TcpSession tcp = this.RequireAuthenticatedTcpSession();
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);

        List<CharacterRosterEntry> roster = [];
        using PacketScope<CharacterListRequest> lease = PacketFactory<CharacterListRequest>.Acquire();
        await foreach (CharacterSummary item in tcp.StreamAnsweredAsync<CharacterSummary>(
            lease.Value,
            reqOpts,
            ct).ConfigureAwait(false))
        {
            if (item.IsTerminator || item.CharacterId == Guid.Empty)
            {
                continue;
            }

            _characterNames[item.CharacterId] = item.Name;
            _ = CharacterLook.TryCreate(item.RaceId, item.BodyType, item.AppearanceOptions, out CharacterLook look);
            roster.Add(new CharacterRosterEntry(
                item.CharacterId,
                item.Name,
                item.Power,
                item.ZoneTier,
                item.PositionX,
                item.PositionY,
                look,
                (HeroArchetypeClass)item.ClassId,
                item.Traits));
        }

        return roster;
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<CharacterCreationOutcome> CreateCharacterAsync(
        string characterName,
        CharacterLook look,
        CancellationToken ct = default)
    {
        TcpSession tcp = this.RequireAuthenticatedTcpSession();
        CharacterNameValidationError validationError = CharacterNameRules.Validate(characterName);
        if (validationError == CharacterNameValidationError.Length)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.NameLength);
        }

        if (validationError == CharacterNameValidationError.InvalidCharacters)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.InvalidName);
        }

        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        using PacketScope<CharacterCreate> lease = PacketFactory<CharacterCreate>.Acquire();
        lease.Value.CharacterName = characterName;
        lease.Value.RaceId = look.RaceId;
        lease.Value.BodyType = look.BodyType;
        lease.Value.AppearanceOptions = look.ToOptionArray();

        MutationResult created;
        try
        {
            created = await tcp.RequestAsync<MutationResult>(
                lease.Value,
                reqOpts,
                MutationReplies.CharacterCreate,
                ct).ConfigureAwait(false);
        }
        catch (RequestRejectedException ex)
        {
            return RequestRejections.IsTooFast(ex)
                ? new CharacterCreationOutcome(CharacterCreationStatus.TooFast)
                : new CharacterCreationOutcome(CharacterCreationStatus.Refused, ex.Reason.ToString());
        }
        catch (TimeoutException)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.NoAnswer);
        }

        using MutationResult reply = created;
        if (reply.Status == OpStatus.Ok)
        {
            _lookChosen(look);
            return new CharacterCreationOutcome(CharacterCreationStatus.Created);
        }

        if (reply.Status == OpStatus.Invalid)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.InvalidName);
        }

        if (reply.Status == OpStatus.Conflict)
        {
            return new CharacterCreationOutcome(CharacterCreationStatus.NameTaken);
        }

        return new CharacterCreationOutcome(CharacterCreationStatus.Refused, reply.Status.ToString());
    }

    internal static async Task<AuthResult> RequestPasswordSignInAsync(TcpSession tcp, RequestOptions reqOpts, string username, string password, CancellationToken ct)
    {
        using PacketScope<AuthLogin> lease = PacketFactory<AuthLogin>.Acquire();
        lease.Value.Username = username;
        lease.Value.Password = password;
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        return await tcp.RequestAsync<AuthResult>(lease.Value, reqOpts, predicate: null, ct).ConfigureAwait(false);
    }

    internal static async Task<AuthResult> RequestTokenSignInAsync(TcpSession tcp, RequestOptions reqOpts, Bytes32 token, CancellationToken ct)
    {
        using PacketScope<TokenSignInRequest> lease = PacketFactory<TokenSignInRequest>.Acquire();
        lease.Value.Token = token;
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        try
        {
            return await tcp.RequestAsync<AuthResult>(lease.Value, reqOpts, predicate: null, ct).ConfigureAwait(false);
        }
        finally
        {
            lease.Value.Token = Bytes32.Zero; // the pooled request must not keep the secret
        }
    }

    // Drops the connection that failed. A server that said it is busy is not an error to log.
    private async Task DropFailedConnectionAsync(Exception failure)
    {
        await _connection.TearDownTransportsAsync().ConfigureAwait(false);
        if (failure is not ServerBusyException)
        {
            // The exception text names sockets and addresses: log it for developers, show the player plain words.
            await Console.Error.WriteLineAsync($"[Auth] Connection failed: {failure.Message}").ConfigureAwait(false);
        }
    }

    private async Task<AuthenticationOutcome> FailedSignInAsync(Exception failure)
    {
        await this.DropFailedConnectionAsync(failure).ConfigureAwait(false);
        return failure is ServerBusyException busy
            ? new AuthenticationOutcome(AuthenticationStatus.ServerBusy, RetryAfter: busy.RetryAfter)
            : new AuthenticationOutcome(AuthenticationStatus.Unreachable);
    }

    // A rejected sign-in reached the server: the text says so instead of "unreachable".
    private static async Task<string> DescribeSignInRejectionAsync(RequestRejectedException rejection)
    {
        await Console.Error.WriteLineAsync($"[Auth] Request rejected: {rejection.Reason}").ConfigureAwait(false);
        return RequestRejections.IsTooFast(rejection)
            ? GameText.Get(RequestRejections.TooFastKey)
            : GameText.Format("auth.error_status", new TextArg("status", rejection.Reason.ToString()));
    }

    public TcpSession RequireAuthenticatedTcpSession()
    {
        if (_connection.Tcp is not { IsConnected: true } tcp || !_connection.IsSignedIn)
        {
            throw new InvalidOperationException("Session must connect and authenticate before issuing world requests.");
        }

        return tcp;
    }

    private static string FormatProfileAvailability(ProfileAvailability availability, string profileName) => availability switch
    {
        ProfileAvailability.Online => GameText.Format("server_join.error.online", new TextArg("name", profileName)),
        ProfileAvailability.NameTaken => GameText.Format("server_join.error.name_taken", new TextArg("name", profileName)),
        ProfileAvailability.InvalidName => GameText.Get("auth.invalid_name"),
        ProfileAvailability.ProtocolMismatch => GameText.Get("auth.version_mismatch"),
        ProfileAvailability.Locked => GameText.Get("auth.locked"),
        ProfileAvailability.Available or ProfileAvailability.Registered or _ => string.Empty,
    };

    private static AuthenticationOutcome Answered(AuthStatus status) => status switch
    {
        AuthStatus.InvalidCredentials => new(AuthenticationStatus.InvalidCredentials),
        AuthStatus.AccountExists => new(AuthenticationStatus.AccountExists),
        AuthStatus.Locked => new(AuthenticationStatus.Locked),
        AuthStatus.InvalidInput => new(AuthenticationStatus.InvalidFormat),
        AuthStatus.ProtocolMismatch => new(AuthenticationStatus.VersionMismatch),
        AuthStatus.ServerClosing => new(AuthenticationStatus.ServerClosing),
        AuthStatus.Ok or _ => new(AuthenticationStatus.Refused, Reason: status.ToString()),
    };

    private static async Task<AuthenticationOutcome> RejectedAsync(RequestRejectedException rejection)
    {
        await Console.Error.WriteLineAsync($"[Auth] Request rejected: {rejection.Reason}").ConfigureAwait(false);
        return RequestRejections.IsTooFast(rejection)
            ? new AuthenticationOutcome(AuthenticationStatus.TooFast)
            : new AuthenticationOutcome(AuthenticationStatus.Refused, Reason: rejection.Reason.ToString());
    }

    /// <summary>
    /// The auto-login starter look: the catalog's default, on the first race's body named <paramref name="bodyCode"/>
    /// when it has one (ADR-042).
    /// </summary>
    internal static CharacterLook StarterLook(RaceCatalog? races, string? bodyCode)
    {
        if (races is null)
        {
            return default;
        }

        CharacterLook look = races.DefaultLook();
        BodyTypeDefinition? body = bodyCode is null
            ? null
            : races.Races[0].Bodies.Find(b => string.Equals(b.Code, bodyCode, StringComparison.OrdinalIgnoreCase));
        if (body is null)
        {
            return look;
        }

        Span<byte> options = stackalloc byte[look.OptionCount];
        look.CopyOptionsTo(options);
        return new CharacterLook(look.RaceId, body.Id, options);
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<SystemNotice>(this.OnEnteredElsewhere));

    // The server closes the connection right after this notice. Reconnecting would throw the newer client out in turn,
    // so this one stays down until the player leaves for the title screen. The remembered sign-in is kept.
    private void OnEnteredElsewhere(SystemNotice pkt)
    {
        if (pkt.Kind == SystemNoticeKind.EnteredElsewhere)
        {
            connection.Dismiss();
        }
    }
}
