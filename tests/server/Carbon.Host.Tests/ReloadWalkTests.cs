// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Economy;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Every document of <c>resources/config</c> is taken over by a reload step or refused until a restart.</summary>
public sealed class ReloadWalkTests : IDisposable
{
    private readonly ReloadFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Reload_AnyDocumentFilledWithWhatNobodyCanRead_IsRefused()
    {
        List<string> taken = [];
        string source = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        foreach (string file in Directory.GetFiles(source, "*.json"))
        {
            string name = Path.GetFileName(file);
            string original = _fixture.Read(name);
            File.WriteAllText(_fixture.PathOf(name), "[[]]");
            Exception? refused = Record.Exception(_fixture.Config.Reload);
            if (refused is null)
            {
                taken.Add(name);
            }

            File.WriteAllText(_fixture.PathOf(name), original);
            _ = Record.Exception(_fixture.Config.Reload);
        }

        taken.Should().BeEmpty("a document that no step reads and that needs no restart changes nothing, yet clients are told it did");
    }
}
