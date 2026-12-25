// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace WireAudit;

/// <summary>A <c>[SerializePackable]</c> contract: its fields, who builds it and who handles it.</summary>
internal sealed class PacketInfo
{
    public PacketInfo(INamedTypeSymbol type, string file)
    {
        this.Type = type;
        this.File = file;
    }

    public INamedTypeSymbol Type { get; }

    public string File { get; }

    public ushort? OpCode { get; set; }

    public string OpCodeName { get; set; } = string.Empty;

    public List<FieldUse> Fields { get; } = [];

    public HashSet<Side> Constructs { get; } = [];

    /// <summary>Gets the members (outside contracts/) that fill or rent this packet, to test reachability.</summary>
    public HashSet<ISymbol> SenderMembers { get; } = new(SymbolEqualityComparer.Default);

    public HashSet<Side> Handles { get; } = [];

    public bool IsPacket => this.OpCode.HasValue;

    public string Direction =>
        this.Type.ContainingNamespace.ToDisplayString().EndsWith(".C2S", StringComparison.Ordinal) ? "C2S"
        : this.Type.ContainingNamespace.ToDisplayString().EndsWith(".S2C", StringComparison.Ordinal) ? "S2C"
        : "shared";
}
