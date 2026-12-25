// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>The written form of a command shape (ADR-132 D2).</summary>
public sealed class CommandShapeWireTests
{
    [Fact]
    public void ReservedCharactersOfAWordAreEscaped_SoAWordIsNeverReadAsSomethingElse()
    {
        CommandArgument argument = new("a <b>", false, CommandArgumentKind.Item, ["$player", "x|y", "a;b", @"c\d", "[e]:f"]);
        string wire = CommandTreeWireCodec.Encode("x", [], new CommandShape([new CommandForm([argument])]));

        Assert.True(CommandTreeWireCodec.TryDecode(wire, out _, out _, out CommandShape? shape, out _));
        CommandArgument read = Assert.Single(Assert.Single(shape!.Forms).Arguments);
        Assert.Equal(argument.Name, read.Name);
        Assert.Equal(argument.Kind, read.Kind);
        Assert.Equal(argument.Words, read.Words);
    }

    [Theory]
    [InlineData("junk")]
    [InlineData("=<")]
    [InlineData("=<a>")]
    [InlineData("=<a:x]")]
    [InlineData("=<a:x> ")]
    [InlineData("=<a:x><b:y>")]
    [InlineData("=<:x>")]
    [InlineData("=<a:$nothing>")]
    [InlineData("=<a:$item|$item>")]
    [InlineData("=<a:x\\")]
    public void DamagedTextGivesNoShapeAndNoException(string third)
    {
        Assert.True(CommandTreeWireCodec.TryDecode("x||" + third, out _, out _, out CommandShape? shape, out string note));
        Assert.Null(shape);
        Assert.Empty(note);
    }

    [Fact]
    public void RandomTextNeverThrows()
    {
        const string Alphabet = "=#<>[]:|$; \\abitem";
        Random random = new(214);
        Span<char> text = stackalloc char[24];
        for (int run = 0; run < 20_000; run++)
        {
            int length = random.Next(text.Length);
            for (int i = 0; i < length; i++)
            {
                text[i] = Alphabet[random.Next(Alphabet.Length)];
            }

            _ = CommandTreeWireCodec.TryDecode("x||=" + new string(text[..length]), out _, out _, out _, out _);
        }
    }

    [Fact]
    public void ADescriptionIsNeverReadAsAShape_AndASeparatorInANameAddsNoPart()
    {
        string wire = CommandTreeWireCodec.EncodeNote("x||=<a:$item>", [], "=<a:$item>");

        Assert.True(CommandTreeWireCodec.TryDecode(wire, out string name, out _, out CommandShape? shape, out string note));
        Assert.Equal("x=<a:$item>", name);
        Assert.Null(shape);
        Assert.Equal("=<a:$item>", note);
    }
}
