// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A zone has the colour of its attack, taken from the sheet the attack names (ADR-164).</summary>
public sealed class ElementZoneTests
{
    [Fact]
    public void A_zone_has_the_colour_of_its_attack()
    {
        // Two spells of one monster: the colour is the attack's, not the monster's.
        HashSet<(byte, byte, byte)> frost = Zone(VfxClipId.IceSphereBurst);
        HashSet<(byte, byte, byte)> storm = Zone(VfxClipId.TwoColorStorm);

        frost.Should().Contain(Middle(Element.Frost)).And.NotContain(Middle(Element.Storm));
        storm.Should().Contain(Middle(Element.Storm)).And.NotContain(Middle(Element.Frost));
        Zone(VfxClipId.ImpactBlueLarge).Should().BeEquivalentTo(Zone(VfxClipId.None), "a plain impact says no element");
    }

    [Fact]
    public void An_attack_that_burns_freezes_or_poisons_has_a_sheet_that_does()
    {
        Dictionary<string, Element> wanted = new() { ["burning"] = Element.Fire, ["frostbite"] = Element.Frost, ["poisoned"] = Element.Venom };
        string path = Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "resources", "config", "monsters.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

        List<string> wrong = [];
        foreach (JsonElement monster in document.RootElement.GetProperty("monsters").EnumerateArray())
        {
            if (!monster.TryGetProperty("attacks", out JsonElement attacks))
            {
                continue;
            }

            foreach (JsonElement attack in attacks.EnumerateArray())
            {
                if (attack.TryGetProperty("visualVfxId", out JsonElement sheet)
                    && attack.TryGetProperty("procEffectKey", out JsonElement effect)
                    && wanted.TryGetValue(effect.GetString()!, out Element element)
                    && SheetElements.Of(sheet.GetByte()) is { } shown
                    && shown != element)
                {
                    wrong.Add($"{monster.GetProperty("id").GetString()}: {effect.GetString()} shows {shown}");
                }
            }
        }

        wrong.Should().BeEmpty();
    }

    private static (byte, byte, byte) Middle(Element element)
    {
        ColorRgba middle = ElementInks.Of(element).Middle;
        return (middle.R, middle.G, middle.B);
    }

    private static HashSet<(byte, byte, byte)> Zone(VfxClipId sheet)
    {
        AttackPhaseView attack = new(
            AttackKind.Spell, AttackPhase.Windup, 0.5f, new Vector2(120f, 100f), Vector2.UnitX, 40f, 0f,
            AttackAreaShape.Circle, VisualVfxId: (byte)sheet);
        using HeadlessGeometry geometry = new(1.5f);
        AttackTelegraphRenderer.Draw(geometry.Batch, new Vector2(60f, 100f), in attack, 0f);
        HashSet<(byte, byte, byte)> colours = [];
        foreach (VertexColor vertex in geometry.Vertices)
        {
            colours.Add(((byte)vertex.Color, (byte)(vertex.Color >> 8), (byte)(vertex.Color >> 16)));
        }

        return colours;
    }
}
