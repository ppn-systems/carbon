// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;
using Carbon.Application.World.Hosting;

namespace Carbon.Architecture.Tests;

/// <summary>
/// One clock for every test (prompt 179): a test that reads the wall clock passes or fails with the hour. Tests take
/// their clocks from <c>tests/shared</c>, every world a test builds has one, and the machine's clock is read only where
/// a file below says why.
/// </summary>
public sealed class TestClockGuardTests
{
    private const string SharedClocks = "use Carbon.Testing.ManualClock (moved by hand), TickClock (moves with a world's ticks), SkippingClock (ends every wait at once) or TimerClock (ends a delay when moved past it)";

    /// <summary>The files that read the machine's clock, each with the reason no clock of the test can stand in.</summary>
    private static readonly Dictionary<string, string> s_machineClock = new(StringComparer.Ordinal)
    {
        ["tests/engine/Carbon.Economy.Tests/SeasonCalendarTests.cs"] = "the shipped calendar must cover the twelve months after today",
        ["tests/server/Carbon.Host.Tests/OperatorHostProcessTests.cs"] = "a real host process stamps its own start",
        ["tests/server/Carbon.Host.Tests/OperatorStatusTests.cs"] = "a real file's write time",
        ["tests/desktop/Carbon.Desktop.Tests/OfferClosingTests.cs"] = "ChatSession stamps a notice with the machine's clock and takes no other",
        ["tests/desktop/Carbon.Desktop.Tests/Live/TradeLiveTests.cs"] = "the client's session opens Confirm on the machine's clock and takes no other",
        ["tests/desktop/Carbon.Desktop.Tests/Live/LanDoorLiveTests.cs"] = "the client's session opens Confirm on the machine's clock and takes no other",
        ["tests/desktop/Carbon.Desktop.Tests/WindowAllocationTests.cs"] = "the social window words how long ago on the machine's clock and takes no other",
        ["tests/desktop/Carbon.Desktop.Tests/HudFrameAllocationTests.cs"] = "the trader and trade windows count down on the machine's clock and take no other",
        ["tests/desktop/Carbon.Desktop.Tests/AnsweredInvitationTests.cs"] = "the chat panel of a HudUiState and the duel card run on the machine's clock and take no other",
        ["tests/desktop/Carbon.Desktop.Tests/SkillMasterWindowTests.cs"] = "the training window counts down on the machine's clock and takes no other",
        ["tests/desktop/Carbon.Desktop.Tests/SkillWindowsTests.cs"] = "the keyboard of a training under way, which counts down on the machine's clock",
    };

    [Fact]
    public void Tests_DeriveNoClockOfTheirOwn() =>
        Violations.ShouldBeEmpty(
            Sources().Where(source => !source.File.StartsWith("tests/shared/", StringComparison.Ordinal))
                .SelectMany(source => FindOwnClocks(source.Text).Select(found => $"{source.File}: {found}")),
            $"a clock is written once, in tests/shared: {SharedClocks}");

    [Fact]
    public void Tests_BuildEveryWorldWithAClock() =>
        Violations.ShouldBeEmpty(
            Sources().SelectMany(source => FindWorldsWithoutClock(source.Text).Select(found => $"{source.File}:{found}")),
            $"a world without a clock follows the real day, with its bosses, seasons and weather: set Time, and {SharedClocks}");

    [Fact]
    public void Tests_ReadTheMachinesClockOnlyWhereTheReasonIsListed() =>
        Violations.ShouldBeEmpty(
            Sources().Where(source => !s_machineClock.ContainsKey(source.File))
                .SelectMany(source => FindMachineClockReads(source.Text).Select(found => $"{source.File}:{found}")),
            $"the test must pass at any hour: {SharedClocks}, or list the file with its reason in this guard");

    [Fact]
    public void MachineClockList_NamesOnlyFilesThatStillReadIt() =>
        Violations.ShouldBeEmpty(
            s_machineClock.Keys.Where(file => !Sources().Any(source => source.File == file && FindMachineClockReads(source.Text).Count > 0)),
            "an entry that is no longer needed is removed from the list");

    [Theory]
    [InlineData("class Steps : TimeProvider { }")]
    [InlineData("sealed class Fixed(DateTimeOffset now) : System.TimeProvider { }")]
    public void OwnClockRule_WhenATestDerivesOne_ReportsIt(string source) => FindOwnClocks(source).Should().ContainSingle();

    [Theory]
    [InlineData("var d = new AuthoritativeWorldDependencies { WorldSeed = 1UL };")]
    [InlineData("AuthoritativeWorldDependencies d = new() { WorldSeed = 1UL };")]
    [InlineData("class C { AuthoritativeWorldDependencies Make() => new() { WorldSeed = 1UL }; }")]
    [InlineData("class C { AuthoritativeWorldDependencies _d; C() => _d = new() { WorldSeed = 1UL }; }")]
    [InlineData("var d = new AuthoritativeWorldDependencies { Time = null };")]
    [InlineData("var d = TestWorld.Dependencies(sink) with { Time = null };")]
    [InlineData("var d = TestWorld.Dependencies(sink) with { Time = null! };")]
    [InlineData("var d = TestWorld.Dependencies(sink) with { Time = default! };")]
    [InlineData("var d = TestWorld.Dependencies(sink) with { Time = default(TimeProvider)! };")]
    public void WorldClockRule_WhenAWorldHasNoClock_ReportsIt(string source) => FindWorldsWithoutClock(source).Should().ContainSingle();

    [Theory]
    [InlineData("var d = new AuthoritativeWorldDependencies { Time = clock };")]
    [InlineData("var d = TestWorld.Dependencies(sink) with { TileSize = 16f };")]
    public void WorldClockRule_WhenAWorldHasAClock_ReportsNothing(string source) => FindWorldsWithoutClock(source).Should().BeEmpty();

