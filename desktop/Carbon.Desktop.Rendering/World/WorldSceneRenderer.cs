// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Silk.NET.OpenGL;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.World.Bosses;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;
using Carbon.Simulation.ECS;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World.Arenas;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Weathering;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Orchestrates the 6-pass 2.5D world rendering pipeline using declarative <c>.cvg.json</c> vector rigs (DIP),
/// cached terrain chunks, Y-sorted props &amp; buildings, combat VFX ribbons, day/night lighting, and screen-space overlays.
/// Depends strictly on read-only <see cref="IWorldReadModel"/> (ISP).
/// </summary>
public sealed partial class WorldSceneRenderer : IDisposable
{
    /// <summary>Most actor feet kept for trampling each frame; nearer-to-view actors win when there are more.</summary>
    private static readonly ColorRgba s_spentShrineShade = new(12, 16, 28, 140);

    private const int MaxActorFeet = 64;

    private readonly IGraphicsDevice _device;

    // GPU resources, created on first draw (EnsureGpuResources) so the renderer can be built without a GL context.
    private GeometryBatch _geometryBatch = null!;
    private ChunkTerrainRenderer _terrainRenderer = null!;
    private bool _gpuReady;
    private readonly WorldLightingPass _lighting;
    private readonly string? _qualityOverride;
    private string? _gpuRenderer;
    private GraphicsQuality? _qualityChoice;
    private PostPassPlan _plan = PostPassPlan.For(GraphicsQuality.Low);
    private readonly WorldSky _sky;
    private readonly WeatherMarks _weatherMarks = new();
    private IVectorArtLibrary? _art;
    private WorldActorRenderer _actors;
    private readonly CombatFeedbackTracker _feedback = new();
    private readonly ImpactPresenter _impact = new();
    private readonly PropImpactPresenter _propImpacts;
    private readonly ImpactTargetResolver _impactTargets = new();
    private readonly FoliageTrampleCache _trample = new();
    private readonly Vector2[] _actorFeet = new Vector2[MaxActorFeet];
    private int _actorFeetCount;
    private readonly WorldEntityOverlayRenderer _overlays;
    private readonly CatchPlateRenderer _catchPlate = new();
    private readonly PlacementGhostRenderer _placementGhost = new();
    private readonly ConstructionSiteRenderer _constructionSites = new();
    private readonly SpriteVfxLayer _vfxLayer = new();
    private SpriteVfxLibrary? _vfxLibrary;
    private Houses? _houses;
    private readonly List<HouseLayer> _houseLayers = new(128);
    private readonly List<PointLight> _lights = new(128);
    private readonly WorldEffectsPass _effects = new();
    private readonly TownSky _townSky = new();
    private readonly LootDropTracker _loot = new();
    private readonly HeroSight _sight = new();
    private int _dyingCount;
    private readonly GroundPass _ground;
    private readonly WorldBossOmenPainter _omen = new();
    private readonly DiverLights _diverLights = new();
    private readonly BiomeMoodField _moodField = new();
    private BiomeMood _mood = BiomeMood.Neutral;
    private LightningImpulse _lightningImpulse;
    private ImpactFeelOptions _feel = ImpactFeelOptions.Default;
    private SunShadow.State _sun;
    private readonly List<GroundSortKey> _groundKeys = new(2048);
    private readonly List<PropRenderPayload> _groundProps = new(2048);
    private readonly List<Entity> _groundEntities = new(128);
    private readonly List<RemoteEntityView> _groundRemotes = new(128);
    private readonly List<CanopySortKey> _canopyKeys = new(1024);
    private readonly List<CanopyRenderPayload> _canopyPayloads = new(1024);
    private readonly List<DestroyedPropRenderItem> _remnantList = new(512);
    private readonly List<DamagedPropOverlayMarker> _damagedProps = new(64);
    private float _frameWindStrength;

    private string[] _modVfxDirectories;
    private PointOfInterestResolver? _landmarks;
    private ulong _boundSeed;
    private float _animTime;
    private bool _disposed;
    private ChunkWorld2D? _boundChunkWorld;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldSceneRenderer"/> class. GPU resources (geometry batch, terrain
    /// renderer) are created on the first <see cref="Render"/>, so construction needs no GL context.
    /// </summary>
    /// <param name="device">Graphics device the world renders with.</param>
    /// <param name="options">Client rendering/atmosphere options.</param>
    /// <param name="artRepository">Optional injected declarative vector-art repository (DIP).</param>
    /// <param name="modAssets">Optional pre-discovered client mod asset directories from composition root (DIP).</param>
    public WorldSceneRenderer(
        IGraphicsDevice device,
        DesktopOptions options,
        IVectorArtLibrary? artRepository = null,
        ModAssetRoots? modAssets = null)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        ArgumentNullException.ThrowIfNull(options);

