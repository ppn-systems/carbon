// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Rules;

/// <summary>A word of the rules that is not on its list.</summary>
/// <param name="Key">Which rule.</param>
/// <param name="Offered">The words it may be.</param>
/// <param name="Stood">What stood there.</param>
public readonly record struct WorldRuleRefusal(string Key, IReadOnlyList<string> Offered, string Stood);
