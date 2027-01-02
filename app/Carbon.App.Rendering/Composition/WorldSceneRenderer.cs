// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.Overlays;
using Carbon.App.Rendering.PostProcessing;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.World.Arenas;
using Carbon.App.Rendering.World.Bosses;
using Carbon.App.Rendering.World.Festivals;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.Rendering.World.Props;
using Carbon.App.Rendering.World.SeaPlaces;
using Carbon.App.Rendering.World.Sky;
using Carbon.App.Rendering.World.Structures;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.Rendering.World.Weathering;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// Draws the world of a frame: it keeps the GPU resources, opens and ends the batches, and calls the passes in their order.
/// Depends strictly on read-only <see cref="IWorldReadModel"/> (ISP).
/// </summary>
public sealed class WorldSceneRenderer : IDisposable
{
    private readonly IGraphicsDevice _device;

    // GPU resources, created on first draw (EnsureGpuResources) so the renderer can be built without a GL context.
    private GeometryBatch _geometryBatch = null!;
    private ChunkTerrainRenderer _terrainRenderer = null!;
    private bool _gpuReady;
    private bool _disposed;

    // The most lights the ground and the props of the underworld give at once, and over how far the last ones fade.
    private const int DeepLightsKept = 24;
    private const float DeepLightFade = 96f;

    private readonly WorldPreset _preset;
    private readonly WorldSky _sky;
    private readonly LoadedArt _art;
    private readonly BoundWorld _bound = new();
    private readonly WeatherMarks _marks = new();
    private readonly CombatFeedbackTracker _feedback = new();
    private readonly ImpactPresenter _impact = new();
    private readonly PropImpactPresenter _propImpacts;
    private readonly LootDropTracker _loot = new();
    private readonly TownSky _townSky = new();
    private readonly List<PointLight> _lights = new(128);
    private readonly HeroEcho _echo = new();
    private Vector2 _before;
    private readonly DepthOrder _order = new();
    private readonly WorldEntityOverlayRenderer _overlays;
    private readonly ResourceRoots _resources;
    private readonly WorldBossOmenPainter _omen = new();
    private ImpactFeelOptions _feel = ImpactFeelOptions.Default;
    private readonly FrameClocks _clocks;
    private readonly FrameComposer _composer;
    private readonly PropsInView _props;
    private readonly FiguresInView _figures;
    private readonly FiguresPainter _figurePainter;
    private readonly LandPass _land;
    private readonly ShadowPass _shadows;
    private readonly AimPass _aim;
    private readonly WorldEffectsPass _effects;
    private readonly GroundEffectsPass _groundEffects;
    private readonly GroundPass _ground;
    private readonly HousesPass _houses;
    private readonly FestivalDecorationPainter _decorations;
    private readonly LighthouseRenderer _lighthouses;
    private readonly StandingPass _standing;
    private readonly CanopyPass _canopies;
    private readonly WeatherPass _weather;
    private readonly SpriteVfxPass _vfx;
    private readonly ChargeStage _charges;
    private readonly GrassBend _grass = new();
    private readonly WorldLightingPass _lighting;
    private readonly ScreenPass _screen;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldSceneRenderer"/> class. GPU resources are created on the first
    /// <see cref="Render"/>, so construction needs no GL context.
    /// </summary>
    /// <param name="device">Graphics device the world renders with.</param>
    /// <param name="view">The start of the world and the forced quality.</param>
    /// <param name="resources">Where the resources may lie.</param>
    /// <param name="artRepository">The vector art, loaded from <paramref name="resources"/> when <see langword="null"/>.</param>
    /// <param name="modAssets">The asset directories of the mod packs; none when <see langword="null"/>.</param>
    public WorldSceneRenderer(
        IGraphicsDevice device, ViewOptions view, ResourceRoots resources, IVectorArtLibrary? artRepository = null, ModAssetRoots? modAssets = null)
    {
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        _device = device ?? throw new ArgumentNullException(nameof(device));
        ArgumentNullException.ThrowIfNull(view);
        modAssets ??= ModAssetRoots.Empty;
        this.TimeScale = view.TimeScale;
        _preset = new WorldPreset(view.GraphicsQualityOverride);
        _sky = new WorldSky(view.StartHour, view.DayLengthSeconds, view.WeatherRainOverride, view.WeatherPast);
        _art = new LoadedArt(artRepository ?? VectorArtLibrary.LoadOrDefault(resources, overlayDirectories: modAssets.Art), _loot);
        _propImpacts = new PropImpactPresenter(_feedback, _impact, _art.Library, _loot);
        _vfx = new SpriteVfxPass(device, resources);
        _vfx.UseDirectories([.. modAssets.Vfx]);
        _charges = new ChargeStage(_vfx, _impact);
        HeroSight sight = new();
        _clocks = new FrameClocks(_sky, _feedback, _impact, _propImpacts, _art, _preset);
        _lighting = new WorldLightingPass(device, _sky.Scene, _sky.Clock, _sky.Wilds, _lights);
        _composer = new FrameComposer(device, _sky, _impact, _clocks, _lighting);
        _props = new PropsInView(_art, _propImpacts);
        _figures = new FiguresInView(_art, _loot, _impact, _grass);
        _figurePainter = new FiguresPainter(_art, _figures, _impact, new FestivalHatPainter(_art));
        _land = new LandPass(_sky, _townSky, _impact, _bound, _marks, new SeaPlaceRenderer(_art.Library));
        _shadows = new ShadowPass(_props, _art, _marks);
        _aim = new AimPass(_art);
        _effects = new WorldEffectsPass(_feedback, _townSky, sight, _art, _sky.Arrival);
        _groundEffects = new GroundEffectsPass(this.DuelRing, this.WarFlags, _effects);
        _ground = new GroundPass(_loot, _art);
        _houses = new HousesPass(_bound, _art);
        _decorations = new FestivalDecorationPainter(_art);
        _lighthouses = new LighthouseRenderer(sight);
        _standing = new StandingPass(
            new PropsPainter(_art, _props, _propImpacts, _grass, sight, _marks), _figurePainter, _houses, _lighthouses, sight, _grass);
        _canopies = new CanopyPass(_props, _art, sight, _marks);
        _weather = new WeatherPass(_art, _sky);
        _overlays = new WorldEntityOverlayRenderer(_loot, _art, _feedback);
        _screen = new ScreenPass(_art, _sky, _overlays, _bound, _props, _figures, _aim);
    }

