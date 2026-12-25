// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Carbon.Desktop.Ui.Menu;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Dedicated singleplayer world startup screen (ADR-064) displaying a Minecraft-inspired Chunk Colormap
/// progression grid while the integrated <c>Carbon.Host</c> process starts and authenticates the session.
/// </summary>
internal sealed class WorldLoadingScene : MenuScene
{
    private const int GridDimension = 21;
    private const float CellSize = 10f;
    private const float GridPixels = GridDimension * CellSize;
    internal const float MessageWidth = 620f;
    internal const float MessageLineHeight = 22f;

    private static readonly ColorRgba s_backdropScrim = new(8, 12, 20, 168);
    private static readonly ColorRgba s_stageEmpty = new(0, 0, 0, 255);
    private static readonly ColorRgba s_stageSeed = new(44, 48, 58, 255);
    private static readonly ColorRgba s_stageStructure = new(96, 102, 116, 255);
    private static readonly ColorRgba s_stageBiome = new(58, 118, 158, 255);
    private static readonly ColorRgba s_stageSurfaceA = new(98, 166, 84, 255);
    private static readonly ColorRgba s_stageSurfaceB = new(182, 154, 80, 255);
    private static readonly ColorRgba s_stageLightA = new(126, 212, 206, 255);
    private static readonly ColorRgba s_stageLightB = new(236, 198, 98, 255);
    private static readonly ColorRgba s_stageFull = new(244, 246, 250, 255);

    private enum LoadingPhase
    {
        StartingHost = 0,
        Authenticating = 1,
        EnteringWorld = 2,
        Finalizing = 3,
        Failed = 4,
    }