    [Theory]
    [InlineData("var now = DateTimeOffset.UtcNow;")]
    [InlineData("var now = System.DateTime.UtcNow;")]
    [InlineData("var now = DateTime.Now;")]
    [InlineData("var clock = TimeProvider.System;")]
    public void MachineClockRule_WhenATestReadsIt_ReportsIt(string source) => FindMachineClockReads(source).Should().ContainSingle();

    [Fact]
    public void MachineClockRule_WhenATestReadsItsOwnClock_ReportsNothing() =>
        FindMachineClockReads("var now = clock.Now; var later = ManualClock.DefaultStart; var s = \"DateTime.UtcNow\";").Should().BeEmpty();

    private static IEnumerable<(string File, string Text)> Sources() =>
        RepositoryLayout.TrackedFiles("tests")
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal))
            .Select(file => (file, Path.Combine(RepositoryLayout.Root, file)))
            .Where(source => File.Exists(source.Item2))
            .Select(source => (source.file, File.ReadAllText(source.Item2)));

    private static SyntaxNode Parse(string source) => CSharpSyntaxTree.ParseText(source).GetRoot();

    private static int Line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    private static List<string> FindOwnClocks(string source) =>
        [.. Parse(source).DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Where(type => type.BaseList?.Types.Any(basis => Names(basis.Type, "TimeProvider")) == true)
            .Select(type => type.Identifier.ValueText)];

    private static List<string> FindMachineClockReads(string source) =>
        [.. Parse(source).DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Where(access => access.Name.Identifier.ValueText switch
            {
                "UtcNow" or "Now" => Names(access.Expression, "DateTime") || Names(access.Expression, "DateTimeOffset"),
                "System" => Names(access.Expression, "TimeProvider"),
                _ => false,
            })
            .Select(access => $"{Line(access)}: {access}")];

    /// <summary>
    /// Worlds built without a clock: a dependencies object that sets no <c>Time</c>, and a <c>with</c> expression that
    /// takes the clock of <c>TestWorld</c> away again.
    /// </summary>
    private static List<string> FindWorldsWithoutClock(string source)
    {
        SyntaxNode root = Parse(source);
        IEnumerable<SyntaxNode> built = root.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>()
            .Where(creation => (creation is ObjectCreationExpressionSyntax spelled ? spelled.Type : TargetType(creation)) is { } type &&
                Names(type, "AuthoritativeWorldDependencies") &&
                !Sets(creation.Initializer).Any(set => IsClock(set.Right)));
        IEnumerable<SyntaxNode> changed = root.DescendantNodes().OfType<WithExpressionSyntax>()
            .Where(with => Sets(with.Initializer).Any(set => !IsClock(set.Right)));
        return [.. built.Concat(changed).Select(node => $"{Line(node)}: a world without a clock")];
    }

    // The assignments to Time in an initializer.
    private static IEnumerable<AssignmentExpressionSyntax> Sets(InitializerExpressionSyntax? initializer) =>
        initializer?.Expressions.OfType<AssignmentExpressionSyntax>().Where(set => set.Left.ToString() == "Time") ?? [];

    // Nothing stays nothing behind a "!" or parentheses.
    private static bool IsClock(ExpressionSyntax value) => value switch
    {
        PostfixUnaryExpressionSyntax forgiven => IsClock(forgiven.Operand),
        ParenthesizedExpressionSyntax parenthesized => IsClock(parenthesized.Expression),
        DefaultExpressionSyntax => false,
        _ => !value.IsKind(SyntaxKind.NullLiteralExpression) && !value.IsKind(SyntaxKind.DefaultLiteralExpression),
    };

    /// <summary>The type a <c>new(...)</c> builds, as far as the file says it: a declaration, a member or a return type.</summary>
    private static TypeSyntax? TargetType(SyntaxNode creation) => creation.Parent switch
    {
        EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } => declaration.Type,
        EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax property } => property.Type,
        AssignmentExpressionSyntax assignment => MemberType(assignment),
        ReturnStatementSyntax or ArrowExpressionClauseSyntax => creation.Ancestors().Select(node => node switch
        {
            MethodDeclarationSyntax method => method.ReturnType,
            LocalFunctionStatementSyntax function => function.ReturnType,
            PropertyDeclarationSyntax property => property.Type,
            _ => null,
        }).FirstOrDefault(returned => returned is not null),
        _ => null,
    };

    // The declared type of the field or property of the enclosing class that is assigned to.
    private static TypeSyntax? MemberType(AssignmentExpressionSyntax assignment)
    {
        string name = assignment.Left switch
        {
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => access.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => string.Empty,
        };
        return assignment.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Members.Select(member => member switch
        {
            FieldDeclarationSyntax field when field.Declaration.Variables.Any(v => v.Identifier.ValueText == name) => field.Declaration.Type,
            PropertyDeclarationSyntax property when property.Identifier.ValueText == name => property.Type,
            _ => null,
        }).FirstOrDefault(declared => declared is not null);
    }

    // Whether the last name of a type or qualified expression is the given one, with or without '?'.
    private static bool Names(SyntaxNode node, string name) => node switch
    {
        NullableTypeSyntax nullable => Names(nullable.ElementType, name),
        QualifiedNameSyntax qualified => Names(qualified.Right, name),
        AliasQualifiedNameSyntax alias => Names(alias.Name, name),
        MemberAccessExpressionSyntax access => Names(access.Name, name),
        SimpleNameSyntax simple => simple.Identifier.ValueText == name,
        _ => false,
    };
}