    /// <summary>
    /// Gets or sets the player's saved graphics quality (<see langword="null"/> = auto, chosen from the GPU on the first
    /// draw). <c>CARBON_GRAPHICS_QUALITY</c> wins over it (ADR-041). Cosmetic only.
    /// </summary>
    public GraphicsQuality? QualityChoice
    {
        get => _preset.Choice;
        set => _preset.Choice = value;
    }

    /// <summary>Gets how fast the sky of this run moves.</summary>
    public float TimeScale { get; }

    /// <summary>Gets the graphics quality preset in effect.</summary>
    public GraphicsQuality Quality => _preset.Quality;

    /// <summary>
    /// Gets or sets whether the world renders at a low resolution with nearest upscale and a snapped camera (ADR-051).
    /// On by default; off restores the full-resolution ADR-041 path. Cosmetic only, and it needs the offscreen passes
    /// (the Low preset has none).
    /// </summary>
    public bool PixelArtMode { get; set; } = true;

    /// <summary>Gets or sets the pixel scale (<see langword="null"/> = auto, from the window height; ADR-051).</summary>
    public int? PixelScaleChoice { get; set; }

    /// <summary>Gets the passes the current <see cref="Quality"/> runs.</summary>
    internal PostPassPlan Plan => _preset.Plan;

    /// <summary>Gets the current in-game hour <c>[0..24)</c> from the atmospheric cycle.</summary>
    public float TimeOfDayHour => _sky.Clock.Hour;

    /// <summary>Gets the current night darkness factor <c>[0..1]</c> from the atmospheric cycle.</summary>
    public float NightFactor => _sky.Scene.Light.Night;

    /// <summary>Gets how far into the night it is, 0 by day and 1 at midnight, whatever the moon.</summary>
    public float NightDepth => _sky.Scene.Light.NightDepth;

