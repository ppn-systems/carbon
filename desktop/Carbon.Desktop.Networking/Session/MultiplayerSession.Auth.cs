// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Items.Enhancement;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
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
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, this.ClearWorldState, ct).ConfigureAwait(false);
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
            await _connection.TearDownTransportsAsync().ConfigureAwait(false);
            await Console.Error.WriteLineAsync($"[Auth] Profile check failed: {ex.Message}").ConfigureAwait(false);
            return new ProfileStatusOutcome(false, ProfileAvailability.Locked, GameText.Get("auth.server_unreachable"));
        }
    }

    /// <inheritdoc/>
    public async Task<AuthenticationOutcome> LoginAsync(
        string host,
        ushort tcpPort,
        string username,
        string password,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new AuthenticationOutcome(false, GameText.Get("auth.invalid_endpoint"));
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return new AuthenticationOutcome(false, GameText.Get("auth.credentials_required"));
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, this.ClearWorldState, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

            using AuthResult result = await RequestPasswordSignInAsync(tcp, reqOpts, username.Trim(), password, ct).ConfigureAwait(false);

            if (result.Status == AuthStatus.Ok)
            {
                _connection.IsSignedIn = true;
                _connection.RememberPasswordSignIn(host.Trim(), tcpPort, username.Trim(), password);
                return new AuthenticationOutcome(true, GameText.Get("auth.signed_in"), result.AccountId);
            }

            return new AuthenticationOutcome(false, FormatAuthStatus(result.Status));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            return new AuthenticationOutcome(false, await DescribeSignInRejectionAsync(ex).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await _connection.TearDownTransportsAsync().ConfigureAwait(false);

            // The exception text names sockets and addresses: log it for developers, show the player plain words.
            await Console.Error.WriteLineAsync($"[Auth] Connection failed: {ex.Message}").ConfigureAwait(false);
            return new AuthenticationOutcome(false, GameText.Get("auth.server_unreachable"));
        }
    }

    /// <inheritdoc/>
    public async Task<AuthenticationOutcome> RegisterAsync(
        string host,
        ushort tcpPort,
        string username,
        string password,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new AuthenticationOutcome(false, GameText.Get("auth.invalid_endpoint"));
        }

        string trimmedUser = username?.Trim() ?? string.Empty;
        if (trimmedUser.Length < CharacterNameRules.MinLength || trimmedUser.Length > 24)
        {
            return new AuthenticationOutcome(false, GameText.Get("auth.username_length"));
        }

        if (string.IsNullOrEmpty(password) || password.Length < 6 || password.Length > 128)
        {
            return new AuthenticationOutcome(false, GameText.Get("auth.password_length"));
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, this.ClearWorldState, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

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
                return new AuthenticationOutcome(true, GameText.Get("auth.registered"), result.AccountId);
            }

            return new AuthenticationOutcome(false, FormatAuthStatus(result.Status));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            return new AuthenticationOutcome(false, await DescribeSignInRejectionAsync(ex).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await _connection.TearDownTransportsAsync().ConfigureAwait(false);

            // The exception text names sockets and addresses: log it for developers, show the player plain words.
            await Console.Error.WriteLineAsync($"[Auth] Connection failed: {ex.Message}").ConfigureAwait(false);
            return new AuthenticationOutcome(false, GameText.Get("auth.server_unreachable"));
        }
    }

    /// <inheritdoc/>
    public async Task<AuthenticationOutcome> LoginWithTokenAsync(
        string host,
        ushort tcpPort,
        Bytes32 token,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new AuthenticationOutcome(false, GameText.Get("auth.invalid_endpoint"));
        }

        if (token.IsZero)
        {
            return new AuthenticationOutcome(false, GameText.Get("auth.invalid_credentials"));
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, this.ClearWorldState, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using AuthResult result = await RequestTokenSignInAsync(tcp, reqOpts, token, ct).ConfigureAwait(false);

            if (result.Status == AuthStatus.Ok)
            {
                _connection.IsSignedIn = true;
                _connection.RememberTokenSignIn(host.Trim(), tcpPort, token);
                return new AuthenticationOutcome(true, GameText.Get("auth.signed_in"), result.AccountId);
            }

            return new AuthenticationOutcome(false, FormatAuthStatus(result.Status), CredentialsRejected: result.Status == AuthStatus.InvalidCredentials);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            return new AuthenticationOutcome(false, await DescribeSignInRejectionAsync(ex).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await _connection.TearDownTransportsAsync().ConfigureAwait(false);
            await Console.Error.WriteLineAsync($"[Auth] Connection failed: {ex.Message}").ConfigureAwait(false);
            return new AuthenticationOutcome(false, GameText.Get("auth.server_unreachable"));
        }
    }

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public async Task RevokeRememberTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0 || token.IsZero)
        {
            return;
        }

        try
        {
            TcpSession tcp = await _connection.EnsureTcpConnectedAsync(host.Trim(), tcpPort, this.ClearWorldState, ct).ConfigureAwait(false);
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

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default)
    {
        TcpSession tcp = this.RequireAuthenticatedTcpSession();
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);

        List<CharacterRosterEntry> roster = [];
        using PacketScope<CharacterListRequest> lease = PacketFactory<CharacterListRequest>.Acquire();
        await foreach (CharacterSummary item in tcp.StreamAsync<CharacterSummary>(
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

    /// <inheritdoc/>
    public async Task<(bool Succeeded, string Message)> CreateCharacterAsync(
        string characterName,
        CharacterLook look,
        CancellationToken ct = default)
    {
        TcpSession tcp = this.RequireAuthenticatedTcpSession();
        CharacterNameValidationError validationError = CharacterNameRules.Validate(characterName);
        if (validationError == CharacterNameValidationError.Length)
        {
            return (false, GameText.Get("auth.name_length"));
        }

        if (validationError == CharacterNameValidationError.InvalidCharacters)
        {
            return (false, GameText.Get("auth.invalid_name"));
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
            return (false, RequestRejections.IsTooFast(ex)
                ? GameText.Get(RequestRejections.TooFastKey)
                : GameText.Format("auth.create_failed", new TextArg("status", ex.Reason.ToString())));
        }

        using MutationResult reply = created;
        if (reply.Status == OpStatus.Ok)
        {
            _local.Look = look;
            return (true, GameText.Format("auth.character_created", new TextArg("name", characterName)));
        }

        if (reply.Status == OpStatus.Invalid)
        {
            return (false, GameText.Get("auth.invalid_name"));
        }

        if (reply.Status == OpStatus.Conflict)
        {
            return (false, GameText.Get("auth.name_taken"));
        }

        return (false, GameText.Format("auth.create_failed", new TextArg("status", reply.Status.ToString())));
    }

    /// <inheritdoc/>
    public async Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default)
    {
        if (characterId == Guid.Empty)
        {
            return (false, GameText.Get("auth.no_character"));
        }

        TcpSession tcp = this.RequireAuthenticatedTcpSession();

        // Gameplay tables come only from the server (ADR-014): never enter the world on stale or missing config.
        try
        {
            using CancellationTokenSource configTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            configTimeout.CancelAfter(SessionConfigSync.ConfigSyncTimeoutMs);
            _ = await this.WaitForGameConfigAsync(configTimeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (false, GameText.Get("auth.config_timeout"));
        }
        catch (InvalidOperationException ex)
        {
            return (false, ex.Message);
        }

        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

        using PacketScope<CharacterSelect> selectLease = PacketFactory<CharacterSelect>.Acquire();
        selectLease.Value.CharacterId = characterId;
        if (look is CharacterLook desiredLook)
        {
            selectLease.Value.HasLook = true;
            selectLease.Value.RaceId = desiredLook.RaceId;
            selectLease.Value.BodyType = desiredLook.BodyType;
            selectLease.Value.AppearanceOptions = desiredLook.ToOptionArray();
        }
        else
        {
            selectLease.Value.HasLook = false;
            selectLease.Value.RaceId = 0;
            selectLease.Value.BodyType = 0;
            selectLease.Value.AppearanceOptions = [];
        }

        // Clear any stale entities before sending CharacterSelect so initial EntitySpawn packets arriving
        // concurrently with CharacterEnterWorld are not wiped by the post-await continuation.
        lock (_world.Gate)
        {
            _world.ClearEntities();
            _cachedRemoteViews = [];
            _remoteViewsDirty = true;
        }

        // Titles and progress are pushed before the reply too.
        _achievements.Reset();

        CharacterEnterWorld entered;
        try
        {
            entered = await tcp.RequestAsync<CharacterEnterWorld>(
                selectLease.Value,
                reqOpts,
                predicate: null,
                ct).ConfigureAwait(false);
        }
        catch (RequestRejectedException ex)
        {
            return (false, RequestRejections.IsTooFast(ex)
                ? GameText.Get(RequestRejections.TooFastKey)
                : GameText.Format("auth.enter_failed", new TextArg("status", ex.Reason.ToString())));
        }

        using CharacterEnterWorld enter = entered;
        if (enter.Status != OpStatus.Ok)
        {
            return (false, GameText.Format("auth.enter_failed", new TextArg("status", enter.Status.ToString())));
        }

        lock (_world.Gate)
        {
            _combatEvents.Clear();
            _propImpactEvents.Clear();
            _strikeImpactEvents.Clear();
            _itemBreakEvents.Clear();
            _hudNotifications.Clear();
            this.ApplyLocalCharacterEntryLocked(enter, resetNeedsAndWallet: true);
            _forge.ResetLocked();
            _luckyWheel.ResetLocked();
            _inventoryLoaded = false;
            _localFacingDir = new Vector2(0f, 1f);
            _localHitFlashTimer = 0f;
            _damageVignetteTimer = 0f;
            _localStatusEffects = [];
            _currentAction = ActionState.None;
            _combo.Reset();

            _activeCharacterName = _characterNames.TryGetValue(characterId, out string? cachedName)
                ? cachedName
                : _options.CharacterName;

            Vector2 initialPos = new(enter.PositionX, enter.PositionY);
            this.InitializeZoneWorldLocked(
                enter.WorldId,
                enter.WorldKind,
                enter.GeneratorKind,
                enter.WorldSeed,
                enter.Frequency,
                initialPos);
        }

        _activeCharacterId = characterId;
        _connection.OnEnteredWorld();

        await this.FetchInventorySnapshotAsync(tcp, reqOpts, ct).ConfigureAwait(false);
        this.RequestMissingChunkDeltasAround(new Vector2(enter.PositionX, enter.PositionY));
        _ = _bounties.TryQuery();
        _connection.ScheduleUdpReconnect(1.5f);
        await _connection.TryOpenAuthenticatedUdpAsync(tcp, ct).ConfigureAwait(false);

        return (true, GameText.Get("auth.entered"));
    }

    /// <inheritdoc/>
    public async Task LogoutAsync(CancellationToken ct = default)
    {
        _connection.DisableAutoReconnect();
        _activeCharacterId = Guid.Empty;
        _connection.ForgetCredentials();

        await _connection.AcquireConnectGateAsync(ct).ConfigureAwait(false);
        try
        {
            await _connection.StopForLogoutLockedAsync().ConfigureAwait(false);

            TcpSession? tcp = _connection.Tcp;
            if (tcp is { IsConnected: true } && _connection.IsSignedIn)
            {
                try
                {
                    RequestOptions reqOpts = RequestOptions.Default.WithTimeout(2000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
                    using PacketScope<AuthLogout> lease = PacketFactory<AuthLogout>.Acquire();
                    using MutationResult _ = await tcp.RequestAsync<MutationResult>(lease.Value, reqOpts, MutationReplies.Logout, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // Best-effort server logout before clearing local world state.
                }
            }

            this.ClearWorldState();
            _connection.IsSignedIn = false;
            _activeCharacterName = string.Empty;
        }
        finally
        {
            _connection.ReleaseConnectGate();
        }
    }

    /// <inheritdoc/>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        AuthenticationOutcome loginOutcome = await this.LoginAsync(
            _options.ServerHost,
            _options.ServerTcpPort,
            _options.Username,
            _options.Password,
            ct).ConfigureAwait(false);

        if (!loginOutcome.Succeeded)
        {
            AuthenticationOutcome regOutcome = await this.RegisterAsync(
                _options.ServerHost,
                _options.ServerTcpPort,
                _options.Username,
                _options.Password,
                ct).ConfigureAwait(false);

            if (!regOutcome.Succeeded)
            {
                throw new InvalidOperationException($"Auto authentication failed: {loginOutcome.Message} / {regOutcome.Message}");
            }
        }

        IReadOnlyList<CharacterRosterEntry> roster = await this.ListCharactersAsync(ct).ConfigureAwait(false);
        Guid selectedCharacterId;
        if (roster.Count > 0)
        {
            selectedCharacterId = roster[0].CharacterId;
        }
        else
        {
            // The starter look is the creator's default from the server's races.json (ADR-042).
            _ = _races.Apply(await this.WaitForGameConfigAsync(ct).ConfigureAwait(false));
            CharacterLook starterLook = StarterLook(_races.Current, _options.CharacterBodyCode);
            (bool created, string createMsg) = await this.CreateCharacterAsync(_options.CharacterName, starterLook, ct: ct).ConfigureAwait(false);
            if (!created)
            {
                throw new InvalidOperationException($"Failed to create starter character: {createMsg}");
            }

            IReadOnlyList<CharacterRosterEntry> updated = await this.ListCharactersAsync(ct).ConfigureAwait(false);
            if (updated.Count == 0)
            {
                throw new InvalidOperationException("Character list remained empty after creation.");
            }

            selectedCharacterId = updated[0].CharacterId;
        }

        (bool entered, string enterMsg) = await this.EnterWorldAsync(selectedCharacterId, ct: ct).ConfigureAwait(false);
        if (!entered)
        {
            throw new InvalidOperationException(enterMsg);
        }
    }

    private static async Task<AuthResult> RequestPasswordSignInAsync(TcpSession tcp, RequestOptions reqOpts, string username, string password, CancellationToken ct)
    {
        using PacketScope<AuthLogin> lease = PacketFactory<AuthLogin>.Acquire();
        lease.Value.Username = username;
        lease.Value.Password = password;
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        return await tcp.RequestAsync<AuthResult>(lease.Value, reqOpts, predicate: null, ct).ConfigureAwait(false);
    }

    private static async Task<AuthResult> RequestTokenSignInAsync(TcpSession tcp, RequestOptions reqOpts, Bytes32 token, CancellationToken ct)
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

    // A rejected sign-in reached the server: the text says so instead of "unreachable".
    private static async Task<string> DescribeSignInRejectionAsync(RequestRejectedException rejection)
    {
        await Console.Error.WriteLineAsync($"[Auth] Request rejected: {rejection.Reason}").ConfigureAwait(false);
        return RequestRejections.IsTooFast(rejection)
            ? GameText.Get(RequestRejections.TooFastKey)
            : GameText.Format("auth.error_status", new TextArg("status", rejection.Reason.ToString()));
    }

    private TcpSession RequireAuthenticatedTcpSession()
    {
        if (_connection.Tcp is not { IsConnected: true } tcp || !_connection.IsSignedIn)
        {
            throw new InvalidOperationException("Session must connect and authenticate before issuing world requests.");
        }

        return tcp;
    }

    private async Task FetchInventorySnapshotAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        lock (_world.Gate)
        {
            _inventoryLoaded = false;
            _inventory.Clear();
            this.PublishInventorySlotsLocked();
        }

        try
        {
            using PacketScope<InventoryRequest> lease = PacketFactory<InventoryRequest>.Acquire();
            await foreach (InventorySlotItem item in tcp.StreamAsync<InventorySlotItem>(
                lease.Value,
                reqOpts,
                ct).ConfigureAwait(false))
            {
                if (item.IsTerminator || item.SlotIndex >= _inventory.Capacity)
                {
                    continue;
                }

                ItemSlot rawSlot = new(
                    item.ItemId,
                    item.Count,
                    0UL,
                    item.Durability,
                    FreshnessSeconds: item.FreshnessSeconds,
                    Enchantments: new ItemEnchantments(item.EnchantLines, item.EnchantCount),
                    Sockets: new ItemSockets(item.Sockets));
                ItemSlot hydrated = ItemEnhancementPolicy.WithUpgradeLevel(in rawSlot, item.UpgradeLevel);
                lock (_world.Gate)
                {
                    _inventory.SetSlot(item.SlotIndex, in hydrated);
                    this.PublishInventorySlotsLocked();
                }
            }
        }
        finally
        {
            lock (_world.Gate)
            {
                _inventoryLoaded = true;
            }
        }
    }

    private static string FormatProfileAvailability(ProfileAvailability availability, string profileName) => availability switch
    {
        ProfileAvailability.Online => GameText.Format("server_join.error.online", new TextArg("name", profileName)),
        ProfileAvailability.NameTaken => GameText.Format("server_join.error.name_taken", new TextArg("name", profileName)),
        ProfileAvailability.InvalidName => GameText.Get("auth.invalid_name"),
        ProfileAvailability.ProtocolMismatch => GameText.Get("auth.version_mismatch"),
        ProfileAvailability.Locked => GameText.Get("auth.banned"),
        ProfileAvailability.Available or ProfileAvailability.Registered or _ => string.Empty,
    };

    private static string FormatAuthStatus(AuthStatus status) => status switch
    {
        AuthStatus.InvalidCredentials => GameText.Get("auth.invalid_credentials"),
        AuthStatus.AccountExists => GameText.Get("auth.username_exists"),
        AuthStatus.Locked => GameText.Get("auth.banned"),
        AuthStatus.InvalidInput => GameText.Get("auth.invalid_format"),
        AuthStatus.ProtocolMismatch => GameText.Get("auth.version_mismatch"),
        AuthStatus.Ok => GameText.Format("auth.error_status", new TextArg("status", status.ToString())),
        _ => GameText.Format("auth.error_status", new TextArg("status", status.ToString())),
    };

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
}
