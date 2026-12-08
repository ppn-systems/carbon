// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Menu.Forms;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Ui.Menu.Forms.Character;

namespace Carbon.Desktop.Tests;

/// <summary>The character creator's name rules and turntable (docs/art/menu-ui.md rule 18).</summary>
public sealed class CharacterCreatorRulesTests
{
    [Theory]
    [InlineData("k", "character.name.length")]
    [InlineData("abcdefghijklmnopqrstu", "character.name.length")]
    [InlineData("hùng", "character.name.chars")]
    [InlineData("ayla stone", "character.name.chars")]
    [InlineData("Ayla", "character.name.chars")]
    [InlineData("ayla_2", "character.name.chars")]
    [InlineData("  ayla  ", "character.name.chars")]
    [InlineData("ay", null)]
    [InlineData("ayla2", null)]
    public void CharacterNameError_MirrorsTheServersIdentifierRule(string name, string? expected) =>
        AccountRules.CharacterNameError(name).Should().Be(expected, "the client explains what the server would refuse (CharacterNameRules: 2-20 lowercase ASCII a-z and 0-9)");

    [Theory]
    [InlineData('A', 'a')]
    [InlineData('Z', 'z')]
    [InlineData('a', 'a')]
    [InlineData('0', '0')]
    [InlineData('_', '_')]
    [InlineData(' ', ' ')]
    public void NormalizeCharacterNameChar_LowercasesOnlyAsciiUppercase(char typed, char expected) =>
        AccountRules.NormalizeCharacterNameChar(typed).Should().Be(expected);

    [Fact]
    public void CharacterTurntable_LeftAloneTurnsAQuarterEveryStep()
    {
        CharacterTurntable turntable = new(animate: true);

        turntable.Advance(CharacterTurntable.AutoStepSeconds - 0.01f);
        turntable.Index.Should().Be(0);
        turntable.Advance(0.02f);
        turntable.Index.Should().Be(1, "every side is shown in turn");
    }

    [Fact]
    public void CharacterTurntable_AManualTurnPausesTheAutomaticTurning()
    {
        CharacterTurntable turntable = new(animate: true);
        turntable.Turn(-1);
        turntable.Index.Should().Be(3, "left from south wraps to east");

        turntable.Advance(CharacterTurntable.ResumeSeconds - 0.1f);
        turntable.Index.Should().Be(3, "the player's choice holds for a while");
        turntable.Advance(0.1f + CharacterTurntable.AutoStepSeconds);
        turntable.Index.Should().Be(0, "then the turntable carries on");
    }

    [Fact]
    public void CharacterTurntable_WithMotionOff_OnlyTurnsWhenAsked()
    {
        CharacterTurntable turntable = new(animate: false);
        turntable.Advance(60f);
        turntable.Index.Should().Be(0);

        turntable.Turn(1);
        turntable.Index.Should().Be(1);
    }
}
