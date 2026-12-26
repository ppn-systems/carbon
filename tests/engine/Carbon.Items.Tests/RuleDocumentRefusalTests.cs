// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Enhancement;
using Carbon.Items.Repair;
using Carbon.Testing;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>Every way <c>repair.json</c> and <c>enhancement.json</c> are refused, with type and whole message.</summary>
public sealed class RuleDocumentRefusalTests
{
    private const string Recordings = "tests/engine/Carbon.Items.Tests/Recordings/";
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void Repair_EachSpoiledCopy_IsRefusedAsRecorded() =>
        RefusalRecording.Verify(
            Recordings + "repair.refusals.txt",
            ItemRules.ReadShippedDocument("repair.json"),
            json => RepairCompiler.LoadFromJson(json, s_rules.ItemCatalog, s_rules.Enhancement));

    [Fact]
    public void Enhancement_EachSpoiledCopy_IsRefusedAsRecorded() =>
        RefusalRecording.Verify(
            Recordings + "enhancement.refusals.txt",
            ItemRules.ReadShippedDocument("enhancement.json"),
            json => EnhancementCompiler.LoadFromJson(json, s_rules.ItemCatalog));
}
