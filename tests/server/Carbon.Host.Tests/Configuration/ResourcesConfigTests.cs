// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Contracts.Config.Documents;
using Carbon.Runtime.Configuration;
using Carbon.Runtime.Configuration.Snapshots;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests.Configuration;

/// <summary>Guards the shipped <c>resources/config/*.json</c> documents that every domain owns.</summary>
public sealed class ResourcesConfigTests
{
    private static readonly string s_configDirectory = RepositoryPaths.ConfigDirectory;

    [Fact]
    public void ResourcesConfig_EveryFile_HasValidUniqueName()
    {
        string[] names = [.. Directory.GetFiles(s_configDirectory, GameConfigStore.SearchPattern).Select(Path.GetFileNameWithoutExtension).Select(static n => n!)];

        names.Should().OnlyContain(static n => ConfigDocumentName.IsValid(n), "config files are named [a-z0-9_-]");
        names.Should().OnlyHaveUniqueItems(static n => n.ToUpperInvariant());
        names.Length.Should().BeLessThanOrEqualTo(ConfigProtocolLimits.MaxDocuments);
    }

    [Fact]
    public void ResourcesConfig_EveryFile_IsStrictJsonAndLoadsIntoStore()
    {
        foreach (string file in Directory.GetFiles(s_configDirectory, GameConfigStore.SearchPattern))
        {
            Action parse = () => ConfigJsonCanonicalizer.Canonicalize(File.ReadAllBytes(file));
            parse.Should().NotThrow($"{Path.GetFileName(file)} must be strict JSON");
        }

        GameConfigStore store = GameConfigStore.Load(s_configDirectory);
        store.Entries.Should().OnlyContain(static e => e.ByteLength <= ConfigProtocolLimits.MaxDocumentBytes);
    }
}
