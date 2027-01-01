// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.VectorArt;
using Carbon.App.Menu;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class SharedVectorArtTests
{
    [Fact]
    public async Task Value_ManyReaders_CompileOncePerAssetVersion()
    {
        int compiled = 0;
        SharedVectorArt art = new(overlayDirectories: ["first"], compile: overlays =>
        {
            _ = Interlocked.Increment(ref compiled);
            return VectorArtLibrary.LoadOrDefault(TestMachine.Resources);
        });

        await Task.WhenAll(art.WarmAsync(), art.WarmAsync(), Task.Run(() => art.Value));
        IVectorArtLibrary? first = art.Value;

        compiled.Should().Be(1);
        first.Should().NotBeNull();
        art.Value.Should().BeSameAs(first);

        art.Reset(["second"]);

        art.IsReady.Should().BeFalse();
        art.Version.Should().Be(1);
        art.Value.Should().NotBeSameAs(first);
        art.Value.Should().BeSameAs(art.Value);
        compiled.Should().Be(2);
    }

    [Fact]
    public async Task Warm_BrokenFile_IsLogged()
    {
        SharedVectorArt art = new(compile: static _ => throw new InvalidDataException("damaged art file"));
        TextWriter error = Console.Error;
        using StringWriter log = new();
        Console.SetError(log);
        try
        {
            Task warm = art.WarmAsync();
            await Task.WhenAny(warm);
            _ = warm.Exception;
        }
        finally
        {
            Console.SetError(error);
        }

        log.ToString().Should().Contain("damaged art file");
    }
    [Fact]
    public async Task Warm_BrokenFile_FailsTheReaderNotTheStart()
    {
        SharedVectorArt art = new(compile: static _ => throw new InvalidDataException("damaged"));

        Func<Task> warm = art.WarmAsync;
        Action read = () => _ = art.Value;

        await warm.Should().ThrowAsync<InvalidDataException>();
        read.Should().Throw<InvalidDataException>();
    }
}
