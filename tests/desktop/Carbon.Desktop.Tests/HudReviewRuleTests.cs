// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a leader sees on a compact party row, where the minimap takes clicks, the portrait's rig and the motes.</summary>
public sealed class HudReviewRuleTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    public void CompactLeaderRow_ShowsDeadAndOffline_BeforeTheButtons(bool online, bool dead, bool shown)
    {
        PartyLayout compact = new(66f, PartyLayout.CompactRow);
        PartyMemberView member = new("Binh", online, IsDead: dead);

        PartyFrameWidget.ShowsStatus(member, buttons: true, compact).Should().Be(shown);
        PartyFrameWidget.ShowsStatus(member, buttons: false, compact).Should().BeTrue("a row without buttons has room");

        RectangleF word = PartyFrameWidget.StatusRect(1, compact, buttons: true, width: 40f);
        RectangleF row = PartyFrameWidget.RowRect(1, compact);
        word.Right.Should().BeLessThanOrEqualTo(PartyFrameWidget.PromoteRect(1, compact).X);
        word.Y.Should().BeInRange(row.Y, row.Y + 2f, "it stands on the name's line");
        float nameRight = PartyFrameWidget.NameRight(1, compact, buttons: true, statusWidth: 40f);
        nameRight.Should().BeLessThanOrEqualTo(word.X, "the name is cut before the word");
        nameRight.Should().BeGreaterThan(row.X + 40f, "some of the name still shows");
    }

    [Fact]
    public void Minimap_TakesTheDiscAndItsBezel_NotTheCorners()
    {
        RectangleF map = HudColumnLayout.GetMinimapMapRect(1280);
        Vector2 centre = new(map.Center.X, map.Center.Y);

        MinimapRadarWidget.ContainsPoint(centre, 1280).Should().BeTrue();
        MinimapRadarWidget.ContainsPoint(new Vector2(map.Right + HudColumnLayout.MapBezel - 0.5f, centre.Y), 1280).Should().BeTrue("the bezel is the map's");
        MinimapRadarWidget.ContainsPoint(new Vector2(map.X + 4f, map.Y + 4f), 1280).Should().BeFalse("the corner is empty world");
        MinimapRadarWidget.ContainsPoint(new Vector2(map.Right - 4f, map.Bottom - 4f), 1280).Should().BeFalse();
    }

    [Fact]
    public void RigWithoutBones_DropsOnlyTheirShapes_AndKeepsTheRest()
    {
        CompiledVectorShape[] shapes = [Shape(VectorBoneId.Head, -30f), Shape(VectorBoneId.LegLeft, -5f), Shape(VectorBoneId.LegRight, -5f)];
        Dictionary<string, CompiledVectorAnimation> clips = new(StringComparer.OrdinalIgnoreCase) { ["idle"] = new(1f, true, []) };
        CompiledVectorRig rig = new(34f, 34f, new Vector2[(int)VectorBoneId.Count], shapes, clips)
        {
            Id = "hero",
            Title = "Hero",
            Level = 1,
            AccentColor = default,
            HeadTopOffset = 30f,
            SouthGrip = Vector2.One,
            SideGrip = Vector2.Zero,
            NorthGrip = Vector2.Zero,
            SupportsModularHuman = true,
            TorsoWidthScale = 0.9f,
            WindupTremble = 2f,
        };

        CompiledVectorRig bust = rig.Without(VectorBoneId.LegLeft, VectorBoneId.LegRight);

        bust.Shapes.Should().ContainSingle().Which.Bone.Should().Be(VectorBoneId.Head);
        bust.TryGetAnimation("idle", out _).Should().BeTrue("the portrait moves");
        bust.TorsoWidthScale.Should().Be(0.9f);
        bust.WindupTremble.Should().Be(2f);
        bust.SouthGrip.Should().Be(Vector2.One);
        bust.SupportsModularHuman.Should().BeTrue();
        bust.SouthPortraitBounds.W.Should().BeLessThan(rig.SouthPortraitBounds.W, "framed to what is left");
        rig.Shapes.Should().HaveCount(3, "the rig itself is unchanged");
    }

    [Fact]
    public void Motes_RiseBesideTheText_NeverOverIt()
    {
        const float textHalf = 250f;
        for (int i = 0; i < 24; i++)
        {
            for (float t = 0f; t <= 1f; t += 0.1f)
            {
                (float x, float _, float _) = LevelUpBannerWidget.Mote(i, t, textHalf, 310f);

                bool clear = x >= textHalf || x + 3f <= -textHalf;
                clear.Should().BeTrue("mote {0} at {1} is at x {2}", i, t, x);
            }
        }
    }

    private static CompiledVectorShape Shape(VectorBoneId bone, float y) =>
        new(VectorShapeKind.Rect, bone, VectorFacingFilter.Any, new Vector2(0f, y), new Vector2(8f, 8f), 0f, 1f, new ColorRgba(255, 255, 255, 255), false, default, 0f, null);
}
