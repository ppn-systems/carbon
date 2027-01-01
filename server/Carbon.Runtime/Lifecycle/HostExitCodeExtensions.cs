// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Runtime.Lifecycle.Ticking;

namespace Carbon.Runtime.Lifecycle;

/// <summary>What each <see cref="HostExitCode"/> means, and which one a tick run ends with.</summary>
internal static class HostExitCodeExtensions
{
    /// <summary>The sentence of the operator's table in <c>docs/technical/persistence.md</c>.</summary>
    public static string Sentence(this HostExitCode code) => code switch
    {
        HostExitCode.Stopped =>
            "Orderly stop, the world saved. A friend, guild, codex, achievement, tower or rift row that could not be written is only logged",
        HostExitCode.Faulted => "A world tick failed, or anything else went wrong at the start or while listening",
        HostExitCode.Refused => "A setting, an argument or a config file the server does not accept; the message names it",
        HostExitCode.WorldInUse => "The local world is open in another game",
        HostExitCode.SchemaMismatch => "The database has another schema version",
        HostExitCode.TerrainMismatch => "The database holds a world with another seed, frequency, tile size, generator or generator version",
        HostExitCode.SaveFailed => "The final save failed",
        HostExitCode.PortTaken => "A TCP, UDP or WebSocket port is taken; the log names it and its setting",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Not a code of the host."),
    };

    /// <summary>The code of a run that ended with its ticks.</summary>
    public static HostExitCode Of(WorldTickStopReason reason) => reason switch
    {
        WorldTickStopReason.Stopped => HostExitCode.Stopped,
        WorldTickStopReason.Faulted => HostExitCode.Faulted,
        WorldTickStopReason.SaveFailed => HostExitCode.SaveFailed,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not an end of a tick run."),
    };
}
