// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace WireAudit;

/// <summary>A <c>[SerializeOrder]</c> field and the sides that write and read it.</summary>
internal sealed class FieldUse
{
    public FieldUse(IPropertySymbol property, int order)
    {
        this.Property = property;
        this.Order = order;
    }

    public IPropertySymbol Property { get; }

    public int Order { get; }

    public HashSet<Side> Writers { get; } = [];

    public HashSet<Side> Readers { get; } = [];
}
