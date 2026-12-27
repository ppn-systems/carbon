// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Common.Wire;

/// <summary>
/// Global Carbon wire protocol metadata shared across all modules.
/// </summary>
public static class WireProtocol
{
    /// <summary>
    /// Current wire protocol version negotiated during authentication (v1 pre-release baseline, ADR-073).
    /// </summary>
    public const ushort Version = 1;
}
