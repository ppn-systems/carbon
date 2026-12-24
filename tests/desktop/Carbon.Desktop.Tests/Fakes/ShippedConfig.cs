// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Catalog;
using Carbon.Configuration;
using Carbon.Economy;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The shipped config files as the catalog a config sync delivers.</summary>
internal static class ShippedConfig
{
    public static ConfigCatalog Catalog(params string[] documents)
    {
        string directory = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in documents)
        {
            byte[] utf8 = File.ReadAllBytes(Path.Combine(directory, name + ".json"));
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1, utf8));
        }

        return new ConfigCatalog(1, [.. entries]);
    }
}
