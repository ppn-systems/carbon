// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Runtime.Lifecycle.Ticking;

namespace Carbon.Runtime.Lifecycle;

/// <summary>What each <see cref="ServerExitCode"/> means, and which one a tick run ends with.</summary>
internal static class ServerExitCodeExtensions
{
    /// <summary>The sentence of the operator's table in <c>docs/technical/persistence.md</c>.</summary>
    public static string Sentence(this ServerExitCode code) => code switch
    {
        ServerExitCode.Stopped =>
            "Orderly stop, the world saved. A friend, guild, codex, achievement, tower or rift row that could not be written is only logged",
        ServerExitCode.Faulted => "A world tick failed, or anything else went wrong at the start or while listening",
        ServerExitCode.Refused => "A setting, an argument or a config file the server does not accept; the message names it",
        ServerExitCode.WorldInUse => "The local world is open in another game",
        ServerExitCode.SchemaMismatch => "The database has another schema version",
        ServerExitCode.TerrainMismatch => "The database holds a world with another seed, frequency, tile size, generator or generator version",
        ServerExitCode.SaveFailed => "The final save failed",
        ServerExitCode.PortTaken => "A TCP, UDP or WebSocket port is taken; the log names it and its setting",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Not a code of the host."),
    };

    /// <summary>The code of a run that ended with its ticks.</summary>
    public static ServerExitCode Of(WorldTickStopReason reason) => reason switch
    {
        WorldTickStopReason.Stopped => ServerExitCode.Stopped,
        WorldTickStopReason.Faulted => ServerExitCode.Faulted,
        WorldTickStopReason.SaveFailed => ServerExitCode.SaveFailed,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not an end of a tick run."),
    };
}
