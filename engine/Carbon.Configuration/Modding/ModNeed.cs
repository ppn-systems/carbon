// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>A pack and the packs it needs, by id.</summary>
public readonly record struct ModNeed(string Id, IReadOnlyList<string> Dependencies);
