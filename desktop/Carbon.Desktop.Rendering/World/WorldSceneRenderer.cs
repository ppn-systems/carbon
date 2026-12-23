// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Silk.NET.OpenGL;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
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
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.Rendering.Water;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Maps.Building.Structures;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;
using Carbon.Simulation.ECS;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Structures;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Orchestrates the 6-pass 2.5D world rendering pipeline using declarative <c>.cvg.json</c> vector rigs (DIP),
/// cached terrain chunks, Y-sorted props &amp; buildings, combat VFX ribbons, day/night lighting, and screen-space overlays.
/// Depends strictly on read-only <see cref="IWorldReadModel"/> (ISP).
/// </summary>
public sealed partial class WorldSceneRenderer : IDisposable
{
    /// <summary>Most actor feet kept for trampling each frame; nearer-to-view actors win when there are more.</summary>
    private const int MaxActorFeet = 64;

    private readonly IGraphicsDevice _device;

    // GPU resources, created on first draw (EnsureGpuResources) so the renderer can be built without a GL context.
    private GeometryBatch _geometryBatch = null!;
    private ChunkTerrainRenderer _terrainRenderer = null!;
    private Texture2D? _radialGlowTexture;
    private bool _gpuReady;
    private WorldPostPipeline? _post;
    private readonly string? _qualityOverride;
    private string? _gpuRenderer;
    private GraphicsQuality? _qualityChoice;
    private PostPassPlan _plan = PostPassPlan.For(GraphicsQuality.Low);
    private readonly Atmosphere _atmosphere;
    private IVectorArtLibrary? _art;
    private WorldActorRenderer _actors;
    private readonly CombatFeedbackTracker _feedback = new();
    private readonly ImpactPresenter _impact = new();
    private readonly FoliageTrampleCache _trample = new();
    private readonly Vector2[] _actorFeet = new Vector2[MaxActorFeet];
    private int _actorFeetCount;
    private readonly WorldEntityOverlayRenderer _overlays = new();
    private readonly ConstructionOverlayRenderer _construction = new();
    private readonly SpriteVfxLayer _vfxLayer = new();
    private SpriteVfxLibrary? _vfxLibrary;
    private RoofRenderer? _roofs;
    private readonly List<PointLight> _lights = new(128);
    private readonly BiomeParticleField _biomeParticles = new();
    private readonly VisibleStructureEffectIndex _structureEffects = new();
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

        ModAssetRoots resolvedMods = modAssets ?? ModAssetRoots.Discover(options.ResolveEffectiveModsDirectory());
        _modVfxDirectories = [.. resolvedMods.Vfx];
        _art = artRepository ?? VectorArtLibrary.LoadOrDefault(overlayDirectories: resolvedMods.Art);
        _actors = new WorldActorRenderer(_art);
        _atmosphere = new Atmosphere(options.StartHour, options.DayLengthSeconds, options.WeatherRainOverride);
        _qualityOverride = options.GraphicsQualityOverride;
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
    public float TimeOfDayHour => _atmosphere.Hour;

    /// <summary>Gets the current night darkness factor <c>[0..1]</c> from the atmospheric cycle.</summary>
    public float NightFactor => _atmosphere.Night;

    /// <summary>Gets the current rain intensity <c>[0..1]</c> from the atmospheric cycle.</summary>
    public float RainIntensity => _atmosphere.Rain;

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
        _actors = new WorldActorRenderer(_art);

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
    public ImpactFeelOptions Feel { get; set; } = ImpactFeelOptions.Default;

    /// <summary>Sets the audio sink the frame's strike, prop, item-break and VFX events are forwarded to (ADR-057).</summary>
    public IWorldSoundSink? SoundSink
    {
        set
        {
            _feedback.SoundSink = value;
            _impact.SoundSink = value;
            _vfxLayer.SoundSink = value;
        }
    }

    /// <summary>Gets or sets whether the local player is drawn downed for a screenshot preview (<c>CARBON_UI_PREVIEW=death</c>).</summary>
    public bool PreviewDowned { get; set; }