    /// <summary>Gets the current rain intensity <c>[0..1]</c> from the atmospheric cycle.</summary>
    public float RainIntensity => _sky.Scene.Light.Rain;

    /// <summary>Gets the declarative vector-art repository shared with HUD widgets.</summary>
    public IVectorArtLibrary? VectorArt => _art.Library;

    /// <summary>Hot-reloads vector art, actor rigs, terrain sprites and VFX sheets from mod overlays on the render thread (ADR-071).</summary>
    public void ReloadModAssets(ModAssetRoots modAssets, IVectorArtLibrary? artRepository = null)
    {
        ArgumentNullException.ThrowIfNull(modAssets);
        ObjectDisposedException.ThrowIf(_disposed, this);

        _art.Use(artRepository ?? VectorArtLibrary.LoadOrDefault(_resources, overlayDirectories: modAssets.Art));
        _propImpacts.UseArt(_art.Library);
        _vfx.UseDirectories([.. modAssets.Vfx]);
        if (_gpuReady)
        {
            _terrainRenderer.Dispose();
            _terrainRenderer = new ChunkTerrainRenderer(_device, _art.Library);
        }
    }

    /// <summary>Gets the combat &amp; gathering feedback tracker shared with HUD target unit frames.</summary>
    public CombatFeedbackTracker FeedbackTracker => _feedback;

    /// <summary>Gets or sets what is seen of the dread of the underworld in the next frame.</summary>
    public DreadView Dread { get; set; }

    /// <summary>Gets or sets a value indicating whether solid collision debug overlays are rendered.</summary>
    public bool ShowDebugOverlay { get; set; }

    /// <summary>Gets or sets the impact feedback settings (screen shake, reduced flashes).</summary>
    public ImpactFeelOptions Feel
    {
        get => _feel;
        set
        {
            _feel = value;
            _sky.Feel = value;
            _bound.Houses?.Renderer.ReduceMotion = value.ReduceMotion;
        }
    }

    /// <summary>Gets the sky, weather and ambient light (tests).</summary>
    internal WorldSky Sky => _sky;

    /// <summary>Gets what moves the clocks of a frame (tests).</summary>
    internal FrameClocks Clocks => _clocks;

    /// <summary>Gets the hit presentation (tests).</summary>
    internal ImpactPresenter Impact => _impact;

    /// <summary>Sets the audio sink the frame's strike, prop, item-break and VFX events are forwarded to (ADR-057).</summary>
    public IWorldSoundSink? SoundSink
    {
        set
        {
            _feedback.SoundSink = value;
            _impact.SoundSink = value;
            _propImpacts.SoundSink = value;
            _vfx.SoundSink = value;
        }
    }

    /// <summary>Gets or sets whether the local player is drawn downed for a screenshot preview (<c>CARBON_UI_PREVIEW=death</c>).</summary>
    public bool PreviewDowned { get; set; }

    /// <summary>Ensures deterministic landmark metadata matches the active world seed.</summary>
    public void EnsureWorldBound(IWorldTerrainView world)
    {
        if (!_bound.TryBind(world))
        {
            return;
        }

        _bound.Houses!.Renderer.ReduceMotion = this.Feel.ReduceMotion;
        _effects.Reset();
        _loot.Reset();
        _marks.Clear();
        _impact.Stains.Clear();
        _propImpacts.Clear();
        _feedback.Forget();
        _vfx.Forget();
        _grass.Forget();
        _echo.Forget();
        this.DuelRing.Clear();
        this.WarFlags.Clear();
        _clocks.Air.Reset(_sky.Scene);
        this.InvalidateAll();
    }

    /// <summary>Gets the ring of a running duel on the ground (ADR-084).</summary>
    public DuelRingPresenter DuelRing { get; } = new();

    /// <summary>Gets the flags of the guild war arena on the ground (ADR-097).</summary>
    public WarFlagPresenter WarFlags { get; } = new();

    /// <summary>Queries whether the player is currently standing inside a landmark building interior.</summary>
    public bool TryGetBuildingAt(Vector2 playerWorld, out RectangleF room) => _bound.TryGetBuildingAt(playerWorld, out room);

    /// <summary>Gets the terrain meshes, none before the first draw (tests).</summary>
    internal ChunkTerrainRenderer? Terrain => _gpuReady ? _terrainRenderer : null;

