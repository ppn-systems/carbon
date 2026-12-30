// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Tests.SoundRun;

/// <summary>The journey of the recorded run.</summary>
internal sealed class SoundRunScript(SoundRunStage stage)
{
    private const ushort Wolf = 103;
    private const ushort Slime = 101;
    private const ulong Other = 9;
    private const ushort BoatItem = 403;

    public void Play()
    {
        stage.Note("enter");
        stage.Run(0.5f);
        this.Movement();
        this.Ground();
        this.Acts();
        this.Skills();
        this.Blows();
        this.Creatures();
        this.Bosses();
        this.ArrowsAndStatuses();
        this.Surroundings();
        this.Winnings();
        this.Windows();
        this.Health();
        this.Journeys();
        this.Field();
        this.Dig();
        this.Festival();
        this.Workshop();
        this.Street();
        this.Rides();
        this.Row();
    }

    // What a hand does, heard at its contact: the hero's field and another's.
    private void Field()
    {
        stage.Remotes.Clear();
        stage.Run(1f);
        stage.Note("a field, worked by the hero");
        foreach (ActionAnimationKind kind in (ActionAnimationKind[])[ActionAnimationKind.Till, ActionAnimationKind.Sow, ActionAnimationKind.Pour, ActionAnimationKind.Pluck])
        {
            stage.Note("own " + kind);
            this.Act(kind, onTile: true, seconds: 1.2f);
        }

        stage.Note("something picked up off the ground");
        this.Act(ActionAnimationKind.Pluck, onTile: false, seconds: 1.2f);
        stage.Note("a meal and a drink");
        stage.Consumed = ConsumedSound.Meal;
        this.Act(ActionAnimationKind.ConsumeItem, onTile: false, seconds: 1.2f);
        stage.Consumed = ConsumedSound.Drink;
        this.Act(ActionAnimationKind.Drink, onTile: false, seconds: 1.2f);
        stage.Consumed = ConsumedSound.Silent;

        foreach (ActionAnimationKind kind in (ActionAnimationKind[])[ActionAnimationKind.Till, ActionAnimationKind.Sow, ActionAnimationKind.Pour, ActionAnimationKind.Pluck])
        {
            stage.Note("another's " + kind);
            this.OtherAct(kind, 1.2f, Vector2.Zero);
        }

        stage.Note("another sows walking");
        this.OtherAct(ActionAnimationKind.Sow, 1.2f, new Vector2(60f, 0f));
    }

    private void Dig()
    {
        stage.Note("own dig");
        this.Act(ActionAnimationKind.Dig, onTile: true, seconds: 3f);
        stage.Note("another digs");
        this.OtherAct(ActionAnimationKind.Dig, 3f, Vector2.Zero);
    }

    private void Festival()
    {
        stage.Note("three fireworks");
        for (byte kind = 1; kind <= 3; kind++)
        {
            stage.Fireworks.Add((stage.Position + new Vector2(100f * kind, 0f), kind, 0f, kind));
            stage.Run(0.5f);
        }

        stage.Run(3f);
        stage.Fireworks.Clear();
        stage.Note("one found in the sky");
        stage.Fireworks.Add((stage.Position, 4, 0.5f, 4));
        stage.Run(3f);
        stage.Fireworks.Clear();
    }

    private void Workshop()
    {
        stage.Note("a craft in its window");
        stage.WindowOpen = true;
        stage.Windows++;
        stage.Run(0.5f);
        stage.CraftsDone++;
        stage.Bag += 1;
        stage.Run(1f);
        stage.Note("a furnace gives two pieces");
        stage.FurnaceOutput = 1;
        stage.Run(1.5f);
        stage.FurnaceOutput = 2;
        stage.Run(1.5f);
        stage.WindowOpen = false;
        stage.Windows++;
        stage.FurnaceOutput = 0;
        stage.Run(1f);
    }

    private void Street()
    {
        foreach ((string name, ushort archetype) in ((string, ushort)[])[("players", 0), ("wolves", Wolf), ("golems", 102), ("harpies", 125), ("slimes", Slime)])
        {
            stage.Note("five " + name + " pass, the link lost in the middle");
            for (int i = 0; i < 5; i++)
            {
                Vector2 at = stage.Position + new Vector2(-240f + (20f * i), 40f * i);
                stage.Remotes.Add(archetype == 0 ? Player((ulong)(2000 + i), at) : Monster((ulong)(2100 + i), archetype, at));
            }

            this.Move(1.5f, new Vector2(120f, 0f));
            stage.Severed = true;
            stage.Run(0.3f);
            stage.Severed = false;
            this.Move(1f, new Vector2(120f, 0f));
            stage.Remotes.Clear();
            stage.Run(1f);
        }
    }

