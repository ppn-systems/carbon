// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Bounties;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The line of a claimed contract names everything it paid, in one sentence (ADR-224).</summary>
[Collection(GameTextGroup.Name)]
public sealed class BountyPaidLineTests : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose() => GameText.Current = _previous;

    [Theory]
    [InlineData("en", "320,12,2,45", "Bounty complete! You earned 320 Gold, 12 Diamonds, 2 Lucky Spin Tickets and 45 minutes off your skill training.")]
    [InlineData("en", "1200,1,1,done", "Bounty complete! You earned 1,200 Gold, 1 Diamond, 1 Lucky Spin Ticket and a finished skill training.")]
    [InlineData("en", "36,0,0,0", "Bounty complete! You earned 36 Gold.")]
    [InlineData("en", "36,0,1,0", "Bounty complete! You earned 36 Gold and 1 Lucky Spin Ticket.")]
    [InlineData("vi", "320,12,2,45", "Hoàn thành truy nã! Bạn nhận được 320 Vàng, 12 Kim Cương, 2 Vé Vòng Quay May Mắn và 45 phút luyện kỹ năng được rút ngắn.")]
    [InlineData("vi", "36,0,0,done", "Hoàn thành truy nã! Bạn nhận được 36 Vàng và một kỹ năng vừa luyện xong.")]
    public void TheLine_NamesWhatWasPaid(string language, string args, string line)
    {
        Localizer words = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = words.SetLanguage(language);
        GameText.Current = words;

        BountyPaidText.Of((args ?? string.Empty).Split(',')).Should().Be(line);
    }
}