    /// <summary>Waits for every requested VFX sheet from warm-up frames to finish loading and upload (tests).</summary>
    internal void WaitForPendingLoads() => _vfx.WaitForAsked();

    /// <summary>Marks the terrain meshes around a modified chunk to be baked again (nothing is cached before the first draw).</summary>
    public void InvalidateChunk(int chunkX, int chunkY)
    {
        _townSky.Invalidate(chunkX, chunkY);
        if (_gpuReady)
        {
            _terrainRenderer.InvalidateChunk(chunkX, chunkY);
        }
    }

    /// <summary>Marks the terrain mesh of one chunk to be baked again (nothing is cached before the first draw).</summary>
    public void InvalidateMesh(int chunkX, int chunkY, bool ownTile = false)
    {
        _townSky.Invalidate(chunkX, chunkY);
        if (_gpuReady)
        {
            _terrainRenderer.InvalidateMesh(chunkX, chunkY, ownTile);
        }
    }

    /// <summary>Invalidates all cached GPU terrain meshes (nothing is cached before the first draw).</summary>
    public void InvalidateAll()
    {
        if (_gpuReady)
        {
            _terrainRenderer.InvalidateAll();
        }
    }

    /// <summary>Evicts cached GPU terrain meshes outside the specified chunk radius (nothing is cached before the first draw).</summary>
    public void EvictDistant(int centerChunkX, int centerChunkY, int evictionRadius)
    {
        if (_gpuReady)
        {
            _terrainRenderer.EvictDistant(centerChunkX, centerChunkY, evictionRadius);
        }
    }

    /// <summary>
    /// Gets the box on screen of the text over an entity, its plate or loot name, as last placed; empty without one.
    /// </summary>
    public RectangleF TextBoxOf(ulong networkId) => _overlays.TextBoxOf(networkId);

    /// <summary>Gets the box of the hero's own plate as the last frame drew it; empty when there was none.</summary>
    public RectangleF HeroPlateBox => _overlays.HeroPlateBox;

