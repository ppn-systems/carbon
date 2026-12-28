// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Menu.Launching;
using Carbon.Desktop.Scenes.Heroes;
using Carbon.Desktop.Scenes.Loading;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// The screen over the start of a local world (ADR-064): a Minecraft-inspired chunk colormap with its progress, the
/// phase the start is in, and the reason with a way back when it fails.
/// </summary>
internal sealed class WorldLoadingScene : MenuScene
{
    private static readonly ColorRgba s_backdropScrim = new(8, 12, 20, 168);

    private readonly LocalWorldEntry _world;
    private readonly LocalWorldStart _start;
    private readonly LoadingBar _bar = new();
    private readonly ChunkMapPainter _map;
    private readonly CachedText _percentText = new();
    private readonly HudTwoLineText _errorLines = new();
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);

    private float _completeHold;
    private bool _transitioned;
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
        _map = new ChunkMapPainter(world.Seed);
        _start = new LocalWorldStart(
            flow.LocalWorld,
            new LastPlayedMark(flow.Worlds, flow.Notice),
            flow.Session,
            flow.Hero,
            flow.Files.Heroes,
            () => flow.Leaving,
            flow.Options.Paths.ResolveEffectiveModsDirectory);
    }

    internal LocalWorldStart Start => _start;

    internal LoadingBar Bar => _bar;

    /// <summary>Gets the back button rectangle shown on failure (tests).</summary>
    internal RectangleF BackButtonBounds => _backButton.Bounds;

    /// <summary>Gets the centered chunk colormap square rectangle (tests).</summary>
    internal RectangleF ChunkGridBounds => _gridRect;

    /// <inheritdoc/>
    protected override MenuShape Shape => MenuShape.Free(s_backdropScrim);

    private bool HasFailed => _start.Phase == LocalStartPhase.Failed;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        this.AttachSounds(_backButton);
        _start.Begin(_world);
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _start.Cancel();
        base.Leave(context);
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float gridX = MathF.Floor((width - ChunkMapPainter.Size) * 0.5f);
        float gridY = MathF.Floor((height - ChunkMapPainter.Size) * 0.5f) + 18f;
        _gridRect = new RectangleF(gridX, gridY, ChunkMapPainter.Size, ChunkMapPainter.Size);
        _titleRect = new RectangleF(0f, gridY - 62f, width, 28f);
        _percentRect = new RectangleF(0f, gridY - 32f, width, 22f);
        _phaseRect = new RectangleF(MathF.Floor((width - LoadingMessage.Width) * 0.5f), _gridRect.Bottom + 14f, LoadingMessage.Width, LoadingMessage.LineHeight * 2f);
        _backButton.Bounds = new RectangleF(MathF.Floor((width - 220f) * 0.5f), _phaseRect.Bottom + 8f, 220f, 38f);
        return new RectangleF(MathF.Floor((width - 420f) * 0.5f), _titleRect.Y, 420f, _backButton.Bounds.Bottom - _titleRect.Y);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        this.TakeOutcome();
        if (this.HasFailed)
        {
            this.UpdateBack(context, dt);
            return;
        }

        _bar.Advance(_start.Phase, dt);
        if (_start.Phase == LocalStartPhase.Entered && _bar.IsFull && !_transitioned)
        {
            _completeHold += dt;
            float holdTarget = this.Flow.Options.View.MenuMotion ? 0.16f : 0f;
            if (_completeHold >= holdTarget)
            {
                _transitioned = true;
                if (_start.MustChoose)
                {
                    MenuSwitch.To(context, () => new HeroChoiceScene(this.Flow));
                    return;
                }

                this.EnteringWorld = true;
                MenuSwitch.To(context, () => new WorldGameplayScene(this.Flow));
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
        ColorRgba frame = this.HasFailed ? UiPalette.DangerBorder : UiPalette.BorderOuter;
        geometry.FillRectangle(new RectangleF(_gridRect.X - 2f, _gridRect.Y - 2f, _gridRect.Width + 4f, _gridRect.Height + 4f), frame);
        _map.Paint(geometry, in _gridRect, _bar.Value);
        if (this.HasFailed)
        {
            _backButton.DrawOverlay(geometry);
        }
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        ColorRgba black = UiPalette.TextOutline;
        string heading = GameText.Get("world_loading.loading_terrain");
        UiText.DrawCenteredText(spriteBatch, font, heading, in _titleRect, UiPalette.TextPrimary, black, 1.15f);

        int pct = Math.Clamp((int)MathF.Round(_bar.Value * 100f), 0, 100);
        string pctLabel = _percentText.Format("world_loading.percent", new TextArg("value", pct));
        UiText.DrawCenteredText(spriteBatch, font, pctLabel, in _percentRect, UiPalette.TextWarm, black, 1f);

        RectangleF line = _phaseRect with { Height = LoadingMessage.LineHeight };
        if (this.HasFailed)
        {
            LoadingMessage.Draw(spriteBatch, font, _errorLines, _start.ErrorMessage, line, black);
            _backButton.DrawText(spriteBatch, font);
            return;
        }

        string phaseKey = _start.Phase == LocalStartPhase.StartingHost
            ? "singleplayer.status.starting"
            : _start.Phase == LocalStartPhase.EnteringWorld
                ? "world_loading.entering"
                : "world_loading.joining";
        UiText.DrawCenteredText(spriteBatch, font, GameText.Get(phaseKey), in line, UiPalette.TextMuted, black, 1f);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _start.Dispose();
        }

        base.Dispose(disposing);
    }

    // The target changes here, on the frame's thread, once the start has ended with a world or a reason.
    private void TakeOutcome()
    {
        if (!_start.Take())
        {
            return;
        }

        if (_start.World is { } world)
        {
            this.Flow.Target.PlayLocally(world);
        }
        else
        {
            this.Flow.Target.LeaveLocalWorld();
        }
    }

    private void UpdateBack(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        _backButton.IsEnabled = true;
        Vector2 pointer = this.Screen.PointerPosition(in mouse);
        if (kb.IsKeyPressed(Key.Escape) || _backButton.Update(pointer, mouse.IsButtonDown(MouseButton.Left), mouse.IsButtonPressed(MouseButton.Left), dt))
        {
            MenuSwitch.To(context, () => new SingleplayerWorldScene(this.Flow));
        }
    }
}
