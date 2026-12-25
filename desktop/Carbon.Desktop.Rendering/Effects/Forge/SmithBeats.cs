// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>What one step of the timeline passed: the blows that fell and whether the answer started to play.</summary>
[Flags]
internal enum SmithBeats : byte
{
    None = 0,
    Blow = 1,
    Resolved = 2,
}
