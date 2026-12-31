// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Biomes;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A cast is heard once, from what is cast: the hero's and another's, at every tier.</summary>
public sealed class SkillCastSoundTests
{
    private const float Frame = 0.05f;
    private const float Seconds = 0.3f;

    public static TheoryData<ushort, byte> EveryRankOfEveryActiveSkill()
    {
        TheoryData<ushort, byte> casts = [];
        foreach (SkillDefinition skill in SkillCatalog.Skills.All)
        {
            if (skill.EffectKind == SkillEffectKind.PassiveMastery)
            {
                continue;
            }

            for (byte rank = 1; rank <= skill.MaxRank; rank++)
            {
                casts.Add(skill.Id, rank);
            }
        }

        return casts;
    }

    [Theory]
    [MemberData(nameof(EveryRankOfEveryActiveSkill))]
    public void OwnCast_StartsOneCueAndNoBossTelegraph(ushort id, byte rank)
    {
        (ActionAnimationKind kind, List<WorldVfxEvent> sheets) = Cast(id, rank);
        using NamedAudio sound = NamedAudio.Create();
        WorldSoundDirector director = new(sound.Audio);
        WorldSoundFrame frame = Meadow();
        director.Update(in frame, [], Frame);

        frame.Stance = frame.Stance with { Action = new ActionState(kind, Seconds, Seconds, Vector2.UnitX, 0u, 0) };
        director.Update(in frame, [], Frame);
        Tell(director, sheets);

        sound.Started.Should().ContainSingle().Which.Should().NotStartWith("boss");
    }

    [Theory]
    [MemberData(nameof(EveryRankOfEveryActiveSkill))]
    public void AnothersCast_StartsOneCueAndNoBossTelegraph(ushort id, byte rank)
    {
        (ActionAnimationKind kind, List<WorldVfxEvent> sheets) = Cast(id, rank);
        using NamedAudio sound = NamedAudio.Create();
        WorldSoundDirector director = new(sound.Audio);
        WorldSoundFrame frame = Meadow();
        RemoteEntityView other = new(9, EntityKind.Player, "other", new Vector2(64f, 0f), Vector2.Zero, 8f, 100f, 100f);
        director.Update(in frame, [other], Frame);

        director.Update(in frame, [other with { AttackAnimRemaining = Seconds, ActiveActionKind = kind }], Frame);
        Tell(director, sheets);

        sound.Started.Should().ContainSingle().Which.Should().NotStartWith("boss");
    }

    private static (ActionAnimationKind Kind, List<WorldVfxEvent> Sheets) Cast(ushort id, byte rank)
    {
        SkillCatalog.Skills.TryGet(id, out SkillDefinition? skill).Should().BeTrue();
        SkillSpec spec = skill!.EvaluateRank(rank);
        List<WorldVfxEvent> sheets = [];
        SkillVfx.Emit(sheets, Vector2.Zero, new Vector2(120f, 0f), Vector2.UnitX, skill, in spec);
        return (ActionAnimationRules.MapSkillAnimKind(skill.AnimArchetype), sheets);
    }

    private static void Tell(IWorldSoundSink sink, List<WorldVfxEvent> sheets)
    {
        foreach (WorldVfxEvent sheet in sheets)
        {
            sink.OnWorldVfx(in sheet);
        }
    }

    private static WorldSoundFrame Meadow() => new()
    {
        Stance = new HeroStance { Biome = BiomeKind.LushPlains, Action = ActionState.None },
        Health = new HeroHealth(100f, 100f, Dead: false),
        Around = new Surroundings { WorldKind = WorldKind.Overworld, WorldId = "overworld", TileSize = 32f },
    };
}
