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
using Carbon.Desktop.Networking.Identity;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public Task<ProfileStatusOutcome> CheckProfileStatusAsync(string host, ushort tcpPort, string profileName, CancellationToken ct = default) =>
        _signIn.CheckProfileStatusAsync(host, tcpPort, profileName, ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> LoginAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) =>
        _signIn.LoginAsync(host, tcpPort, username, password, ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> RegisterAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) =>
        _signIn.RegisterAsync(host, tcpPort, username, password, ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> LoginWithTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default) =>
        _signIn.LoginWithTokenAsync(host, tcpPort, token, ct);

    /// <inheritdoc/>
    public Task<RememberTokenGrant?> RequestRememberTokenAsync(CancellationToken ct = default) =>
        _signIn.RequestRememberTokenAsync(ct);

    /// <inheritdoc/>
    public Task RevokeRememberTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default) =>
        _signIn.RevokeRememberTokenAsync(host, tcpPort, token, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default) =>
        _signIn.ListCharactersAsync(ct);

    /// <inheritdoc/>
    public Task<(bool Succeeded, string Message)> CreateCharacterAsync(string characterName, CharacterLook look, CancellationToken ct = default) =>
        _signIn.CreateCharacterAsync(characterName, look, ct);

    /// <inheritdoc/>
    public async Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default)
    {
        if (characterId == Guid.Empty)
        {
            return (false, GameText.Get("auth.no_character"));
        }

        TcpSession tcp = _signIn.RequireAuthenticatedTcpSession();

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
            _feedback.ClearLocked();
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

            _avatar.CharacterName = _signIn.TryGetCharacterName(characterId, out string? cachedName)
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

        _avatar.CharacterId = characterId;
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
        _avatar.CharacterId = Guid.Empty;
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
            _avatar.CharacterName = string.Empty;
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
            _ = _gameData.Races.Apply(await this.WaitForGameConfigAsync(ct).ConfigureAwait(false));
            CharacterLook starterLook = SignInSession.StarterLook(_gameData.Races.Current, _options.CharacterBodyCode);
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
}
