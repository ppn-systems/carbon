// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Config;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>skills-ranks</c>, <c>skills-drill</c>, <c>skills-lacking</c>, <c>skills-rankup</c> and <c>skills-ready</c>: six skills
/// on the bar, in the states the skill windows and the bar show.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class SkillsSamplePreview(PreviewSeed seed) : SamplePreview(seed, shotFrame: 70)
{
    /// <summary>The frame the moment of a film strip happens on.</summary>
    private const int MomentFrame = 72;

    private readonly string _name = seed.Name;
    private long _finishUtcMs;

    protected override void Push(MultiplayerSession client, int frame)
    {
        SkillSample sample = new(FirstRank: 5);
        switch (_name)
        {
            case "skills-drill":
                if (!this.TryFinish(client, out long finish))
                {
                    return;
                }

                sample = sample with { TrainingSkillId = 1, TrainingRank = 6, TrainingFinishUtcMs = finish };
                break;
            case "skills-lacking":
                sample = sample with { Mana = 9f, Stamina = 14f };
                break;
            case "skills-rankup":
                sample = sample with { FirstRank = frame < MomentFrame ? (byte)5 : (byte)6 };
                break;
            case "skills-ready":
                // One push: the client counts the wait down itself, until the skill is ready again.
                if (this.Pushed)
                {
                    return;
                }

                sample = sample with { Cooldown = 1.1f };
                break;
            default:
                break;
        }

        SampleStats.PushSkills(client, in sample);
        this.Pushed = true;
    }

    // Half of the time of the rank is left, counted once so that the gauge stands still.
    private bool TryFinish(MultiplayerSession client, out long finish)
    {
        ProgressionConfig? config = client.Progression?.Current;
        if (_finishUtcMs == 0L && config is not null && config.SkillTraining.TryGetScaled(6, 1, out _, out _, out int seconds, out _, out _))
        {
            _finishUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + (seconds * 450L);
        }

        finish = _finishUtcMs;
        return finish != 0L;
    }
}
