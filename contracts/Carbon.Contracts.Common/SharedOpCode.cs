// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Common;

/// <summary>
/// Carbon shared cross-module protocol opcodes.
/// <para>Band <c>0x0100-0x01FF</c> (ADR-191 D2); <c>0x0000-0x00FF</c> belongs to Nalix.</para>
/// </summary>
public static class SharedOpCode
{
    /// <summary>Generic result returned by every write handler (<see cref="MutationResultEvent"/>).</summary>
    public const ushort MutationResultEvent = 0x0180;
}
