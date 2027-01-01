// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The words of the details panel name the number the server sent.</summary>
[Collection("GameText")]
public sealed class StatusEffectPanelWordsTests
{
    private static readonly StatusEffectCatalog s_shipped = StatusEffectLoader.ShippedDefaults();

    private static readonly string[] s_numberWords = ["×", "damage every", "max HP"];

    [Fact]
    public void Prepare_EveryShippedEffectAtEveryLevel_TheWordsMatchTheNumber()
    {
        ILocalizer previous = GameText.Current;
        Localizer english = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = english.SetLanguage("en");
        GameText.Current = english;
        try
        {
            List<string> wrong = [];
            foreach (StatusEffectDefinition definition in s_shipped.Effects)
            {
                for (byte level = 1; level <= definition.MaxLevel; level++)
                {
                    (float number, string words) = Expected(definition, level);
                    string line = PanelLines(definition, level, number);
                    if (words.Length > 0 && !line.Contains(words, StringComparison.Ordinal))
                    {
                        wrong.Add($"{definition.Key} {level}: '{words}' not in [{line}]");
                    }

                    if (words.Length == 0 && s_numberWords.Any(word => line.Contains(word, StringComparison.Ordinal)))
                    {
                        wrong.Add($"{definition.Key} {level}: has no number, but says [{line}]");
                    }
                }
            }

            wrong.Should().BeEmpty();
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    // The number the server sends, and the words that belong to it. A derived effect without a modifier is sent the
    // pace its need leaves; any other effect without a number says nothing.
    private static (float Number, string Words) Expected(StatusEffectDefinition def, byte level)
    {
        float magnitude = def.MagnitudeAt(level);
        float speed = def.MoveSpeedMultiplierAt(level);
        float damage = def.DamageDealtMultiplierAt(level);
        float view = def.ViewRadiusMultiplierAt(level);
        float health = def.HealthRegenMultiplierAt(level);
        float stamina = def.StaminaRegenMultiplierAt(level);
        (float Number, string Words) found =
            magnitude > 0f ? (magnitude, def.IsPercentMaxHealth ? "% max HP every" : "damage every")
            : speed != 1f ? (speed, "Move speed ×" + Text(speed))
            : damage != 1f ? (damage, "Damage dealt ×" + Text(damage))
            : view != 1f ? (view, "View range ×" + Text(view))
            : health != 1f ? (health, "Health regeneration ×" + Text(health))
            : stamina != 1f ? (stamina, "Stamina regeneration ×" + Text(stamina))
            : def.Derived != StatusDerivation.None ? (0.7f, "Move speed ×" + Text(0.7f))
            : (1f, string.Empty);
        return def.Stun ? (found.Number, "Cannot move or attack")
            : def.Root ? (found.Number, "Cannot move")
            : found;
    }

    private static string Text(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string PanelLines(StatusEffectDefinition definition, byte level, float number)
    {
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.LocalStatusEffects.Returns([new LocalStatusEffect(definition.Id, 1, 8f, 10f, number, 0, 0, Level: level)]);
        world.StatusEffectDefinitions.Returns(s_shipped);
        StatusEffectStripWidget strip = new();
        strip.Open(definition.Id);
        BitmapFontAtlas atlas = new(Substitute.For<ITexture>());
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        using BitmapFont font = new("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        strip.Prepare(world, font, mouse: null, viewportWidth: 1280);
        return string.Join('|', strip.PanelLines);
    }
}
