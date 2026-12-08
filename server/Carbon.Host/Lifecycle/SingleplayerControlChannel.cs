// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Processes line-oriented singleplayer sidecar control commands (such as live Allow Cheats toggles) received over
/// redirected <c>stdin</c> (ADR-064 / ADR-065).
/// </summary>
internal sealed class SingleplayerControlChannel
{
    private readonly ISingleplayerCheatsOverride _cheatsOverride;
    private readonly ICommandTreeSynchronizer _treeSynchronizer;
    private readonly ILogger _logger;

    public SingleplayerControlChannel(
        ISingleplayerCheatsOverride cheatsOverride,
        ICommandTreeSynchronizer treeSynchronizer,
        ILogger logger)
    {
        _cheatsOverride = cheatsOverride ?? throw new ArgumentNullException(nameof(cheatsOverride));
        _treeSynchronizer = treeSynchronizer ?? throw new ArgumentNullException(nameof(treeSynchronizer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void HandleLine(string rawLine)
    {
        if (!SidecarControlCommand.TryParseCheats(rawLine, out bool enableCheats))
        {
            return;
        }

        List<ulong> affected = [];
        _ = _cheatsOverride.SetSingleplayerAllowCheats(enableCheats, affected);
        for (int i = 0; i < affected.Count; i++)
        {
            _treeSynchronizer.SyncCommandTreeToConnection(affected[i], string.Empty);
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Singleplayer Allow Cheats toggled to {Enabled} ({Count} active sessions updated).",
                enableCheats,
                affected.Count);
        }
    }
}
