// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The picture follows the seed field: it waits for the typing to rest and shows only the last seed.</summary>
public sealed class LandPreviewTests
{
    private const float Frame = 0.05f;

    private readonly ConcurrentQueue<ulong> _drawn = new();

    [Fact]
    public async Task Follow_TheFirstText_IsDrawnAtOnce()
    {
        LandPictureWorker worker = new(this.Draw);
        LandPreview preview = new(worker);

        preview.Follow("7", 0f);
        preview.IsBehind.Should().BeTrue();
        await this.ArriveAsync(worker);
        preview.Follow("7", Frame);

        preview.Picture!.Side.Should().Be(7);
        preview.IsBehind.Should().BeFalse();
    }

    [Fact]
    public async Task Follow_ALaterText_WaitsForTheTypingToRest()
    {
        LandPictureWorker worker = new(this.Draw);
        LandPreview preview = new(worker);
        preview.Follow("7", 0f);
        await this.ArriveAsync(worker);
        preview.Follow("7", Frame);

        preview.Follow("8", Frame);
        preview.Follow("8", Frame);
        preview.Follow("81", Frame);
        preview.Follow("81", LandPreview.RestSeconds - 0.01f);

        _drawn.Should().Equal([7UL], "the typing has not rested");
        preview.Picture!.Side.Should().Be(7, "the old one stands");
        preview.IsBehind.Should().BeTrue("dimmed");

        preview.Follow("81", 0.02f);
        await this.ArriveAsync(worker);
        preview.Follow("81", Frame);

        _drawn.Should().Equal(7UL, 81UL);
        preview.Picture!.Side.Should().Be(81);
    }

    [Fact]
    public async Task Request_WhileAnotherIsDrawn_GivesTheOtherUp()
    {
        using ManualResetEventSlim release = new();
        LandPictureWorker worker = new((seed, token) =>
        {
            if (seed == 1UL)
            {
                // Holds the first survey until the test has asked for the second; it ignores the token on purpose.
                release.Wait(Eventually.Limit, CancellationToken.None);
            }

            return this.Draw(seed, token);
        });

        worker.Request(1UL);
        Task first = worker.Running;
        worker.Request(2UL);
        await Eventually.CompletesAsync(worker.Running, "the second picture is drawn");
        release.Set();
        await Eventually.CompletesAsync(first, "the first survey ends");

        worker.TryTake(out LandPicture? picture).Should().BeTrue();
        picture!.Side.Should().Be(2, "the late first picture must not replace the second");
        worker.TryTake(out _).Should().BeFalse("a picture arrives once");
    }

    [Fact]
    public async Task Close_WhileOneIsDrawn_GivesItUpAndNothingArrives()
    {
        using ManualResetEventSlim begun = new();
        using ManualResetEventSlim cancelled = new();
        bool givenUp = false;
        LandPictureWorker worker = new((seed, token) =>
        {
            using CancellationTokenRegistration told = token.Register(cancelled.Set);
            begun.Set();
            givenUp = cancelled.Wait(Eventually.Limit, CancellationToken.None);
            token.ThrowIfCancellationRequested();
            return this.Draw(seed, token);
        });
        LandPreview preview = new(worker);
        preview.Follow("7", 0f);
        begun.Wait(Eventually.Limit, CancellationToken.None).Should().BeTrue();

        preview.Close();
        await Eventually.CompletesAsync(worker.Running, "the survey is given up");

        givenUp.Should().BeTrue();
        worker.TryTake(out _).Should().BeFalse();
        preview.Picture.Should().BeNull();
        preview.IsBehind.Should().BeFalse();
    }

    [Fact]
    public async Task Follow_AnEmptiedField_MeansAnyLandAndShowsNoPicture()
    {
        LandPictureWorker worker = new(this.Draw);
        LandPreview preview = new(worker);
        preview.Follow("7", 0f);
        await this.ArriveAsync(worker);
        preview.Follow("7", Frame);

        preview.Follow("  ", Frame);
        preview.Follow("  ", 1f);

        preview.IsAnyLand.Should().BeTrue();
        preview.Picture.Should().BeNull();
        preview.IsBehind.Should().BeFalse();
        _drawn.Should().ContainSingle();
    }

    [Fact]
    public async Task Follow_ADrawingThatFails_StopsWaiting()
    {
        LandPictureWorker worker = new(static (_, _) => throw new System.InvalidOperationException("broken"));
        LandPreview preview = new(worker);
        preview.Follow("7", 0f);

        await this.ArriveAsync(worker);
        preview.Follow("7", Frame);

        preview.IsBehind.Should().BeFalse();
        preview.Picture.Should().BeNull();
    }

    private LandPicture Draw(ulong seed, CancellationToken token)
    {
        _drawn.Enqueue(seed);
        return new LandPicture((int)seed, [], []);
    }

    private Task ArriveAsync(LandPictureWorker worker) => Eventually.CompletesAsync(worker.Running, "the picture is drawn");
}
