// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps;

/// <summary>What a <see cref="C2S.WaystoneCommand"/> asks for (ADR-126 D6).</summary>
public enum WaystoneCommandKind : byte
{
    /// <summary>List the destinations of the waystone used.</summary>
    List = 1,

    /// <summary>Rename the waystone used; only its owner may.</summary>
    Rename = 2,
}
