// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What a shot inflicts is put down to the skill that fired it, not to the number of its picture.</summary>
public sealed class ShotAfflictionWorldTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_volley_that_poisons_names_its_skill(bool onOpponent)
    {
        SkillDefinition volley = SkillCatalog.Skills.All.ToArray().First(s => s.ProcEffectKey == "poisoned" && s.EffectKind == SkillEffectKind.ProjectileVolley);
        ActionHarness h = new();
        h.Ready(volley.Id);
        h.Player.Stats = h.Player.Stats with { MaxMana = 1000f, MaxStamina = 1000f };
        h.Player.RefillVitals();
        Entity target;
        if (onOpponent)
        {
            PlayerState opponent = h.Join(new System.Numerics.Vector2(20f, 0f));
            opponent.Bout = new Fighter(opponent, h.Player);
            h.Player.Bout = new Fighter(h.Player, opponent);
            h.Player.PendingAttackAim = new System.Numerics.Vector2(20f, 0f);
            h.Simulation.Entities.SetHealth(opponent.Entity, new HealthComponent(10_000f, 10_000f));
            target = opponent.Entity;
        }
        else
        {
            target = h.SpawnMonster(100_000f);
        }

        // Each cast is five arrows at 60 %: a few casts poison whatever the rolls are.
        for (int cast = 0; cast < 6 && !Poisoned(h, target, out _); cast++)
        {
            h.Ready(volley.Id);
            h.Player.PendingAttackAim = new System.Numerics.Vector2(20f, 0f);
            h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(volley.Id);
            _ = h.Attack();
            h.Step(10);
            h.Tick += 3000UL;
        }

        Poisoned(h, target, out ActiveStatusEffect poison).Should().BeTrue("a volley that hits poisons sooner or later");
        poison.Origin.SourceId.Should().Be(volley.Id);
        volley.Id.Should().NotBe(volley.ProjectileVisual, "or the test could not tell the two apart");
    }

    private static bool Poisoned(ActionHarness h, Entity target, out ActiveStatusEffect poison)
    {
        poison = default;
        if (!h.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(target, out StatusEffectBuffer? buffer) || buffer is null)
        {
            return false;
        }

        foreach (ActiveStatusEffect effect in buffer.ActiveEffects)
        {
            if (effect.Origin.Source == StatusSource.Skill)
            {
                poison = effect;
                return true;
            }
        }

        return false;
    }

    private sealed class Fighter(PlayerState state, PlayerState opponent) : BoutFighter(state)
    {
        public override bool IsFighting => true;

        public override bool IsImmobile => false;

        public override uint BoutId => 1U;

        public override int OpponentCount => 1;

        public override PlayerState OpponentAt(int index) => opponent;

        public override CharacterRecord ApplyHeld(CharacterRecord record, StatusSaveCodec savedStatuses) => record;
    }
}
