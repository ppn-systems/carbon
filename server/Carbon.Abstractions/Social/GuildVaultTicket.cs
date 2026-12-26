// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Social;
using Carbon.Items.Containers;
using Carbon.Abstractions.World;

namespace Carbon.Abstractions.Social;

/// <summary>
/// One vault operation between the social side and the world (ADR-085 D5): the request, filled in by the world tick with
/// what moved and the character record to save with the vault.
/// </summary>
public sealed class GuildVaultTicket : IPreparedTicket<GuildVaultTicket>
{
    /// <summary>Gets the sender's connection.</summary>
    public required ulong ConnectionId { get; init; }

    /// <summary>Gets the sender's character.</summary>
    public required Guid CharacterId { get; init; }

    /// <summary>Gets what to do.</summary>
    public required GuildVaultAction Action { get; init; }

    /// <summary>Gets the vault slot; negative means any.</summary>
    public int VaultSlot { get; init; } = -1;

    /// <summary>Gets the bag slot; negative means any.</summary>
    public int BagSlot { get; init; } = -1;

    /// <summary>Gets the units to move; 0 means the whole stack.</summary>
    public int Quantity { get; init; }

    /// <summary>Gets the item the source slot must hold; 0 means any.</summary>
    public ushort ExpectedItemId { get; init; }

    /// <summary>Gets the gold to donate.</summary>
    public long Gold { get; init; }

    /// <summary>Gets the slots that accept deposits at the guild's level.</summary>
    public int Capacity { get; init; }

    /// <summary>Gets a working copy of the saved vault slots; the tick changes it.</summary>
    public ItemSlot[] Vault { get; init; } = [];

    /// <summary>Gets or sets the outcome of the tick's checks.</summary>
    public GuildVaultResult Result { get; set; } = GuildVaultResult.Unavailable;

    /// <summary>Gets or sets the stack that moves.</summary>
    public ItemSlot Moved { get; set; }

    /// <summary>Gets the vault slots the operation changed.</summary>
    public List<GuildVaultSlotRecord> Changed { get; } = [];

    /// <summary>Gets or sets the character as it must be saved with the vault.</summary>
    public CharacterRecord? Character { get; set; }

    /// <summary>Gets or sets the older saves of this character that must finish before the commit.</summary>
    public Task PriorWrites { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets the save the world needs before it can prepare this request; nothing is held meanwhile.</summary>
    public Task? SaveFirst { get; set; }

    /// <summary>Gets or sets the world that prepared the operation.</summary>
    public IPreparedStepWorld<GuildVaultTicket>? Origin { get; set; }
}
