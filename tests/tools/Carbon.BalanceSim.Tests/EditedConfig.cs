// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;
using Carbon.Testing;

namespace Carbon.BalanceSim.Tests;

/// <summary>The shipped config with one file changed, to make a rule fire.</summary>
internal static class EditedConfig
{
    public static BalanceContent Load(string fileName, Action<JsonNode> edit)
    {
        DirectoryInfo copy = Directory.CreateTempSubdirectory("balance-config");
        try
        {
            foreach (string file in Directory.GetFiles(RepositoryPaths.ConfigDirectory, "*.json"))
            {
                File.Copy(file, Path.Combine(copy.FullName, Path.GetFileName(file)));
            }

            string path = Path.Combine(copy.FullName, fileName);
            JsonNode document = JsonNode.Parse(File.ReadAllText(path))!;
            edit(document);
            File.WriteAllText(path, document.ToJsonString());
            return BalanceContent.LoadFromDirectory(copy.FullName);
        }
        finally
        {
            copy.Delete(recursive: true);
        }
    }
}