    private void Rides()
    {
        foreach (ushort mount in (ushort[])[440, 441, 442])
        {
            stage.Note("the hero rides " + mount);
            stage.Mount = mount;
            stage.Run(0.3f);
            stage.Walk(1.5f, 360f);
            stage.Note("on stone");
            stage.Floor = StructureKind.StoneFloor;
            stage.Walk(1f, 360f);
            stage.Floor = StructureKind.None;
            stage.Mount = 0;
            stage.Run(2f);
        }

        stage.Note("another gets on a horse and rides");
        stage.Remotes.Add(Player(Other, stage.Position + new Vector2(-240f, 0f)));
        stage.Run(0.3f);
        stage.Remotes[0] = stage.Remotes[0] with { EquippedWeaponId = 440 };
        this.Move(2f, new Vector2(240f, 0f));
        stage.Remotes.Clear();
        stage.Run(1f);
    }

    private void Row()
    {
        stage.Note("the hero rows");
        stage.Biome = BiomeKind.DeepOcean;
        stage.Aboard = true;
        stage.Walk(3f, 180f);
        stage.Note("and lies still");
        stage.Run(1f);
        stage.Aboard = false;
        stage.Note("another rows past");
        stage.Remotes.Add(Player(Other, stage.Position + new Vector2(-240f, 0f)) with { EquippedWeaponId = BoatItem });
        this.Move(3f, new Vector2(160f, 0f));
        stage.Remotes.Clear();
        stage.Biome = BiomeKind.LushPlains;
        stage.Run(1f);
    }

    // Moves everybody in sight this fast for so long.
    private void Move(float seconds, Vector2 unitsPerSecond)
    {
        for (int i = 0; i < (int)MathF.Round(seconds / SoundRunStage.Frame); i++)
        {
            for (int r = 0; r < stage.Remotes.Count; r++)
            {
                stage.Remotes[r] = stage.Remotes[r] with { Position = stage.Remotes[r].Position + (unitsPerSecond * SoundRunStage.Frame), Velocity = unitsPerSecond };
            }

            stage.Step();
        }
    }

    private void OtherAct(ActionAnimationKind kind, float seconds, Vector2 velocity)
    {
        RemoteEntityView player = Player(Other, stage.Position + new Vector2(96f, 0f)) with { Velocity = velocity };
        stage.Remotes.Add(player);
        stage.Step();
        for (float left = seconds; left > 0f; left -= SoundRunStage.Frame)
        {
            stage.Remotes[0] = player with { ActiveActionKind = kind, AttackAnimDuration = seconds, AttackAnimRemaining = left };
            stage.Step();
        }

        stage.Remotes[0] = player;
        stage.Run(1f);
        stage.Remotes.Clear();
        stage.Run(1f);
    }

    private void Movement()
    {
        stage.Note("walk");
        stage.Walk(1.5f, 180f);
        stage.Note("sprint");
        stage.Sprinting = true;
        stage.Walk(1.5f, 300f);
        stage.Note("held, the key down");
        stage.Moving = true;
        stage.Run(1f);
        stage.Note("exhausted, the sprint key down");
        stage.Walk(1.5f, 180f);
        stage.Sprinting = false;
        stage.Note("on an animal");
        stage.Walk(1.5f, 360f);
        stage.Note("jump and land");
        stage.JumpHeight = 8f;
        stage.Run(0.3f);
        stage.JumpHeight = 0f;
        stage.Run(0.5f);
        stage.Note("wade");
        stage.Swim = SwimState.Wading;
        stage.Walk(1f, 180f);
        stage.Note("swim, dive and out");
        stage.Swim = SwimState.Swimming;
        stage.Walk(2f, 100f);
        stage.Swim = SwimState.Diving;
        stage.Walk(1f, 100f);
        stage.Swim = SwimState.Walking;
        stage.Walk(0.5f, 180f);
        stage.Note("jump into water");
        stage.JumpHeight = 8f;
        stage.Run(0.3f);
        stage.JumpHeight = 0f;
        stage.Swim = SwimState.Swimming;
        stage.Run(0.5f);
        stage.Swim = SwimState.Walking;
        stage.Run(0.5f);
        stage.Note("aboard a boat at sea");
        stage.Biome = BiomeKind.DeepOcean;
        stage.Aboard = true;
        stage.Walk(1f, 180f);
        stage.Aboard = false;
        stage.Biome = BiomeKind.LushPlains;
        stage.Run(2.5f);
    }

