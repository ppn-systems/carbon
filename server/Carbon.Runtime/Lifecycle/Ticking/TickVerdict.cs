// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Runtime.Lifecycle.Ticking;

/// <summary>What the tick loop does with one period of the world's clock.</summary>
internal enum TickVerdict
{
    /// <summary>Steps the world.</summary>
    Step,

    /// <summary>Steps the world once more and saves it: the pause begins after this step.</summary>
    StepAndSave,

    /// <summary>Leaves the world where it stands.</summary>
    Skip,
}
