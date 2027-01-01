// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common.Sidecar;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Lifecycle.Singleplayer;

/// <summary>
/// The requests of a local world's owner: the door to the local network, the pause, Allow Cheats and GameMode
/// (ADR-064 / ADR-065 / ADR-078 / ADR-199 / ADR-203).
/// </summary>
internal sealed class LocalWorldControls : ILocalWorldRequests
{
    private readonly ISingleplayerCheatsOverride _cheatsOverride;
    private readonly ICommandTreeSynchronizer _treeSynchronizer;
    private readonly ILogger _logger;
    private readonly IWorldAdminService? _world;
    private readonly GameMode _defaultGameMode;
    private readonly WorldPause? _pause;
    private readonly LocalNetworkControl? _network;
    private readonly bool _cheatsNever;

    public LocalWorldControls(
        ISingleplayerCheatsOverride cheatsOverride,
        ICommandTreeSynchronizer treeSynchronizer,
        ILogger logger,
        IWorldAdminService? world = null,
        SidecarWorldTerms terms = default,
        WorldPause? pause = null,
        LocalNetworkControl? network = null)
    {
        _cheatsOverride = cheatsOverride ?? throw new ArgumentNullException(nameof(cheatsOverride));
        _treeSynchronizer = treeSynchronizer ?? throw new ArgumentNullException(nameof(treeSynchronizer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _world = world;
        _defaultGameMode = terms.DefaultGameMode;
        _pause = pause;
        _network = network;
        _cheatsNever = terms.CheatsNever;
    }

    /// <inheritdoc/>
    public void SetLanOpen(bool open)
    {
        if (open)
        {
            _network?.Open();
        }
        else
        {
            _network?.Close();
        }
    }

    /// <inheritdoc/>
    public void SendOut(string guest) => _network?.SendOut(guest);

    /// <inheritdoc/>
    public void SetPaused(bool paused)
    {
        _pause?.Request(paused);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Singleplayer parent asked for the world to {Wish}.", paused ? "pause" : "go on");
        }
    }

    /// <inheritdoc/>
    public void SetCheats(bool allowed)
    {
        // ADR-202 D8: a world of one life never takes them, whoever asks.
        if (allowed && _cheatsNever)
        {
            _logger.LogWarning("Rejected singleplayer CHEATS on: a world of one life never allows cheats.");
            return;
        }

        List<ulong> affected = [];
        _ = _cheatsOverride.SetSingleplayerAllowCheats(allowed, affected);
        for (int i = 0; i < affected.Count; i++)
        {
            _treeSynchronizer.SyncCommandTreeToConnection(affected[i], string.Empty);
        }

        _ = _world?.EnforceSingleplayerGameModePolicy(allowed, _defaultGameMode);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Singleplayer Allow Cheats toggled to {Enabled} ({Count} active sessions updated).",
                allowed,
                affected.Count);
        }
    }

    /// <inheritdoc/>
    public void SetGameMode(GameMode mode)
    {
        // ADR-202 D8: asked of the rule itself, not left to the cheats never having been switched on.
        if (_cheatsNever || !_cheatsOverride.IsSingleplayerAllowCheatsEnabled)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Rejected singleplayer GAMEMODE change to {Mode}: cheats are not allowed here.", mode);
            }

            return;
        }

        _ = _world?.EnforceSingleplayerGameModePolicy(allowCheats: true, _defaultGameMode, mode);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Singleplayer GameMode switched to {Mode}.", mode);
        }
    }
}
