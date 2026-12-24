// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Economy;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>A copy of the shipped config folder that a scene may edit, removed when the scene ends.</summary>
internal sealed class ScriptConfig : IDisposable
{
    public ScriptConfig()
    {
        this.Folder = System.IO.Directory.CreateTempSubdirectory("carbon-script-config-").FullName;
        foreach (string file in System.IO.Directory.GetFiles(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "*.json"))
        {
            File.Copy(file, Path.Combine(this.Folder, Path.GetFileName(file)));
        }
    }

    public string Folder { get; }

    /// <summary>Changes every <paramref name="from"/> in one document, which must hold at least one.</summary>
    public void Edit(string document, string from, string to)
    {
        string path = Path.Combine(this.Folder, document);
        string text = File.ReadAllText(path);
        text.Should().Contain(from, $"the edit of {document} must change it");
        File.WriteAllText(path, text.Replace(from, to, StringComparison.Ordinal));
    }

    public void Dispose() => System.IO.Directory.Delete(this.Folder, recursive: true);
}