    private void Ground()
    {
        foreach (StructureKind floor in (StructureKind[])[StructureKind.WoodFloor, StructureKind.PlankDeck, StructureKind.WoodBridge, StructureKind.StoneFloor])
        {
            stage.Note("floor " + floor);
            stage.Floor = floor;
            stage.Walk(0.5f, 180f);
        }

        stage.Floor = StructureKind.None;
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            stage.Note("biome " + biome);
            stage.Biome = biome;
            stage.Walk(0.5f, 180f);
            stage.Run(2.1f);
            stage.Night = true;
            stage.Run(0.1f);
            stage.Night = false;
            stage.Run(0.1f);
        }

        stage.Biome = BiomeKind.LushPlains;
        stage.Run(2.5f);
    }

    private void Acts()
    {
        foreach (ActionAnimationKind kind in Enum.GetValues<ActionAnimationKind>())
        {
            stage.Note("act " + kind);
            this.Act(kind, onTile: true);
        }

        stage.Note("act Hammer off a tile");
        this.Act(ActionAnimationKind.Hammer, onTile: false);
        foreach (ConsumedSound consumed in Enum.GetValues<ConsumedSound>())
        {
            stage.Note("consume " + consumed);
            stage.Consumed = consumed;
            this.Act(ActionAnimationKind.ConsumeItem, onTile: false);
        }

        stage.Consumed = ConsumedSound.Silent;
    }

    private void Act(ActionAnimationKind kind, bool onTile, Action? started = null, float seconds = 0.4f)
    {
        for (int i = 0; i < (int)MathF.Round(seconds / SoundRunStage.Frame); i++)
        {
            stage.Action = new ActionState(kind, seconds, seconds - (i * SoundRunStage.Frame), Vector2.UnitX, 0U, 0, OnTile: onTile);
            if (i == 0)
            {
                started?.Invoke();
            }

            stage.Step();
        }

        stage.Action = ActionState.None;
        stage.Run(1f);
    }

    private void Skills()
    {
        List<WorldVfxEvent> sheets = [];
        foreach (SkillDefinition skill in SkillCatalog.Skills.All)
        {
            if (skill.EffectKind == SkillEffectKind.PassiveMastery)
            {
                continue;
            }

            ActionAnimationKind kind = ActionAnimationRules.MapSkillAnimKind(skill.AnimArchetype);
            byte heard = 0;
            for (byte rank = 1; rank <= skill.MaxRank; rank++)
            {
                SkillSpec spec = skill.EvaluateRank(rank);
                if (spec.VisualTier == heard)
                {
                    continue;
                }

                heard = spec.VisualTier;
                Vector2 aim = stage.Position + new Vector2(120f, 0f);
                stage.Note($"own {skill.Code} tier {spec.VisualTier}");
                this.Act(kind, onTile: false, () =>
                {
                    sheets.Clear();
                    SkillVfx.Emit(sheets, stage.Position, aim, Vector2.UnitX, skill, in spec);
                    this.Hear(sheets);
                });
                stage.Run(1f);

                stage.Note($"another's {skill.Code} tier {spec.VisualTier}");
                RemoteEntityView caster = Player(Other, stage.Position + new Vector2(200f, 0f));
                stage.Remotes.Add(caster);
                stage.Step();
                sheets.Clear();
                SkillVfx.Emit(sheets, caster.Position, stage.Position, -Vector2.UnitX, skill, in spec);
                this.Hear(sheets);
                stage.Remotes[0] = caster with { AttackAnimRemaining = 0.3f, ActiveActionKind = kind };
                stage.Step();
                stage.Remotes[0] = caster;
                stage.Run(1f);
                stage.Remotes.Clear();
                stage.Run(5f);
            }
        }
    }

    private void Hear(List<WorldVfxEvent> sheets)
    {
        IWorldSoundSink sink = stage.Director;
        foreach (WorldVfxEvent sheet in sheets)
        {
            sink.OnWorldVfx(in sheet);
        }
    }

    private void Blows()
    {
        IWorldSoundSink sink = stage.Director;
        Vector2 at = stage.Position + new Vector2(96f, 0f);
        stage.Note("hit");
        sink.OnStrikeContact(Hit(1001, at, local: true));
        stage.Run(0.5f);
        stage.Note("critical hit");
        sink.OnStrikeContact(Hit(1001, at, local: true, critical: true));
        stage.Run(0.5f);
        stage.Note("hurt");
        sink.OnStrikeContact(new StrikeImpactEvent(2, 1, stage.Position, 5f, 50f, false, false, IsLocalAttacker: false, IsLocalVictim: true));
        stage.Run(0.5f);
        stage.Note("another player hurt, then killed");
        stage.Remotes.Add(Player(Other, at));
        stage.Step();
        sink.OnStrikeContact(Hit(Other, at));
        stage.Run(0.5f);
        sink.OnStrikeContact(Hit(Other, at, killed: true));
        stage.Run(0.5f);
        stage.Remotes.Clear();
        stage.Note("an unknown monster hurt and killed");
        sink.OnStrikeContact(Hit(1002, at));
        stage.Run(0.5f);
        sink.OnStrikeContact(Hit(1003, at, killed: true));
        stage.Run(0.5f);
        stage.Note("a slime killed before and after it is gone");
        stage.Remotes.Add(Monster(1004, Slime, at));
        stage.Step();
        sink.OnStrikeContact(Hit(1004, at));
        stage.Run(0.5f);
        sink.OnStrikeContact(Hit(1004, at, killed: true, local: true));
        stage.Run(0.5f);
        stage.Remotes[0] = Monster(1005, Slime, at);
        stage.Step();
        stage.Remotes.Clear();
        stage.Run(0.2f);
        sink.OnStrikeContact(Hit(1005, at, killed: true));
        stage.Run(1f);

        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            stage.Note("prop " + category);
            sink.OnPropImpact(Prop(category, MapPropKind.OakTree, at), isLocalStrike: true);
            stage.Run(0.5f);
        }

        stage.Note("bush broken");
        sink.OnPropImpact(Prop(PropCategory.Flora, MapPropKind.Bush, at, destroyed: true), isLocalStrike: true);
        stage.Run(0.5f);
        stage.Note("structure destroyed and besieged");
        sink.OnPropImpact(Prop(PropCategory.Structure, MapPropKind.None, at, destroyed: true), isLocalStrike: false);
        sink.OnPropImpact(Prop(PropCategory.Structure, MapPropKind.None, at), isLocalStrike: false);
        stage.Run(0.5f);
        stage.Note("tier blocked");
        sink.OnPropImpact(Prop(PropCategory.Mineral, MapPropKind.IronVein, at, blocked: true), isLocalStrike: true);
        sink.OnPropImpact(Prop(PropCategory.Mineral, MapPropKind.IronVein, at, blocked: true), isLocalStrike: false);
        stage.Run(0.5f);
        stage.Note("tree down, item broken");
        sink.OnTreeLanded(at);
        sink.OnItemBreak(new ItemBreakEvent(at, 1U, 0));
        stage.Run(9f);
    }

    private void Creatures()
    {
        Vector2 at = stage.Position + new Vector2(96f, 0f);
        stage.Note("a wolf winds up and strikes");
        stage.Remotes.Add(Monster(1100, Wolf, at));
        stage.Step();
        stage.Remotes[0] = Monster(1100, Wolf, at, AttackPhase.Windup);
        stage.Run(0.5f);
        stage.Remotes[0] = Monster(1100, Wolf, at, AttackPhase.Active);
        stage.Run(0.5f);
        stage.Note("it leaves and returns mid-attack");
        stage.Remotes.Clear();
        stage.Run(0.3f);
        stage.Remotes.Add(Monster(1100, Wolf, at, AttackPhase.Windup));
        stage.Run(0.5f);
        stage.Remotes[0] = Monster(1100, Wolf, at, AttackPhase.Active);
        stage.Run(0.5f);
        stage.Remotes.Clear();
        stage.Run(0.5f);

        stage.Note("eight wolves, six voices");
        for (int i = 0; i < 8; i++)
        {
            stage.Remotes.Add(Monster((ulong)(1200 + i), Wolf, stage.Position + new Vector2(i < 7 ? 200f + (20f * i) : 60f, 0f)));
        }

        stage.Step();
        for (int i = 0; i < 8; i++)
        {
            stage.Remotes[i] = stage.Remotes[i] with { Attack = Phase(AttackPhase.Windup) };
        }

        stage.Run(0.3f);
        stage.Remotes.Clear();
        stage.Run(1f);

        stage.Note("another player swings");
        RemoteEntityView player = Player(Other, at);
        stage.Remotes.Add(player);
        stage.Step();
        foreach (ActionAnimationKind kind in (ActionAnimationKind[])[ActionAnimationKind.SwordSlash, ActionAnimationKind.AxeChop, ActionAnimationKind.BowShot, ActionAnimationKind.Hammer])
        {
            for (float left = 0.4f; left > 0f; left -= SoundRunStage.Frame)
            {
                stage.Remotes[0] = player with { ActiveActionKind = kind, AttackAnimDuration = 0.4f, AttackAnimRemaining = left };
                stage.Step();
            }

            stage.Remotes[0] = player;
            stage.Run(0.5f);
        }

        stage.Remotes.Clear();
        stage.Run(9f);
    }

    private void Bosses()
    {
        IWorldSoundSink sink = stage.Director;
        Vector2 at = stage.Position + new Vector2(120f, 0f);
        RemoteEntityView boss = Monster(1300, 109, at) with { Rank = MonsterRank.Boss, CurrentHealth = 1000f, MaxHealth = 1000f };

        stage.Note("a boss arrives");
        stage.Remotes.Add(boss with { ArrivalSeconds = 0f });
        stage.Step();
        stage.Remotes[0] = boss with { ArrivalSeconds = 1.6f };
        stage.Run(1f);
        stage.Remotes[0] = boss with { ArrivalSeconds = 3f };
        stage.Run(3.5f);
        stage.Note("its first wound");
        stage.Remotes[0] = boss with { ArrivalSeconds = 9f, CurrentHealth = 900f };
        stage.Run(5f);
        stage.Note("it falls into its next phase");
        stage.Remotes[0] = boss with { ArrivalSeconds = 20f, CurrentHealth = 400f };
        stage.Run(6f);
        stage.Remotes.Clear();
        stage.Run(9f);

        RemoteEntityView old = Monster(1301, 109, at) with { Rank = MonsterRank.Boss, CurrentHealth = 1000f, MaxHealth = 1000f };
        stage.Note("one there all along is wounded");
        stage.Remotes.Add(old);
        stage.Run(0.5f);
        stage.Remotes[0] = old with { CurrentHealth = 900f };
        stage.Run(5f);
        stage.Note("it leaves and returns");
        stage.Remotes.Clear();
        stage.Run(5f);
        stage.Remotes.Add(old with { CurrentHealth = 900f });
        stage.Run(5f);
        stage.Note("two wounded bosses, the nearer changes");
        stage.Remotes.Add(old with { NetworkId = 1302, CurrentHealth = 900f, Position = stage.Position + new Vector2(300f, 0f) });
        stage.Run(5f);
        stage.Remotes[0] = stage.Remotes[0] with { Position = stage.Position + new Vector2(400f, 0f) };
        stage.Run(5f);
        stage.Remotes[0] = stage.Remotes[0] with { Position = at };
        stage.Run(5f);
        stage.Note("it dies after it is gone");
        stage.Remotes.RemoveAt(1);
        stage.Step();
        stage.Remotes.Clear();
        stage.Run(0.2f);
        sink.OnStrikeContact(Hit(1301, at, killed: true, local: true));
        stage.Run(10f);
    }

    private void ArrowsAndStatuses()
    {
        Vector2 at = stage.Position + new Vector2(96f, 0f);
        stage.Note("an arrow appears and vanishes");
        stage.Remotes.Add(Arrow(1400, at));
        stage.Run(0.3f);
        stage.Remotes.Add(Arrow(1401, at + new Vector2(50f, 0f)));
        stage.Run(0.3f);
        stage.Remotes.Clear();
        stage.Run(1f);

        stage.Note("a slime slimed, leaving and returning");
        RemoteEntityView slime = Monster(1402, Slime, at);
        stage.Remotes.Add(slime);
        stage.Run(0.5f);
        stage.Remotes[0] = slime with { VisualEffects = ActorVisualEffectMask.Slimed };
        stage.Run(1f);
        stage.Remotes[0] = slime with { VisualEffects = ActorVisualEffectMask.Slimed | ActorVisualEffectMask.WarHaste };
        stage.Run(1f);
        stage.Remotes.Clear();
        stage.Run(1f);
        stage.Remotes.Add(slime with { VisualEffects = ActorVisualEffectMask.Slimed });
        stage.Run(1f);
        stage.Remotes.Clear();

        stage.Note("the hero slimed and hasted");
        stage.Effects = ActorVisualEffectMask.Slimed;
        stage.Run(1f);
        stage.Effects = ActorVisualEffectMask.Slimed | ActorVisualEffectMask.WarHaste;
        stage.Run(1f);
        stage.Effects = ActorVisualEffectMask.None;
        stage.Run(1f);
    }

    private void Surroundings()
    {
        Vector2 at = stage.Position + new Vector2(96f, 0f);
        stage.Note("doors");
        stage.Doors = [new DoorMove(at, true), new DoorMove(stage.Position - new Vector2(64f, 0f), false)];
        stage.Run(1f);
        stage.Note("fires");
        stage.Campfire = at;
        stage.Furnace = stage.Position - new Vector2(64f, 0f);
        stage.Run(1f);
        stage.Campfire = null;
        stage.Furnace = null;
        stage.Run(0.5f);
        stage.Note("rain");
        stage.Rain = 0.8f;
        stage.Run(1f);
        stage.Rain = 0f;
        stage.Run(0.5f);
        stage.Note("thunder near and far");
        stage.StrikeAt = stage.Position + new Vector2(8f * SoundRunStage.TileSize, 0f);
        stage.Strikes++;
        stage.Run(1f);
        stage.StrikeAt = stage.Position + new Vector2(20f * SoundRunStage.TileSize, 0f);
        stage.Strikes++;
        stage.Run(2f);
        stage.Note("a bite that is caught");
        stage.Float = stage.Position + new Vector2(160f, 0f);
        stage.Fishing = new FishingView(FishingPhase.Waiting, 2, 0);
        stage.Run(1f);
        stage.Fishing = new FishingView(FishingPhase.Bite, 2, 0);
        stage.Run(0.5f);
        stage.Fishing = new FishingView(FishingPhase.Caught, 2, 0);
        stage.Run(1f);
        stage.Note("a bite that is missed");
        stage.Fishing = new FishingView(FishingPhase.Waiting, 2, 0);
        stage.Run(1f);
        stage.Fishing = new FishingView(FishingPhase.Bite, 2, 0);
        stage.Run(0.5f);
        stage.Fishing = new FishingView(FishingPhase.Missed, 2, 0);
        stage.Run(1f);
        stage.Fishing = default;
        stage.Run(0.5f);
    }

    private void Winnings()
    {
        stage.Note("gold");
        stage.Gold += 10;
        stage.Run(0.5f);
        stage.Note("diamonds");
        stage.Diamonds += 1;
        stage.Run(0.5f);
        stage.Note("bag");
        stage.Bag += 2;
        stage.Run(0.5f);
        stage.Note("level");
        stage.Level += 1;
        stage.Run(0.5f);
        stage.Note("trading");
        stage.WindowOpen = true;
        stage.TraderOpen = true;
        stage.Windows++;
        stage.Run(0.5f);
        stage.Gold -= 20;
        stage.Bag += 1;
        stage.Run(0.5f);
        stage.Gold += 5;
        stage.Run(0.5f);
        stage.WindowOpen = false;
        stage.TraderOpen = false;
        stage.Windows++;
        stage.Run(0.5f);
    }

    private void Windows()
    {
        stage.Note("ping");
        stage.Pings++;
        stage.Run(0.5f);
        stage.Note("enchant");
        stage.Enchants++;
        stage.Enchanted = true;
        stage.Run(0.5f);
        stage.Enchants++;
        stage.Enchanted = false;
        stage.Run(0.5f);
        stage.Note("repair");
        stage.Repairs++;
        stage.Repaired = true;
        stage.Run(0.5f);
        stage.Repairs++;
        stage.Repaired = false;
        stage.Run(0.5f);
        foreach (ForgeSfxCue cue in Enum.GetValues<ForgeSfxCue>())
        {
            stage.Note("forge " + cue);
            stage.Director.OnForgeCue(cue);
            stage.Run(0.5f);
        }

        foreach (PlayerTradeSfxCue cue in Enum.GetValues<PlayerTradeSfxCue>())
        {
            stage.Note("trade " + cue);
            stage.Director.OnPlayerTradeCue(cue);
            stage.Run(0.5f);
        }

        stage.Note("toast and refusal");
        stage.Director.OnNotification();
        stage.Director.OnRefused();
        stage.Run(0.5f);
    }

    private void Health()
    {
        stage.Note("low health");
        stage.Health = 20f;
        stage.Run(2.5f);
        stage.Health = 5f;
        stage.Run(1.5f);
        stage.Health = 100f;
        stage.Run(0.5f);
        stage.Note("death and return");
        stage.Health = 0f;
        stage.Dead = true;
        stage.Run(2f);
        stage.Health = 100f;
        stage.Dead = false;
        stage.Run(1f);
    }

    private void Journeys()
    {
        IWorldSoundSink sink = stage.Director;
        stage.Note("fight, then flee to the town");
        sink.OnStrikeContact(Hit(1500, stage.Position, local: true));
        stage.Run(1f);
        this.Travel("skyhaven", WorldKind.TownHub);
        stage.Run(2f);
        stage.Note("2 s in the town");
        stage.Run(8f);
        stage.Note("into a cave with a wounded boss");
        this.Travel("cave", WorldKind.Dungeon);
        stage.Rain = 0.8f;
        stage.Run(1f);
        stage.Rain = 0f;
        RemoteEntityView boss = Monster(1501, 109, stage.Position + new Vector2(120f, 0f)) with { Rank = MonsterRank.Boss, CurrentHealth = 900f, MaxHealth = 1000f };
        stage.Remotes.Add(boss);
        stage.Remotes.Add(Arrow(1502, stage.Position + new Vector2(64f, 0f)));
        stage.Run(1f);
        stage.Note("to the warfield");
        stage.Remotes.Clear();
        this.Travel("warfield", WorldKind.TownHub);
        stage.Run(3f);
        stage.Note("back to the overworld, an arrow in the air and a slimed slime in sight");
        stage.Remotes.Add(Arrow(1503, new Vector2(2064f, 2000f)));
        stage.Remotes.Add(Monster(1504, Slime, new Vector2(2096f, 2000f)) with { VisualEffects = ActorVisualEffectMask.Slimed });
        this.Travel("overworld", WorldKind.Overworld);
        stage.Run(3f);
        stage.Note("another arrow");
        stage.Remotes.Add(Arrow(1505, new Vector2(2064f, 2000f)));
        stage.Run(1f);
    }

    private void Travel(string world, WorldKind kind)
    {
        stage.WorldId = world;
        stage.WorldKind = kind;
        stage.Position = new Vector2(2000f, 2000f);
        stage.Step();
    }

    private static StrikeImpactEvent Hit(ulong defender, Vector2 at, bool killed = false, bool local = false, bool critical = false) =>
        new(2, defender, at, 5f, 50f, critical, killed, IsLocalAttacker: local, IsLocalVictim: false);

    private static PropImpactEvent Prop(PropCategory category, MapPropKind prop, Vector2 at, bool destroyed = false, bool blocked = false) =>
        new(2, 3, at, prop, category, 10f, destroyed ? 0f : 90f, 100f, 0, destroyed, blocked);

    private static AttackPhaseView Phase(AttackPhase phase) => new(default, phase, 0f, default, default, 0f, 0f, default);

    private static RemoteEntityView Monster(ulong id, ushort archetype, Vector2 at, AttackPhase phase = AttackPhase.None) =>
        new(id, EntityKind.Monster, "monster", at, Vector2.Zero, 8f, 50f, 50f, ArchetypeId: archetype, Attack: Phase(phase));

    private static RemoteEntityView Player(ulong id, Vector2 at) =>
        new(id, EntityKind.Player, "other", at, Vector2.Zero, 8f, 100f, 100f);

    private static RemoteEntityView Arrow(ulong id, Vector2 at) =>
        new(id, EntityKind.Projectile, "arrow", at, Vector2.Zero, 2f, 1f, 1f);
}
