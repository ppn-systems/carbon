// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Carbon.App.Rendering.Effects.Sheets;
using Carbon.Contracts.Entities.Attacks;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Verifies <c>resources/vfx/vfx.json</c> manifest integrity against spritesheet PNG headers and <see cref="VfxClipId"/>.</summary>
public sealed class VfxManifestTests
{
    [Fact]
    public void ShippedVfxManifest_CoversEveryVfxClipIdWithValidSpritesheetDimensions()
    {
        VfxManifest? manifest = VfxManifest.LoadOrNull(TestMachine.Resources, out string? dir);
        manifest.Should().NotBeNull();
        dir.Should().NotBeNull();

        HashSet<byte> seenIds = [];
        foreach (VfxClipEntry entry in manifest!.Clips)
        {
            Enum.IsDefined((VfxClipId)entry.Id).Should().BeTrue($"clip '{entry.Code}' id {entry.Id} must exist in VfxClipId");
            entry.Id.Should().NotBe(0);
            seenIds.Add(entry.Id).Should().BeTrue($"duplicate clip id {entry.Id}");

            string pngPath = Path.Combine(dir!, entry.Sheet.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(pngPath).Should().BeTrue($"missing spritesheet for {entry.Code}: {pngPath}");

            byte[] header = new byte[24];
            using (FileStream fs = File.OpenRead(pngPath))
            {
                fs.ReadExactly(header);
            }

            int width = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4));
            int height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4));
            int rows = (entry.FrameCount + entry.Columns - 1) / entry.Columns;

            width.Should().BeGreaterThanOrEqualTo(entry.Columns * entry.FrameWidth, $"{entry.Code} PNG width too small");
            height.Should().BeGreaterThanOrEqualTo(rows * entry.FrameHeight, $"{entry.Code} PNG height too small");
            entry.AnchorY.Should().BeInRange(0.05f, 1.0f);
            entry.DefaultScale.Should().BeGreaterThan(0f);
        }

        foreach (VfxClipId clipId in Enum.GetValues<VfxClipId>())
        {
            if (clipId != VfxClipId.None)
            {
                seenIds.Should().Contain((byte)clipId, $"VfxClipId.{clipId} missing from vfx.json");
            }
        }
    }
}