        ModAssetRoots resolvedMods = modAssets ?? ClientModPacks.Discover(options.ResolveEffectiveModsDirectory());
        _modVfxDirectories = [.. resolvedMods.Vfx];
        _art = artRepository ?? VectorArtLibrary.LoadOrDefault(overlayDirectories: resolvedMods.Art);
        _overlays = new WorldEntityOverlayRenderer(_loot);
        _ground = new GroundPass(_loot);
        _actors = new WorldActorRenderer(_art, _loot);
        _sky = new WorldSky(options.StartHour, options.DayLengthSeconds, options.WeatherRainOverride, options.WeatherPast);
        _qualityOverride = options.GraphicsQualityOverride;
        _lighting = new WorldLightingPass(device, _sky.Scene, _sky.Clock, _sky.Wilds, _lights);
        _impact.Targets = _impactTargets;
        _propImpacts = new PropImpactPresenter(_feedback, _impact, _art, _loot);
        this.RefreshQuality();
    }

    /// <summary>
    /// Gets or sets the player's saved graphics quality (<see langword="null"/> = auto, chosen from the GPU on the first
    /// draw). <c>CARBON_GRAPHICS_QUALITY</c> wins over it (ADR-041). Cosmetic only.
    /// </summary>
    public GraphicsQuality? QualityChoice
    {
        get => _qualityChoice;
        set
        {
            if (_qualityChoice != value)
            {
                _qualityChoice = value;
                this.RefreshQuality();
            }
        }
    }

    /// <summary>Gets the graphics quality preset in effect.</summary>
    public GraphicsQuality Quality { get; private set; }

    /// <summary>
    /// Gets or sets whether the world renders at a low resolution with nearest upscale and a snapped camera (ADR-051).
    /// On by default; off restores the full-resolution ADR-041 path. Cosmetic only, and it needs the offscreen passes
    /// (the Low preset has none).
    /// </summary>
    public bool PixelArtMode { get; set; } = true;

    /// <summary>Gets or sets the pixel scale (<see langword="null"/> = auto, from the window height; ADR-051).</summary>
    public int? PixelScaleChoice { get; set; }

    /// <summary>Gets the passes the current <see cref="Quality"/> runs.</summary>
    internal PostPassPlan Plan => _plan;

    /// <summary>Gets the current in-game hour <c>[0..24)</c> from the atmospheric cycle.</summary>
    public float TimeOfDayHour => _sky.Clock.Hour;

    /// <summary>Gets the current night darkness factor <c>[0..1]</c> from the atmospheric cycle.</summary>
    public float NightFactor => _sky.Scene.Light.Night;

    /// <summary>Gets how far into the night it is, 0 by day and 1 at midnight, whatever the moon.</summary>
    public float NightDepth => _sky.Scene.Light.NightDepth;

    /// <summary>Gets the current rain intensity <c>[0..1]</c> from the atmospheric cycle.</summary>
    public float RainIntensity => _sky.Scene.Light.Rain;

    /// <summary>Gets the declarative vector-art repository shared with HUD widgets.</summary>
    public IVectorArtLibrary? VectorArt => _art;

    /// <summary>
    /// Hot-reloads vector art, actor rigs, terrain sprites, and VFX sheets from active mod overlays on the render
    /// thread (ADR-071).
    /// </summary>
    public void ReloadModAssets(ModAssetRoots modAssets, IVectorArtLibrary? artRepository = null)
    {
        ArgumentNullException.ThrowIfNull(modAssets);
        ObjectDisposedException.ThrowIf(_disposed, this);

        _modVfxDirectories = [.. modAssets.Vfx];
        _art = artRepository ?? VectorArtLibrary.LoadOrDefault(overlayDirectories: modAssets.Art);
        _actors = new WorldActorRenderer(_art, _loot);
        _propImpacts.UseArt(_art);

        if (_gpuReady)
        {
            _vfxLibrary?.Dispose();
            _vfxLibrary = SpriteVfxLibrary.Load(_device, _modVfxDirectories);
            _terrainRenderer.Dispose();
            _terrainRenderer = new ChunkTerrainRenderer(_device, _art);
        }
    }

    /// <summary>Gets the combat &amp; gathering feedback tracker shared with HUD target unit frames.</summary>
    public CombatFeedbackTracker FeedbackTracker => _feedback;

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
            _effects.ReduceMotion = value.ReduceMotion;
            _effects.ReduceFlashes = value.ReduceFlashes;
            _houses?.Renderer.ReduceMotion = value.ReduceMotion;
        }
    }

    /// <summary>Gets the sky, weather and ambient light (tests).</summary>
    internal WorldSky Sky => _sky;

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
            _vfxLayer.SoundSink = value;
        }
    }

    /// <summary>Gets or sets whether the local player is drawn downed for a screenshot preview (<c>CARBON_UI_PREVIEW=death</c>).</summary>
    public bool PreviewDowned { get; set; }

    /// <summary>Ensures deterministic landmark metadata matches the active world seed.</summary>
    public void EnsureWorldBound(IWorldTerrainView world)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (_houses is null
            || _boundSeed != world.WorldSeed
            || !ReferenceEquals(_boundChunkWorld, world.ChunkWorld)
            || !ReferenceEquals(_landmarks, world.ChunkWorld.Generator.Landmarks))
        {
            _landmarks = world.ChunkWorld.Generator.Landmarks;
            _houses = new Houses(world.ChunkWorld.TileSize, world.ChunkWorld.Generator);
            _houses.Renderer.ReduceMotion = this.Feel.ReduceMotion;
            _boundSeed = world.WorldSeed;
            _boundChunkWorld = world.ChunkWorld;
            _effects.Reset();
            _loot.Reset();
            _weatherMarks.Clear();
            // Stains, light and haze belong to the ground of the world left behind.
            _impact.Stains.Clear();
            _propImpacts.Clear();
            this.DuelRing.Clear();
            this.WarFlags.Clear();
            _moodField.Reset();
            _mood = BiomeMood.Neutral;
            _sky.Scene.AmbientTint = _mood.AmbientTint;
            this.InvalidateAll();
        }
    }

    /// <summary>Gets the ring of a running duel on the ground (ADR-084).</summary>
    public DuelRingPresenter DuelRing { get; } = new();

    /// <summary>Gets the flags of the guild war arena on the ground (ADR-097).</summary>
    public WarFlagPresenter WarFlags { get; } = new();

    private void DrawArenas(float tileSize, float frameDt)
    {
        bool plain = this.Quality == GraphicsQuality.Low;
        this.DuelRing.Draw(_geometryBatch, _animTime, frameDt, this.Feel, plain);
        if (!plain)
        {
            this.DuelRing.AppendLights(_lights, _sky.Scene.Light.Night);
        }

        this.WarFlags.Draw(_geometryBatch, tileSize, _animTime, frameDt, _frameWindStrength, this.Feel, plain);
    }

    /// <summary>Queries whether the player is currently standing inside a landmark building interior.</summary>
    public bool TryGetBuildingAt(Vector2 playerWorld, out RectangleF room)
    {
        // Rooms of the building grid (village buildings, shrines, player builds) from the houses last surveyed.
        if (_houses is not null)
        {
            if (_boundChunkWorld is not null)
            {
                _houses.Survey.Refresh(_boundChunkWorld.Buildings, playerWorld.X - 320f, playerWorld.Y - 320f, playerWorld.X + 320f, playerWorld.Y + 320f);
            }

            if (_houses.Place.TryGetBuildingBounds(_boundChunkWorld?.Buildings, playerWorld, out room))
            {
                return true;
            }
        }

        room = default;
        return false;
    }

    /// <summary>Gets the terrain meshes, none before the first draw (tests).</summary>
    internal ChunkTerrainRenderer? Terrain => _gpuReady ? _terrainRenderer : null;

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
    /// Gets the screen y of the top of the text the last frame drew over the entity <paramref name="networkId"/>; positive
    /// infinity when there was none.
    /// </summary>
    public float TextTopOf(ulong networkId) => _overlays.TextTopOf(networkId);

    /// <summary>Gets the box of the hero's own plate as the last frame drew it; empty when there was none.</summary>
    public RectangleF HeroPlateBox => _overlays.HeroPlateBox;

    /// <summary>Executes the full multi-pass 2.5D frame render pipeline.</summary>
    public void Render(
        IWorldReadModel world,
        CameraRig2D cameraRig,
        int viewportWidth,
        int viewportHeight,
        float frameDt,
        float timeScale,
        SpriteBatch? spriteBatch = null,
        BitmapFont? font = null,
        Vector2? aimedWorldPosition = null,
        bool showCombatNumbers = true,
        BuildPaletteState? buildPalette = null,
        GameFontSet? fontSet = null,
        bool showRealmTitles = true)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(cameraRig);
        ChunkWorld2D? chunkWorld = world.TryGetChunkWorld();
        if (chunkWorld is null || !world.IsReady || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        this.EnsureGpuResources();
        this.EnsureWorldBound(world);
        _animTime += frameDt;
        PlayerLightProfile playerLightProfile = PlayerLightResolver.Resolve(world, world);
        _sky.Enter(world.WorldKind);
        _sky.Scene.NightVisionActive = playerLightProfile.HasNightVision;
        WaterView water = world.LocalWater;
        _sky.Scene.Depth = DepthLight.For(in water);
        _sky.Advance(
            new ServerSky(
                world.AuthoritativeTimeHour,
                world.AuthoritativeWeather,
                world.AuthoritativeRainIntensity,
                world.AuthoritativeMoonPhase,
                world.AuthoritativeNightEvent,
                world.AuthoritativeNightEventPhase,
                world.AuthoritativeIsNight),
            frameDt,
            timeScale);
        _lights.Clear();

        _feedback.Update(world, world, frameDt, _animTime, aimedWorldPosition);
        this.UpdateBiomeMood(world, chunkWorld, frameDt);
        this.UpdateImpact(world, ViewOf(cameraRig, viewportWidth, viewportHeight), frameDt);
        _propImpacts.Update(world, world, frameDt, _animTime, this.Feel, this.Quality == GraphicsQuality.Low);
        this.UpdateLightning(world, chunkWorld.TileSize, frameDt);
        _actors.BeginFrame(frameDt, _animTime);
        if (_vfxLibrary is not null)
        {
            _vfxLayer.Update(world, _vfxLibrary, frameDt);
        }

        _device.SetViewport(0, 0, (uint)viewportWidth, (uint)viewportHeight);
        cameraRig.Resize(viewportWidth, viewportHeight);
        Vector4 clearColor = new(0.04f, 0.05f, 0.08f, 1.0f);
        int pixelScale = _plan.UsesOffscreenScene ? PixelArtPolicy.Resolve(this.PixelArtMode, this.PixelScaleChoice, viewportHeight) : 1;

        // Pixel-art mode: outlines and strokes in the world pass stay at least one low-res pixel wide (ADR-051).
        // Set every frame on the world batch, which only this renderer uses; scale 1 leaves the minimum at zero.
        _geometryBatch.MinLineThickness = pixelScale > 1 ? PixelArtPolicy.MinLineWorldWidth(pixelScale, cameraRig.Camera.Zoom) : 0f;
        _vfxLayer.Presentation = new VfxPresentation(this.Feel.ReduceFlashes, _geometryBatch.MinLineThickness);
        WorldPostPipeline? post = _plan.UsesOffscreenScene ? _lighting.EnsurePostPipeline() : null;
        if (post is not null)
        {
            post.BeginScene(in _plan, viewportWidth, viewportHeight, pixelScale, in clearColor);
        }
        else
        {
            _device.SetClearColor(in clearColor);
            _device.Clear(ClearBufferMask.ColorBufferBit);
        }

        float halfW = viewportWidth * 0.5f / cameraRig.Camera.Zoom;
        float halfH = viewportHeight * 0.5f / cameraRig.Camera.Zoom;
        float minX = cameraRig.Camera.Position.X - halfW;
        float maxX = cameraRig.Camera.Position.X + halfW;
        float minY = cameraRig.Camera.Position.Y - halfH;
        float maxY = cameraRig.Camera.Position.Y + halfH;

        // Screen shake offsets the world view only (HUD and camera follow are untouched); zero when the setting is off.
        Vector2 shake = _impact.CameraOffset(this.Feel);
        // The effective view centre is the camera plus the shake; pixel-art mode snaps that centre to the low-res grid
        // (ADR-051), so shake moves in whole low-res pixels too. The simulation and culling keep the true position.
        // At scale 1 the snap is the identity and the translation is exactly the shake, as before.
        Vector2 cameraPos = cameraRig.Camera.Position;
        Vector2 viewCentre = PixelCameraSnap.SnapPosition(cameraPos + shake, cameraRig.Camera.Zoom, pixelScale);
        Vector2 viewShift = cameraPos - viewCentre;
        Matrix4x4 viewProj = Matrix4x4.CreateTranslation(viewShift.X, viewShift.Y, 0f) * cameraRig.Camera.ViewProjectionMatrix;
        float tileSize = chunkWorld.TileSize;

        _terrainRenderer.SetWeather(_sky.Memory.Now);
        this.DrawTerrainPass(chunkWorld, in viewProj, minX, maxX, minY, maxY);

        bool isDungeon = world.WorldKind == Contracts.Common.WorldKind.Dungeon;
        if (!isDungeon)
        {
            // No rain falls in a cave: the look at the biome waits for the way out.
            _sky.Precipitation.AdvanceTo(_sky.Clock.AnimationTime, chunkWorld, new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f));
        }

        SkyFrame skyFrame = _sky.Frame(this.Quality != GraphicsQuality.Low);

        _weatherMarks.Advance(world, _art, new RectangleF(minX, minY, maxX - minX, maxY - minY), in skyFrame, this.PreviewDowned, frameDt);

        // Pass 2..4: Shore foam, ground remnants, Y-sorted props & vector-rig entities, canopies & VFX
        _geometryBatch.Begin(viewProj);
        if (world.WorldKind == Contracts.Common.WorldKind.TownHub)
        {
            _townSky.DrawBelow(_geometryBatch, chunkWorld, new SkyView(
                new RectangleF(minX, minY, maxX - minX, maxY - minY), cameraPos, _animTime, _sky.Clock.Hour, skyFrame.Night, skyFrame.Rain,
                tileSize, _geometryBatch.MinLineThickness > 0f ? _geometryBatch.MinLineThickness : SkyView.DefaultCell,
                this.Quality == GraphicsQuality.Low, this.Feel.ReduceMotion)
            {
                // The island is shaped for the zoom the camera rests at, not the one it is easing through.
                Unit = pixelScale > 1 ? PixelArtPolicy.MinLineWorldWidth(pixelScale, CameraRig2D.RestingZoom) : SkyView.DefaultCell,
            });
        }

        // Under the foam and the waterfalls, which lie on the water.
        WaterBody.Draw(_geometryBatch, in water, _sky.Scene.Light.NightDepth, _sky.Scene.NightVisionActive, chunkWorld, new RectangleF(minX, minY, maxX - minX, maxY - minY));

        WaterFeel waterFeel = new(this.Feel.ReduceMotion, this.Feel.ReduceFlashes, this.Quality == GraphicsQuality.Low);
        RectangleF seen = new(minX, minY, maxX - minX, maxY - minY);
        SeaBedPainter.Draw(_geometryBatch, in water, chunkWorld, in seen, _animTime, waterFeel);
        ColorRgba sky = AmbientAnimator.SkyTint(_sky.Clock.Hour, _sky.Scene.Light.BloodMoon);
        SurfaceLightPainter.Glints(_geometryBatch, in water, chunkWorld, in seen, sky, _animTime, waterFeel);
        if (!isDungeon)
        {
            float moon = MoonPools.Moonlight(_sky.Scene.Light.NightDepth * SkyLightRule.MoonBrightness(skyFrame.Moon), skyFrame.Rain);
            SurfaceLightPainter.Moon(_geometryBatch, in water, chunkWorld, in seen, world.LocalPlayerInterpolatedPosition, moon, _animTime, waterFeel);
        }

        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out float cMaxX, out float cMaxY);
            if (cMaxX < minX || cMinX > maxX || cMaxY < minY || cMinY > maxY)
            {
                continue;
            }

            AmbientAnimator.DrawShoreFoam(_geometryBatch, _terrainRenderer.Meshes.GetShoreSpots(chunk.Key), _animTime, tileSize, this.Quality == GraphicsQuality.Low || this.Feel.ReduceMotion, minX, maxX, minY, maxY);
            // A town in the sky draws its own falls.
            if (world.WorldKind != Contracts.Common.WorldKind.TownHub)
            {
                AmbientAnimator.DrawWaterfalls(_geometryBatch, _terrainRenderer.Meshes.GetWaterfalls(chunk.Key), _animTime, minX, maxX, minY, maxY);
            }
        }

        if (!isDungeon)
        {
            _weatherMarks.DrawGround(_geometryBatch, in seen, in skyFrame, sky);
            SkyShadows.Draw(_geometryBatch, this.FlockPainter(world.WorldKind, water), in skyFrame, tileSize, minX, minY, maxX, maxY);
        }

        // Haze and stains lie on the ground: everything that stands, drops or warns is drawn over them. The haze goes
        // under the flames, which have to reach the composite pass in their own colours.
        if (this.Quality != GraphicsQuality.Low)
        {
            BiomeHaze.Draw(_geometryBatch, _animTime, new Vector2(minX, minY), new Vector2(maxX, maxY), _mood.HazeColor, _mood.HazeDensity);
        }

        _sky.Ground.Draw(_geometryBatch, world, chunkWorld, tileSize, _lights, in skyFrame, minX, minY, maxX, maxY, _houses?.Opacity, _weatherMarks.Puddles);
        if (!isDungeon)
        {
            // The hero's own lantern is hung by the lighting pass, later: it is lent for the gleams and taken back.
            int lit = _lights.Count;
            HeroLantern.Collect(_lights, world.LocalPlayerInterpolatedPosition, in playerLightProfile, coreless: false, in skyFrame);
            _weatherMarks.DrawGleams(_geometryBatch, in seen, CollectionsMarshal.AsSpan(_lights), in skyFrame);
            _lights.RemoveRange(lit, _lights.Count - lit);
        }


        _impact.Stains.Draw(_geometryBatch);

        FarmPlotRenderer.Draw(_geometryBatch, world, chunkWorld, minX, minY, maxX, maxY, _animTime);

        if (this.ShowDebugOverlay)
        {
            DrawDebugSolids(_geometryBatch, chunkWorld, tileSize, minX, minY, maxX, maxY);
        }

        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        PlacementPreview aim = PlacementPreview.Resolve(world, aimedWorldPosition, buildPalette, playerPos, tileSize);

        this.CollectVisibleObjects(chunkWorld, tileSize, minX, maxX, minY, maxY, playerPos, aim.HasTile, aim.TileX, aim.TileY);
        this.CollectFallingProps();
        _placementGhost.BeginFrame();
        _constructionSites.BeginFrame(world);

        // Sun shadows of the trees, on the ground under everything that stands (docs/art/graphics-quality.md).
        _sun = isDungeon
            ? default
            : SunShadow.At(_sky.Clock.Hour, _sky.Scene.Light.Rain, _sky.Scene.Light.Moon);
        _frameWindStrength = WindField.Strength(_animTime, _sky.Scene.Light.Rain);
        _townSky.Advance(_frameWindStrength, frameDt);
        Span<CanopyRenderPayload> shadowTrees = CollectionsMarshal.AsSpan(_canopyPayloads);
        for (int i = 0; i < shadowTrees.Length; i++)
        {
            GroundPass.DrawTreeShadow(_geometryBatch, in _sun, in shadowTrees[i].Prop);
        }

        Span<PropRenderPayload> standing = CollectionsMarshal.AsSpan(_groundProps);
        for (int i = 0; i < standing.Length; i++)
        {
            ref readonly MapProp prop = ref standing[i].Prop;
            if (!prop.HasCanopy && GroundPass.CastsShadow(prop.Type))
            {
                GroundPass.DrawPropShadow(_geometryBatch, in _sun, GroundPass.ShadowFoot(in prop), prop.Radius);
            }
        }

        Span<DestroyedPropRenderItem> remnantSpan = CollectionsMarshal.AsSpan(_remnantList);
        for (int i = 0; i < remnantSpan.Length; i++)
        {
            MapProp remnant = remnantSpan[i].Prop;
            VectorPropRenderer.DrawDestroyedRemnant(_geometryBatch, in remnant, _art);
            _weatherMarks.Caps.OnRemnant(_geometryBatch, _boundChunkWorld!, in remnant, _art);
        }

        if (aim.HasTile && !_placementGhost.TryDraw(_geometryBatch, world, _art, tileSize, aim.TileX, aim.TileY, buildPalette))
        {
            DrawTargetTileHighlight(_geometryBatch, world, chunkWorld, tileSize, aim.TileX, aim.TileY);
        }

        this.DrawArenas(tileSize, frameDt); // on the ground, under everything that stands
        _effects.DrawGround(_geometryBatch, world, this.Quality, _lights, frameDt);
        RiftView rift = world.Rift.View;
        RiftPoolRenderer.Draw(_geometryBatch, in rift, playerPos, tileSize, _animTime);
        this.CollectActors(world, minX, maxX, minY, maxY, playerPos);

        _actors.DrawWakes(_geometryBatch, chunkWorld, playerPos, this.Feel, _animTime);
        _actors.DrawJumpDust(_geometryBatch);

        // Trampled low vegetation bends only on Medium and up; the wind lean still applies everywhere.
        bool trample = this.Quality != GraphicsQuality.Low;
        _trample.BeginFrame(_animTime);

        this.PlaceHouses(world, chunkWorld, playerPos, cameraRig.InteriorBlend, frameDt, new RectangleF(minX, minY, maxX - minX, maxY - minY));
        this.DrawFestivalDecorations(world, tileSize);
        _omen.Draw(_geometryBatch, world, _art, _impact, this.Feel, _lights, this.Quality == GraphicsQuality.Low, DateTimeOffset.UtcNow);
        _actors.Spectacle.Collect(world, _groundRemotes, _impact, this.Feel, this.Quality == GraphicsQuality.Low, frameDt);
        _ground.DrawActors(_geometryBatch, world, _groundEntities, _groundRemotes, _art, in _sun, this.Feel, this.PreviewDowned, this.Quality == GraphicsQuality.Low, _animTime, frameDt, _actors.Spectacle, _actors.Mounts);
        _actors.Dying.DrawShadows(_geometryBatch, _dyingCount, in _sun);
        _sight.BeginFrame(frameDt, HeroOutline.LocalBox(world, _art));
        this.DrawYSortedPass(world, chunkWorld, trample);
        _actors.DrawActCells(_geometryBatch, _houses?.Cover); // over what is worked and who works it

        _constructionSites.DrawMarkers(_geometryBatch, _art, tileSize, minX, minY, maxX, maxY, _animTime, _houses?.Cover);

        // Pass 4: Overhead swaying canopies, particles & action swing ribbons
        this.DrawCanopies();
        _weatherMarks.DrawAir(_geometryBatch, chunkWorld, _houses, new RectangleF(minX, minY, maxX - minX, maxY - minY), in skyFrame);

        _effects.Draw(_geometryBatch, world, chunkWorld, cameraRig, this.Quality, in skyFrame, _lights, _houses?.InView, _feedback, frameDt, _animTime, _townSky, this.Feel.ReduceFlashes, _sight, minX, minY, maxX, maxY);
        this.CollectDeepLights(world, new RectangleF(minX, minY, maxX - minX, maxY - minY), playerPos, frameDt, _sky.Scene.Gloom > 0.02f, this.IsNight(world));

        // The weather joins the scene batch, before the lighting: it is lit like the rest of the world, and it needs no
        // overlay batch (one draw call) of its own.
        this.DrawWeatherOverlay(cameraRig, world.WorldKind, this.FlockPainter(world.WorldKind, world.LocalWater), in skyFrame, minX, minY, maxX, maxY);

        _geometryBatch.End();

        if (spriteBatch is not null && _vfxLibrary is not null)
        {
            _vfxLayer.Draw(spriteBatch, _vfxLibrary, in viewProj, additivePass: false);
            _vfxLayer.AppendLights(_lights, _vfxLibrary);
        }

        _lighting.Draw(_geometryBatch, in _plan, post, spriteBatch, in viewProj, playerPos, in playerLightProfile, minX, minY, maxX, maxY, viewportWidth, viewportHeight, pixelScale, in _mood, in skyFrame);

        if (spriteBatch is not null && _vfxLibrary is not null)
        {
            _vfxLayer.Draw(spriteBatch, _vfxLibrary, in viewProj, additivePass: true);
        }

        if (cameraRig.InteriorBlend > 0.005f && _houses is not null)
        {
            float minLine = _geometryBatch.MinLineThickness;
            _geometryBatch.MinLineThickness = 0f;
            _geometryBatch.Begin(viewProj);
            _houses.Mask.Draw(_geometryBatch, chunkWorld.Buildings, cameraRig.InteriorBlend, new RectangleF(minX, minY, maxX - minX, maxY - minY), this.Quality != GraphicsQuality.Low);
            _geometryBatch.End();
            _geometryBatch.MinLineThickness = minLine;
        }

        this.DrawLightning(world, in viewProj, tileSize);
        this.DrawFireworks(world, in viewProj);

        this.DrawScreenOverlays(world, chunkWorld, cameraRig, in viewProj, viewportWidth, viewportHeight, spriteBatch, font, fontSet, showCombatNumbers, showRealmTitles, playerPos, tileSize);
    }

    // The light and air of the biome under the player, cross-faded. Towns and dungeons have their own and stay neutral.
    internal void UpdateBiomeMood(IWorldReadModel world, ChunkWorld2D chunkWorld, float frameDt)
    {
        if (_moodField.Advance(frameDt))
        {
            if (!HasBiomeLook(world.WorldKind))
            {
                _moodField.Observe(BiomeMoodGroup.Plains);
            }
            else
            {
                Vector2 player = world.LocalPlayerInterpolatedPosition;
                int tx = (int)MathF.Floor(player.X / chunkWorld.TileSize);
                int ty = (int)MathF.Floor(player.Y / chunkWorld.TileSize);
                _moodField.Observe(chunkWorld.Generator.SampleTile(tx, ty).Biome);
            }
        }

        // The depth of the night counts too: night vision lifts the darkness, not the hour.
        _mood = _moodField.Current(_sky.Clock.Hour, MathF.Max(_sky.Scene.Light.Night, _sky.Scene.Light.NightDepth));
        _sky.Scene.AmbientTint = _mood.AmbientTint;
    }

    internal void UpdateImpact(IWorldReadModel world, RectangleF view, float frameDt)
    {
        _impactTargets.Bind(world, world, _art);
        _impact.AlliesAndStains = this.Quality != GraphicsQuality.Low;
        _impact.ViewBounds = view;
        _impact.Update(world, frameDt, this.Feel, _feedback);
    }

    // Who draws the flocks of the land, or nobody where none is seen.
    private LandBirdPainter? FlockPainter(Contracts.Common.WorldKind kind, WaterView water) =>
        AmbientLife.Seen(kind, water.SwimState) ? _sky.Overhead.Birds : null;

    // Towns and dungeons have a light and air of their own: no biome mood, haze or particles.
    internal static bool HasBiomeLook(Contracts.Common.WorldKind kind) =>
        kind is not (Contracts.Common.WorldKind.TownHub or Contracts.Common.WorldKind.Dungeon);

    internal void UpdateLightning(IWorldReadModel world, float tileSize, float frameDt)
    {
        (uint landed, Vector2 strike) = world.Lightning.Landed();
        float trauma = _lightningImpulse.Step(frameDt, landed, strike, world.LocalPlayerInterpolatedPosition, tileSize, this.Feel.ReduceFlashes);
        _sky.Scene.StrikeBoost = _lightningImpulse.Boost;
        if (trauma > 0f && this.Feel.ScreenShake)
        {
            _impact.AddTrauma(trauma);
        }
    }

    private static RectangleF ViewOf(CameraRig2D cameraRig, int viewportWidth, int viewportHeight)
    {
        float width = viewportWidth / cameraRig.Camera.Zoom;
        float height = viewportHeight / cameraRig.Camera.Zoom;
        return new RectangleF(cameraRig.Camera.Position.X - (width * 0.5f), cameraRig.Camera.Position.Y - (height * 0.5f), width, height);
    }

    private void DrawLightning(IWorldReadModel world, in Matrix4x4 viewProj, float tileSize)
    {
        Span<LightningView> strikes = stackalloc LightningView[16];
        int count = world.Lightning.Copy(strikes);
        if (count == 0)
        {
            return;
        }

        _geometryBatch.Begin(viewProj);
        for (int i = 0; i < count; i++)
        {
            LightningRenderer.Draw(_geometryBatch, in strikes[i], tileSize, this.Feel.ReduceFlashes);
        }

        _geometryBatch.End();
    }

    private void DrawTerrainPass(ChunkWorld2D chunkWorld, in Matrix4x4 viewProj, float minX, float maxX, float minY, float maxY)
    {
        // Pass 1: Static cached terrain VBO chunks
        _terrainRenderer.DrawsSeamDetail = this.Quality != GraphicsQuality.Low;
        _terrainRenderer.SetWind(_animTime, this.Quality == GraphicsQuality.Low ? 0f : WindField.Strength(_animTime, _sky.Scene.Light.Rain), _geometryBatch.MinLineThickness);
        _terrainRenderer.Prepare(chunkWorld, new RectangleF(minX, minY, maxX - minX, maxY - minY));
        _terrainRenderer.Begin(in viewProj);
        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            _terrainRenderer.RenderChunk(chunk);
        }

        _terrainRenderer.End();
    }

    private void DrawYSortedPass(IWorldReadModel world, ChunkWorld2D chunkWorld, bool trample)
    {
        float tileSize = chunkWorld.TileSize;
        // Pass 3: Strict North-to-South Y-sorted drawing
        _groundKeys.Sort();
        Span<GroundSortKey> groundKeys = CollectionsMarshal.AsSpan(_groundKeys);
        Span<PropRenderPayload> props = CollectionsMarshal.AsSpan(_groundProps);
        Span<Entity> entities = CollectionsMarshal.AsSpan(_groundEntities);
        Span<RemoteEntityView> remotes = CollectionsMarshal.AsSpan(_groundRemotes);
        bool isNight = this.IsNight(world);
        for (int i = 0; i < groundKeys.Length; i++)
        {
            ref readonly GroundSortKey key = ref groundKeys[i];
            switch (key.Kind)
            {
                case GroundItemKind.Prop:
                    ref readonly PropRenderPayload propPayload = ref props[key.Index];
                    float swayX = this.GroundPropSwayX(in propPayload.Prop, tileSize, trample);
                    VectorPropRenderer.DrawGround(
                        _geometryBatch, in propPayload.Prop, _art, propPayload.ShakeOffset, propPayload.HitFlash, swayX,
                        propPayload.ScaleY, propPayload.Shine, this.TrunkAlpha(in propPayload.Prop));
                    _weatherMarks.Caps.OnBody(_geometryBatch, world.ChunkWorld, in propPayload.Prop, _art, propPayload.ShakeOffset);
                    this.DimSpentShrine(world, in propPayload.Prop, tileSize);
                    break;
                case GroundItemKind.FallingProp:
                    this.DrawFallingProp(_propImpacts.Falls[key.Index]);
                    break;
                case GroundItemKind.LocalEntity:
                    _actors.DrawLocalEntity(_geometryBatch, world, entities[key.Index], _impact, this.Feel, this.PreviewDowned, this.Quality == GraphicsQuality.Low, _animTime);
                    break;
                case GroundItemKind.RemoteEntity:
                    RemoteEntityView figure = Struck(in remotes[key.Index], _impact.RecoilFor(remotes[key.Index].NetworkId), this.Feel.ReduceMotion);
                    _actors.DrawRemoteEntity(_geometryBatch, world, in figure, _impact, this.Feel, _lights, _animTime, this.Quality == GraphicsQuality.Low, isNight);
                    this.DrawFestivalCostume(world, in remotes[key.Index]);
                    break;
                case GroundItemKind.DyingMonster:
                    _actors.Dying.Draw(_geometryBatch, world, key.Index, isNight, this.Quality == GraphicsQuality.Low, _animTime);
                    break;
                case GroundItemKind.HouseLayer:
                    _houses!.Renderer.DrawLayer(_geometryBatch, chunkWorld.Buildings, _houseLayers[key.Index], _animTime, _sky.Scene.Light.Night, this.Quality == GraphicsQuality.Low ? default : _sun);
                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    /// Gets the view a struck monster is drawn from. A monster the hero's blade has just reached gives way as one struck by
    /// others does: the hit window counted from contact stands in for the session's, which does not count the hero's own
    /// hits. With reduced motion nothing is copied, so only the flash stays.
    /// </summary>
    internal static RemoteEntityView Struck(in RemoteEntityView remote, float window, bool reduceMotion) =>
        !reduceMotion && remote.Kind == EntityKind.Monster && window > remote.HitFlashRemaining
            ? remote with { HitFlashRemaining = window }
            : remote;

    // ADR-126: a shrine the player prayed at today lies in shade until the next UTC day.
    private void DimSpentShrine(IWorldReadModel world, in MapProp prop, float tileSize)
    {
        if (prop.Type == MapPropKind.AncientShrine &&
            world.Travel.Shrines.IsSpent(
                (int)MathF.Floor(prop.WorldPositionX / tileSize),
                (int)MathF.Floor(prop.WorldPositionY / tileSize)))
        {
            _geometryBatch.FillCircle(prop.WorldPosition + new Vector2(0f, -8f), 18f * prop.Scale, s_spentShrineShade, segments: 16);
        }
    }

    // The houses of the frame: where the hero is among them, their shadows, their lights and their layers to be sorted.
    private void PlaceHouses(IWorldReadModel world, ChunkWorld2D chunkWorld, Vector2 playerPos, float interiorBlend, float frameDt, RectangleF view)
    {
        if (_houses is null)
        {
            return;
        }

        float maxX = view.X + view.Width;
        float maxY = view.Y + view.Height;
        _houses.Survey.Refresh(chunkWorld.Buildings, view.X, view.Y, maxX, maxY);
        _houses.Renderer.Weather = _sky.Memory.Now;
        _houses.Place.Follow(chunkWorld.Buildings, playerPos, interiorBlend);
        _houses.Opacity.Follow(HeroOutline.LocalBox(world, _art), frameDt, this.Feel.ReduceMotion);
        _houses.Renderer.DrawShadows(_geometryBatch, view.X, view.Y, maxX, maxY, this.Quality == GraphicsQuality.Low ? default : _sun);
        _houses.Lights.Collect(_lights, view.X, view.Y, maxX, maxY, _animTime, _sky.Scene.Light.Night, this.Feel.ReduceFlashes);
        this.SortFiguresUnderRoofs(world, _houses.Cover);
        _houses.Renderer.CollectLayers(_houseLayers, view.X, view.Y, maxX, maxY);
        for (int i = 0; i < _houseLayers.Count; i++)
        {
            _groundKeys.Add(new GroundSortKey(_houseLayers[i].FootY, GroundItemKind.HouseLayer, i));
        }
    }

    // A trunk that stands before the hero lets them show through.
    private byte TrunkAlpha(in MapProp prop) => prop.HasCanopy
        ? _sight.Trunk(SightKey(in prop, trunk: true), VectorPropRenderer.TrunkBox(in prop, _art), prop.GroundFootprintY)
        : byte.MaxValue;

    // Trees do not move, so where one stands names it.
    private static ulong SightKey(in MapProp prop, bool trunk) =>
        (((ulong)BitConverter.SingleToUInt32Bits(prop.WorldPositionX) << 32) ^ ((ulong)BitConverter.SingleToUInt32Bits(prop.WorldPositionY) << 1) ^ (trunk ? 1UL : 0UL)) | (1UL << 63);

    private void DrawCanopies()
    {
        _canopyKeys.Sort();
        Span<CanopySortKey> canopyKeys = CollectionsMarshal.AsSpan(_canopyKeys);
        Span<CanopyRenderPayload> payloads = CollectionsMarshal.AsSpan(_canopyPayloads);
        for (int i = 0; i < canopyKeys.Length; i++)
        {
            ref readonly CanopyRenderPayload canopyItem = ref payloads[canopyKeys[i].Index];
            MapProp tree = canopyItem.Prop;
            float sway = WindField.SwayWithStrength(_animTime, tree.WorldPosition, _frameWindStrength, tree.Scale);
            byte alpha = _sight.Over(SightKey(in tree, trunk: false), VectorPropRenderer.CrownBox(in tree, _art), HeroSight.CrownFaded);
            VectorPropRenderer.DrawCanopy(_geometryBatch, in tree, _art, alpha, sway + canopyItem.ShakeX);
            _weatherMarks.Caps.OnCrown(_geometryBatch, _boundChunkWorld!, in tree, _art, sway + canopyItem.ShakeX, alpha);
            _weatherMarks.Drips.AddCrown(_boundChunkWorld!, in tree, VectorPropRenderer.CrownBox(in tree, _art));
            if (alpha == 255)
            {
                // Leaves leave the canopy centre and land on the ground about 12 units below the prop origin.
                Vector2 canopy = tree.WorldPosition + new Vector2(sway, tree.CanopyOffsetY);
                uint seed = ((uint)(int)tree.WorldPositionX * 73856093u) ^ ((uint)(int)tree.WorldPositionY * 19349663u);
                FallingLeaves.Draw(_geometryBatch, in tree, seed, canopy, (12f * tree.Scale) - tree.CanopyOffsetY, _animTime, _sky.Scene.Light.Rain, _frameWindStrength);
            }
        }
    }

    private void DrawScreenOverlays(
        IWorldReadModel world,
        ChunkWorld2D chunkWorld,
        CameraRig2D cameraRig,
        in Matrix4x4 viewProj,
        int viewportWidth,
        int viewportHeight,
        SpriteBatch? spriteBatch,
        BitmapFont? font,
        GameFontSet? fontSet,
        bool showCombatNumbers,
        bool showRealmTitles,
        Vector2 playerPos,
        float tileSize)
    {
        // Pass 6: Screen-space proportional monster/NPC/player plates, ghost-trail HP bars & combat numbers
        BitmapFont? overlayFont = fontSet?.Ui ?? font;
        if (spriteBatch is not null && overlayFont is not null)
        {
            HousesInView? maskHouses = cameraRig.InteriorBlend > 0.5f ? _houses?.InView : null;
            int activeBuilding = maskHouses is not null ? _houses!.Place.ActiveOrFading : -1;
            Matrix4x4 screenProj = ScreenProjection.TopLeft(viewportWidth, viewportHeight);
            // Screen-space overlays are not world geometry: the pixel-art stroke minimum (world units) does not apply.
            _geometryBatch.MinLineThickness = 0f;
            _geometryBatch.Begin(screenProj);
            // Lit glass shines over the light map, in this batch so that it costs no draw call. Indoors the yard stays dim.
            if (cameraRig.InteriorBlend <= 0.5f)
            {
                _sky.Ground.LanternGlass.Draw(
                    _geometryBatch, in viewProj, viewportWidth, viewportHeight, HeroOutline.LocalBox(world, _art), CollectionsMarshal.AsSpan(_groundRemotes));
            }

            ReadOnlySpan<PointLight> lightSpan = CollectionsMarshal.AsSpan(_lights);
            RectangleF kept = _catchPlate.Layout(_actors.LocalCatch, world, cameraRig, overlayFont, this.Feel.ReduceMotion, _vfxLayer.HeroBadgeBox);
            _overlays.DrawGeometry(
                _geometryBatch,
                world,
                _art,
                _feedback,
                cameraRig,
                CollectionsMarshal.AsSpan(_damagedProps),
                overlayFont,
                viewportWidth,
                viewportHeight,
                _animTime,
                _sky.Scene.Light.Darkness,
                lightSpan,
                showRealmTitles,
                chunkWorld.Buildings,
                maskHouses,
                activeBuilding,
                this.Feel,
                showCombatNumbers,
                fontSet,
                staticShapes: this.Quality == GraphicsQuality.Low,
                heroBadge: kept);
            _catchPlate.DrawGeometry(_geometryBatch);
            _geometryBatch.End();

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            _overlays.DrawText(
                spriteBatch,
                overlayFont,
                world,
                _feedback,
                cameraRig,
                showCombatNumbers,
                fontSet);
            _catchPlate.DrawText(spriteBatch, overlayFont);
            _placementGhost.DrawText(spriteBatch, overlayFont, cameraRig, tileSize);
            _constructionSites.DrawText(spriteBatch, overlayFont, cameraRig, playerPos, tileSize);
            spriteBatch.End();
        }
    }

    /// <summary>Gets the character clip for a swim state (ADR-032, <c>base_hero.cvg.json</c>), or <see langword="null"/> out of deep water.</summary>
    internal static string? SwimClip(SwimState state) => WorldActorRenderer.SwimClip(state);

    /// <summary>Gets the character clip for an active rest mode (<c>base_hero.cvg.json</c>), or <see langword="null"/> while awake.</summary>
    internal static string? RestClip(RestMode mode) => WorldActorRenderer.RestClip(mode);

    /// <summary>Gets the hero rig clip for the local player's action (<c>base_hero.cvg.json</c>).</summary>
    public static string ResolveCharacterClip(CompiledVectorRig? rig, ActionState action, float attackSwingTimer, bool moving) =>
        WorldActorRenderer.ResolveCharacterClip(rig, action, attackSwingTimer, moving);

    /// <summary>Gets the progress to play an action's body-centred VFX at, or <see langword="null"/> to skip it.</summary>
    public static float? ReleaseVfxProgress(ActionAnimationKind kind, byte comboStep, float progress) =>
        WorldActorRenderer.ReleaseVfxProgress(kind, comboStep, progress);

    /// <summary>Gets the local action as drawn this frame with its clip time remapped by any hit-stop.</summary>
    public static ActionState ShownAction(ActionState action, ImpactPresenter impact) =>
        WorldActorRenderer.ShownAction(action, impact);

    /// <summary>World-unit shift of a hero toward its aim for the attack lean (zero for non-attacks).</summary>
    public static Vector2 AttackLean(in ActionState action) =>
        WorldActorRenderer.AttackLean(in action);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            if (_gpuReady)
            {
                _lighting.Dispose();
                _vfxLibrary?.Dispose();
                _terrainRenderer.Dispose();
                _geometryBatch.Dispose();
            }

            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }

    private bool IsNight(IWorldReadModel world) => world.AuthoritativeIsNight ?? (_sky.Scene.Light.Night > 0.4f);

    // The diver's own light, other divers' and what glows on the creatures in view.
    private void CollectDeepLights(IWorldReadModel world, in RectangleF view, Vector2 playerPos, float frameDt, bool lit, bool isNight)
    {
        WaterView water = world.LocalWater;
        _diverLights.Collect(_lights, in water, playerPos, world, in view, frameDt, lit, this.Quality == GraphicsQuality.Low);
        if (lit)
        {
            CreatureLights.Collect(_lights, _art, world.RemoteEntities, in view, _animTime, this.Feel.ReduceFlashes || this.Quality == GraphicsQuality.Low, isNight, world.ChunkWorld);
        }
    }

    // Clouds, rain, splashes and fireflies.
    private void DrawWeatherOverlay(CameraRig2D cameraRig, Contracts.Common.WorldKind kind, LandBirdPainter? birds, in SkyFrame sky, float minX, float minY, float maxX, float maxY)
    {
        if (kind != Contracts.Common.WorldKind.Dungeon && cameraRig.InteriorBlend < 0.5f)
        {
            _sky.Overhead.Draw(_geometryBatch, in sky, minX, minY, maxX, maxY, birds: birds is not null);
        }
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
        _terrainRenderer = new ChunkTerrainRenderer(_device, _art);
        _vfxLibrary = SpriteVfxLibrary.Load(_device, _modVfxDirectories);
        _lighting.CreateResources();

        _gpuRenderer = _device.Capabilities?.Renderer;
        _gpuReady = true;
        this.RefreshQuality();
    }

    // Resolves the preset (override, saved choice, GPU default) and its pass plan; runs only when an input changes.
    private void RefreshQuality()
    {
        this.Quality = GraphicsQualityPolicy.Resolve(_qualityOverride, _qualityChoice, _gpuRenderer);
        _plan = PostPassPlan.For(this.Quality);
    }
}
