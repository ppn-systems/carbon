// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Runtime.Lifecycle.Ticking;

/// <summary>How a tick run ended; <see cref="ServerExitCodeExtensions"/> says which code the host then ends with.</summary>
internal enum WorldTickStopReason
{
    /// <summary>The host asked the run to stop (orderly shutdown).</summary>
    Stopped,

    /// <summary>A tick threw: the run stopped the host so its supervisor restarts it (audit TS-5).</summary>
    Faulted,

    /// <summary>An orderly stop whose final save failed: rows of the world were lost (ADR-128).</summary>
    SaveFailed,
}
