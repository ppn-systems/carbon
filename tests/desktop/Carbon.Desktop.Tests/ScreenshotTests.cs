// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Rendering.Capture;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The screenshot key keeps every picture: a new PNG each time, and a word when none could be written.</summary>
[Collection("GameText")]
public sealed class ScreenshotTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("carbon-shots").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task TwoPicturesOfOneSecond_AreTwoFiles_AndEachNoticeNamesItsOwn()
    {
        string folder = Path.Combine(_root, "screenshots");
        ScreenshotKeeper keeper = new(new PictureFolder(folder), new ManualClock(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero)));

        keeper.Keep(Picture());
        keeper.Keep(Picture());
        await keeper.Writing.ConfigureAwait(true);

        File.Exists(Path.Combine(folder, "2026-03-04_05-06-07.png")).Should().BeTrue();
        File.Exists(Path.Combine(folder, "2026-03-04_05-06-07_2.png")).Should().BeTrue();
        keeper.TryTakeNotice(out HudNotice first).Should().BeTrue();
        first.Tone.Should().Be(NoticeTone.Success);
        first.Text.Should().Contain("2026-03-04_05-06-07.png");
        keeper.TryTakeNotice(out HudNotice second).Should().BeTrue();
        second.Text.Should().Contain("2026-03-04_05-06-07_2.png");
    }

    [Fact]
    public async Task FolderThatCannotBeWritten_IsSaidSo()
    {
        string file = Path.Combine(_root, "not-a-folder");
        await File.WriteAllTextAsync(file, "taken").ConfigureAwait(true);
        ScreenshotKeeper keeper = new(new PictureFolder(file), new ManualClock(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero)));

        keeper.Keep(Picture());
        await keeper.Writing.ConfigureAwait(true);

        keeper.TryTakeNotice(out HudNotice notice).Should().BeTrue();
        notice.Tone.Should().Be(NoticeTone.Error);
    }

    [Fact]
    public async Task APictureThatCannotBeWritten_IsToldOnce_AndLeavesNoFile()
    {
        string folder = Path.Combine(_root, "screenshots");
        int made = 0;
        ScreenshotKeeper keeper = new(
            new PictureFolder(folder, file => ++made == 1 ? new FullDisk(file) : throw new InvalidOperationException("Tried another name.")),
            new ManualClock(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero)));

        keeper.Keep(Picture());
        await keeper.Writing.ConfigureAwait(true);

        keeper.TryTakeNotice(out HudNotice notice).Should().BeTrue();
        notice.Tone.Should().Be(NoticeTone.Error);
        made.Should().Be(1);
        Directory.GetFiles(folder).Should().BeEmpty();
    }

    /// <summary>A file on a full disk: it is made, and takes nothing.</summary>
    private sealed class FullDisk(string file) : FileStream(file, FileMode.CreateNew, FileAccess.Write)
    {
        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("No space left on device.");
    }

    [Fact]
    public void Png_HoldsTheSizeAndEveryPixel()
    {
        byte[] png = PngEncoder.Encode(Picture());

        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)).Should().Be(2);
        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)).Should().Be(2);
        int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(33));
        using ZLibStream zlib = new(new MemoryStream(png, 41, length), CompressionMode.Decompress);
        using MemoryStream raw = new();
        zlib.CopyTo(raw);
        raw.ToArray().Should().Equal(0, 1, 2, 3, 4, 5, 6, 0, 7, 8, 9, 10, 11, 12);
    }

    [Fact]
    public void Pixels_ReadFromTheBottomUp_AreKeptTopRowFirst()
    {
        byte[] pixels = [1, 1, 2, 2, 3, 3];

        FrameReader.FlipRows(pixels, stride: 2);

        pixels.Should().Equal(3, 3, 2, 2, 1, 1);
    }

    // Two rows of two pixels, read as RGBA: both read-backs drop the alpha, and a BMP wants blue first in padded rows.
    [Theory]
    [InlineData(false, 6, new byte[] { 1, 2, 3, 5, 6, 7, 9, 10, 11, 13, 14, 15 })]
    [InlineData(true, 8, new byte[] { 3, 2, 1, 7, 6, 5, 0, 0, 11, 10, 9, 15, 14, 13, 0, 0 })]
    public void Pixels_ReadAsRgba_LoseTheirAlpha(bool blueFirst, int stride, byte[] expected)
    {
        byte[] rgba = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        byte[] pixels = new byte[stride * 2];

        FrameReader.DropAlpha(rgba, width: 2, pixels, stride, blueFirst);

        pixels.Should().Equal(expected);
    }

    private static FramePicture Picture() => new(2, 2, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]);
}
