// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Common;
using Carbon.Contracts.Config;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nalix.Abstractions.Networking.Packets;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// The rules of the two-client live scenarios (<c>tests/desktop/Carbon.Desktop.Tests/Live</c>): which client packets no
/// scenario sends, that they never run beside each other or wait a fixed time, and that CI runs them in a step of their own.
/// </summary>
/// <remarks>
/// A packet counts as sent when a test names it in <c>ShouldHaveSent(typeof(…))</c>, which the live host checks as the
/// test runs. <c>LiveOpcodeAllowlist.txt</c> lists the rest and only shrinks.
/// </remarks>
public sealed partial class LiveTestRulesTests
{
    private const string LiveDirectory = "tests/desktop/Carbon.Desktop.Tests/Live";

    private static readonly Assembly[] s_contractAssemblies =
    [
        typeof(SharedOpCode).Assembly,
        typeof(ConfigOpCode).Assembly,
        typeof(IdentityOpCode).Assembly,
        typeof(MapOpCode).Assembly,
        typeof(EntityOpCode).Assembly,
        typeof(ItemOpCode).Assembly,
        typeof(SocialOpCode).Assembly,
        typeof(AdventureOpCode).Assembly,
    ];

    [Fact]
    public void ClientPackets_AreSentByALiveTestOrListed()
    {
        HashSet<string> packets = [.. s_contractAssemblies
            .SelectMany(static a => a.GetTypes())
            .Where(static t => t is { IsClass: true, IsAbstract: false } && typeof(IPacketStaticOpcode).IsAssignableFrom(t))
            .Where(static t => t.Namespace?.EndsWith(".C2S", StringComparison.Ordinal) ?? false)
            .Select(static t => t.Name)];
        HashSet<string> sent = ClaimedSends(LocalizationStore.ParseSources("tests/desktop").Select(static s => s.Tree));
        HashSet<string> listed = [.. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, "tests", "architecture", "Carbon.Architecture.Tests", "LiveOpcodeAllowlist.txt"))
            .Select(static line => line.Trim())
            .Where(static line => line.Length > 0 && line[0] != '#')];

        packets.Should().NotBeEmpty();
        Violations.ShouldBeEmpty(
            packets.Where(p => !sent.Contains(p) && !listed.Contains(p)),
            "a client packet no live test sends needs a scenario, or a line in LiveOpcodeAllowlist.txt");
        Violations.ShouldBeEmpty(
            listed.Where(p => sent.Contains(p) || !packets.Contains(p)),
            "these lines of LiveOpcodeAllowlist.txt are sent by a live test now, or name no client packet: delete them (the list only shrinks)");
    }

    [Fact]
    public void ClaimedSends_ReadsOnlyShouldHaveSent()
    {
        SyntaxTree tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(
            "class C { void M() { live.ShouldHaveSent(typeof(Ns.CraftItem), typeof(MailSend)); Other(typeof(SignIn)); } }");

        ClaimedSends([tree]).Should().BeEquivalentTo("CraftItem", "MailSend");
    }

    [Fact]
    public void LiveScenarios_RunSeriallyAndNeverSleep()
    {
        string[] scenarios = [.. Directory.GetFiles(Path.Combine(RepositoryLayout.Root, LiveDirectory), "*Tests.cs")];

        scenarios.Should().NotBeEmpty();
        Violations.ShouldBeEmpty(
            scenarios.Where(static f => !File.ReadAllText(f).Contains("[Collection(LiveHostGroup.Name)]", StringComparison.Ordinal))
                .Select(RepositoryLayout.Relative),
            "a live host shares process-wide Nalix state, so every scenario is in the serial Live host collection");
        Violations.ShouldBeEmpty(
            scenarios.Where(static f => FixedSleep().IsMatch(File.ReadAllText(f))).Select(RepositoryLayout.Relative),
            "a scenario waits on a condition (LiveWorld.UntilAsync), never on a fixed time");
    }

    [Fact]
    public void CiWorkflow_RunsTheLiveScenariosInAThreeMinuteStepOfTheLiveJob()
    {
        const string Run = "run: dotnet test tests/Carbon.Desktop.Tests.slnx -c Release --no-build --filter ";
        string workflow = File.ReadAllText(Path.Combine(RepositoryLayout.Root, ".github", "workflows", "ci.yml")).ReplaceLineEndings("\n");

        int desktopStart = workflow.IndexOf("\n  test-desktop:\n", StringComparison.Ordinal);
        string desktopJob = workflow[desktopStart..workflow.IndexOf("\n  test-live:\n", desktopStart, StringComparison.Ordinal)];
        desktopJob.Should().Contain("run: python3 -I tools/ci/shards.py run tests/Carbon.Desktop.Tests.slnx ")
            .And.Contain("--exclude Carbon.Desktop.Tests.Live. ")
            .And.Contain("tools/ci/trx.py check");

        int liveStart = workflow.IndexOf("\n  test-live:\n", StringComparison.Ordinal);
        string liveJob = workflow[liveStart..workflow.IndexOf("\n  test-host:\n", liveStart, StringComparison.Ordinal)];
        string[] steps = liveJob.Split("\n      - ");
        int liveStep = Array.FindIndex(steps, static s => s.StartsWith("name: Test two live clients\n", StringComparison.Ordinal));

        liveJob.Should().NotContain("matrix:", "real loopback servers and clients run once on a quiet runner")
            .And.Contain("needs.changes.outputs.desktop == 'true'");
        steps[liveStep].Should().Contain(Run + "\"FullyQualifiedName~Carbon.Desktop.Tests.Live.\"")
            .And.Contain("timeout-minutes: 3\n")
            .And.Contain("if: ${{ !cancelled() && steps.prepare.outcome == 'success' }}");
        steps[liveStep + 1].Should().StartWith("name: Test load bots\n")
            .And.Contain("if: ${{ !cancelled() && steps.prepare.outcome == 'success' }}", "it runs when the step before it failed");
        steps[liveStep + 2].Should().Contain("tools/ci/trx.py check")
            .And.Contain("=${{ steps.live.outcome }}")
            .And.Contain("=${{ steps.load-bots.outcome }}");
    }

    private static HashSet<string> ClaimedSends(IEnumerable<SyntaxTree> trees) =>
    [
        .. trees
            .SelectMany(static t => t.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            .Where(static i => i.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ShouldHaveSent" })
            .SelectMany(static i => i.ArgumentList.Arguments)
            .Select(static a => a.Expression)
            .OfType<TypeOfExpressionSyntax>()
            .Select(static t => t.Type is QualifiedNameSyntax qualified ? qualified.Right.Identifier.ValueText : t.Type.ToString()),
    ];

    [GeneratedRegex(@"Task\.Delay|Thread\.Sleep")]
    private static partial Regex FixedSleep();
}
