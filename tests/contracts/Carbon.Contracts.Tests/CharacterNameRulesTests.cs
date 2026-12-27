// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Characters;
using Xunit;

namespace Carbon.Contracts.Tests;

public sealed class CharacterNameRulesTests
{
    [Theory]
    [InlineData("ab")]
    [InlineData("hero")]
    [InlineData("hero123")]
    [InlineData("a1b2c3d4e5f6g7h8i9j0")]
    public void Validate_ValidLowercaseAlphanumericNames_ReturnsNone(string name)
    {
        Assert.Equal(CharacterNameValidationError.None, CharacterNameRules.Validate(name));
        Assert.True(CharacterNameRules.IsValid(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("abcdefghijklmnopqrstu")]
    public void Validate_InvalidLength_ReturnsLength(string? name)
    {
        Assert.Equal(CharacterNameValidationError.Length, CharacterNameRules.Validate(name));
        Assert.False(CharacterNameRules.IsValid(name));
    }

    [Theory]
    [InlineData("Hero")]
    [InlineData("HERO")]
    [InlineData("hero_1")]
    [InlineData("hero 1")]
    [InlineData(" hero")]
    [InlineData("hero ")]
    [InlineData("hùng")]
    [InlineData("ánh")]
    [InlineData("hero!")]
    public void Validate_DisallowedCharacters_ReturnsInvalidCharacters(string name)
    {
        Assert.Equal(CharacterNameValidationError.InvalidCharacters, CharacterNameRules.Validate(name));
        Assert.False(CharacterNameRules.IsValid(name));
    }

    [Theory]
    [InlineData('A', 'a')]
    [InlineData('Z', 'z')]
    [InlineData('a', 'a')]
    [InlineData('5', '5')]
    [InlineData('_', '_')]
    [InlineData(' ', ' ')]
    [InlineData('\u00C0', '\u00C0')]
    public void NormalizeInputChar_LowercasesOnlyAsciiUppercase(char input, char expected) =>
        Assert.Equal(expected, CharacterNameRules.NormalizeInputChar(input));
}
