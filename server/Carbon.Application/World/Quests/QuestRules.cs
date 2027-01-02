// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures.Definitions;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>
/// The quest chain with every name of <c>quests.json</c> resolved to an id (ADR-107). Compiling fails on a name no
/// catalog knows, so renaming or removing content a quest uses stops the server from starting.
/// </summary>
public sealed class QuestRules
{
    private readonly uint[] _targets;
    private readonly uint[][] _rewardItems;
    private readonly string[][] _noticeArgs;
    private readonly HashSet<uint> _bosses;

    private QuestRules(QuestCatalog catalog, uint[] targets, uint[][] rewardItems, HashSet<uint> bosses)
    {
        this.Catalog = catalog;
        _targets = targets;
        _rewardItems = rewardItems;
        _bosses = bosses;
        _noticeArgs = new string[catalog.Count][];
        for (int i = 0; i < catalog.Count; i++)
        {
            _noticeArgs[i] = [catalog[i].Id];
        }
    }

    /// <summary>Gets the chain.</summary>
    public QuestCatalog Catalog { get; }

    /// <summary>Gets the resolved target of quest <paramref name="index"/>; 0 when it has none (for a boss: any boss).</summary>
    public uint TargetOf(int index) => _targets[index];

    /// <summary>Gets the item id of reward stack <paramref name="item"/> of quest <paramref name="index"/>.</summary>
    public uint RewardItemId(int index, int item) => _rewardItems[index][item];

    /// <summary>Gets the cached notice arguments of quest <paramref name="index"/>: its id.</summary>
    public string[] NoticeArgs(int index) => _noticeArgs[index];

    /// <summary>Gets whether <paramref name="archetypeId"/> is a boss.</summary>
    public bool IsBoss(uint archetypeId) => _bosses.Contains(archetypeId);

    /// <summary>Resolves <paramref name="catalog"/> against the game's catalogs.</summary>
    /// <exception cref="InvalidDataException">A quest names something that does not exist.</exception>
    public static QuestRules Compile(QuestCatalog catalog, MonsterCatalog monsters, ItemCatalog items, NpcCatalog npcs)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(monsters);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(npcs);

        Dictionary<string, ushort> monsterIds = new(StringComparer.Ordinal);
        HashSet<uint> bosses = [];
        foreach (MonsterDefinition definition in monsters.Definitions)
        {
            monsterIds[definition.Id] = definition.ArchetypeId;
            if (definition.IsBoss)
            {
                _ = bosses.Add(definition.ArchetypeId);
            }
        }

        uint[] targets = new uint[catalog.Count];
        uint[][] rewards = new uint[catalog.Count][];
        for (int i = 0; i < catalog.Count; i++)
        {
            QuestDefinition quest = catalog[i];
            targets[i] = quest.Kind switch
            {
                QuestGoalKind.Kill => Monster(monsterIds, quest),
                QuestGoalKind.Boss when quest.Target.Length == 0 => 0U,
                QuestGoalKind.Boss => bosses.Contains(Monster(monsterIds, quest)) ? Monster(monsterIds, quest) : throw Unknown(quest, quest.Target),
                QuestGoalKind.Gather or QuestGoalKind.Craft => Item(items, quest, quest.Target),
                QuestGoalKind.Build => Named<StructureKind>(quest, out StructureKind kind) && kind != StructureKind.None
                    ? (uint)kind
                    : throw Unknown(quest, quest.Target),
                QuestGoalKind.Reach => Named<BiomeKind>(quest, out BiomeKind biome) ? (uint)biome : throw Unknown(quest, quest.Target),
                QuestGoalKind.Talk => npcs.TryGetByCode(quest.Target, out NpcArchetypeSpec npc) ? npc.ArchetypeId : throw Unknown(quest, quest.Target),
                QuestGoalKind.Sleep when quest.Target == QuestGoalRules.InnTarget => QuestGoalRules.InnBed,
                QuestGoalKind.None or QuestGoalKind.Sleep or QuestGoalKind.Fish or QuestGoalKind.Enhance or
                QuestGoalKind.Outpost or QuestGoalKind.Treasure or QuestGoalKind.Bounty or QuestGoalKind.SeaChest or
                QuestGoalKind.TowerFloor or QuestGoalKind.RiftTier or QuestGoalKind.WorldBoss or QuestGoalKind.Socket or
                QuestGoalKind.Harvest or QuestGoalKind.Tame or
                _ => quest.Target.Length == 0 ? 0U : throw Unknown(quest, quest.Target),
            };

            if (!npcs.TryGetByCode(quest.Speaker, out _))
            {
                throw Unknown(quest, quest.Speaker);
            }

            foreach (string name in quest.Guide)
            {
                if (!IsName(name, out BiomeKind _))
                {
                    throw Unknown(quest, name);
                }
            }

            rewards[i] = new uint[quest.Items.Count];
            for (int r = 0; r < quest.Items.Count; r++)
            {
                rewards[i][r] = Item(items, quest, quest.Items[r].Item);
            }
        }

        return new QuestRules(catalog, targets, rewards, bosses);
    }

    private static bool Named<TEnum>(QuestDefinition quest, out TEnum value)
        where TEnum : struct, Enum =>
        IsName(quest.Target, out value);

    private static bool IsName<TEnum>(string name, out TEnum value)
        where TEnum : struct, Enum =>
        Enum.TryParse(name, ignoreCase: false, out value) && Enum.IsDefined(value) && !char.IsAsciiDigit(name[0]);

    private static ushort Monster(Dictionary<string, ushort> ids, QuestDefinition quest) =>
        ids.TryGetValue(quest.Target, out ushort id) ? id : throw Unknown(quest, quest.Target);

    private static uint Item(ItemCatalog items, QuestDefinition quest, string code) =>
        items.TryGetByCode(code, out ItemCatalogEntry? entry) ? entry.Id : throw Unknown(quest, code);

    private static InvalidDataException Unknown(QuestDefinition quest, string name) =>
        new($"quests.json: quest '{quest.Id}' names '{name}', which does not exist.");
}