    /// <summary>Draws one frame of the world; with no sprite batch, no sprites and no text are drawn.</summary>
    public void Render(
        IWorldReadModel world, CameraRig2D cameraRig, in FrameStep step, SpriteBatch? sprites = null,
        in AimInput aim = default, in OverlayText text = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(cameraRig);
        ChunkWorld2D? chunks = world.TryGetChunkWorld();
        if (chunks is null || !world.IsReady || step.Width <= 0 || step.Height <= 0)
        {
            return;
        }

        this.EnsureGpuResources();
        this.EnsureWorldBound(world);
        _lights.Clear();
        _clocks.Advance(world, chunks, cameraRig, in step, aim.Position, _feel);
        _vfx.Update(world, world, world.Events, step.Dt);
        _charges.Advance(world.Hazards.Charges, world.LocalPlayerInterpolatedPosition, chunks.TileSize, _feel);
        FrameSettings settings = new(_feel, _preset, this.PixelArtMode, this.PixelScaleChoice, this.PreviewDowned, this.ShowDebugOverlay);
        WorldFrame frame = _composer.Compose(_geometryBatch, world, chunks, cameraRig, in step, in settings);
        _vfx.Present(frame.Feel.ReduceFlashes, frame.ArtPixel);
        // Ports, not answers: each pass is handed the ones it reads, taken again every frame.
        FigureViews views = new(world, world, world, world.Season);
        HeroViews own = new(world, world.Rift);
        ITravelSession travel = world.Travel;
        _marks.Advance(in frame, _art.Library, in views, in own);
        TerrainMeshPass.Draw(in frame, _terrainRenderer);

        PlacementPreview preview = PlacementPreview.Resolve(world, world, aim.Position, aim.Palette, frame.Hero, frame.TileSize);
        _props.Collect(in frame, in preview, WildPixels.Of(_geometryBatch), travel);
        _figures.Collect(in frame, in views, in own, world);
        _order.Gather(_props, _figures);

        _geometryBatch.Begin(frame.ViewProj);
        _land.Draw(in frame, _geometryBatch, _lights, _terrainRenderer.Meshes, world, world.Tower);
        DreadView dread = this.Dread;
        DreadPainter.DrawGround(in frame, _geometryBatch, in dread);
        _props.HandLightsTo(_lights);
        if (frame.Chunks.Generator is UnderworldWorldGenerator)
        {
            NearestLights.Keep(_lights, frame.Hero, DeepLightsKept, DeepLightFade);
        }
        _townSky.Advance(frame.Wind.Strength, frame.Dt); // after the sky below the town is drawn
        _shadows.Draw(in frame, _geometryBatch);
        _aim.Draw(in frame, _geometryBatch, in preview, aim.Palette, world, world);
        _groundEffects.Draw(in frame, _geometryBatch, _lights, in views, in own);
        _charges.DrawGround(in frame, _geometryBatch, _lights);
        _figures.HandLightsTo(_lights);
        _ground.DrawWakes(in frame, _geometryBatch);
        RectangleF hero = HeroOutline.LocalBox(views, own, _art.Library);
        _houses.Draw(in frame, _geometryBatch, _lights, _order, hero);
        _decorations.Draw(in frame, _geometryBatch, views.Season, world);
        _omen.Draw(_geometryBatch, world, _art.Library, _impact, frame.Feel, _lights, frame.Plain, DateTimeOffset.UtcNow);
        _lighthouses.Collect(in frame, _lights, _order);
        _ground.DrawActors(in frame, _geometryBatch, _figures, in views, in own, travel);
        _standing.Draw(in frame, _geometryBatch, _lights, _order, hero, in views, in own, travel);
        _art.Actors.DrawActCells(_geometryBatch, _bound.Houses?.Cover); // over what is worked and who works it
        _aim.DrawSites(in frame, _geometryBatch, _bound.Houses?.Cover);
        _canopies.Draw(in frame, _geometryBatch);
        _marks.DrawAir(in frame, _geometryBatch, _bound.Houses, world);
        _effects.Draw(in frame, _geometryBatch, _lights, _bound.Houses?.InView, in views, in own, travel);
        _echo.Note(frame.Hero, world.Pose.Facing, Vector2.DistanceSquared(frame.Hero, _before) > 0.04f, step.Dt);
        _before = frame.Hero;
        DreadPainter.DrawInCrystals(in frame, _geometryBatch, in dread, _echo, in views, _art.Library);
        _weather.Draw(in frame, _geometryBatch, _lights, in views);
        _geometryBatch.End();

        _vfx.DrawUnder(sprites, in frame, _lights);
        DreadPainter.DimLights(_lights, in dread, frame.TileSize, frame.Feel);
        WorldFrame lit = frame with { HeroLight = DreadPainter.Carried(frame.HeroLight, in dread, frame.Feel) };
        _lighting.Draw(_geometryBatch, sprites, _preset.Plan, in lit);
        _vfx.DrawOver(sprites, in frame);
        DreadPainter.DrawGlints(in frame, _geometryBatch, in dread);
        _lighthouses.DrawBeams(in frame, _geometryBatch);
        _houses.DrawMask(in frame, _geometryBatch);
        StrikePass.Draw(in frame, _geometryBatch, world.Hazards.Lightning, views.Season);
        _charges.DrawOver(in frame, _geometryBatch);
        ChargeStage.DrawAim(in frame, _geometryBatch, aim.Charge); // over the light, as a mine is too dark to read it under
        _screen.Draw(in frame, _geometryBatch, sprites, in text, _lights, world);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_gpuReady)
        {
            _lighting.Dispose();
            _vfx.Dispose();
            _terrainRenderer.Dispose();
            _geometryBatch.Dispose();
        }

        _disposed = true;
        GC.SuppressFinalize(this);
    }

    // Creates the GPU resources once, in the original order; later frames only read a flag and allocate nothing here.
    private void EnsureGpuResources()
    {
        if (_gpuReady)
        {
            return;
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
        _geometryBatch = new GeometryBatch(_device);
        _terrainRenderer = new ChunkTerrainRenderer(_device, _art.Library);
        _vfx.CreateResources();
        _lighting.CreateResources();

        _preset.Found(_device.Capabilities?.Renderer);
        _gpuReady = true;
    }
}
