// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS.Systems;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// One scripted run of the hero's own acts and steps: the hand, the skills, the harvest key, picking up and walking,
/// held against a recording (prompt 345). A change of the recording is a change of what the player sees or the server
/// receives. It was recorded on the code before the acts and the step were split (commit a8aef01).
/// </summary>
[Collection("GameText")]
public sealed class HeroActsRecordedRunTests : IAsyncDisposable
{
    private const ulong Slime = 800UL;

    // Status effects of the shipped catalog.
    private const ushort Slowed = 2;
    private const ushort Stunned = 4;
    private const ushort Unsaddled = 21;

    private readonly HeroActsRun _run = new();
    private Vector2 _land;
    private Vector2 _water;
    private Vector2 _byProp;

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task TheRecordedActs_DoWhatTheyDid()
    {
        await _run.ConnectAsync().ConfigureAwait(true);
        await this.BeforeTheWorldAsync().ConfigureAwait(true);
        this.FindPlaces();
        await this.HandAsync().ConfigureAwait(true);
        await this.RefusalsAsync().ConfigureAwait(true);
        await this.SkillsAsync().ConfigureAwait(true);
        await this.GatheringAsync().ConfigureAwait(true);
        await this.WalkingAsync().ConfigureAwait(true);
        await this.MountAndBoatAsync().ConfigureAwait(true);
        await this.CorrectionsAsync().ConfigureAwait(true);

        string recording = Path.Combine(
            RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "RecordedRun", "HeroActsRecording.txt");
        string seen = _run.ToString();
        string recorded = File.Exists(recording) ? (await File.ReadAllTextAsync(recording).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (seen != recorded)
        {
            string actual = Path.Combine(Path.GetTempPath(), "carbon-acts-run.actual.txt");
            await File.WriteAllTextAsync(actual, seen).ConfigureAwait(true);
            string[] then = recorded.Split('\n');
            string[] now = seen.Split('\n');
            int line = 0;
            while (line < then.Length && line < now.Length && then[line] == now[line])
            {
                line++;
            }

            seen.Should().Be(recorded, $"line {line + 1} is the first that differs; what was seen is in {actual}");
        }
    }

    private async Task BeforeTheWorldAsync()
    {
        _run.Note($"before the world: primary {_run.Session.TryTriggerPrimaryAction(Vector2.UnitX)} " +
            $"cast {_run.Session.TryCastSkill(1, Vector2.UnitX)} harvest {_run.Session.TryHarvestNearbyProp()} " +
            $"pickup {_run.Session.TryPickupLoot(5UL)}");
        _run.Enter(new Vector2(16f, 16f));
        _run.Numbers();
        await _run.SeeAsync("entered").ConfigureAwait(true);
    }

    // Open ground with room to the east, open water, and a spot beside a prop: the first of each the seed has.
    private void FindPlaces()
    {
        float size = _run.TileSize;
        Vector2 Centre(int x, int y) => new((x + 0.5f) * size, (y + 0.5f) * size);
        bool Free(int x, int y) => !_run.Session.ChunkWorld.Props.TryGetPropAt(x, y, out _);
        bool Afloat(int x, int y) => MovementSystem.IsAfloat(100f, Centre(x, y), _run.Session.ChunkWorld.Physics);

        (int X, int Y) First(Func<int, int, bool> wanted)
        {
            for (int y = 8; y < 600; y++)
            {
                for (int x = 8; x < 600; x++)
                {
                    if (wanted(x, y))
                    {
                        return (x, y);
                    }
                }
            }

            throw new InvalidOperationException("The seed has no such place.");
        }

        (int landX, int landY) = First((x, y) =>
            Enumerable.Range(-3, 24).All(dx => Enumerable.Range(-3, 7).All(dy => Free(x + dx, y + dy) && !Afloat(x + dx, y + dy))));
        (int waterX, int waterY) = First((x, y) =>
            Enumerable.Range(-2, 12).All(dx => Enumerable.Range(-2, 5).All(dy => Afloat(x + dx, y + dy))));
        (int propX, int propY) = First((x, y) => !Free(x, y) && Free(x - 1, y) && !Afloat(x - 1, y));
        _land = Centre(landX, landY);
        _water = Centre(waterX, waterY);
        _byProp = Centre(propX - 1, propY);
    }

    private Vector2 East(float tiles) => _run.Position + new Vector2(tiles * _run.TileSize, 0f);

    private Vector2 South(float tiles) => _run.Position + new Vector2(0f, tiles * _run.TileSize);

    private async Task PrimaryAsync(string step, Vector2 aim)
    {
        bool done = _run.Session.TryTriggerPrimaryAction(aim);
        _ = done; // the answer about a chunk is read by nobody
        await _run.SeeAsync(step).ConfigureAwait(true);
    }

    // Lets the waits and the pose run out.
    private async Task RestAsync(int seconds = 3)
    {
        _run.Step(seconds * 30);
        await _run.SeeAsync("a rest").ConfigureAwait(true);
    }

    private async Task HandAsync()
    {
        _run.MoveTo(_land);
        await _run.SeeAsync("on open ground").ConfigureAwait(true);
        foreach (string? held in new[] { null, "wood_pickaxe", "hunting_bow", "arcane_staff", "sapling", "wood_rod" })
        {
            _run.Hold(held);
            await this.PrimaryAsync($"primary with {held ?? "a bare hand"}", this.East(1)).ConfigureAwait(true);
            _run.Step(10);
            await this.PrimaryAsync($"again soon with {held ?? "a bare hand"}, south", this.South(1)).ConfigureAwait(true);
            await this.RestAsync().ConfigureAwait(true);
        }

        _run.Hold("sapling");
        await this.PrimaryAsync("a piece aimed out of reach", this.East(30)).ConfigureAwait(true);
        await this.RestAsync().ConfigureAwait(true);
        _run.Spawn(Slime, this.East(2));
        _run.Session.SetLockedTarget(Slime);
        _run.Hold("wood_sword");
        await this.PrimaryAsync("a swing at the locked target", this.East(2)).ConfigureAwait(true);
        await this.PrimaryAsync("aimed at the hero's own feet", _run.Position).ConfigureAwait(true);
        _run.Session.SetLockedTarget(0UL);
        await this.RestAsync().ConfigureAwait(true);

        _run.MoveTo(_water - new Vector2(3f * _run.TileSize, 0f));
        _run.Hold("wood_rod");
        await _run.SeeAsync("beside the water").ConfigureAwait(true);
        _run.MoveTo(_water);
        _run.Hold("wood_rod");
        await this.PrimaryAsync("a rod at water", this.East(2)).ConfigureAwait(true);
        await this.PrimaryAsync("the same again", this.East(2)).ConfigureAwait(true);
        await this.RestAsync().ConfigureAwait(true);

        _run.MoveTo(_land);
        _run.Hold("small_health_potion", 5);
        await this.PrimaryAsync("a potion", this.East(1)).ConfigureAwait(true);
        _run.Step(5);
        await this.PrimaryAsync("a second one during the wait", this.South(1)).ConfigureAwait(true);
        _run.Hold("wood_sword");
        await this.PrimaryAsync("a sword during the potion's wait", this.East(1)).ConfigureAwait(true);
        await this.RestAsync(20).ConfigureAwait(true);

        _run.Hold("marrow_cleansing_elixir", 2);
        await this.PrimaryAsync("an elixir with nothing to reset", this.South(1)).ConfigureAwait(true);
        CharacterProgressionState spent = new();
        spent.SetAttribute(PrimaryAttributeId.Attack, 3U);
        _run.Numbers(progression: spent);
        await this.PrimaryAsync("an elixir with something to reset", this.East(1)).ConfigureAwait(true);
        await this.RestAsync(20).ConfigureAwait(true);
        _run.Numbers();
    }

    private async Task RefusalsAsync()
    {
        // The action lock of a cast: it silences a swing and a bow, not a rod at water, and not a consumable's own notice.
        ushort skill = this.Skill(static s => !s.MovesCaster).Id;
        _run.Numbers(progression: Ranked(skill));
        _ = _run.Session.TryCastSkill(skill, this.East(2));
        await _run.SeeAsync("a cast locks the hand").ConfigureAwait(true);
        _run.Hold("wood_sword");
        await this.PrimaryAsync("a sword while locked", this.South(1)).ConfigureAwait(true);
        _run.Hold("arcane_staff");
        _run.Numbers(mana: 0f, progression: Ranked(skill));
        await this.PrimaryAsync("a staff with no mana while locked: the lock wins", this.East(1)).ConfigureAwait(true);
        _run.Hold("marrow_cleansing_elixir", 2);
        await this.PrimaryAsync("an elixir with nothing to reset while locked: the elixir wins", this.East(1)).ConfigureAwait(true);
        await this.RestAsync(30).ConfigureAwait(true);

        _run.Hold("arcane_staff");
        _run.Numbers(mana: 0f, stamina: 0f);
        await this.PrimaryAsync("a staff with no mana and no stamina", this.South(1)).ConfigureAwait(true);
        _run.Hold("hunting_bow");
        await this.PrimaryAsync("a bow with no stamina", this.East(1)).ConfigureAwait(true);
        _run.Hold("wood_sword");
        await this.PrimaryAsync("a sword with no stamina", this.South(1)).ConfigureAwait(true);
        await this.RestAsync(10).ConfigureAwait(true);
        _run.Numbers();

        _run.Exhausted();
        _run.Hold("hunting_bow");
        await this.PrimaryAsync("a bow while exhausted", this.East(1)).ConfigureAwait(true);
        _run.Hold("wood_sword");
        await this.PrimaryAsync("a sword while exhausted", this.South(1)).ConfigureAwait(true);
        await this.RestAsync(10).ConfigureAwait(true);
        _run.Exhausted();
        _run.Hold("wood_pickaxe");
        await this.PrimaryAsync("a pickaxe while exhausted", this.East(1)).ConfigureAwait(true);
        await this.RestAsync(10).ConfigureAwait(true);
        _run.Exhausted();
        _run.Hold("arcane_staff");
        await this.PrimaryAsync("a staff while exhausted", this.East(1)).ConfigureAwait(true);
        await this.RestAsync(10).ConfigureAwait(true);
        _run.Numbers();
    }

    private async Task SkillsAsync()
    {
        SkillDefinition still = this.Skill(static s => !s.MovesCaster);
        SkillDefinition moving = this.Skill(static s => s.MovesCaster);
        _run.Note($"skills {still.Code} {moving.Code}");
        _run.Numbers(progression: Ranked(still.Id, moving.Id));

        async Task CastAsync(string step, ushort id, float tiles = 3)
        {
            bool cast = _run.Session.TryCastSkill(id, this.East(tiles));
            await _run.SeeAsync($"{step}: {cast}").ConfigureAwait(true);
        }

        await CastAsync("no skill", 0).ConfigureAwait(true);
        await CastAsync("an unknown skill", 9999).ConfigureAwait(true);
        // A learned skill is open to every race, so the race refuses only one that is not learned.
        _run.Numbers();
        _run.Race(2);
        await CastAsync("a skill of another race, not learned: the race wins", still.Id).ConfigureAwait(true);
        _run.Race(1);
        await CastAsync("a skill not learned", still.Id).ConfigureAwait(true);
        _run.Numbers(progression: Ranked(still.Id, moving.Id));
        _run.Hold("wood_sword");
        _run.Spawn(Slime, this.East(2));
        _run.Session.SetLockedTarget(Slime);
        await CastAsync("a skill at the locked target", still.Id).ConfigureAwait(true);
        await CastAsync("the same during its wait", still.Id).ConfigureAwait(true);
        _run.Session.SetLockedTarget(0UL);
        await this.RestAsync(30).ConfigureAwait(true);
        await CastAsync("a skill that moves", moving.Id).ConfigureAwait(true);
        await this.RestAsync(40).ConfigureAwait(true);

        _run.Effects(Stunned);
        await CastAsync("a moving skill while stunned", moving.Id).ConfigureAwait(true);
        _run.Numbers(mana: 0f, progression: Ranked(still.Id, moving.Id));
        await CastAsync("stunned and no mana: the hold wins", moving.Id).ConfigureAwait(true);
        _run.Effects();
        await CastAsync("no mana", moving.Id).ConfigureAwait(true);
        _run.Numbers(mana: 0f, stamina: 0f, progression: Ranked(still.Id, moving.Id));
        await CastAsync("no mana and no stamina: the mana wins", moving.Id).ConfigureAwait(true);
        _run.Numbers(stamina: 0f, progression: Ranked(still.Id, moving.Id));
        await CastAsync("no stamina", moving.Id).ConfigureAwait(true);
        _run.Numbers(progression: Ranked(still.Id, moving.Id));
        await this.RestAsync(10).ConfigureAwait(true);
    }

    private async Task GatheringAsync()
    {
        _run.MoveTo(_land);
        _run.Hold("wood_pickaxe");
        _run.Note($"harvest with nothing near: {_run.Session.TryHarvestNearbyProp()}");
        await _run.SeeAsync("no prop").ConfigureAwait(true);
        _run.MoveTo(_byProp);
        _run.Note($"harvest: {_run.Session.TryHarvestNearbyProp()}");
        await _run.SeeAsync("a prop").ConfigureAwait(true);
        _run.Note($"harvest again at once: {_run.Session.TryHarvestNearbyProp()}");
        await _run.SeeAsync("a prop again").ConfigureAwait(true);
        await this.RestAsync().ConfigureAwait(true);
        _run.Numbers(stamina: 0f);
        _run.Exhausted();
        _run.Note($"harvest exhausted: {_run.Session.TryHarvestNearbyProp()}");
        await _run.SeeAsync("a prop while exhausted").ConfigureAwait(true);
        await this.RestAsync(10).ConfigureAwait(true);
        ushort skill = this.Skill(static s => !s.MovesCaster).Id;
        _run.Numbers(progression: Ranked(skill));
        _ = _run.Session.TryCastSkill(skill, this.East(2));
        await _run.SeeAsync("a cast beside the prop").ConfigureAwait(true);
        _run.Note($"harvest while locked: {_run.Session.TryHarvestNearbyProp()}");
        await _run.SeeAsync("a prop while locked").ConfigureAwait(true);
        await this.RestAsync(30).ConfigureAwait(true);
        _run.Numbers();

        _run.Note($"pickup nothing: {_run.Session.TryPickupLoot(0UL)}");
        _run.Note($"pickup: {_run.Session.TryPickupLoot(77UL)}");
        await _run.SeeAsync("picking up").ConfigureAwait(true);
        await this.RestAsync().ConfigureAwait(true);
    }

    private async Task WalkingAsync()
    {
        _run.MoveTo(_land);
        _run.Hold(null);
        await _run.SeeAsync("back on open ground").ConfigureAwait(true);
        _run.Step(30, Vector2.UnitX);
        await _run.SeeAsync("walking").ConfigureAwait(true);
        _run.Step(30, -Vector2.UnitX, sprint: true);
        await _run.SeeAsync("sprinting").ConfigureAwait(true);
        _run.Step(1, -Vector2.UnitY, jump: true);
        _run.Step(8, -Vector2.UnitY);
        await _run.SeeAsync("in the air").ConfigureAwait(true);
        _run.Step(30);
        await _run.SeeAsync("landed and standing").ConfigureAwait(true);
        for (int second = 1; second <= 12; second++)
        {
            _run.Step(30, second % 2 == 0 ? -Vector2.UnitX : Vector2.UnitX, sprint: true);
            await _run.SeeAsync($"sprinting on, second {second}").ConfigureAwait(true);
        }

        await this.RestAsync(10).ConfigureAwait(true);
        _run.Effects(Slowed);
        _run.Step(30, Vector2.UnitX);
        await _run.SeeAsync("slowed").ConfigureAwait(true);
        _run.Effects(Stunned);
        _run.Step(30, Vector2.UnitY, sprint: true, jump: true);
        await _run.SeeAsync("stunned").ConfigureAwait(true);
        _run.Effects();
        _run.Step(30, Vector2.UnitY);
        await _run.SeeAsync("free again").ConfigureAwait(true);
        _run.Step(120);
        await _run.SeeAsync("standing past the keep-alive").ConfigureAwait(true);

        _run.MoveTo(_land);
        _run.Numbers(traits: CharacterTraits.CreativeMode);
        _run.Note($"flight: {_run.Session.TrySetCreativeFlight(true)}");
        _run.Step(30, Vector2.UnitX);
        await _run.SeeAsync("flying").ConfigureAwait(true);
        _run.Step(30, Vector2.UnitY, sprint: true);
        await _run.SeeAsync("flying fast").ConfigureAwait(true);
        _run.Note($"flight off: {_run.Session.TrySetCreativeFlight(false)}");
        _run.Step(30, Vector2.UnitX);
        await _run.SeeAsync("on foot again").ConfigureAwait(true);
        _run.Numbers();
        _run.Note($"flight without the trait: {_run.Session.TrySetCreativeFlight(true)}");
    }

    private async Task MountAndBoatAsync()
    {
        _run.MoveTo(_land);
        _run.Hold("brown_horse");
        _run.Step(30, Vector2.UnitX, sprint: true);
        await _run.SeeAsync("in the saddle").ConfigureAwait(true);
        _run.Step(1, Vector2.UnitX, jump: true);
        _run.Step(20, Vector2.UnitX);
        await _run.SeeAsync("a jump in the saddle").ConfigureAwait(true);
        await this.PrimaryAsync("primary in the saddle", this.East(1)).ConfigureAwait(true);
        ushort skill = this.Skill(static s => !s.MovesCaster).Id;
        _run.Numbers(progression: Ranked(skill));
        _run.Note($"cast in the saddle: {_run.Session.TryCastSkill(skill, this.East(2))}");
        _run.Note($"harvest in the saddle: {_run.Session.TryHarvestNearbyProp()}");
        _run.Note($"pickup in the saddle: {_run.Session.TryPickupLoot(78UL)}");
        await _run.SeeAsync("acts in the saddle").ConfigureAwait(true);
        _run.Effects(Unsaddled);
        _run.Step(30, -Vector2.UnitX);
        await _run.SeeAsync("thrown from it").ConfigureAwait(true);
        _run.Effects();
        _run.Step(30, -Vector2.UnitX);
        await _run.SeeAsync("up again").ConfigureAwait(true);
        await this.RestAsync().ConfigureAwait(true);

        _run.MoveTo(_water);
        _run.Hold("wood_boat");
        _run.Step(30, Vector2.UnitX, sprint: true, jump: true);
        await _run.SeeAsync("in a boat").ConfigureAwait(true);
        await this.PrimaryAsync("primary aboard", this.East(1)).ConfigureAwait(true);
        _run.Numbers(progression: Ranked(skill));
        _run.Note($"cast aboard: {_run.Session.TryCastSkill(skill, this.East(2))}");
        await _run.SeeAsync("a cast aboard").ConfigureAwait(true);
        _run.Hold(null);
        _run.Step(30, Vector2.UnitX);
        await _run.SeeAsync("swimming").ConfigureAwait(true);
        _run.Numbers();
    }

    private async Task CorrectionsAsync()
    {
        _run.MoveTo(_land);
        _run.Hold(null);
        await _run.SeeAsync("home for the corrections").ConfigureAwait(true);
        _run.Step(20, Vector2.UnitX);
        await _run.SeeAsync("walked on").ConfigureAwait(true);
        _run.Correct(_run.Position + new Vector2(-12f, 3f), _run.LastSentTick - 5U);
        _run.Step(1, Vector2.UnitX);
        await _run.SeeAsync("a small correction").ConfigureAwait(true);
        _run.Step(15);
        await _run.SeeAsync("faded").ConfigureAwait(true);
        _run.Correct(_run.Position + new Vector2(400f, 200f), _run.LastSentTick - 2U);
        _run.Step(1);
        await _run.SeeAsync("a large correction").ConfigureAwait(true);
        _run.Hold("brown_horse");
        _run.Step(20, Vector2.UnitX);
        _run.Effects(Unsaddled);
        _run.Correct(_run.Position, _run.LastSentTick - 8U);
        _run.Step(1, Vector2.UnitX);
        await _run.SeeAsync("thrown, with ticks unanswered").ConfigureAwait(true);
        _run.Effects();
    }

    private SkillDefinition Skill(Func<SkillDefinition, bool> wanted) =>
        _run.Session.Skills.Current.All.ToArray()
            .Where(static s => SkillCatalog.CanRaceAccessSkill(s, 1, default))
            .Where(s => wanted(s) && s.EvaluateRank(1).ComputeStaminaCost(100f) > 0f && s.EvaluateRank(1).ComputeManaCost(80f) > 0f)
            .OrderBy(static s => s.Id)
            .First();

    private static CharacterProgressionState Ranked(params ushort[] skills)
    {
        CharacterProgressionState progression = new();
        foreach (ushort skill in skills)
        {
            progression.SetSkillRank(skill, 1);
        }

        return progression;
    }
}
