// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Serialization;
using Carbon.Primitives.Validation;
using FluentAssertions;
using Xunit;

namespace Carbon.Primitives.Tests;

/// <summary>The one reader of rule documents and the check of a lower_snake code (ADR-170).</summary>
public sealed partial class RuleDocumentTests
{
    [Theory]
    [InlineData("{", "a.json is malformed: *")]
    [InlineData("null", "a.json is empty.")]
    public void Read_NoDocument_ThrowsInvalidDataNamingTheFile(string json, string message)
    {
        Action read = () => RuleDocumentReader.Read(json, Context.Default.Sample, "a.json");

        read.Should().Throw<InvalidDataException>().WithMessage(message);
    }

    [Fact]
    public void Read_EmptyWithItsOwnWords_SaysThem()
    {
        Action read = () => RuleDocumentReader.Read("null", Context.Default.Sample, "a.json", "a.json: has nothing.");

        read.Should().Throw<InvalidDataException>().WithMessage("a.json: has nothing.");
    }

    [Theory]
    [InlineData("ab_1", true, true)]
    [InlineData("1ab", true, false)]
    [InlineData("1ab", false, true)]
    [InlineData("Ab", false, false)]
    [InlineData("a-b", false, false)]
    [InlineData("abcde", false, false)]
    [InlineData("", false, false)]
    [InlineData(null, false, false)]
    public void Matches_Code_FollowsTheCallersLimits(string? value, bool startsWithLetter, bool matches) =>
        LowerSnakeCode.Matches(value, 1, 4, startsWithLetter).Should().Be(matches);

    internal sealed class Sample
    {
        public int Value { get; init; }
    }

    [JsonSerializable(typeof(Sample))]
    private sealed partial class Context : JsonSerializerContext;
}
