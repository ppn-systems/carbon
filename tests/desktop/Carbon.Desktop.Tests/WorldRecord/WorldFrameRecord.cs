// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Lightning;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Arenas;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Xunit;

namespace Carbon.Desktop.Tests.WorldRecord;

/// <summary>Temporary: writes a hash of every world frame of a list of cases to the file CARBON_RECORD_OUT names.</summary>
[Collection("GameText")]
public sealed class WorldFrameRecord : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 1f / 60f;
    private const float Tile = 32f;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly StringBuilder _record = new();

    public void Dispose() => GameText.Current = _previous;

    [Fact]
    public void Record()
    {
        string? path = Environment.GetEnvironmentVariable("CARBON_RECORD_OUT");
        if (path is null)
        {
            return;
        }

        GameText.Current = EnglishText.Create();
        foreach (GraphicsQuality quality in (GraphicsQuality[])[GraphicsQuality.Low, GraphicsQuality.Medium, GraphicsQuality.High])
        {
            foreach (bool pixels in (bool[])[true, false])
            {
                this.Case("night_rain", quality, pixels, _ => { });
                this.Case("day_clear", quality, pixels, rig => rig.Day());
            }

            this.Case("dusk_reduced", quality, true, rig =>
            {
                rig.Day();
                rig.World.AuthoritativeTimeHour = 19.2f;
                rig.Renderer.Feel = new ImpactFeelOptions(false, true, true);
            });
            this.Case("inside_house", quality, true, rig => rig.MoveHero(new Vector2(6f * Tile, 11f * Tile)));
            this.Case("behind_house", quality, true, rig => rig.MoveHero(new Vector2(6f * Tile, 8f * Tile)));
            this.Case("dungeon", quality, true, rig => rig.World.WorldKind = WorldKind.Dungeon);
            this.Case("sky_town_festival", quality, true, rig =>
            {
                rig.Day();
                rig.World.WorldKind = WorldKind.TownHub;
                rig.World.WorldId = "skyhaven";
                rig.World.Season = new Festival(rig.World.LocalPlayerInterpolatedPosition);
            });
            foreach (SeasonKind season in Enum.GetValues<SeasonKind>())
            {
                this.Case($"hats_{season}", quality, true, rig =>
                {
                    rig.World.Season = new Festival(rig.World.LocalPlayerInterpolatedPosition, season);
                    Vector2 hero = rig.World.LocalPlayerInterpolatedPosition;
                    ushort[] costumed = [118, 123, 105, 101];
                    for (int i = 0; i < costumed.Length; i++)
                    {
                        rig.World.Add(40UL + (ulong)i, EntityKind.Monster, "Guest", hero + new Vector2((i - 2) * Tile * 2f, 3f * Tile), costumed[i]);
                    }
                });
            }

            this.Case("monsters_dying", quality, true, rig => rig.Monsters());
            this.Case("struck_prop", quality, true, rig => rig.Blow(destroyed: false));
            this.Case("fallen_prop", quality, true, rig => rig.Blow(destroyed: true));
            this.Case("aim_and_ghost", quality, true, rig =>
            {
                rig.Palette = new BuildPaletteState { IsOpen = true };
                rig.Palette.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);
                rig.Aim = rig.World.LocalPlayerInterpolatedPosition + new Vector2(2f * Tile, Tile);
                rig.Renderer.ShowDebugOverlay = true;
            });
            this.Case("aim_tile", quality, true, rig =>
            {
                MapProp prop = rig.NearestProp();
                rig.MoveHeroBeside(prop.WorldPosition);
                rig.Aim = prop.WorldPosition;
            });
            this.Case("at_the_water", quality, true, rig => rig.ToTheWater());
            this.Case("lightning_duel_war", quality, true, rig =>
            {
                Vector2 here = rig.World.LocalPlayerInterpolatedPosition;
                rig.World.Lightning = new Storm(here + new Vector2(3f * Tile, -2f * Tile));
                rig.Renderer.DuelRing.Show(new DuelRingSight(here, 384f, 32f, 1f, here + new Vector2(384f, 0f), here));
                rig.Renderer.WarFlags.Show(0, GuildWarFlagOwner.Own, GuildWarFlagOwner.Enemy, GuildWarFlagOwner.Neutral);
            });
            this.Case("diving", quality, true, rig => rig.World.LocalWater = new WaterView(SwimState.Diving, WaterDepthTier.Deep, 0.12f, 20f, 30f));
            this.Case("swimming_hero", quality, true, rig => rig.World.LocalWater = new WaterView(SwimState.Swimming, WaterDepthTier.Medium, 0.07f, 30f, 30f));
            this.Case("downed", quality, true, rig => rig.Renderer.PreviewDowned = true);
            this.Case("zoomed_out", quality, true, rig =>
            {
                rig.Day();
                rig.Camera.Camera.Zoom = 0.75f;
            });
        }

        File.WriteAllText(path, _record.ToString());
    }

    private void Case(string name, GraphicsQuality quality, bool pixels, Action<Rig> arrange)
    {
        using Rig rig = new(quality, pixels);
        arrange(rig);
        rig.Frames(200);
        rig.Events(rig);
        for (int i = 0; i < 4; i++)
        {
            string one = WorldFrameRecorder.Record(() => rig.Frames(1));
            _record.Append(name).Append(' ').Append(quality).Append(pixels ? " pixel " : " full ").Append(i).Append(' ').AppendLine(one);
            rig.Frames(i * 5);
        }
    }

    private sealed class Rig : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _sprites;
        private readonly HudOverlayRenderer _hud;

        public Rig(GraphicsQuality quality, bool pixels)
        {
            _device = new GraphicsDevice(WorldFrameRecorder.Create());
            this.Renderer = new WorldSceneRenderer(_device, new DesktopOptions(), VectorArtLibrary.LoadOrDefault()) { QualityChoice = quality, PixelArtMode = pixels };
            _sprites = new SpriteBatch(_device);
            _hud = new HudOverlayRenderer(_device, string.Empty, VectorArtLibrary.LoadOrDefault());
            this.World.StandHero(this.World.LocalPlayerInterpolatedPosition);
            _hud.Update(this.World, Width, Height, Step);
            this.Camera = new CameraRig2D(new Camera2D(Width, Height), macroView: false);
            this.Camera.Camera.Position = this.World.LocalPlayerInterpolatedPosition;
            this.Aim = this.World.LocalPlayerInterpolatedPosition;
        }

        public StillWorld World { get; } = new();

        public WorldSceneRenderer Renderer { get; }

        public CameraRig2D Camera { get; }

        public Vector2 Aim { get; set; }

        public BuildPaletteState? Palette { get; set; }

        public Action<Rig> Events { get; private set; } = static rig => rig.World.Strike();

        public void Day()
        {
            this.World.AuthoritativeTimeHour = 11f;
            this.World.AuthoritativeIsNight = false;
            this.World.AuthoritativeWeather = WeatherKind.Clear;
            this.World.AuthoritativeRainIntensity = 0f;
        }

        public void MoveHero(Vector2 at)
        {
            this.World.LocalPlayerInterpolatedPosition = at;
            this.World.Simulation.Entities.GetTransform(this.World.LocalPlayer).Position = at;
            this.Camera.Camera.Position = at;
            this.Camera.Update(at, true, new RectangleF(at.X - 96f, at.Y - 80f, 192f, 160f), 1f);
        }

        public void Monsters()
        {
            Vector2 hero = this.World.LocalPlayerInterpolatedPosition;
            this.World.Entities.Add(Monster(20UL, hero + new Vector2(-3f * Tile, -2f * Tile), MonsterRank.Elite));
            this.World.Entities.Add(Monster(21UL, hero + new Vector2(4f * Tile, 2f * Tile), MonsterRank.Boss));
            this.World.Entities.Add(Monster(22UL, hero + new Vector2(0f, 2f * Tile), MonsterRank.Normal) with { SpawnAgeSeconds = 0.2f, ArrivalSeconds = 0.5f });
            this.World.Entities.Add(new RemoteEntityView(30UL, EntityKind.Pet, "Lamp", hero + new Vector2(Tile, Tile), Vector2.Zero, 8f, 10f, 10f, 1, Vector2.UnitX, WeaponUpgradeLevel: (byte)PetTrait.Glow));
            this.Events = static rig =>
            {
                Vector2 at = rig.World.LocalPlayerInterpolatedPosition + new Vector2(-2f * Tile, -Tile);
                rig.World.Dying.Add(new DyingMonsterView(Monster(23UL, at, MonsterRank.Elite), 0.3f));
                rig.World.Strike();
            };
        }

        public MapProp NearestProp()
        {
            Vector2 hero = this.World.LocalPlayerInterpolatedPosition;
            MapProp nearest = default;
            float best = float.MaxValue;
            foreach (Carbon.Maps.Data.Chunk2D chunk in this.World.ChunkWorld.ActiveChunks)
            {
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    MapProp prop = chunk.Props[i];
                    float distance = Vector2.DistanceSquared(prop.WorldPosition, hero);
                    if (prop.Destructibility.IsDestructible && !prop.Destructibility.IsDestroyed && distance < best)
                    {
                        (nearest, best) = (prop, distance);
                    }
                }
            }

            return nearest;
        }

        public void ToTheWater()
        {
            for (int ring = 1; ring < 600; ring++)
            {
                for (int side = -ring; side <= ring; side++)
                {
                    foreach ((int x, int y) in ((int, int)[])[(side, -ring), (side, ring), (-ring, side), (ring, side)])
                    {
                        if (WaterWading.IsWater(this.World.ChunkWorld.Generator.SampleTile(x * 2, y * 2).Biome))
                        {
                            Vector2 shore = new((x * 2 * Tile) + 16f, (y * 2 * Tile) + 16f);
                            this.World.ChunkWorld.UpdateAroundPosition(shore, chunkRadius: 2, evictionRadius: 8);
                            this.MoveHero(shore);
                            this.Camera.Camera.Position = shore;
                            return;
                        }
                    }
                }
            }

            throw new InvalidOperationException("no water");
        }

        public void Blow(bool destroyed)
        {
            MapProp prop = this.NearestProp();
            int x = (int)MathF.Floor(prop.WorldPositionX / Tile);
            int y = (int)MathF.Floor(prop.WorldPositionY / Tile);
            this.MoveHeroBeside(prop.WorldPosition);
            this.Events = rig =>
            {
                float left = destroyed ? 0f : prop.Destructibility.MaxDurability * 0.5f;
                if (!rig.World.ChunkWorld.TrySetPropStateAt(x, y, left, destroyed, prop.GrowthStage, out MapProp before, out _))
                {
                    throw new InvalidOperationException("no prop there");
                }

                rig.World.PropImpacts.Add(new PropImpactEvent(
                    x, y, prop.WorldPosition, prop.Type, prop.Category, 10f, left, prop.Destructibility.MaxDurability, 0, destroyed, false, before));
            };
        }

        public void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                this.Renderer.Render(
                    this.World, this.Camera, new FrameStep(Width, Height, Step, 1f), _sprites,
                    new AimInput(this.Aim, this.Palette), new OverlayText(_hud.WorldFontSet));
            }
        }

        public void Dispose()
        {
            this.Renderer.Dispose();
            _hud.Dispose();
            _sprites.Dispose();
            _device.Dispose();
        }

        public void MoveHeroBeside(Vector2 at)
        {
            Vector2 stand = at + new Vector2(-Tile, 0f);
            this.World.LocalPlayerInterpolatedPosition = stand;
            this.World.Simulation.Entities.GetTransform(this.World.LocalPlayer).Position = stand;
            this.Camera.Camera.Position = stand;
        }

        private static RemoteEntityView Monster(ulong id, Vector2 at, MonsterRank rank) =>
            new(id, EntityKind.Monster, "Golem", at, Vector2.Zero, 12f, 40f, 80f, 3, Vector2.UnitX, Rank: rank);
    }

    private sealed class Storm(Vector2 at) : ILightningSession
    {
        private uint _landed;

        public int Copy(Span<LightningView> destination)
        {
            destination[0] = new LightningView(at, 0.3f);
            destination[1] = new LightningView(at + new Vector2(96f, 32f), -0.05f);
            return 2;
        }

        public (uint Count, Vector2 Position) Landed() => (++_landed / 200U, at);
    }

    private sealed class Festival(Vector2 at, SeasonKind season = SeasonKind.Christmas) : ISeasonSession
    {
        public SeasonView View => new(season, 0L, null);

        public FestivalCatalog Festivals => FestivalCatalog.Embedded;

        public int CopyFireworks(Span<FireworkView> destination)
        {
            destination[0] = new FireworkView(at + new Vector2(64f, -96f), 0, 0.8f);
            destination[1] = new FireworkView(at + new Vector2(-64f, -128f), 1, 1.4f);
            return 2;
        }

        public bool TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity = 1) => false;
    }
}
