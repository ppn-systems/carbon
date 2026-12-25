// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Host.Lifecycle;

/// <summary>How a tick run ended; the value is the host's process exit code.</summary>
internal enum WorldTickStopReason
{
    /// <summary>The host asked the run to stop (orderly shutdown).</summary>
    Stopped = 0,

    /// <summary>A tick threw: the run stopped the host so its supervisor restarts it (audit TS-5).</summary>
    Faulted = 1,

    // 2 to 5 and 7 are other exit codes of the host.

    /// <summary>An orderly stop whose final save failed: rows of the world were lost (ADR-128).</summary>
    SaveFailed = 6,
}
