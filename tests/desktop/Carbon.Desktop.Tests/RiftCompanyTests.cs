// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Who the first page of the rift window says would go, and when its button is off (ADR-189 D10).</summary>
public sealed class RiftCompanyTests
{
    private const string Town = "skyhaven";

    private static string[] Names(RiftCompany company) => [.. Enumerable.Range(0, company.Count).Select(company.Name)];

    private static RiftCompany Read(PartyView? party, string hero)
    {
        RiftCompany company = new();
        company.Read(party, hero, Town);
        return company;
    }

    private static PartyMemberView In(string name, string world, bool online = true) => new(name, online, WorldId: world);

    [Fact]
    public void SomeoneInNoParty_GoesAlone()
    {
        RiftCompany company = Read(null, "An");

        Names(company).Should().Equal("An");
        (company.MayOpen, company.IsAlone, company.IsLeader(0)).Should().Be((true, true, false));
    }

    [Fact]
    public void ALeader_TakesTheMembersWhoStandInTheirWorld_AndNobodyElse()
    {
        PartyView party = new([In("Binh", Town), In("An", Town), In("Chi", "overworld"), In("Dung", Town, online: false)], LeaderIndex: 1, SelfIndex: 1);

        RiftCompany company = Read(party, "An");

        Names(company).Should().Equal("An", "Binh");
        (company.MayOpen, company.IsAlone, company.IsLeader(0), company.IsLeader(1)).Should().Be((true, false, true, false));
    }

    [Fact]
    public void ALeaderWhoseCompanionsAreElsewhere_GoesAlone() =>
        Read(new PartyView([In("An", Town), In("Binh", "overworld")], 0, 0), "An").IsAlone.Should().BeTrue();

    [Fact]
    public void AMemberWhoDoesNotLead_MayNotOpen()
    {
        RiftCompany company = Read(new PartyView([In("An", Town), In("Binh", Town)], 0, 1), "Binh");

        (company.MayOpen, company.IsAlone, company.Count).Should().Be((false, false, 2));
    }

    [Fact]
    public void TheButtonOfAMemberWhoDoesNotLead_DoesNothing()
    {
        RiftView view = new() { HasProgress = true, MaxTier = 1 };
        RectangleF panel = RiftWindowLayout.Panel(1280, 720);
        RectangleF open = RiftWindowLayout.Primary(in panel);
        Vector2 at = new(open.X + (open.Width * 0.5f), open.Y + (open.Height * 0.5f));

        RiftModalWidget.HitTest(in view, in panel, at, 0, mayOpen: false).Should().Be(RiftWindowAction.None);
        RiftModalWidget.HitTest(in view, in panel, at, 0, mayOpen: true).Should().Be(RiftWindowAction.Open);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void AnOfferOfOneMember_IsTheOfferForOne(int members, bool alone)
    {
        RiftView view = new() { Phase = RiftPhase.Offer, Tier = 1, MaxTier = 1, MemberCount = (byte)members };

        RiftModalWidget.IsAloneOffer(in view).Should().Be(alone);
        RiftModalWidget.CanAgree(in view).Should().BeTrue("opening did not agree");
    }

    private static bool Inside(RectangleF part, RectangleF panel) =>
        part.X >= panel.X && part.Y >= panel.Y && part.Right <= panel.Right && part.Bottom <= panel.Bottom;

    private static bool Overlap(RectangleF a, RectangleF b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    [Fact]
    public void TheCards_StandInsideThePanel_AndApart()
    {
        RectangleF panel = RiftWindowLayout.Panel(1280, 720);
        RectangleF[] parts =
        [
            RiftWindowLayout.Stepper(in panel), RiftWindowLayout.Company(in panel), RiftWindowLayout.Prize(in panel),
            RiftWindowLayout.Ahead(in panel), RiftWindowLayout.Reason(in panel), RiftWindowLayout.Primary(in panel),
        ];
        RectangleF[] alone = [RiftWindowLayout.AloneRule(in panel, 0), RiftWindowLayout.AloneRule(in panel, 1), RiftWindowLayout.Agree(in panel), RiftWindowLayout.Decline(in panel)];

        foreach (RectangleF[] set in (RectangleF[][])[parts, alone])
        {
            for (int i = 0; i < set.Length; i++)
            {
                Inside(set[i], panel).Should().BeTrue($"part {i} is inside the window");
                for (int j = i + 1; j < set.Length; j++)
                {
                    Overlap(set[i], set[j]).Should().BeFalse($"parts {i} and {j} do not overlap");
                }
            }
        }
    }
}
