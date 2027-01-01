// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Bounties;
using Carbon.App.Hud.Activities.Bounties.Rendering;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The words of the bounty board stay inside their room in both languages, on the smallest canvas.</summary>
public sealed class BountyTextFitTests
{
    // Every letter as wide as a wide average letter of the game's UI face (Inter) at 16 units, so real text is narrower.
    private const float Letter = 8.6f;

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryLineOfTheBoard_FitsItsRoom(string language)
    {
        Localizer words = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = words.SetLanguage(language);
        RectangleF panel = BountyBoardLayout.Panel(1280, 720);
        float pane = BountyBoardLayout.Pane(in panel).Width;
        float poster = BountyBoardLayout.Poster(in panel, 0).Width - 8f;
        float button = BountyBoardLayout.Button(in panel).Width - (UiMetrics.Space2 * 2f);

        foreach (string tier in new[] { "wood", "bronze", "iron", "silver", "gold", "platinum", "mythril", "mythic" })
        {
            Fits(words.Text("bounty.tier." + tier), UiMetrics.CaptionScale, poster);
        }

        foreach (string key in new[] { "bounty.status.active", "bounty.status.ready" })
        {
            Fits(words.Text(key), UiMetrics.CaptionScale, poster);
        }

        foreach (string key in new[] { "bounty.sealed_title" })
        {
            Fits(words.Text(key), UiMetrics.TitleScale, pane);
        }

        foreach (string key in new[] { "bounty.sealed_line", "bounty.one_at_a_time", "bounty.no_turns" })
        {
            Fits(words.Text(key), UiMetrics.BodyScale, pane);
        }

        Fits(words.Text("bounty.abandon_note"), UiMetrics.CaptionScale, pane);
        foreach (string key in new[] { "bounty.accept", "bounty.claim", "bounty.abandon", "bounty.abandon_confirm" })
        {
            Fits(words.Text(key), UiMetrics.BodyScale, button);
        }

        // The widest reward line any rank writes: three icons and amounts with the word between them.
        float or = Width(words.Text("bounty.or"), UiMetrics.BodyScale);
        float widest = Enumerable.Range(0, BountyTierCatalog.TierCount).Max(i =>
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(i);
            string[] amounts =
            [
                words.Format("bounty.reward_range", TextArg.Compact("min", (ulong)spec.MinGold), TextArg.Compact("max", (ulong)spec.MaxGold)),
                words.Format("bounty.reward_range", new TextArg("min", spec.MinDiamonds), new TextArg("max", spec.MaxDiamonds)),
                words.Format("bounty.reward_ticket", new TextArg("count", spec.MaxTickets)),
            ];
            return amounts.Sum(a => BountyRewardIcons.Side + 4f + Width(a, UiMetrics.BodyScale)) + ((or + 20f) * 2f);
        });
        widest.Should().BeLessThanOrEqualTo(pane, "the reward is one line");
    }

    private static float Width(string text, float scale) => text.Length * Letter * scale;

    private static void Fits(string text, float scale, float room) =>
        Width(text, scale).Should().BeLessThanOrEqualTo(room, "'{0}' is written there", text);
}
