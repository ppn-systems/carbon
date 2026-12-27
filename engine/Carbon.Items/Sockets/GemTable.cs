// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Collections.Immutable;

namespace Carbon.Items.Sockets;

/// <summary>What <see cref="GemCatalogCompiler"/> reads out of the kinds of <c>gems.json</c>.</summary>
/// <param name="Effects">What each code gives in a weapon and then in armor, two entries per code.</param>
/// <param name="ItemByCode">The item of each code, code 1 first.</param>
/// <param name="CodeByItem">The code of each gem item.</param>
internal sealed record GemTable(
    ImmutableArray<(GemStat Stat, float Value)> Effects,
    ImmutableArray<uint> ItemByCode,
    Dictionary<uint, byte> CodeByItem);
