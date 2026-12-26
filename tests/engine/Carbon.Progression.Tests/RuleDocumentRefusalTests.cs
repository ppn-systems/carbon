// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Progression.Races;
using Carbon.Testing;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>Every way <c>races.json</c> is refused, with type and whole message.</summary>
public sealed class RuleDocumentRefusalTests
{
    [Fact]
    public void Races_EachSpoiledCopy_IsRefusedAsRecorded() =>
        RefusalRecording.Verify(
            "tests/engine/Carbon.Progression.Tests/Recordings/races.refusals.txt",
            File.ReadAllText(RepositoryPaths.ConfigFile("races.json")),
            json => RaceCatalog.LoadFromJson(json));
}
