// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Application.Achievements;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Players.Activities;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Progression.Achievements;

namespace Carbon.Application.World.Deeds;

/// <summary>Counts what the codex and the challenge tower already stored (ADR-108 D2).</summary>
public sealed class StoredAchievementHistory(CodexStore? codex, TowerStore? tower, MonsterCatalog? monsters) : IAchievementHistory
{
    private const uint DeepRegionMask =
        (1u << (int)BiomeKind.GlowcapForest) | (1u << (int)BiomeKind.SunlessShore) |
        (1u << (int)BiomeKind.CrystalForest) | (1u << (int)BiomeKind.SeaOfFire);

    private readonly CodexCatalogMetadata _metadata = Build(monsters);

    /// <summary>Gets how many regions of the underworld a mask of discovered biomes holds.</summary>
    internal static uint DeepRegionsIn(uint biomeMask) => (uint)BitOperations.PopCount(biomeMask & DeepRegionMask);

    /// <inheritdoc/>
    public async Task<uint[]> ReadAsync(Guid characterId)
    {
        uint[] counts = new uint[AchievementCatalog.CounterCount];
        if (codex is not null && await codex.LoadAsync(characterId).ConfigureAwait(false) is { } record)
        {
            PlayerCodexState state = new();
            CodexBinaryCodec.DeserializeInto(record, state);
            ReadOnlySpan<uint> kills = state.KillsByArchetypeSpan;
            for (int i = 0; i < kills.Length; i++)
            {
                if (kills[i] == 0U)
                {
                    continue;
                }

                counts[(int)AchievementCounter.MonsterKills] += kills[i];
                counts[(int)AchievementCounter.SpeciesKinds]++;
                if (i == RootFireKeeper.ArchetypeId)
                {
                    counts[(int)AchievementCounter.KeepersSlain] += kills[i];
                }

                if (_metadata.IsBoss((ushort)i))
                {
                    counts[(int)AchievementCounter.BossKinds]++;
                }
            }

            counts[(int)AchievementCounter.Biomes] = (uint)BitOperations.PopCount(state.DiscoveredBiomeMask);
            counts[(int)AchievementCounter.ItemsSeen] = (uint)state.DiscoveredItemCount;
            counts[(int)AchievementCounter.DeepRegions] = DeepRegionsIn(state.DiscoveredBiomeMask);
            // Nothing else leads into the underworld: whoever knows a region of it went down.
            counts[(int)AchievementCounter.Descents] = Math.Min(1U, counts[(int)AchievementCounter.DeepRegions]);
        }

        if (tower is not null)
        {
            counts[(int)AchievementCounter.TowerFloor] = (uint)Math.Max(0, (await tower.LoadAsync(characterId).ConfigureAwait(false)).HighestFloor);
        }

        return counts;
    }

    private static CodexCatalogMetadata Build(MonsterCatalog? monsters)
    {
        CodexCatalogMetadata metadata = new();
        metadata.Rebuild(monsters, loot: null, items: null);
        return metadata;
    }
}
