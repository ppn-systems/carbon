// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text;
using Carbon.Configuration.Ini;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

/// <summary>The tolerant read of a file a person may have edited: a bad line costs that line.</summary>
public sealed class IniReadableLinesTests
{
    [Theory]
    [InlineData("this line is broken")]
    [InlineData("Bad-Key = 1")]
    [InlineData("a = \\q")]
    [InlineData("keep = 2")]
    public void ParseReadable_ABadLine_CostsThatLine(string bad)
    {
        List<int> skipped = [];

        IniDocument doc = IniDocument.ParseReadable(Encoding.UTF8.GetBytes($"[s]\nkeep = 1\n{bad}\nafter = 3\n"), skipped);

        skipped.Should().Equal(3);
        doc.ToDictionary().Should().Equal(new Dictionary<string, string> { ["s.keep"] = "1", ["s.after"] = "3" });
    }

    [Theory]
    [InlineData("[broken")]
    [InlineData("broken]")]
    [InlineData("[Bad Name]")]
    public void ParseReadable_ABadSectionHeader_DropsItsKeysAndNotTheNextSection(string header)
    {
        List<int> skipped = [];

        IniDocument doc = IniDocument.ParseReadable(Encoding.UTF8.GetBytes($"[first]\na = 1\n{header}\nb = 2\n[last]\nc = 3\n"), skipped);

        skipped.Should().Equal(3, 4);
        doc.ToDictionary().Should().Equal(new Dictionary<string, string> { ["first.a"] = "1", ["last.c"] = "3" });
    }

    [Fact]
    public void ParseReadable_ARepeatedSection_AddsItsNewKeys()
    {
        List<int> skipped = [];

        IniDocument doc = IniDocument.ParseReadable("[s]\na = 1\n[s]\nb = 2\n"u8, skipped);

        skipped.Should().Equal(3);
        doc.Sections.Should().Equal("s");
        doc.ToDictionary().Should().Equal(new Dictionary<string, string> { ["s.a"] = "1", ["s.b"] = "2" });
    }

    [Fact]
    public void ParseReadable_AByteOrderMark_IsNotABadLine()
    {
        List<int> skipped = [];

        IniDocument doc = IniDocument.ParseReadable([0xEF, 0xBB, 0xBF, (byte)'a', (byte)'=', (byte)'1'], skipped);

        skipped.Should().BeEmpty();
        doc.TryGetValue("a", out string value).Should().BeTrue();
        value.Should().Be("1");
    }

    [Fact]
    public void ParseReadable_BytesThatAreNoText_CostTheirLine()
    {
        List<int> skipped = [];

        IniDocument doc = IniDocument.ParseReadable([(byte)'a', (byte)'=', 0xFF, (byte)'\n', (byte)'b', (byte)'=', (byte)'2'], skipped);

        skipped.Should().Equal(1);
        doc.ToDictionary().Should().Equal(new Dictionary<string, string> { ["b"] = "2" });
    }
}
