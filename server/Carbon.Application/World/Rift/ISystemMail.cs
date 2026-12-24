// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Rift;

/// <summary>Sends what a character could not take into their bag as a letter from the game (ADR-120 D3).</summary>
public interface ISystemMail
{
    /// <summary>Puts a letter with <paramref name="items"/> in the character's inbox. Call off the tick.</summary>
    Task DeliverAsync(Guid characterId, string characterName, ItemSlot[] items, CancellationToken ct = default);
}
