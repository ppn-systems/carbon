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

    /// <summary>Changes the first occurrence of <paramref name="from"/> in one document.</summary>
    public void Edit(string document, string from, string to)
    {
        string path = Path.Combine(this.Folder, document);
        string text = File.ReadAllText(path);
        int at = text.IndexOf(from, StringComparison.Ordinal);
        at.Should().BeGreaterThanOrEqualTo(0, $"{document} must hold {from}");
        File.WriteAllText(path, string.Concat(text.AsSpan(0, at), to, text.AsSpan(at + from.Length)));
    }

    public void Dispose() => System.IO.Directory.Delete(this.Folder, recursive: true);
}
