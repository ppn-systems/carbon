// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Achievements;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Storage;
using Carbon.Maps.Generators;
using Carbon.Simulation.World;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// How the local character gets into a world and back into it: the first entry, the reconnect after a lost connection
/// and the transfer to another zone.
/// </summary>
internal sealed class WorldEntrySession : SessionFeature
{
    /// <summary>How long the player waits for the server to let them in before being told and offered another try.</summary>
    private const int AnswerTimeoutMs = 15_000;

    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly ServerClock _clock;
    private readonly ServerConnection _connection;
    private readonly CharacterRoster _roster;
    private readonly GameConfigSession _gameData;
    private readonly ZoneWorldSession _zone;
    private readonly MovementSession _movement;
    private readonly PendingCorrection _correction;
    private readonly InventorySession _inventory;
    private readonly LocomotionSession _locomotion;
    private readonly RemoteEntitySession _remotes;
    private readonly LocalActionState _action;
    private readonly StatusEffectSession _statusEffects;
    private readonly ForgeSession _forge;
    private readonly LuckyWheelSession _luckyWheel;
    private readonly SessionFeedback _feedback;
    private readonly EnvironmentSession _sky;
    private readonly AchievementSession _achievements;
    private readonly BountySession _bounties;
    private readonly ChestSession _chest;
    private readonly TowerSession _tower;
    private readonly string _fallbackCharacterName;
    private readonly Action _leaveZone;

