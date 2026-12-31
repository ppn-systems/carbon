// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// The one question the Skill Master asks before a training is cancelled or finished with diamonds: it names what is lost or
/// spent. It closes by itself when the training it asks about ends.
/// </summary>
internal sealed class TrainingQuestion
{
    private readonly IWorldCombatView _combat;
    private readonly IWorldEconomyView _economy;

    internal TrainingQuestion(IWorldCombatView combat, IWorldEconomyView economy)
    {
        _combat = combat;
        _economy = economy;
    }

    private readonly SpendDialog _dialog = new();
    private readonly CachedText _body = new();
    private readonly DerivedTextCache _skillNames = new("skill.", ".name");

    public bool IsOpen => _dialog.IsOpen;

    /// <summary>Gets the operation the open dialog asks about.</summary>
    public SkillTrainingOp Operation { get; private set; }

    /// <summary>Gets the skill whose training the open dialog asks about.</summary>
    public ushort SkillId { get; private set; }

    public void Open(SkillTrainingOp operation, ushort skillId, double now)
    {
        this.Operation = operation;
        this.SkillId = skillId;
        _dialog.Open(now);
    }

    public void Close() => _dialog.Close();

    /// <returns>Whether the player confirmed <see cref="Operation"/>.</returns>
    public bool Click(IWorldCombatView combat, IWorldEconomyView economy, Vector2 mouse, int viewportWidth, int viewportHeight, double now)
    {
        if (combat.Growth.TrainingSkillId != this.SkillId)
        {
            _dialog.Close();
            return false;
        }

        if (_dialog.Click(mouse, viewportWidth, viewportHeight, now) != UiDialogPart.Confirm || !this.CanConfirm(combat, economy))
        {
            return false;
        }

        _dialog.Close();
        return true;
    }

    public void CollectFocus(HudFocusTargets targets, int viewportWidth, int viewportHeight) =>
        _dialog.CollectFocus(targets, viewportWidth, viewportHeight);

    public void Draw(in HudWindowFrame f, bool pointerDown)
    {
        if (!_dialog.IsVisible)
        {
            return;
        }

        UiDialogContent content = default;
        if (_dialog.IsOpen)
        {
            if (_combat.Growth.TrainingSkillId == this.SkillId && _combat.Skills.Current.TryGet(this.SkillId, out SkillDefinition? skill))
            {
                content = this.Ask(_combat, _economy, skill);
            }
            else
            {
                _dialog.Close();
            }
        }

        _dialog.Draw(in f, in content, default, pointerDown);
    }

    /// <summary>Gets the Potential the running training cost when it started; a cancel does not return it.</summary>
    internal static ulong SpentPotential(IWorldCombatView combat, SkillDefinition skill)
    {
        ProgressionConfig? cfg = combat.Progression?.Current;
        return cfg is not null && cfg.SkillTraining.TryGetScaled(combat.Growth.TrainingTargetRank, skill.TrainingTier, out _, out ulong potential, out _, out _, out _)
            ? potential
            : 0UL;
    }

    private UiDialogContent Ask(IWorldCombatView combat, IWorldEconomyView economy, SkillDefinition skill)
    {
        bool skipping = this.Operation == SkillTrainingOp.SkipWithDiamonds;
        TextArg name = new("name", _skillNames.Text(skill.Code, skill.DisplayName));
        TextArg rank = new("rank", combat.Growth.TrainingTargetRank);
        string body = skipping
            ? _body.Format("skill_master.skip_confirm_body", name, rank, new TextArg("diamonds", SkillDrill.Of(combat, economy).Diamonds))
            : _body.Format("skill_master.cancel_confirm_body", name, rank, TextArg.Compact("tn", SpentPotential(combat, skill)));
        return new UiDialogContent(
            GameText.Get(skipping ? "skill_master.skip_confirm_title" : "skill_master.cancel_confirm_title"),
            string.Empty,
            UiPalette.TextWarm,
            body,
            GameText.Get("skill_master.confirm_btn"),
            GameText.Get("skill_master.back_btn"),
            skipping ? UiButtonKind.Primary : UiButtonKind.Danger,
            ConfirmDisabled: !this.CanConfirm(combat, economy));
    }

    private bool CanConfirm(IWorldCombatView combat, IWorldEconomyView economy) =>
        this.Operation != SkillTrainingOp.SkipWithDiamonds || SkillDrill.Of(combat, economy).CanPay;
}
