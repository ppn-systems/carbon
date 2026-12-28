// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common.Sidecar;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Processes line-oriented singleplayer sidecar control commands (the pause, Allow Cheats and GameMode toggles) received
/// over redirected <c>stdin</c> (ADR-064 / ADR-065 / ADR-078 / ADR-199).
/// </summary>
internal sealed class SingleplayerControlChannel
{
    private readonly ISingleplayerCheatsOverride _cheatsOverride;
    private readonly ICommandTreeSynchronizer _treeSynchronizer;
    private readonly ILogger _logger;
    private readonly IWorldAdminService? _world;
    private readonly GameMode _defaultGameMode;
    private readonly WorldPause? _pause;
    private readonly bool _cheatsNever;

    public SingleplayerControlChannel(
        ISingleplayerCheatsOverride cheatsOverride,
        ICommandTreeSynchronizer treeSynchronizer,
        ILogger logger,
        IWorldAdminService? world = null,
        GameMode defaultGameMode = GameMode.Survival,
        WorldPause? pause = null,
        bool cheatsNever = false)
    {
        _cheatsOverride = cheatsOverride ?? throw new ArgumentNullException(nameof(cheatsOverride));
        _treeSynchronizer = treeSynchronizer ?? throw new ArgumentNullException(nameof(treeSynchronizer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _world = world;
        _defaultGameMode = defaultGameMode;
        _pause = pause;
        _cheatsNever = cheatsNever;
    }

    public void HandleLine(string rawLine)
    {
        if (SidecarControlCommand.TryParsePause(rawLine, out bool paused))
        {
            _pause?.Request(paused);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Singleplayer parent asked for the world to {Wish}.", paused ? "pause" : "go on");
            }

            return;
        }

        if (SidecarControlCommand.TryParseCheats(rawLine, out bool enableCheats))
        {
            // ADR-202 D8: a world of one life never takes them, whoever asks.
            if (enableCheats && _cheatsNever)
            {
                _logger.LogWarning("Rejected singleplayer CHEATS on: a world of one life never allows cheats.");
                return;
            }

            List<ulong> affected = [];
            _ = _cheatsOverride.SetSingleplayerAllowCheats(enableCheats, affected);
            for (int i = 0; i < affected.Count; i++)
            {
                _treeSynchronizer.SyncCommandTreeToConnection(affected[i], string.Empty);
            }

            _ = _world?.EnforceSingleplayerGameModePolicy(enableCheats, _defaultGameMode);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Singleplayer Allow Cheats toggled to {Enabled} ({Count} active sessions updated).",
                    enableCheats,
                    affected.Count);
            }

            return;
        }

        if (SidecarControlCommand.TryParseGameMode(rawLine, out GameMode requestedMode))
        {
            // ADR-202 D8: asked of the rule itself, not left to the cheats never having been switched on.
            if (_cheatsNever || !_cheatsOverride.IsSingleplayerAllowCheatsEnabled)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.LogWarning("Rejected singleplayer GAMEMODE change to {Mode}: cheats are not allowed here.", requestedMode);
                }

                return;
            }

            _ = _world?.EnforceSingleplayerGameModePolicy(allowCheats: true, _defaultGameMode, requestedMode);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Singleplayer GameMode switched to {Mode}.", requestedMode);
            }
        }
    }
}
