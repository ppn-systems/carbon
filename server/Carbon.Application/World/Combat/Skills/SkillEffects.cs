// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>
/// What a skill that is cast does: it is seen, and then it goes to the caster, flies as arrows or lands on an area.
/// Called only under the world lock.
/// </summary>
internal sealed class SkillEffects(
    SelfCast self,
    SkillVolley volley,
    SkillArea area,
    CombatAnnouncer announcer,
    WorldTables tables,
    ICharacterChanges characters)
{
    private readonly SelfCast _self = self ?? throw new ArgumentNullException(nameof(self));
    private readonly SkillVolley _volley = volley ?? throw new ArgumentNullException(nameof(volley));
    private readonly SkillArea _area = area ?? throw new ArgumentNullException(nameof(area));
    private readonly CombatAnnouncer _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly ICharacterChanges _characters = characters ?? throw new ArgumentNullException(nameof(characters));

    public void Apply(PlayerState state, SkillDefinition skill, in SkillSpec spec, byte rank, in SkillShot shot)
    {
        _announcer.QueueSkillCast(shot.Center, shot.Direction, state.Session.PlayerNetworkId, (byte)skill.Id, rank);

        if (skill.EffectKind is SkillEffectKind.SelfRestore or SkillEffectKind.SelfBuff)
        {
            _self.Apply(state, skill, in spec, shot.Origin);
        }
        else
        {
            ItemSlot held = HandSlot.Read(state);
            float weapon = ToolUsagePolicy.EvaluateCombatStrike(_tables.ItemRules, in held, state.Stats.DamageBonus).Damage;
            float damage = SkillStrikePower.Damage(skill, in spec, weapon, state.Stats);
            float critBonus = SkillStrikePower.CritBonus(in spec);
            if (skill.EffectKind == SkillEffectKind.ProjectileVolley)
            {
                _volley.Fire(state, skill, in spec, in shot, damage, critBonus);
            }
            else
            {
                _area.Strike(state, skill, in spec, in shot, damage, critBonus);
            }
        }

        _characters.MarkDirty(state, inventoryChanged: false);
    }
}
