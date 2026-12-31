// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Creatures;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Codex;

/// <summary>
/// What a hero discovers (ADR-079) and what follows from it: the progress staged for them and who hears a first kill,
/// biome or item of a read codex (ADR-108). Called only under the world lock.
/// </summary>
internal sealed class CodexDiscoveries(
    CodexSender sender, CodexCatalogMetadata metadata, Action<PlayerState, AchievementDeed, uint> discovered) : ICodexDiscovery
{
    /// <summary>Marks what entering shows, the spawn biome and the carried items, without announcing it.</summary>
    public void SeedEntryStateLocked(PlayerState player, BiomeKind spawnBiome)
    {
        ArgumentNullException.ThrowIfNull(player);

        _ = player.Codex.TryDiscoverBiome(spawnBiome);
        this.SeedInventoryItemsLocked(player);
    }

    /// <summary>Marks the carried items discovered without announcing them.</summary>
    public void SeedInventoryItemsLocked(PlayerState player)
    {
        ReadOnlySpan<ItemSlot> slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            uint itemId = slots[i].ItemId;
            if (itemId is > 0U and <= ushort.MaxValue)
            {
                _ = player.Codex.TryDiscoverItem(itemId);
            }
        }
    }

    /// <summary>Zero-allocation monster kill hook called under the world lock.</summary>
    public void RecordMonsterKillLocked(PlayerState killer, ushort archetypeId)
    {
        uint next = killer.Codex.RecordMonsterKill(archetypeId);
        if (next == 0U)
        {
            return;
        }

        if (next == 1U && killer.Codex.IsHydrated)
        {
            discovered(killer, AchievementDeed.SpeciesDiscovered, archetypeId);
            if (metadata.IsBoss(archetypeId))
            {
                discovered(killer, AchievementDeed.BossDiscovered, archetypeId);
            }
        }

        ushort[] unlockedDrops = BestiaryTiers.AnnouncesDrops(next, metadata.IsBoss(archetypeId))
            ? (metadata.GetPossibleDrops(archetypeId) ?? [])
            : [];
        sender.QueueProgressLocked(killer, CodexProgressKind.MonsterKill, archetypeId, next, unlockedDrops);
    }

    /// <summary>Zero-allocation biome discovery hook called under the world lock.</summary>
    public void RecordBiomeLocked(PlayerState player, BiomeKind biome)
    {
        if (!player.Codex.TryDiscoverBiome(biome))
        {
            return;
        }

        if (player.Codex.IsHydrated)
        {
            discovered(player, AchievementDeed.BiomeDiscovered, (uint)biome);
        }

        sender.QueueProgressLocked(player, CodexProgressKind.BiomeDiscovered, (byte)biome, 1U, []);
    }

    /// <summary>Zero-allocation item discovery hook called under the world lock.</summary>
    public void RecordItemDiscoveredLocked(PlayerState player, uint itemId)
    {
        if (!player.Codex.TryDiscoverItem(itemId))
        {
            return;
        }

        if (player.Codex.IsHydrated)
        {
            discovered(player, AchievementDeed.ItemDiscovered, itemId);
        }

        sender.QueueProgressLocked(player, CodexProgressKind.ItemDiscovered, (ushort)itemId, 1U, []);
    }

    /// <summary>
    /// Keeps a landed fish's weight when it is the heaviest of its species, and tells the fisher's codex.
    /// </summary>
    /// <returns>
    /// Whether it beat one on record. A codex not yet read cannot tell, and says it did not.
    /// </returns>
    public bool RecordFishLocked(PlayerState player, uint itemId, uint grams)
    {
        if (!player.Codex.TryRecordFish((ushort)itemId, grams, out bool beaten))
        {
            return false;
        }

        sender.QueueProgressLocked(player, CodexProgressKind.FishRecord, (ushort)itemId, grams, []);
        return beaten && player.Codex.IsHydrated;
    }

    /// <summary>Zero-allocation scan of the player's inventory slots called under the world lock whenever inventory mutates.</summary>
    public void RecordInventoryItemsLocked(PlayerState player)
    {
        ReadOnlySpan<ItemSlot> slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            uint itemId = slots[i].ItemId;
            if (itemId is > 0U and <= ushort.MaxValue)
            {
                this.RecordItemDiscoveredLocked(player, itemId);
            }
        }
    }

    /// <summary>
    /// Announces what entering found (the spawn biome, carried items) once the codex is read, when it was not already in
    /// <paramref name="saved"/>.
    /// </summary>
    public void ReportEntryDiscoveriesLocked(PlayerState player, uint savedBiomes, CharacterCodexRecord? saved)
    {
        uint biomes = player.Codex.DiscoveredBiomeMask & ~savedBiomes;
        for (int bit = 0; biomes != 0U; bit++, biomes >>= 1)
        {
            if ((biomes & 1U) != 0U)
            {
                discovered(player, AchievementDeed.BiomeDiscovered, (uint)bit);
            }
        }

        PlayerCodexState before = new();
        if (saved is not null)
        {
            CodexBinaryCodec.DeserializeInto(saved, before);
        }

        ReadOnlySpan<ItemSlot> slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            uint itemId = slots[i].ItemId;
            if (itemId is > 0U and <= ushort.MaxValue && before.TryDiscoverItem(itemId))
            {
                discovered(player, AchievementDeed.ItemDiscovered, itemId);
            }
        }
    }
}
