// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Progression;

[Table("character_codex")]
internal partial struct CharacterCodex
{
    [Key]
    public Guid CharacterId;

    public byte[] KillsBlob;
    public uint DiscoveredBiomeMask;
    public byte[] DiscoveredItemsBlob;
    public byte[] FishRecordsBlob;
}
