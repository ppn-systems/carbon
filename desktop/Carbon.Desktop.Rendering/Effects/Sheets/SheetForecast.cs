// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

/// <summary>
/// Asks ahead for the sheets that are likely to play: those of the attacks of the monsters in view, and of the hero's
/// ground skills, the only skills with sheets. Anything else, such as another player's skill, is loaded when it plays.
/// </summary>
internal sealed class SheetForecast
{
    private const int SkillSlots = 9;

    private readonly HashSet<(ushort Archetype, MonsterRank Rank)> _seen = [];
    private MonsterCatalog? _monsters;
    private bool _pixelArt;

    /// <summary>Forgets what was asked for, for a library that has nothing yet.</summary>
    public void Forget() => _seen.Clear();

    public void Ask(IWorldTerrainView terrain, IWorldCombatView combat, SpriteVfxLibrary library, bool pixelArt)
    {
        MonsterCatalog monsters = combat.Monsters.Current;
        if (!ReferenceEquals(monsters, _monsters) || pixelArt != _pixelArt)
        {
            (_monsters, _pixelArt) = (monsters, pixelArt);
            _seen.Clear();
        }

        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Monster && _seen.Add((entity.ArchetypeId, entity.Rank)))
            {
                AskForMonster(monsters, entity.ArchetypeId, entity.Rank, library, pixelArt);
            }
        }

        AskForSkills(combat, library, pixelArt);
    }

    // Monsters can share a look, and then an archetype id: each of them may be the one in view.
    private static void AskForMonster(MonsterCatalog monsters, ushort archetype, MonsterRank rank, SpriteVfxLibrary library, bool pixelArt)
    {
        ReadOnlySpan<MonsterDefinition> definitions = monsters.Definitions;
        for (int i = 0; i < definitions.Length; i++)
        {
            MonsterDefinition definition = definitions[i];
            if (definition.ArchetypeId != archetype)
            {
                continue;
            }

            for (int k = 0; k < definition.Attacks.Count; k++)
            {
                if (definition.Attacks[k].RequiredRank <= (byte)rank)
                {
                    _ = library.Request((VfxClipId)definition.Attacks[k].VisualVfxId, pixelArt, out _);
                }
            }
        }
    }

    private static void AskForSkills(IWorldCombatView combat, SpriteVfxLibrary library, bool pixelArt)
    {
        Span<ushort> equipped = stackalloc ushort[SkillSlots];
        equipped.Clear();
        combat.Growth.CopyEquippedSkillSlots(equipped);
        for (int i = 0; i < equipped.Length; i++)
        {
            ushort id = equipped[i];
            if (id != 0 && combat.Skills.Current.TryGet(id, out SkillDefinition? skill) && skill.EffectKind == SkillEffectKind.GroundNova)
            {
                SkillSpec spec = skill.EvaluateRank(combat.Growth.GetSkillRank(id));
                _ = library.Request(spec.PrimaryVfx, pixelArt, out _);
                _ = library.Request(spec.AccentVfx, pixelArt, out _);
            }
        }
    }
}
