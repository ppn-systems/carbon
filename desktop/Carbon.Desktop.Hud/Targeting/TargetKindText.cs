// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Hud.Targeting;

/// <summary>
/// The short kind line beside a monster's or villager's name (<c>monster.&lt;id&gt;.kind</c>, <c>npc.&lt;id&gt;.kind</c>),
/// keyed like the name. Keys are built once per id.
/// </summary>
internal sealed class TargetKindText
{
    private readonly DerivedTextCache _monsters = new("monster.", ".kind");
    private readonly DerivedTextCache _artNpcs = new("npc.", ".kind");
    private readonly Dictionary<ushort, string> _npcKeys = [];

    /// <summary>Returns the kind of a target, or the generic NPC or hostile label when no locale has one.</summary>
    /// <param name="kind">Entity kind of the target.</param>
    /// <param name="archetypeId">Monster or NPC archetype.</param>
    /// <param name="artId">Id of the target's art entry; <see langword="null"/> without art.</param>
    /// <returns>The localized text.</returns>
    public string Resolve(EntityKind kind, ushort archetypeId, string? artId)
    {
        if (kind != EntityKind.Npc)
        {
            string hostile = GameText.Get("hud.target.hostile");
            return artId is null ? hostile : _monsters.Text(artId, hostile);
        }

        string fallback = GameText.Get("hud.target.npc");

        // A villager's text follows its catalog name, like the name key; an NPC the catalog lacks follows its art.
        if (!_npcKeys.TryGetValue(archetypeId, out string? key))
        {
            if (!NpcCatalog.Embedded.TryGetSpec(archetypeId, out NpcArchetypeSpec spec))
            {
                return artId is null ? fallback : _artNpcs.Text(artId, fallback);
            }

            key = string.Concat(EntityNameKeys.NpcKey(spec.Name)[..^".name".Length], ".kind");
            _npcKeys[archetypeId] = key;
        }

        return GameText.Current.TryGet(key, out string text) ? text : fallback;
    }
}
