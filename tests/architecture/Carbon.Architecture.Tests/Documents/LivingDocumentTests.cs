// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>
/// What a living document names is there: every tracked Markdown file outside the records (execution prompts, archive
/// and ADRs). There is no list of exceptions; a false alarm is ended by the form of the reference or by a better rule.
/// </summary>
public sealed class LivingDocumentTests : IClassFixture<LivingDocumentFixture>
{
    private readonly DocumentRules _rules;

    public LivingDocumentTests(LivingDocumentFixture fixture)
    {
        System.ArgumentNullException.ThrowIfNull(fixture);
        _rules = fixture.Rules;
    }

    [Fact]
    public void LivingDocuments_ShouldBeFound() => _rules.Documents.Should().NotBeEmpty("a guard that read nothing proves nothing");

    [Fact]
    public void Links_ShouldLeadSomewhere() => Check(_rules.Link.Faults(_rules.Documents));

    [Fact]
    public void Paths_ShouldExist() => Check(_rules.Path.Faults(_rules.Documents));

    [Fact]
    public void TypesAndMembers_ShouldBeDeclared() => Check(_rules.Symbol.Faults(_rules.Documents));

    [Fact]
    public void ConfigKeys_ShouldBeShipped() => Check(_rules.ConfigKey.Faults(_rules.Documents));

    [Fact]
    public void EnvironmentNames_ShouldBeRead() => Check(_rules.EnvironmentName.Faults(_rules.Documents));

    [Fact]
    public void Commands_ShouldBeRegistered() => Check(_rules.Command.Faults(_rules.Documents));

    [Fact]
    public void PacketOpcodes_ShouldMatchTheContracts() => Check(_rules.Opcode.Faults(_rules.Documents));

    [Fact]
    public void Translations_ShouldSayTheSame() => Check(_rules.Twin.Faults(_rules.Documents));

    [Fact]
    public void Screenshots_ShouldBeShown() => Check(_rules.ShownPicture.Faults(_rules.Documents));

    [Fact]
    public void DocumentPathsInSources_ShouldExist() => Check(_rules.SourceDocumentPath.Faults());

    private static void Check(IEnumerable<string> faults) =>
        Violations.ShouldBeEmpty(faults, "a living document says what the repository holds (carbon-docs-style)");
}
