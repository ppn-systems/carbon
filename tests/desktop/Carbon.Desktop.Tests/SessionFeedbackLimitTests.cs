// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A minimised window updates and does not draw, so what only drawing drains must not grow without limit.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class SessionFeedbackLimitTests
{
    [Fact]
    public async Task Update_WithNothingDrained_KeepsOnlyTheNewestOfEachList()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            SessionFeedback feedback = hero.Client.Feedback;
            for (int i = 0; i < 500; i++)
            {
                feedback.Combat.Add(default);
                feedback.PropImpacts.Add(default);
                feedback.StrikeImpacts.Add(default);
                feedback.ItemBreaks.Add(default);
                feedback.Vfx.Add(default);
                feedback.Notify(HudNotice.Info(i.ToString(CultureInfo.InvariantCulture)));
            }

            hero.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);

            feedback.Combat.Should().HaveCount(SessionFeedback.MaxCombat);
            feedback.PropImpacts.Should().HaveCount(SessionFeedback.MaxImpacts);
            feedback.StrikeImpacts.Should().HaveCount(SessionFeedback.MaxImpacts);
            feedback.ItemBreaks.Should().HaveCount(SessionFeedback.MaxItemBreaks);
            feedback.Vfx.Should().HaveCount(SessionFeedback.MaxCombat);
            List<HudNotice> notices = [];
            hero.Client.Events.DrainHudNotifications(notices);
            notices.Should().HaveCount(SessionFeedback.MaxNotices);
            notices[^1].Text.Should().Be("499", "the newest stay and the oldest are dropped");
        }
    }
}