    /// <summary>Initializes the way into a world.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="local">The local player's stats.</param>
    /// <param name="clock">The server clock.</param>
    /// <param name="connection">The transports and sign-in state.</param>
    /// <param name="roster">The names of the account's characters.</param>
    /// <param name="gameData">The synced catalogs.</param>
    /// <param name="zone">The zone's chunk world.</param>
    /// <param name="movement">The predicted movement.</param>
    /// <param name="correction">The server's correction still to replay.</param>
    /// <param name="inventory">The bag.</param>
    /// <param name="locomotion">Stamina.</param>
    /// <param name="remotes">The other entities.</param>
    /// <param name="action">The player's pose.</param>
    /// <param name="statusEffects">The effects on the player.</param>
    /// <param name="forge">The anvil's results.</param>
    /// <param name="luckyWheel">The wheel's results.</param>
    /// <param name="feedback">Where events and notices go.</param>
    /// <param name="sky">Weather and time of day.</param>
    /// <param name="achievements">Titles and progress.</param>
    /// <param name="bounties">The bounty board.</param>
    /// <param name="chest">The open chest.</param>
    /// <param name="tower">The tower arena.</param>
    /// <param name="fallbackCharacterName">The name shown when the roster has none.</param>
    /// <param name="leaveZone">Tells the features that the zone is being left.</param>
    public WorldEntrySession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        ServerClock clock,
        ServerConnection connection,
        CharacterRoster roster,
        GameConfigSession gameData,
        ZoneWorldSession zone,
        MovementSession movement,
        PendingCorrection correction,
        InventorySession inventory,
        LocomotionSession locomotion,
        RemoteEntitySession remotes,
        LocalActionState action,
        StatusEffectSession statusEffects,
        ForgeSession forge,
        LuckyWheelSession luckyWheel,
        SessionFeedback feedback,
        EnvironmentSession sky,
        AchievementSession achievements,
        BountySession bounties,
        ChestSession chest,
        TowerSession tower,
        string fallbackCharacterName,
        Action leaveZone)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _gameData = gameData ?? throw new ArgumentNullException(nameof(gameData));
        _zone = zone ?? throw new ArgumentNullException(nameof(zone));
        _movement = movement ?? throw new ArgumentNullException(nameof(movement));
        _correction = correction ?? throw new ArgumentNullException(nameof(correction));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _remotes = remotes ?? throw new ArgumentNullException(nameof(remotes));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _forge = forge ?? throw new ArgumentNullException(nameof(forge));
        _luckyWheel = luckyWheel ?? throw new ArgumentNullException(nameof(luckyWheel));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _sky = sky ?? throw new ArgumentNullException(nameof(sky));
        _achievements = achievements ?? throw new ArgumentNullException(nameof(achievements));
        _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));
        _chest = chest ?? throw new ArgumentNullException(nameof(chest));
        _tower = tower ?? throw new ArgumentNullException(nameof(tower));
        _fallbackCharacterName = fallbackCharacterName ?? throw new ArgumentNullException(nameof(fallbackCharacterName));
        _leaveZone = leaveZone ?? throw new ArgumentNullException(nameof(leaveZone));
    }

    /// <summary>Selects a character and builds the world the server puts it in.</summary>
    public async Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default)
    {
        if (characterId == Guid.Empty)
        {
            return (false, GameText.Get("auth.no_character"));
        }

        TcpSession tcp = _connection.RequireSignedInTcp();

        // Gameplay tables come only from the server (ADR-014): never enter the world on stale or missing config.
        try
        {
            using CancellationTokenSource configTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            configTimeout.CancelAfter(SessionConfigSync.ConfigSyncTimeoutMs);
            _ = await _gameData.Config.WaitForGameConfigAsync(configTimeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (false, GameText.Get("auth.config_timeout"));
        }
        catch (InvalidOperationException ex)
        {
            return (false, ex.Message);
        }

        using CancellationTokenSource answered = CancellationTokenSource.CreateLinkedTokenSource(ct);
        answered.CancelAfter(AnswerTimeoutMs);
        try
        {
            return await this.EnterAsync(tcp, characterId, look, answered.Token, ct).ConfigureAwait(false);
        }
        catch (RequestRejectedException ex)
        {
            return (false, RequestRejections.EnterFailureText(ex));
        }
        catch (Exception ex) when (ex is TimeoutException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            // Trying again is safe when the server admitted the character after all: entering replaces that session.
            return (false, GameText.Get("auth.no_answer"));
        }
    }

    // answered ends the whole entry at its deadline; ct is the caller's own, for what follows once the player is in.
    private async Task<(bool Succeeded, string Message)> EnterAsync(
        TcpSession tcp, Guid characterId, CharacterLook? look, CancellationToken answered, CancellationToken ct)
    {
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
        // concurrently with CharacterEnterWorld are not wiped by the post-await continuation. The same holds for the
        // wallet and needs, which the server pushes on entry.
        lock (_world.Gate)
        {
            _world.ClearEntities();
            _remotes.InvalidateLocked();
            _local.ResetWalletAndNeeds();
        }

        // Titles, progress and the effects on the character are pushed before the reply too.
        _achievements.Reset();
        _statusEffects.Clear();

        using CharacterEnterWorld enter = await tcp.RequestAsync<CharacterEnterWorld>(
            selectLease.Value,
            reqOpts.WithTimeout(AnswerTimeoutMs),
            predicate: null,
            answered).ConfigureAwait(false);
        if (enter.Status != OpStatus.Ok)
        {
            // ADR-124 D6: another character of the account is still in the world, or a save is on its way.
            return (false, enter.Status == OpStatus.Conflict
                ? GameText.Get("auth.enter_busy")
                : GameText.Format("auth.enter_failed", new TextArg("status", enter.Status.ToString())));
        }

        lock (_world.Gate)
        {
            _feedback.ClearLocked();
            this.ApplyLocalCharacterEntryLocked(enter);
            _forge.ResetLocked();
            _luckyWheel.ResetLocked();
            _inventory.ResetLocked(); // another character's bag, or none
            _action.Facing = new Vector2(0f, 1f);
            _action.Reset();
            _action.ResetCombo();

            _avatar.CharacterId = characterId;
            _avatar.CharacterName = _roster.TryGetCharacterName(characterId, out string? cachedName)
                ? cachedName
                : _fallbackCharacterName;

            Vector2 initialPos = new(enter.PositionX, enter.PositionY);
            _zone.InitializeZoneWorldLocked(
                enter.WorldId,
                enter.WorldKind,
                enter.GeneratorKind,
                enter.WorldSeed,
                enter.Frequency,
                initialPos);
        }

        await _inventory.FetchSnapshotAsync(tcp, reqOpts, answered).ConfigureAwait(false);
        _zone.RequestMissingChunkDeltasAround(new Vector2(enter.PositionX, enter.PositionY));
        _ = _bounties.TryQuery();
        await _connection.HeroEnteredAsync(tcp, ct).ConfigureAwait(false);

        return (true, GameText.Get("auth.entered"));
    }

    /// <summary>
    /// Returns the character to the world it was in, over a link a reconnect signed in on.
    /// </summary>
    /// <returns>Whether the server let it in.</returns>
    public async Task<bool> RejoinAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        using PacketScope<CharacterSelect> selectLease = PacketFactory<CharacterSelect>.Acquire();
        selectLease.Value.CharacterId = _avatar.CharacterId;

        // Both are pushed again on entry, possibly before the reply.
        lock (_world.Gate)
        {
            _world.ClearEntities();
            _remotes.InvalidateLocked();
            _local.ResetWalletAndNeeds();
        }

        _achievements.Reset();

        using CharacterEnterWorld enter = await tcp.RequestAsync<CharacterEnterWorld>(
            selectLease.Value,
            reqOpts,
            predicate: null,
            ct).ConfigureAwait(false);

        if (enter.Status != OpStatus.Ok)
        {
            return false;
        }

        this.ApplyReconnectedWorldState(enter);
        // Outside the reconnect's deadline and gate: it asks again until the bag is complete.
        _ = _inventory.RefillAsync(tcp, reqOpts, _connection.LinkToken);

        _zone.RequestMissingChunkDeltasAround(new Vector2(enter.PositionX, enter.PositionY));
        _ = _bounties.TryQuery();
        return true;
    }

    private void ApplyLocalCharacterEntryLocked(CharacterEnterWorld enter)
    {
        _ = _world.RemoteEntities.Remove(enter.PlayerNetworkId);
        _world.MonsterDeaths.Clear();
        _ = _world.AdvanceGeneration();
        _zone.ResetRequests();
        _world.DirtyChunks.Clear();
        _world.ChangedMapChunks.Clear();
        _world.ChangedMeshChunks.Clear();
        _world.ChangedTileChunks.Clear();
        _movement.RestartLocked();
        _clock.Time = enter.TickRate > 0 ? enter.ServerTick / (double)enter.TickRate : 0.0;
        _correction.Consume();
        _avatar.VisualOffset = Vector2.Zero;
        _inventory.SelectedSlot = enter.SelectedHotbarSlot < 9 ? enter.SelectedHotbarSlot : (byte)0;
        _locomotion.Stamina.Reset(enter.CurrentStamina);
        _local.ApplyEnterWorld(enter);
        _remotes.ResetLocked();
        _avatar.TileSize = enter.TileSize > 0f ? enter.TileSize : 32f;
        _clock.TickRate = enter.TickRate > 0 ? enter.TickRate : (ushort)30;
        _avatar.NetworkId = enter.PlayerNetworkId;
    }

    private void ApplyReconnectedWorldState(CharacterEnterWorld enter)
    {
        lock (_world.Gate)
        {
            this.ApplyLocalCharacterEntryLocked(enter);

            // The world swap runs on the main thread, before the chunk deltas requested next (same FIFO inbox), so the
            // renderer never sees ChunkWorld2D/WorldSimulation replaced mid-frame (audit TS-2). Only plain values are
            // captured: `enter` is a pooled packet disposed when the reconnect returns.
            Vector2 rejoinPos = new(enter.PositionX, enter.PositionY);
            _world.Post(WorldInboxEvent.ForRejoin(
                rejoinPos, enter.WorldSeed, enter.Frequency, enter.WorldId, enter.WorldKind, enter.GeneratorKind));
        }
    }

    /// <summary>Rebuilds or re-centres the world after a reconnect; runs under the inbox drain.</summary>
    public void RebuildWorldForRejoin(in WorldInboxEvent evt)
    {
        // The server may have put the character elsewhere meanwhile: out of a guild war, a tower or a rift.
        string worldId = string.IsNullOrWhiteSpace(evt.WorldId) ? "skyhaven" : evt.WorldId;
        string generatorKind = string.IsNullOrWhiteSpace(evt.GeneratorKind) ? "skyhaven" : evt.GeneratorKind;
        Vector2 rejoinPos = evt.RejoinPosition;
        lock (_world.Gate)
        {
            if (_world.ChunkWorld is not null &&
                _world.Simulation is not null &&
                _world.Simulation.Entities.IsAlive(_avatar.Entity) &&
                _world.Seed == evt.WorldSeed &&
                string.Equals(_world.Id, worldId, StringComparison.Ordinal) &&
                string.Equals(_world.GeneratorKind, generatorKind, StringComparison.Ordinal))
            {
                _world.Simulation.BindNetworkIdentity(_avatar.Entity, _avatar.NetworkId);
                _world.Simulation.Entities.GetTransform(_avatar.Entity).Position = rejoinPos;
                _world.Simulation.EnqueueCommand(SimulationCommand.Teleport(_avatar.Entity, rejoinPos));
                _zone.RecentreLocked(rejoinPos);
            }
            else
            {
                _zone.InitializeZoneWorldLocked(worldId, evt.WorldKind, generatorKind, evt.WorldSeed, evt.Frequency, rejoinPos);
            }
        }
    }

    /// <summary>Clears the zone being left and queues the move to the next one; runs on the network thread.</summary>
    public void OnWorldZoneTransfer(WorldZoneTransfer transfer)
    {
        _leaveZone();
        if (!string.Equals(transfer.WorldId, WorldGeneratorFactory.TowerKind, StringComparison.Ordinal))
        {
            _tower.LeaveArena();
        }

        int generation;
        lock (_world.Gate)
        {
            _avatar.NetworkId = transfer.PlayerNetworkId;
            _world.ClearEntities();
            _remotes.InvalidateLocked();
            generation = _world.AdvanceGeneration();
        }

        Vector2 pos = new(transfer.PositionX, transfer.PositionY);
        _world.Post(WorldInboxEvent.ForZoneTransfer(
            transfer.PlayerNetworkId,
            transfer.WorldId,
            transfer.WorldKind,
            transfer.GeneratorKind,
            transfer.WorldSeed,
            transfer.Frequency,
            pos,
            transfer.ServerTick,
            generation));
    }

    /// <summary>Builds the next zone's world; runs under the inbox drain.</summary>
    public void ApplyZoneTransfer(in WorldInboxEvent evt)
    {
        lock (_world.Gate)
        {
            _avatar.NetworkId = evt.PlayerNetworkId;
            if (evt.WorldGeneration == 0)
            {
                _world.ClearEntities();
                _ = _world.AdvanceGeneration();
            }
            else
            {
                _ = _world.RemoteEntities.Remove(evt.PlayerNetworkId);
                _world.MonsterDeaths.Clear();
            }

            _remotes.InvalidateLocked();
            _zone.ResetRequests();
            _world.DirtyChunks.Clear();
            _world.ChangedMapChunks.Clear();
            _world.ChangedMeshChunks.Clear();
            _world.ChangedTileChunks.Clear();
            _correction.Discard();
            if (evt.ServerTick > 0UL && _clock.TickRate > 0)
            {
                _clock.Time = evt.ServerTick / (double)_clock.TickRate;
            }

            _sky.DropOlderThan(evt.ServerTick);

            _zone.InitializeZoneWorldLocked(
                evt.WorldId ?? "skyhaven",
                evt.WorldKind,
                evt.GeneratorKind ?? "skyhaven",
                evt.WorldSeed,
                evt.Frequency,
                evt.RejoinPosition);
        }

        _chest.Close();
        _chest.ForgetWatch();
        _zone.RequestMissingChunkDeltasAround(evt.RejoinPosition);
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<WorldZoneTransfer>(this.OnWorldZoneTransfer));
}