    /// <summary>Ensures deterministic landmark metadata matches the active world seed.</summary>
    public void EnsureWorldBound(IWorldTerrainView world)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (_roofs is null
            || _boundSeed != world.WorldSeed
            || !ReferenceEquals(_boundChunkWorld, world.ChunkWorld)
            || !ReferenceEquals(_landmarks, world.ChunkWorld.Generator.Landmarks))
        {
            _landmarks = world.ChunkWorld.Generator.Landmarks;
            _roofs = new RoofRenderer(world.ChunkWorld.TileSize);
            _boundSeed = world.WorldSeed;
            _boundChunkWorld = world.ChunkWorld;
            _structureEffects.Reset();
            this.InvalidateAll();
        }
    }

    /// <summary>Queries whether the player is currently standing inside a landmark building interior.</summary>
    public bool TryGetBuildingAt(Vector2 playerWorld, out RectangleF room)
    {
        // Rooms of the building grid (village buildings, shrines, player builds) from the roof renderer's last refresh.
        if (_roofs is not null)
        {
            if (_boundChunkWorld is not null)
            {
                _roofs.Refresh(_boundChunkWorld.Buildings, playerWorld.X - 320f, playerWorld.Y - 320f, playerWorld.X + 320f, playerWorld.Y + 320f);
            }

            if (_roofs.TryGetRoomAt(_boundChunkWorld?.Buildings, playerWorld, out room))
            {
                return true;
            }
        }

        room = default;
        return false;
    }

    /// <summary>Invalidates cached GPU terrain meshes around a modified chunk (nothing is cached before the first draw).</summary>
    public void InvalidateChunk(int chunkX, int chunkY)
    {
        if (_gpuReady)
        {
            _terrainRenderer.InvalidateChunk(chunkX, chunkY);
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
        _atmosphere.SetWorldKind(world.WorldKind);
        _atmosphere.SetNightVision(playerLightProfile.HasNightVision);
        AdvanceAtmosphere(
            _atmosphere,
            world.AuthoritativeTimeHour,
            world.AuthoritativeWeather,
            world.AuthoritativeRainIntensity,
            world.AuthoritativeMoonPhase,
            world.AuthoritativeNightEvent,
            world.AuthoritativeNightEventPhase,
            frameDt,
            timeScale);
        _lights.Clear();

        _feedback.Update(world, world, frameDt, _animTime, aimedWorldPosition);
        _impact.Update(world, frameDt, this.Feel, _feedback);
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
        WorldPostPipeline? post = _plan.UsesOffscreenScene ? this.EnsurePostPipeline() : null;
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

        this.DrawTerrainPass(chunkWorld, in viewProj, tileSize, minX, maxX, minY, maxY);

        // Pass 2..4: Ambient ripples, ground remnants, Y-sorted props & vector-rig entities, canopies & VFX
        _geometryBatch.Begin(viewProj);
        if (world.WorldKind == Contracts.Common.WorldKind.TownHub)
        {
            SkyCloudRenderer.DrawSkyAtmosphere(
                _geometryBatch,
                chunkWorld,
                tileSize,
                minX,
                maxX,
                minY,
                maxY,
                cameraPos,
                _animTime,
                _atmosphere.Hour,
                _atmosphere.Night,
                _atmosphere.Rain);
        }

        ColorRgba sky = AmbientAnimator.SkyTint(_atmosphere.Hour, _atmosphere.BloodMoonStrength);
        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out float cMaxX, out float cMaxY);
            if (cMaxX < minX || cMinX > maxX || cMaxY < minY || cMinY > maxY)
            {
                continue;
            }

            AmbientAnimator.DrawRipples(_geometryBatch, _terrainRenderer.GetRipples(chunk.Key), _animTime, tileSize, sky, minX, maxX, minY, maxY);
            AmbientAnimator.DrawWaterfalls(_geometryBatch, _terrainRenderer.GetWaterfalls(chunk.Key), _animTime, minX, maxX, minY, maxY);
        }

        bool isDungeon = world.WorldKind == Contracts.Common.WorldKind.Dungeon;
        if (!isDungeon)
        {
            _atmosphere.DrawCloudShadows(_geometryBatch, minX, minY, maxX, maxY);
        }

        FarmPlotRenderer.Draw(_geometryBatch, world, chunkWorld, minX, minY, maxX, maxY, _animTime);

        if (this.ShowDebugOverlay)
        {
            DrawDebugSolids(_geometryBatch, chunkWorld, tileSize, minX, minY, maxX, maxY);
        }

        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        PlacementPreview aim = PlacementPreview.Resolve(world, aimedWorldPosition, buildPalette, playerPos, tileSize);

        this.CollectVisibleObjects(chunkWorld, tileSize, minX, maxX, minY, maxY, playerPos, aim.HasTile, aim.TileX, aim.TileY);
        _construction.BeginFrame(world);

        // Sun shadows of the trees, on the ground under everything that stands (docs/art/graphics-quality.md).
        _sun = isDungeon
            ? default
            : SunShadow.At(_atmosphere.Hour, _atmosphere.Rain, _atmosphere.EffectiveMoonIllumination);
        _frameWindStrength = WindField.Strength(_animTime, _atmosphere.Rain);
        Span<CanopyRenderPayload> shadowTrees = CollectionsMarshal.AsSpan(_canopyPayloads);
        for (int i = 0; i < shadowTrees.Length; i++)
        {
            ref readonly MapProp tree = ref shadowTrees[i].Prop;
            SunShadow.Draw(_geometryBatch, in _sun, new Vector2(tree.WorldPositionX, tree.WorldPositionY + (10f * tree.Scale)), tree.CanopyRadius * 0.75f, -2f * tree.CanopyOffsetY, 62f);
        }

        Span<DestroyedPropRenderItem> remnantSpan = CollectionsMarshal.AsSpan(_remnantList);
        for (int i = 0; i < remnantSpan.Length; i++)
        {
            MapProp remnant = remnantSpan[i].Prop;
            VectorPropRenderer.DrawDestroyedRemnant(_geometryBatch, in remnant, _art);
        }

        if (aim.HasTile && !_construction.TryDrawPlacementGhost(_geometryBatch, world, _art, tileSize, aim.TileX, aim.TileY, buildPalette))
        {
            DrawTargetTileHighlight(_geometryBatch, world, chunkWorld, tileSize, aim.TileX, aim.TileY);
        }

        this.DrawDuelRing(); // on the ground, under everything that stands
        this.DrawWarFlags(tileSize);
        RiftView rift = world.Rift;
        RiftPoolRenderer.Draw(_geometryBatch, in rift, playerPos, tileSize, _animTime);
        this.CollectActors(world, minX, maxX, minY, maxY, playerPos);

        _actors.DrawJumpDust(_geometryBatch);

        // Trampled low vegetation bends only on Medium and up; the wind lean still applies everywhere.
        bool trample = this.Quality != GraphicsQuality.Low;
        _trample.BeginFrame(_animTime);

        this.DrawFestivalDecorations(world, tileSize);
        this.DrawYSortedPass(world, tileSize, trample);

        _actors.DrawDyingMonsters(_geometryBatch, world, _animTime);

        _construction.DrawMarkers(_geometryBatch, _art, tileSize, minX, minY, maxX, maxY, _animTime);

        this.DrawRoofs(chunkWorld, playerPos, minX, minY, maxX, maxY);

        // Pass 4: Overhead swaying canopies, particles & action swing ribbons
        this.DrawCanopies(playerPos);

        _structureEffects.Refresh(chunkWorld);
        bool collectLights = _atmosphere.Night > 0.02f;

        if (world.WorldKind == Contracts.Common.WorldKind.TownHub)
        {
            SkyCloudRenderer.DrawSkyForegroundAtmosphere(
                _geometryBatch,
                chunkWorld,
                _lights,
                tileSize,
                minX,
                maxX,
                minY,
                maxY,
                _animTime,
                _atmosphere.Night,
                _atmosphere.Rain,
                _structureEffects.GetSpan(StructureKind.RoofPillar));
        }

        // Ambient particles of the biome under the camera (BiomeParticles): none in town hubs or while submerged.
        this.DrawBiomeParticles(world, chunkWorld, cameraRig, frameDt, minX, minY, maxX, maxY, tileSize);

        _feedback.DrawDebrisParticles(_geometryBatch);
        WorldActorRenderer.DrawActionTrails(_geometryBatch, world, world, playerPos);
        CampfireRenderer.DrawVisibleCampfires(_geometryBatch, _structureEffects.GetSpan(StructureKind.Campfire), _lights, tileSize, minX, maxX, minY, maxY, _animTime, collectLights);
        FurnaceGlowRenderer.DrawVisibleFurnaces(_geometryBatch, _structureEffects.GetSpan(StructureKind.Furnace), _lights, tileSize, minX, maxX, minY, maxY, _animTime, collectLights);
        TorchFlameRenderer.DrawVisibleTorches(_geometryBatch, _structureEffects.GetSpan(StructureKind.StandingTorch), _structureEffects.GetSpan(StructureKind.WallTorch), _lights, tileSize, minX, maxX, minY, maxY, _animTime, collectLights);
        RiftTorchRenderer.Draw(_geometryBatch, in rift, playerPos, _lights, tileSize, minX, maxX, minY, maxY, _animTime, collectLights);
        CookingPotEffectRenderer.DrawVisibleCookingPots(_geometryBatch, _structureEffects.GetSpan(StructureKind.CookingPot), _lights, tileSize, minX, maxX, minY, maxY, _animTime, collectLights);
        WaystoneEffectRenderer.DrawVisibleWaystones(_geometryBatch, _structureEffects.GetSpan(StructureKind.Waystone), _lights, tileSize, minX, maxX, minY, maxY, _animTime, collectLights);
        this.CollectCavePortalLights(_structureEffects.GetSpan(StructureKind.CaveEntrance), _structureEffects.GetSpan(StructureKind.CaveExit), tileSize, minX, maxX, minY, maxY, collectLights);
        AirshipBalloonRenderer.DrawVisibleBalloons(
            _geometryBatch,
            _structureEffects.GetSpan(StructureKind.AirshipBalloon),
            _lights,
            tileSize,
            minX,
            maxX,
            minY,
            maxY,
            _animTime,
            _atmosphere.Night,
            _atmosphere.Rain);
        FishingLineRenderer.Draw(_geometryBatch, world.LocalFishing, playerPos, tileSize, _animTime);

        // The weather joins the scene batch, before the lighting: it is lit like the rest of the world, and it needs no
        // overlay batch (one draw call) of its own.
        this.DrawWeatherOverlay(cameraRig, minX, minY, maxX, maxY, playerPos, isDungeon);

        _geometryBatch.End();

        if (spriteBatch is not null && _vfxLibrary is not null)
        {
            _vfxLayer.Draw(spriteBatch, _vfxLibrary, in viewProj, additivePass: false);
            _vfxLayer.AppendLights(_lights, _vfxLibrary);
        }

        this.DrawLightingPass(post, spriteBatch, in viewProj, playerPos, in playerLightProfile, minX, minY, maxX, maxY, viewportWidth, viewportHeight, pixelScale);

        if (spriteBatch is not null && _vfxLibrary is not null)
        {
            _vfxLayer.Draw(spriteBatch, _vfxLibrary, in viewProj, additivePass: true);
        }

        if (cameraRig.InteriorBlend > 0.005f && _roofs is not null)
        {
            _geometryBatch.MinLineThickness = 0f;
            _geometryBatch.Begin(viewProj);
            _roofs.DrawExteriorMask(_geometryBatch, chunkWorld.Buildings, playerPos, cameraRig.InteriorBlend, minX, minY, maxX, maxY);
            _geometryBatch.End();
        }

        this.DrawLightning(world, in viewProj, tileSize);
        this.DrawFireworks(world, in viewProj);

        this.DrawScreenOverlays(world, chunkWorld, cameraRig, viewportWidth, viewportHeight, spriteBatch, font, fontSet, showCombatNumbers, showRealmTitles, playerPos, tileSize);
    }

    private void DrawLightning(IWorldReadModel world, in Matrix4x4 viewProj, float tileSize)
    {
        Span<LightningView> strikes = stackalloc LightningView[16];
        int count = world.CopyLightning(strikes);
        if (count == 0)
        {
            return;
        }

        _geometryBatch.Begin(viewProj);
        for (int i = 0; i < count; i++)
        {
            LightningRenderer.Draw(_geometryBatch, in strikes[i], tileSize);
        }

        _geometryBatch.End();
    }

    private void DrawTerrainPass(ChunkWorld2D chunkWorld, in Matrix4x4 viewProj, float tileSize, float minX, float maxX, float minY, float maxY)
    {
        // Pass 1: Static cached terrain VBO chunks
        _terrainRenderer.Begin(in viewProj);
        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out float cMaxX, out float cMaxY);
            if (cMaxX < minX || cMinX > maxX || cMaxY < minY || cMinY > maxY)
            {
                continue;
            }

            _terrainRenderer.RenderChunk(chunk, chunkWorld);
        }

        _terrainRenderer.End();
    }

    private void DrawYSortedPass(IWorldReadModel world, float tileSize, bool trample)
    {
        // Pass 3: Strict North-to-South Y-sorted drawing
        _groundKeys.Sort();
        Span<GroundSortKey> groundKeys = CollectionsMarshal.AsSpan(_groundKeys);
        Span<PropRenderPayload> props = CollectionsMarshal.AsSpan(_groundProps);
        Span<Entity> entities = CollectionsMarshal.AsSpan(_groundEntities);
        Span<RemoteEntityView> remotes = CollectionsMarshal.AsSpan(_groundRemotes);
        bool isNight = world.AuthoritativeIsNight ?? (_atmosphere.Night > 0.4f);
        for (int i = 0; i < groundKeys.Length; i++)
        {
            ref readonly GroundSortKey key = ref groundKeys[i];
            switch (key.Kind)
            {
                case GroundItemKind.Prop:
                    ref readonly PropRenderPayload propPayload = ref props[key.Index];
                    float swayX = this.GroundPropSwayX(in propPayload.Prop, tileSize, trample);
                    VectorPropRenderer.DrawGround(_geometryBatch, in propPayload.Prop, _art, propPayload.ShakeOffset, propPayload.HitFlash, swayX);
                    break;
                case GroundItemKind.LocalEntity:
                    _actors.DrawLocalEntity(_geometryBatch, world, entities[key.Index], in _sun, _impact, this.Feel, this.PreviewDowned, _animTime);
                    break;
                case GroundItemKind.RemoteEntity:
                    _actors.DrawRemoteEntity(_geometryBatch, world, in remotes[key.Index], in _sun, _impact, this.Feel, _lights, _animTime, isNight);
                    this.DrawFestivalCostume(world, in remotes[key.Index]);
                    break;
                default:
                    break;
            }
        }
    }

    private void DrawRoofs(ChunkWorld2D chunkWorld, Vector2 playerPos, float minX, float minY, float maxX, float maxY)
    {
        // Roofs over enclosed rooms (ADR-025), above everything walking inside them; the player's own room stays open.
        _roofs?.Refresh(chunkWorld.Buildings, minX, minY, maxX, maxY);
        _roofs?.Draw(_geometryBatch, chunkWorld.Buildings, playerPos, minX, minY, maxX, maxY, _animTime);
        _roofs?.CollectLights(_lights, minX, minY, maxX, maxY, _animTime);
    }

    private void DrawCanopies(Vector2 playerPos)
    {
        _canopyKeys.Sort();
        Span<CanopySortKey> canopyKeys = CollectionsMarshal.AsSpan(_canopyKeys);
        Span<CanopyRenderPayload> payloads = CollectionsMarshal.AsSpan(_canopyPayloads);
        for (int i = 0; i < canopyKeys.Length; i++)
        {
            ref readonly CanopyRenderPayload canopyItem = ref payloads[canopyKeys[i].Index];
            MapProp tree = canopyItem.Prop;
            float sway = WindField.SwayWithStrength(_animTime, tree.WorldPosition, _frameWindStrength, tree.Scale);
            byte alpha = tree.IsUnderCanopy(playerPos) ? (byte)90 : (byte)255;
            VectorPropRenderer.DrawCanopy(_geometryBatch, in tree, _art, alpha, sway + canopyItem.ShakeX, canopyItem.DamageTilt);
            if (alpha == 255)
            {
                // Leaves leave the canopy centre and land on the ground about 12 units below the prop origin.
                Vector2 canopy = tree.WorldPosition + new Vector2(sway, tree.CanopyOffsetY);
                uint seed = ((uint)(int)tree.WorldPositionX * 73856093u) ^ ((uint)(int)tree.WorldPositionY * 19349663u);
                FallingLeaves.Draw(_geometryBatch, in tree, seed, canopy, (12f * tree.Scale) - tree.CanopyOffsetY, _animTime, _atmosphere.Rain, _frameWindStrength);
            }
        }
    }

    private void DrawLightingPass(WorldPostPipeline? post, SpriteBatch? spriteBatch, in Matrix4x4 viewProj, Vector2 playerPos, in PlayerLightProfile playerLightProfile, float minX, float minY, float maxX, float maxY, int viewportWidth, int viewportHeight, int pixelScale)
    {
        // Pass 5: Day/night lighting, weather overlay & interior dimming.
        _atmosphere.CollectPlayerLantern(_lights, playerPos, in playerLightProfile);
        if (post is not null)
        {
            // ADR-041: lights into the half-res light map (cleared to the ambient), then one composite to the back buffer.
            _atmosphere.CollectFireflyLights(_lights, playerPos);
            bool hasLights = _atmosphere.HasLightMapLights(_lights);
            if (hasLights)
            {
                post.BeginLightMap(_atmosphere.Ambient);
                if (spriteBatch is not null && _radialGlowTexture is not null)
                {
                    spriteBatch.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: viewProj);
                    _atmosphere.DrawLightMapLights(spriteBatch, _radialGlowTexture, _lights);
                    spriteBatch.End();
                }
                else
                {
                    _geometryBatch.Begin(viewProj, BlendState.Additive);
                    _atmosphere.DrawLightMapLights(_geometryBatch, _lights);
                    _geometryBatch.End();
                }
            }

            post.Composite(
                in _plan,
                TimeOfDayGrading.Sample(
                    _atmosphere.Hour,
                    _atmosphere.Rain,
                    _atmosphere.EffectiveMoonIllumination,
                    _atmosphere.BloodMoonStrength,
                    _atmosphere.BloodWarningStrength),
                _atmosphere.Ambient,
                viewportWidth,
                viewportHeight,
                pixelScale,
                hasLights);
        }
        else
        {
            _geometryBatch.Begin(viewProj, Atmosphere.Multiply);
            _atmosphere.DrawAmbient(_geometryBatch, minX, minY, maxX, maxY);
            _geometryBatch.End();

            if (spriteBatch is not null && _radialGlowTexture is not null)
            {
                spriteBatch.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: viewProj);
                _atmosphere.DrawLights(spriteBatch, _radialGlowTexture, _lights);
                spriteBatch.End();
            }
            else
            {
                _geometryBatch.Begin(viewProj, BlendState.Additive);
                _atmosphere.DrawLights(_geometryBatch, _lights);
                _geometryBatch.End();
            }
        }
    }

    private void DrawScreenOverlays(
        IWorldReadModel world,
        ChunkWorld2D chunkWorld,
        CameraRig2D cameraRig,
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
            RoofRenderer? maskRoofs = cameraRig.InteriorBlend > 0.5f ? _roofs : null;
            int activeBuilding = maskRoofs is not null
                ? maskRoofs.ActiveOrFadingBuilding(chunkWorld.Buildings, playerPos, cameraRig.InteriorBlend)
                : -1;
            Matrix4x4 screenProj = ScreenProjection.TopLeft(viewportWidth, viewportHeight);
            // Screen-space overlays are not world geometry: the pixel-art stroke minimum (world units) does not apply.
            _geometryBatch.MinLineThickness = 0f;
            _geometryBatch.Begin(screenProj);
            ReadOnlySpan<PointLight> lightSpan = CollectionsMarshal.AsSpan(_lights);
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
                _atmosphere.DarknessFactor,
                lightSpan,
                showRealmTitles,
                chunkWorld.Buildings,
                maskRoofs,
                activeBuilding);
            _geometryBatch.End();

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            _overlays.DrawText(
                spriteBatch,
                overlayFont,
                world,
                _art,
                _feedback,
                cameraRig,
                viewportWidth,
                viewportHeight,
                showCombatNumbers,
                fontSet,
                _atmosphere.DarknessFactor,
                lightSpan,
                showRealmTitles,
                chunkWorld.Buildings,
                maskRoofs,
                activeBuilding);
            _construction.DrawText(spriteBatch, overlayFont, cameraRig, playerPos, tileSize);
            spriteBatch.End();
        }
    }

    /// <summary>
    /// One frame of the atmosphere clocks. Offline the local day cycle runs at <paramref name="timeScale"/>. Online the
    /// server owns the hour (and the weather clock stays put, as before), but the animation clock still advances by
    /// real frame time, so rain falls, clouds drift and fireflies move.
    /// </summary>
    internal static void AdvanceAtmosphere(Atmosphere atmosphere, float? authoritativeHour, float frameDt, float timeScale) =>
        AdvanceAtmosphere(atmosphere, authoritativeHour, null, null, frameDt, timeScale);

    internal static void AdvanceAtmosphere(
        Atmosphere atmosphere,
        float? authoritativeHour,
        WeatherKind? authoritativeWeather,
        float? authoritativeRainIntensity,
        float frameDt,
        float timeScale) =>
        AdvanceAtmosphere(atmosphere, authoritativeHour, authoritativeWeather, authoritativeRainIntensity, null, NightEventKind.None, NightEventPhase.None, frameDt, timeScale);

    internal static void AdvanceAtmosphere(
        Atmosphere atmosphere,
        float? authoritativeHour,
        WeatherKind? authoritativeWeather,
        float? authoritativeRainIntensity,
        MoonPhase? authoritativeMoonPhase,
        NightEventKind authoritativeNightEvent,
        NightEventPhase authoritativeNightEventPhase,
        float frameDt,
        float timeScale)
    {
        atmosphere.SyncWeather(authoritativeWeather, authoritativeRainIntensity);
        atmosphere.SyncLunarAndEvent(authoritativeMoonPhase, authoritativeNightEvent, authoritativeNightEventPhase);
        if (authoritativeHour is float hour)
        {
            atmosphere.SyncToHour(hour);
            atmosphere.Update(0f);
            atmosphere.Animate(frameDt);
        }
        else
        {
            atmosphere.Update(frameDt * timeScale);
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
                _post?.Dispose();
                _vfxLibrary?.Dispose();
                _radialGlowTexture?.Dispose();
                _terrainRenderer.Dispose();
                _geometryBatch.Dispose();
            }

            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }

    private void DrawBiomeParticles(
        IWorldReadModel world,
        ChunkWorld2D chunkWorld,
        CameraRig2D cameraRig,
        float frameDt,
        float minX,
        float minY,
        float maxX,
        float maxY,
        float tileSize)
    {
        WaterView water = world.LocalWater;
        float outdoorOpacity = 1f - Math.Clamp(cameraRig.InteriorBlend, 0f, 1f);
        bool suppressed = world.WorldKind is Contracts.Common.WorldKind.TownHub or Contracts.Common.WorldKind.Dungeon ||
            UnderwaterLook.For(in water).IsSubmerged ||
            outdoorOpacity < 0.02f;
        bool sampleDue = _biomeParticles.Advance(frameDt, WindField.Strength(_animTime, _atmosphere.Rain));
        if (suppressed)
        {
            return;
        }

        if (sampleDue)
        {
            Vector2 centre = cameraRig.Camera.Position;
            int tx = (int)MathF.Floor(centre.X / tileSize);
            int ty = (int)MathF.Floor(centre.Y / tileSize);
            _biomeParticles.Observe(chunkWorld.Generator.SampleTile(tx, ty).Biome);
        }

        _biomeParticles.Draw(
            _geometryBatch,
            _animTime,
            new Vector2(minX, minY),
            new Vector2(maxX, maxY),
            this.Quality,
            _atmosphere.Night,
            _lights,
            outdoorOpacity,
            chunkWorld.Buildings,
            tileSize,
            _roofs);
    }

    private void CollectCavePortalLights(
        ReadOnlySpan<(int Tx, int Ty)> entrances,
        ReadOnlySpan<(int Tx, int Ty)> exits,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        bool collectLights)
    {
        if (!collectLights)
        {
            return;
        }

        float pad = 192f;
        for (int i = 0; i < entrances.Length; i++)
        {
            (int tx, int ty) = entrances[i];
            float wx = (tx + 0.5f) * tileSize;
            float wy = (ty + 0.5f) * tileSize;
            if (wx >= minX - pad && wx <= maxX + pad && wy >= minY - pad && wy <= maxY + pad)
            {
                _lights.Add(new Atmospherics.PointLight(new Vector2(wx + 8f, wy), 92f, new ColorRgba(255, 180, 100), 0.72f));
            }
        }

        for (int i = 0; i < exits.Length; i++)
        {
            (int tx, int ty) = exits[i];
            float wx = (tx + 0.5f) * tileSize;
            float wy = (ty + 0.5f) * tileSize;
            if (wx >= minX - pad && wx <= maxX + pad && wy >= minY - pad && wy <= maxY + pad)
            {
                _lights.Add(new Atmospherics.PointLight(new Vector2(wx, wy + 6f), 135f, new ColorRgba(184, 216, 255), 0.85f));
            }
        }
    }

    // Clouds, rain, splashes and fireflies, and the interior dimming around the room the player stands in.
    private void DrawWeatherOverlay(CameraRig2D cameraRig, float minX, float minY, float maxX, float maxY, Vector2 playerPos, bool isDungeon)
    {
        if (!isDungeon && cameraRig.InteriorBlend < 0.5f)
        {
            _atmosphere.DrawOverlay(_geometryBatch, minX, minY, maxX, maxY, playerPos);
        }

        if (cameraRig.InteriorBlend > 0.01f)
        {
            DrawInteriorRoomMask(_geometryBatch, cameraRig.InteriorRoom, cameraRig.InteriorBlend, minX, minY, maxX, maxY);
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
        if (_device.Gl is not null)
        {
            _radialGlowTexture = CreateRadialGlowTexture(_device);
        }

        _gpuRenderer = _device.Capabilities?.Renderer;
        _gpuReady = true;
        this.RefreshQuality();
    }

    private static Texture2D CreateRadialGlowTexture(IGraphicsDevice device)
    {
        const int size = 64;
        const float half = size * 0.5f;
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            float v = ((y + 0.5f) / half) - 1f;
            for (int x = 0; x < size; x++)
            {
                float u = ((x + 0.5f) / half) - 1f;
                float dist = MathF.Sqrt((u * u) + (v * v));
                byte alpha = (byte)MathF.Round(Math.Clamp(1f - dist, 0f, 1f) * 255f);
                int idx = ((y * size) + x) * 4;
                rgba[idx] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = alpha;
            }
        }

        Texture2D? tex = null;
        try
        {
            tex = new Texture2D(
                device.Gl,
                device.StateCache,
                size,
                size,
                TextureFormat.Rgba8,
                TextureFilter.Linear,
                TextureWrap.ClampToEdge);
            tex.SetData(rgba);
            Texture2D owned = tex;
            tex = null;
            return owned;
        }
        finally
        {
            tex?.Dispose();
        }
    }

    // Resolves the preset (override, saved choice, GPU default) and its pass plan; runs only when an input changes.
    private void RefreshQuality()
    {
        this.Quality = GraphicsQualityPolicy.Resolve(_qualityOverride, _qualityChoice, _gpuRenderer);
        _plan = PostPassPlan.For(this.Quality);
    }

    // Created lazily when the device provides an active GL context so headless mocks can skip post passes.
    private WorldPostPipeline? EnsurePostPipeline()
    {
        if (_post is null && _device.Gl is not null)
        {
            _post = new WorldPostPipeline(_device);
        }

        return _post;
    }
}
