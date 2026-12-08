// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>Root envelope for a <c>scripts/*.script.json</c> mod behavior file (ADR-069).</summary>
public sealed class ModScriptDocument
{
    /// <summary>Schema version.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Declarative event rules defined in this script.</summary>
    public List<ModScriptRule> Rules { get; set; } = [];
}
