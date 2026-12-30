// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Application.Chat;
using Carbon.Application.Chat.RateLimiting;
using Carbon.Application.World.Core.Text;
using Carbon.Economy;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The masked word list and <c>chat.json</c> (ADR-058).</summary>
public sealed class ChatProfanityMaskTests
{
    [Theory]
    [InlineData("you shit", "you ****")]
    [InlineData("SHIT happens", "**** happens")]
    [InlineData("shitake mushrooms", "shitake mushrooms")]
    [InlineData("vãi lồn thật", "*** *** thật")]
    [InlineData("clean line", "clean line")]
    public void Apply_MasksWholeListedWordsOnly(string input, string expected)
    {
        ChatProfanityMask mask = new(["shit", "vãi lồn", "lồn"]);

        mask.Apply(input).Should().Be(expected);
    }

    [Fact]
    public void Apply_UnchangedText_ReturnsTheSameInstance()
    {
        ChatProfanityMask mask = new(["shit"]);
        string text = "nothing to hide";

        mask.Apply(text).Should().BeSameAs(text);
    }

    [Fact]
    public void ShippedChatJson_ParsesWithTheDocumentedLimits()
    {
        string dir = GameEconomy.FindConfigDirectory(System.AppContext.BaseDirectory)!;
        ChatRules rules = ChatRules.Parse(File.ReadAllText(Path.Combine(dir, "chat.json")));

        rules.MaxTextLength.Should().Be(160);
        rules.AllChannels.Should().Be(new ChatRateLimit(5, 10f));
        rules.World.Should().Be(new ChatRateLimit(1, 5f));
        rules.MuteStepsSeconds.Should().Equal(30f, 120f, 600f, 3600f);
        rules.MaskedWords.Should().NotBeEmpty();
    }

    [Fact]
    public void Parse_NonPositiveLimit_IsRefused()
    {
        System.Action parse = () => ChatRules.Parse("""{ "world": { "messages": 0, "seconds": 5 } }""");

        parse.Should().Throw<InvalidDataException>();
    }
}