    private readonly LocalWorldEntry _world;
    private readonly float[] _cellThresholds = new float[GridDimension * GridDimension];
    private readonly byte[] _cellVariants = new byte[GridDimension * GridDimension];
    private readonly CachedText _percentText = new();
    private readonly HudTwoLineText _errorLines = new();
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);
    private readonly CancellationTokenSource _cts = new();

    private Task<LaunchOutcome>? _launchTask;
    private volatile int _phaseCode;
    private string _errorMessage = string.Empty;
    private float _displayProgress;
    private float _completeHold;
    private bool _transitioned;
    private bool _outcomeApplied;
    private bool _disposed;
    private RectangleF _titleRect;
    private RectangleF _percentRect;
    private RectangleF _gridRect;
    private RectangleF _phaseRect;

    /// <summary>Initializes a new instance of the <see cref="WorldLoadingScene"/> class.</summary>
    /// <param name="flow">Shared menu coordinator and persistent stores.</param>
    /// <param name="world">Selected or newly created local world to boot.</param>
    public WorldLoadingScene(MenuFlow flow, LocalWorldEntry world)
        : base(nameof(WorldLoadingScene), flow, "loading")
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        this.InitializeChunkThresholds(world.Seed);
    }

    /// <summary>Gets visual colormap completion from 0 to 1 (tests).</summary>
    internal float Progress => _displayProgress;

    /// <summary>Gets whether local server boot or login failed (tests).</summary>
    internal bool HasFailed => (LoadingPhase)_phaseCode == LoadingPhase.Failed;

    /// <summary>Gets the failure detail shown below the colormap square (tests).</summary>
    internal string ErrorMessage => _errorMessage;

    /// <summary>Gets the back button rectangle shown on failure (tests).</summary>
    internal RectangleF BackButtonBounds => _backButton.Bounds;

    /// <summary>Gets the centered chunk colormap square rectangle (tests).</summary>
    internal RectangleF ChunkGridBounds => _gridRect;

    /// <summary>Gets the active world-launch task so tests can synchronize deterministically.</summary>
    internal Task LaunchTask => _launchTask ?? Task.CompletedTask;

    /// <inheritdoc/>
    protected override bool ShowCardWindow => false;

    /// <inheritdoc/>
    protected override bool ShowGlobalTitle => false;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => false;

    /// <inheritdoc/>
    protected override ColorRgba BackdropScrim => s_backdropScrim;

    /// <inheritdoc/>
    protected override string? Header => null;

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        this.AttachSounds(_backButton);
        _launchTask ??= this.LaunchWorldAsync(_cts.Token);
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        if (!_disposed)
        {
            _cts.Cancel();
        }

        base.Leave(context);
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float gridX = MathF.Floor((width - GridPixels) * 0.5f);
        float gridY = MathF.Floor((height - GridPixels) * 0.5f) + 18f;
        _gridRect = new RectangleF(gridX, gridY, GridPixels, GridPixels);
        _titleRect = new RectangleF(0f, gridY - 62f, width, 28f);
        _percentRect = new RectangleF(0f, gridY - 32f, width, 22f);
        _phaseRect = new RectangleF(MathF.Floor((width - MessageWidth) * 0.5f), _gridRect.Bottom + 14f, MessageWidth, MessageLineHeight * 2f);
        _backButton.Bounds = new RectangleF(MathF.Floor((width - 220f) * 0.5f), _phaseRect.Bottom + 8f, 220f, 38f);
        return new RectangleF(MathF.Floor((width - 420f) * 0.5f), _titleRect.Y, 420f, _backButton.Bounds.Bottom - _titleRect.Y);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        this.ApplyLaunchOutcomeIfCompleted();

        LoadingPhase phase = (LoadingPhase)_phaseCode;

        if (phase == LoadingPhase.Failed)
        {
            _backButton.IsEnabled = true;
            bool leftDown = mouse.IsButtonDown(MouseButton.Left);
            bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
            Vector2 mousePos = this.PointerPosition(in mouse);
            if (kb.IsKeyPressed(Key.Escape) || _backButton.Update(mousePos, leftDown, leftPressed, dt))
            {
                ChangeTo(context, () => new SingleplayerWorldScene(this.Flow));
            }

            return;
        }

        if (phase == LoadingPhase.StartingHost)
        {
            _displayProgress = MathF.Min(0.45f, _displayProgress + ((0.45f - _displayProgress) * MathF.Min(1f, dt * 1.45f)) + (dt * 0.04f));
            return;
        }

        if (phase == LoadingPhase.Authenticating)
        {
            _displayProgress = MathF.Min(0.72f, _displayProgress + ((0.72f - _displayProgress) * MathF.Min(1f, dt * 3.2f)) + (dt * 0.08f));
            return;
        }

        if (phase == LoadingPhase.EnteringWorld)
        {
            _displayProgress = MathF.Min(0.92f, _displayProgress + ((0.92f - _displayProgress) * MathF.Min(1f, dt * 3.6f)) + (dt * 0.08f));
            return;
        }

        _displayProgress = MathF.Min(1f, _displayProgress + (dt * 2.6f));
        if (_displayProgress >= 1f && !_transitioned)
        {
            _completeHold += dt;
            float holdTarget = this.Flow.Options.MenuMotion ? 0.16f : 0f;
            if (_completeHold >= holdTarget)
            {
                _transitioned = true;
                this.EnteringWorld = true;
                ChangeTo(context, () => new WorldGameplayScene(this.Flow));
            }
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (this.HasFailed)
        {
            _backButton.DrawSkin(spriteBatch, skin);
        }
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        ColorRgba frameColor = this.HasFailed ? UiPalette.DangerBorder : UiPalette.BorderOuter;
        geometry.FillRectangle(new RectangleF(_gridRect.X - 2f, _gridRect.Y - 2f, _gridRect.Width + 4f, _gridRect.Height + 4f), frameColor);
        geometry.FillRectangle(in _gridRect, s_stageEmpty);

        float progress = _displayProgress;
        _ = EmitMergedChunkQuads(_cellThresholds, _cellVariants, in _gridRect, progress, geometry);

        if (this.HasFailed)
        {
            _backButton.DrawOverlay(geometry);
        }
    }

    internal int CountMergedQuads(float progress) =>
        EmitMergedChunkQuads(_cellThresholds, _cellVariants, in _gridRect, progress, geometry: null);

    private static int EmitMergedChunkQuads(
        ReadOnlySpan<float> thresholds,
        ReadOnlySpan<byte> variants,
        in RectangleF gridRect,
        float progress,
        GeometryBatch? geometry)
    {
        int quads = 0;
        for (int cy = 0; cy < GridDimension; cy++)
        {
            float cellY = gridRect.Y + (cy * CellSize);
            int rowOffset = cy * GridDimension;
            int runStart = -1;
            ColorRgba runColor = default;

            for (int cx = 0; cx < GridDimension; cx++)
            {
                int idx = rowOffset + cx;
                float delta = progress - thresholds[idx];
                if (delta < 0f)
                {
                    if (runStart >= 0)
                    {
                        geometry?.FillRectangle(new RectangleF(gridRect.X + (runStart * CellSize), cellY, (cx - runStart) * CellSize, CellSize), runColor);
                        quads++;
                        runStart = -1;
                    }

                    continue;
                }

                ColorRgba cellColor = ResolveStageColor(delta, variants[idx]);
                if (runStart < 0)
                {
                    runStart = cx;
                    runColor = cellColor;
                }
                else if (cellColor != runColor)
                {
                    geometry?.FillRectangle(new RectangleF(gridRect.X + (runStart * CellSize), cellY, (cx - runStart) * CellSize, CellSize), runColor);
                    quads++;
                    runStart = cx;
                    runColor = cellColor;
                }
            }

            if (runStart >= 0)
            {
                geometry?.FillRectangle(new RectangleF(gridRect.X + (runStart * CellSize), cellY, (GridDimension - runStart) * CellSize, CellSize), runColor);
                quads++;
            }
        }

        return quads;
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        ColorRgba black = UiPalette.TextOutline;
        string heading = GameText.Get("world_loading.loading_terrain");
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, heading, in _titleRect, UiPalette.TextPrimary, black, 1.15f);

        int pct = Math.Clamp((int)MathF.Round(_displayProgress * 100f), 0, 100);
        string pctLabel = _percentText.Format("world_loading.percent", new TextArg("value", pct));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, pctLabel, in _percentRect, UiPalette.TextWarm, black, 1f);

        if (this.HasFailed)
        {
            this.DrawError(spriteBatch, font, black);
            _backButton.DrawText(spriteBatch, font);
            return;
        }

        this.ApplyLaunchOutcomeIfCompleted();

        LoadingPhase phase = (LoadingPhase)_phaseCode;
        string phaseKey = phase == LoadingPhase.StartingHost
            ? "singleplayer.status.starting"
            : phase == LoadingPhase.EnteringWorld
                ? "world_loading.entering"
                : "world_loading.joining";
        RectangleF status = this.MessageLine(0);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(phaseKey), in status, UiPalette.TextMuted, black, 1f);
    }

    /// <summary>Breaks <paramref name="message"/> onto the lines under the square, as a failure shows it.</summary>
    internal static void FitError(HudTwoLineText lines, BitmapFont font, string message) =>
        lines.Fit(font, message, MessageWidth, 1f);

    /// <summary>Gets the line <paramref name="index"/> (0 or 1) of the message under the square.</summary>
    internal RectangleF MessageLine(int index) =>
        new(_phaseRect.X, _phaseRect.Y + (index * MessageLineHeight), _phaseRect.Width, MessageLineHeight);

    private void DrawError(SpriteBatch spriteBatch, BitmapFont font, ColorRgba outline) =>
        DrawMessage(spriteBatch, font, _errorLines, _errorMessage, this.MessageLine(0), outline);

    /// <summary>Draws <paramref name="message"/> centred on <paramref name="line"/> and, when it needs one, on the line under it.</summary>
    internal static void DrawMessage(SpriteBatch spriteBatch, BitmapFont font, HudTwoLineText lines, string message, RectangleF line, ColorRgba outline)
    {
        FitError(lines, font, message);
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, lines.First, in line, line.Width, MenuPalette.ErrorText, outline, 1f);
        if (lines.Second.Length > 0)
        {
            line = line with { Y = line.Y + MessageLineHeight };
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, lines.Second, in line, line.Width, MenuPalette.ErrorText, outline, 1f);
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _cts.Cancel();
            if (_launchTask is null || _launchTask.IsCompleted)
            {
                _cts.Dispose();
            }
            else
            {
                _ = _launchTask.ContinueWith(
                    static (_, state) => ((CancellationTokenSource)state!).Dispose(),
                    _cts,
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }

        base.Dispose(disposing);
    }

    private void ApplyLaunchOutcomeIfCompleted()
    {
        if (_launchTask is not { IsCompleted: true } completed || _outcomeApplied)
        {
            return;
        }

        _outcomeApplied = true;
        if (completed.Exception is { } fault)
        {
            Console.Error.WriteLine($"[Singleplayer] Launch task faulted: {fault.GetBaseException().Message}");
        }

        LaunchOutcome outcome = completed.IsFaulted
            ? new LaunchOutcome(false, null, GameText.Get("singleplayer.error.start_failed"), false)
            : completed.Result;

        if (outcome.Succeeded && outcome.UpdatedWorld is { } updatedWorld)
        {
            this.Flow.IsSingleplayer = true;
            this.Flow.ActiveLocalWorld = updatedWorld;
            _phaseCode = (int)LoadingPhase.Finalizing;
        }
        else if (!outcome.Canceled)
        {
            this.Flow.IsSingleplayer = false;
            this.Flow.ActiveLocalWorld = null;
            _errorMessage = outcome.ErrorMessage;
            _phaseCode = (int)LoadingPhase.Failed;
        }
    }

    private async Task<LaunchOutcome> LaunchWorldAsync(CancellationToken ct)
    {
        try
        {
            LocalWorldEndpoint endpoint = await this.Flow.LocalWorld.StartAsync(_world, ct).ConfigureAwait(false);
            await this.Flow.Leaving.WaitAsync(ct).ConfigureAwait(false);
            LocalWorldEntry updated = this.TouchLastPlayed();
            _phaseCode = (int)LoadingPhase.Authenticating;

            AuthenticationOutcome auth = await this.Flow.Session.LoginAsync(endpoint.Host, endpoint.TcpPort, endpoint.Username, endpoint.Secret, ct).ConfigureAwait(false);
            if (!auth.Succeeded)
            {
                _ = await this.Flow.LocalWorld.StopAsync().ConfigureAwait(false);
                return new LaunchOutcome(false, null, SignInWording.Of(in auth), false);
            }

            _phaseCode = (int)LoadingPhase.EnteringWorld;
            (bool entered, string enterMsg) = await this.Flow.EnterWorldWithProfileAsync(ct).ConfigureAwait(false);
            if (!entered)
            {
                _ = await this.Flow.LocalWorld.StopAsync().ConfigureAwait(false);
                return new LaunchOutcome(false, null, enterMsg, false);
            }

            return new LaunchOutcome(true, updated, string.Empty, false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            _ = await this.Flow.LocalWorld.StopAsync().ConfigureAwait(false);
            return new LaunchOutcome(false, null, string.Empty, true);
        }
        catch (LocalWorldInUseException)
        {
            _ = await this.Flow.LocalWorld.StopAsync().ConfigureAwait(false);
            return new LaunchOutcome(false, null, GameText.Get("singleplayer.error.world_open"), false);
        }
        catch (LocalWorldOutdatedException)
        {
            _ = await this.Flow.LocalWorld.StopAsync().ConfigureAwait(false);
            return new LaunchOutcome(false, null, GameText.Get("singleplayer.error.world_outdated"), false);
        }
        catch (FileNotFoundException)
        {
            _ = await this.Flow.LocalWorld.StopAsync().ConfigureAwait(false);
            return new LaunchOutcome(false, null, GameText.Get("singleplayer.error.host_missing"), false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[Singleplayer] Failed to launch local world: {ex.Message}").ConfigureAwait(false);
            _ = await this.Flow.LocalWorld.StopAsync().ConfigureAwait(false);
            return new LaunchOutcome(false, null, this.DescribeStartFailure(), false);
        }
    }

    // The local server refuses a bad pack and only stops, so the pack is looked for here to name it.
    private string DescribeStartFailure()
    {
        List<ModLeftOut> leftOut = [];
        _ = ModDiscovery.DiscoverAvailable(this.Flow.Options.ResolveEffectiveModsDirectory(), leftOut);
        return leftOut.Count > 0 ? ModsScene.Describe(leftOut) : GameText.Get("singleplayer.error.start_failed");
    }

    // Only the order of the list depends on it: a world that cannot be written still opens.
    private LocalWorldEntry TouchLastPlayed()
    {
        try
        {
            return this.Flow.Worlds.TouchLastPlayed(_world.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Singleplayer] Could not write the world: {ex.Message}");
            this.Flow.Tell(GameText.Get("singleplayer.status.save_failed"));
            return _world;
        }
    }

    private sealed record LaunchOutcome(bool Succeeded, LocalWorldEntry? UpdatedWorld, string ErrorMessage, bool Canceled);

    private void InitializeChunkThresholds(ulong seed)
    {
        int center = GridDimension / 2;
        float maxDist = MathF.Sqrt(2f * center * center);
        for (int cy = 0; cy < GridDimension; cy++)
        {
            int dy = cy - center;
            int rowOffset = cy * GridDimension;
            for (int cx = 0; cx < GridDimension; cx++)
            {
                int dx = cx - center;
                float normDist = MathF.Sqrt((dx * dx) + (dy * dy)) / maxDist;
                ulong hash = HashCell(seed, cx, cy);
                float jitter = (((hash & 0xFFUL) / 255f) - 0.5f) * 0.12f;
                int idx = rowOffset + cx;
                _cellThresholds[idx] = Math.Clamp(0.02f + (normDist * 0.78f) + jitter, 0.01f, 0.82f);
                _cellVariants[idx] = (byte)((hash >> 8) & 3UL);
            }
        }
    }

    private static ulong HashCell(ulong seed, int cx, int cy)
    {
        ulong x = seed ^ ((uint)cx * 0x9E3779B97F4A7C15UL) ^ ((uint)cy * 0xBF58476D1CE4E5B9UL);
        x ^= x >> 30;
        x *= 0xBF58476D1CE4E5B9UL;
        x ^= x >> 27;
        x *= 0x94D049BB133111EBUL;
        x ^= x >> 31;
        return x;
    }

    private static ColorRgba ResolveStageColor(float delta, byte variant)
    {
        if (delta >= 0.160f)
        {
            return s_stageFull;
        }

        if (delta >= 0.125f)
        {
            return (variant & 1) == 0 ? s_stageLightA : s_stageLightB;
        }

        if (delta >= 0.090f)
        {
            return variant < 2 ? s_stageSurfaceA : s_stageSurfaceB;
        }

        if (delta >= 0.055f)
        {
            return s_stageBiome;
        }

        return delta >= 0.025f ? s_stageStructure : s_stageSeed;
    }
}
