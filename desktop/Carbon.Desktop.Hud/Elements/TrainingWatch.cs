// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>
/// Announces a finished skill training once. The server only clears the training, also before the next login reaches the
/// client, so the training last seen running is kept in the client settings until its end is told: the skill at its
/// target rank means finished, below it means cancelled.
/// </summary>
internal sealed class TrainingWatch(UiSettings settings, ToastFeedWidget feed)
{
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");
    private Guid _characterId;
    private string _key = string.Empty;

    public void Step(IWorldReadModel world)
    {
        Guid characterId = world.ActiveCharacterId;
        if (!world.IsReady || characterId == Guid.Empty)
        {
            return;
        }

        if (characterId != _characterId)
        {
            _characterId = characterId;
            _key = characterId.ToString("n");
        }

        ushort training = world.LocalTrainingSkillId;
        byte target = world.LocalTrainingTargetRank;
        bool remembered = settings.PendingTrainings.TryGetValue(_key, out (ushort SkillId, byte Rank) pending);
        if (remembered ? pending == (training, target) : training == 0)
        {
            return;
        }

        if (remembered && world.GetSkillRank(pending.SkillId) >= pending.Rank &&
            world.Skills.Current.TryGet(pending.SkillId, out SkillDefinition? skill))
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
            _ = settings.PendingTrainings.Remove(_key);
        }
        else
        {
            settings.PendingTrainings[_key] = (training, target);
        }

        settings.Save();
    }
}
