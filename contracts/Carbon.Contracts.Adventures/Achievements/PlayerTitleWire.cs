// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Achievements;

/// <summary>The title one character shows beside its name.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct PlayerTitleWire
{
    /// <summary>Character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>Title id; empty clears it.</summary>
    [SerializeOrder(1)]
    public string TitleId { get; set; }
}
