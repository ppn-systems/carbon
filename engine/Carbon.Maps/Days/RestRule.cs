// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Worlds;

namespace Carbon.Maps.Days;

/// <summary>Who may rest, the one rule of the server and of the client's hint (ADR-206 D1).</summary>
public static class RestRule
{
    /// <summary>Nobody rests in the tower or a rift (ADR-095 D3), swimming, sailing, riding or flying.</summary>
    public static bool Allows(in RestCircumstances at) =>
        !at.Swimming && !at.Aboard && !at.Riding && !at.Flying &&
        !Is(at.GeneratorKind, WorldGeneratorKinds.Tower) && !Is(at.GeneratorKind, WorldGeneratorKinds.Rift);

    private static bool Is(string generator, string kind) => string.Equals(generator, kind, StringComparison.OrdinalIgnoreCase);
}
