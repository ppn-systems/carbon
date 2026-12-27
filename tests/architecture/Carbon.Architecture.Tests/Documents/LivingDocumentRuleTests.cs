// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Each rule finds a small text that breaks it and accepts one that keeps it.</summary>
public sealed class LivingDocumentRuleTests
{
    private const string Docs = "docs";

    private static readonly TrackedTree s_tree = TrackedTree.Of(
        ($"{Docs}/a.md", "# A title\n## Part two: the `rest`\n"),
        ($"{Docs}/screenshots/shown.png", string.Empty),
        ("engine/Carbon.Maps/MapProp.cs", "namespace Carbon.Maps; public class Base { public int Width; } public class MapProp : Base { public void Fell() {} }"),
        ("resources/config/economy.json", """{ "gold": { "chance": 10, "rows": [ { "tier": 1 } ] } }"""),
        ("tools/run.sh", "echo $CARBON_SEED"),
        ("server/Words.cs", "// CARBON_SILENT is only told of.\n#if DEBUG\nclass Words { string _name = \"CARBON_PORT\"; }\n#endif\n"));

    private static readonly DeclaredNames s_names = new(
        new System.Lazy<TypeCatalog>(AssemblyDeclarations.Read),
        new System.Lazy<TypeCatalog>(() => SourceDeclarations.Read([s_tree.Text("engine/Carbon.Maps/MapProp.cs")])),
        new HashSet<string> { "Ultz.Native.GLFW" });

    [Theory]
    [InlineData("[a](a.md) [b](a.md#part-two-the-rest) [c](https://example.org/x.md) [d](../engine)", 0)]
    [InlineData("[a](missing.md)", 1)]
    [InlineData("[a](a.md#part-three)", 1)]
    [InlineData("![a](../../outside.png)", 1)]
    [InlineData("`[a](missing.md)`", 0)]
    public void Links(string text, int faults) => Faults(new LinkRule(s_tree), text).Should().HaveCount(faults);

    [Theory]
    [InlineData("`engine/Carbon.Maps/MapProp.cs:12` `engine/Carbon.Maps/` `engine/*/*.cs` `MapProp.cs` `<name>.json` `contact_sheet.png`", 0)]
    [InlineData("`engine/Carbon.Maps/MapTree.cs`", 1)]
    [InlineData("`resources/config/{economy,loot}.json`", 1)]
    [InlineData("`MapTree.cs`", 1)]
    [InlineData("```\nengine/nothing\n```", 0)]
    public void Paths(string text, int faults) => Faults(new PathRule(s_tree), text).Should().HaveCount(faults);

    [Theory]
    [InlineData("`MapProp` `MapProp.Fell()` `MapProp.Width` `Carbon.Maps` `Carbon.Maps.MapProp` `List<T>.Count` `Ultz.Native.GLFW`", 0)]
    [InlineData("`MapProp.ToString()` `HEAD` `def.ToolTier` `economy.json` `Quit Game` `*Service`", 0)]
    [InlineData("`MapTree`", 1)]
    [InlineData("`MapProp.Grow`", 1)]
    [InlineData("`Carbon.Server.MapProp`", 1)]
    [InlineData("```mermaid\nsequenceDiagram\n    C->>T: MapProp, ChaCha20-Poly1305 and UDP\n```", 0)]
    [InlineData("```mermaid\nsequenceDiagram\n    C->>T: CharacterPick\n```", 1)]
    [InlineData("```mermaid\nflowchart LR\n    a[\"Carbon.Gone\"]\n```", 1)]
    public void Symbols(string text, int faults) => Faults(new SymbolRule(s_names), text).Should().HaveCount(faults);

    [Theory]
    [InlineData("`economy.json:gold.chance` `resources/config/economy.json:gold.rows.tier` `economy.json:gold.*`", 0)]
    [InlineData("`economy.json:gold.odds`", 1)]
    [InlineData("`loot.json:gold`", 1)]
    [InlineData("`economy.json → gold`", 1)]
    public void ConfigKeys(string text, int faults) =>
        Faults(new ConfigKeyRule(new ConfigFiles(s_tree)), text).Should().HaveCount(faults);

