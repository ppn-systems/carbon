// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Runtime.Lifecycle.Singleplayer;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Reads the line-oriented singleplayer sidecar control commands received over redirected <c>stdin</c> into the calls of
/// the local world (ADR-064).
/// </summary>
internal sealed class SingleplayerControlChannel(ILocalWorldRequests world)
{
    private readonly ILocalWorldRequests _world = world ?? throw new ArgumentNullException(nameof(world));

    public void HandleLine(string rawLine)
    {
        if (SidecarControlCommand.TryParseLan(rawLine, out bool open))
        {
            _world.SetLanOpen(open);
        }
        else if (SidecarControlCommand.TryParseSendOut(rawLine, out string guest))
        {
            _world.SendOut(guest);
        }
        else if (SidecarControlCommand.TryParsePause(rawLine, out bool paused))
        {
            _world.SetPaused(paused);
        }
        else if (SidecarControlCommand.TryParseCheats(rawLine, out bool enableCheats))
        {
            _world.SetCheats(enableCheats);
        }
        else if (SidecarControlCommand.TryParseGameMode(rawLine, out GameMode requestedMode))
        {
            _world.SetGameMode(requestedMode);
        }
    }
}
