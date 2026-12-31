// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>
/// Announces a finished skill training once. The server only clears the training, also before the next login reaches the
/// client, so the training last seen running is kept in the hero's file until its end is told: the skill at its
/// target rank means finished, below it means cancelled.
/// </summary>
internal sealed class TrainingWatch(HeroStore heroes, ToastFeedWidget feed)
{
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");

    public void Step(ICharacterProfile profile, IWorldCombatView combat, IWorldTerrainView terrain)
    {
        Guid characterId = profile.ActiveCharacterId;
        if (!terrain.IsReady || characterId == Guid.Empty)
        {
            return;
        }

        ushort training = combat.Growth.TrainingSkillId;
        byte target = combat.Growth.TrainingTargetRank;
        bool remembered = heroes.Trainings.TryGet(characterId, out PendingTraining pending);
        if (remembered ? pending == new PendingTraining(training, target) : training == 0)
        {
            return;
        }

        if (remembered && combat.Growth.GetSkillRank(pending.SkillId) >= pending.Rank &&
            combat.Skills.Current.TryGet(pending.SkillId, out SkillDefinition? skill))
        {
            feed.Push(
                GameText.Format(
                    "skill_master.finished",
                    new TextArg("name", _skillNames.Text(skill.Code, skill.DisplayName)),
                    new TextArg("rank", pending.Rank)),
                NoticeTone.Success);
        }

        if (training == 0)
        {
            heroes.Trainings.Remove(characterId);
        }
        else
        {
            heroes.Trainings.Set(characterId, new PendingTraining(training, target));
        }

        heroes.Save(heroes.Trainings, characterId);
    }
}