    [Theory]
    [InlineData("`CARBON_SEED=4` `CARBON_PORT` `CARBON_DEBUG_*`", 0)]
    [InlineData("`CARBON_SILENT`", 1)]
    [InlineData("`CARBON_SPEED`", 1)]
    public void EnvironmentNames(string text, int faults) =>
        Faults(new EnvironmentNameRule(VariablesInUse.Read(s_tree)), text).Should().HaveCount(faults);

    [Theory]
    [InlineData("`/stop cancel` `/data/` `/tmp/x`", 0)]
    [InlineData("`/halt`", 1)]
    public void Commands(string text, int faults) =>
        Faults(new CommandRule(new HashSet<string> { "stop" }), text).Should().HaveCount(faults);

    [Theory]
    [InlineData("`PartyPing` (`0x500C`, client)", 0)]
    [InlineData("`PartyPing` (`0x500D`)", 1)]
    [InlineData("`PartyPong` (`0x500C`)", 1)]
    public void Opcodes(string text, int faults) =>
        Faults(new OpcodeRule(new Dictionary<string, ushort> { ["PartyPing"] = 0x500C }), text).Should().HaveCount(faults);

    [Fact]
    public void RegisteredCommands_HoldTheVerbsAndAliasesOfClientAndServer()
    {
        TrackedTree tree = TrackedTree.Of(
            ("server/C.cs", """class C { object M() => new BuiltInSlashCommand(b, "help", P.Help, G, aliases: ["who"]); }"""),
            ("examples/m/x.script.json", """{ "rules": [ { "command": "/relic" } ] }"""));

        RegisteredCommands.Read(tree).Should().Contain(["help", "who", "relic", "w"]).And.NotContain("P");
    }

    [Theory]
    [InlineData("# T\n[a](a.md) ![p](x-vi.png) `/stop`", 0)]
    [InlineData("## T\n[a](a.md) ![p](x-vi.png) `/stop`", 1)]
    [InlineData("# T\n[a](a.md) ![p](x-vi.png)", 1)]
    [InlineData("# T\n[a](a.md) ![p](x-vi.png) `/stop` `/help`", 1)]
    public void Translations(string vietnamese, int faults)
    {
        TranslationTwinRule rule = new([new LinkRule(s_tree), new CommandRule(new HashSet<string>())]);

        rule.Faults([MarkdownReader.Read("R.md", "# T\n[a](a.vi.md) ![p](x-en.png) `/stop`"), MarkdownReader.Read("R.vi.md", vietnamese ?? string.Empty)])
            .Should().HaveCount(faults);
    }

    [Theory]
    [InlineData("<img src=\"screenshots/shown.png\">", 0)]
    [InlineData("nothing", 1)]
    public void Screenshots(string text, int faults) =>
        new ShownPictureRule(s_tree).Faults([MarkdownReader.Read($"{Docs}/b.md", text ?? string.Empty)]).Should().HaveCount(faults);

    [Theory]
    [InlineData("a.md", 0)]
    [InlineData("<name>.md", 0)]
    [InlineData("gone.md</c>", 1)]
    [InlineData("gone.md", 1)]
    public void DocumentPathsInSources(string name, int faults) =>
        new SourceDocumentPathRule(TrackedTree.Of(($"{Docs}/a.md", string.Empty), ("x.cs", $"// See {Docs}/{name}.")))
            .Faults().Should().HaveCount(faults);

    [Fact]
    public void DocumentPathsInSources_ReadTextFiles() =>
        new SourceDocumentPathRule(TrackedTree.Of(("ATTRIBUTION.txt", $"See {Docs}/gone.md.")))
            .Faults().Should().ContainSingle();

    [Fact]
    public void Documents_LeaveOutTheRecords()
    {
        DocumentRules rules = new(TrackedTree.Of(($"{Docs}/adr/x.md", string.Empty), ($"{Docs}/archive/y.md", string.Empty)));

        rules.Documents.Should().BeEmpty();
    }

    private static List<string> Faults(IReferenceRule rule, string text) =>
        [.. rule.Faults([MarkdownReader.Read($"{Docs}/b.md", text)])];
}
