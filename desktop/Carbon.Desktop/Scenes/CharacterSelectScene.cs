// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Progression.Races;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Ui.Menu.Forms.Character;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Two-mode Hero Roster &amp; Character Creator scene framed with standardized 9-slice <see cref="NineSliceUiSkin"/>,
/// featuring 4-direction live hero turntable, a classless fresh-start note (ADR-030),
/// and appearance trait customization.
/// </summary>
public sealed class CharacterSelectScene : GameScene
{
    private readonly MenuFlow _flow;
    private readonly IWorldSession _session;
    private readonly CharacterRoster _roster = new();
    private readonly CharacterAppearance _appearance = new();
    private readonly CharacterRosterRequests _requests;
    private readonly CharacterCreatorPanel _creator;
    private readonly CharacterStagePreview _stage;

    private readonly MenuButton _enterWorldButton = new(GameText.Get("character.enter_world"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _openCreatorButton = new(GameText.Get("character.new_hero"), MenuButtonStyle.PrimaryGold);
    private readonly MenuButton _logoutButton = new(GameText.Get("character.back"), MenuButtonStyle.NeutralSlate);
    private readonly RectangleF[] _slotBounds = new RectangleF[CharacterRoster.MaxCharacters];

    private GeometryBatch? _geometryBatch;
    private NineSliceUiSkin? _uiSkin;
    private IVectorArtLibrary? _vectorArt;
    private IInputState? _boundInput;

    private bool _enteringWorld;
    private float _frameDt;
    private int _hoveredSlot = -1;
    private bool _isCreatorMode;

    private float _elapsed;
    private float _backspaceHoldTime;
    private float _backspaceRepeatTime;
    private readonly IMenuSceneCapture? _capture;
    private readonly bool _startedInSingleplayer;
    private readonly CachedText _headerText = new();
    private readonly CachedText _dossierText = new();
    private readonly CachedText[] _rosterRowText = [new(), new(), new(), new()];
    private int _appliedModAssetsVersion;

    /// <summary>
    /// Initializes a new instance of the <see cref="CharacterSelectScene"/> class.
    /// </summary>
    internal CharacterSelectScene(MenuFlow flow)
        : base("CharacterSelect")
    {
        _flow = flow ?? throw new ArgumentNullException(nameof(flow));
        _session = flow.Session;
        _startedInSingleplayer = flow.IsSingleplayer;
        _requests = new CharacterRosterRequests(_session, flow.ReturnToTitleAsync, _roster);
        DesktopOptions options = flow.Options;
        _capture = flow.Capture?.CreateMenuCapture("characters");
        _stage = new CharacterStagePreview(options.MenuMotion);
        _creator = new CharacterCreatorPanel(_appearance, _roster, _requests, options.CharacterName);
    }

    /// <summary>Gets the status line under the panels (behaviour tests).</summary>
    internal string StatusMessage => _requests.StatusMessage;

    /// <summary>Gets whether the status line is an error (behaviour tests).</summary>
    internal bool StatusIsError => _requests.StatusIsError;

    /// <summary>Gets whether the creator panel is shown instead of the roster (behaviour tests).</summary>
    internal bool IsCreatorMode => _isCreatorMode;

    /// <summary>Gets the heroes last loaded from the server (behaviour tests).</summary>
    internal IReadOnlyList<CharacterRosterEntry> Characters => _roster.Characters;

    /// <summary>Gets the selected roster row (behaviour tests).</summary>
    internal int SelectedIndex => _roster.SelectedIndex;

    /// <summary>Gets the look the creator would send (behaviour tests).</summary>
    internal CharacterLook Look => _appearance.Look;

    /// <summary>Gets how many selector rows the creator panel has room for: race, body type, then option rows.</summary>
    internal static int VisibleOptionRows => CharacterCreatorPanel.VisibleOptionRows;

    /// <summary>Gets how many option rows fit under the race and body rows.</summary>
    internal static int VisibleAppearanceRows => CharacterCreatorPanel.VisibleAppearanceRows;

    /// <summary>Gets the first option shown when the race has more options than fit (the mouse wheel scrolls them).</summary>
    internal int OptionScroll => _creator.OptionScroll;

    /// <summary>Gets the hero name field (behaviour tests read its text and feedback).</summary>
    internal MenuTextField CharacterName => _creator.NameField;

    /// <summary>Gets the screen pixels per layout unit (docs/art/menu-ui.md rule 21).</summary>
    internal float UiScale => _flow.Ui.Scale;

    /// <summary>Gets the main window rectangle from the last layout, in canvas units (tests check it fits).</summary>
    internal RectangleF PanelBounds { get; private set; }

    /// <summary>Gets the preview turntable direction index (behaviour tests).</summary>
    internal int TurnIndex => _stage.TurnIndex;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Load(context);

        _geometryBatch = new GeometryBatch(context.Device);
        _uiSkin = NineSliceUiSkin.Load(context.Device);
        IGraphicsDevice device = context.Device;
        _flow.Ui.EnsureFonts(() => new ScaledFontCache(scale => GameFontLoader.LoadFontSet(device, locale: null, scale)));
        _flow.Ui.ReloadChoice();
        this.ApplyScale(context.WindowWidth, context.WindowHeight);
        _vectorArt = VectorArtLibrary.LoadOrDefault(overlayDirectories: _flow.ModAssets.Art);
        _appliedModAssetsVersion = _flow.ModAssetsVersion;
    }

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);

        this.AttachInput(context.Input);
        _flow.Backdrop.Resume();
        _flow.PlayMenuMusic();
        _enterWorldButton.Sounds = _flow.Audio;
        _openCreatorButton.Sounds = _flow.Audio;
        _logoutButton.Sounds = _flow.Audio;
        _requests.LoadRoster();
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        this.DetachInput();
        _flow.Backdrop.Pause();
        if (_enteringWorld)
        {
            // The menus' backdrop is not drawn in the world; free its meshes until the player returns.
            _flow.Backdrop.ReleaseGpu();
        }

        base.Leave(context);
    }

    /// <inheritdoc/>
    public override void Update(SceneContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Update(context, dt);
        _ = _flow.PollModAssetRefresh();
        if (_appliedModAssetsVersion != _flow.ModAssetsVersion)
        {
            _appliedModAssetsVersion = _flow.ModAssetsVersion;
            _vectorArt = VectorArtLibrary.LoadOrDefault(overlayDirectories: _flow.ModAssets.Art);
        }

        _elapsed += (float)dt;
        _frameDt = (float)dt;
        _creator.TickTimers((float)dt);
        _stage.Advance((float)dt);
        _flow.Backdrop.Advance((float)dt);
        bool firstCatalog = _appearance.Catalog is null;
        _appearance.Bind(_session.Races.Current);
        if (firstCatalog && _appearance.Catalog is not null && _flow.Options.CharacterBodyCode is { } bodyCode)
        {
            _ = _appearance.SelectBody(bodyCode); // CARBON_CHARACTER_BODY preselects a body (screenshot capture)
        }

        _creator.ClampScroll();
        this.PollRequests(context);

        if (_requests.IsSigningOut || _requests.IsEnteringWorld)
        {
            return;
        }

        this.ApplyScale(context.WindowWidth, context.WindowHeight);
        this.LayoutControls(_flow.Ui.CanvasWidth, _flow.Ui.CanvasHeight);

        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool busy = _requests.IsLoadingRoster || _requests.IsCreating;

        if (kb.IsKeyPressed(Key.Escape))
        {
            if (_creator.NameField.IsFocused)
            {
                _creator.ClearFocus();
            }
            else if (_isCreatorMode && _roster.Count > 0)
            {
                _isCreatorMode = false;
            }
            else
            {
                this.BeginLogout();
                return;
            }
        }

        if (!_isCreatorMode && _roster.Count > 0)
        {
            if (kb.IsKeyPressed(Key.Up))
            {
                _roster.SelectPrevious();
            }
            else if (kb.IsKeyPressed(Key.Down))
            {
                _roster.SelectNext();
            }
        }

        bool qPressed = kb.IsKeyPressed(Key.Q);
        bool ePressed = kb.IsKeyPressed(Key.E);
        if (_isCreatorMode && _creator.HandlesHorizontalKeys)
        {
            int step = kb.IsKeyPressed(Key.Left) ? -1 : kb.IsKeyPressed(Key.Right) ? 1 : 0;
            _creator.CycleFocusedRowIfNeeded(step, busy);
        }

        this.HandleBackspaceRepeat(kb, (float)dt);

        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = mouse.Position / this.UiScale; // window pixels to canvas units, where the hit rectangles live

        _logoutButton.IsEnabled = !busy;
        _stage.SetButtonsEnabled(!busy);

        if (_logoutButton.Update(mousePos, leftDown, leftPressed, _frameDt))
        {
            this.BeginLogout();
            return;
        }

        bool allowStageKeyTurn = (_isCreatorMode && _creator.HandlesHorizontalKeys)
            ? (qPressed || ePressed)
            : (!_creator.NameField.IsFocused && (qPressed || ePressed || kb.IsKeyPressed(Key.Left) || kb.IsKeyPressed(Key.Right)));
        _stage.Update(
            mousePos,
            leftDown,
            leftPressed,
            _frameDt,
            allowStageKeyTurn,
            qPressed || (!_creator.HandlesHorizontalKeys && kb.IsKeyPressed(Key.Left)),
            ePressed || (!_creator.HandlesHorizontalKeys && kb.IsKeyPressed(Key.Right)));

        if (_isCreatorMode)
        {
            if (!_creator.Update(kb, mousePos, mouse.ScrollDelta.Y, leftDown, leftPressed, _frameDt, busy))
            {
                _isCreatorMode = false;
            }
        }
        else
        {
            this.UpdateRosterMode(kb, mousePos, leftDown, leftPressed, busy);
        }
    }

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);

        if (_geometryBatch is null || _flow.Ui.Fonts is null || _uiSkin is null)
        {
            return;
        }

        int width = context.WindowWidth;
        int height = context.WindowHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        context.Device.SetClearColor(new Vector4(0.04f, 0.06f, 0.11f, 1f));
        context.Device.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        int windowWidth = width;
        int windowHeight = height;
        this.ApplyScale(windowWidth, windowHeight);
        BitmapFont? font = _flow.Ui.Font;
        if (font is null)
        {
            return;
        }

        width = _flow.Ui.CanvasWidth;
        height = _flow.Ui.CanvasHeight;
        this.LayoutControls(width, height);
        Matrix4x4 proj = ScreenProjection.TopLeft(windowWidth / this.UiScale, windowHeight / this.UiScale);

        Vector2 origin = CharacterSelectLayout.GetOrigin(width, height);
        RectangleF mainCard = CharacterSelectLayout.GetPanelRect(origin);
        RectangleF stageCard = CharacterSelectLayout.GetStageCardRect(origin);
        RectangleF rightCard = CharacterSelectLayout.GetRightCardRect(origin);
        RectangleF statusPill = CharacterSelectLayout.GetStatusRect(origin);

        // Pass 1: the menus' shared living backdrop (docs/art/menu-ui.md rule 15)
        _flow.Backdrop.Render(context.Device, _geometryBatch, windowWidth, windowHeight);

        // Pass 2: Standardized 9-Slice Windows, Cards, Hero Slots & Buttons
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
        _uiSkin.DrawWindow(spriteBatch, in mainCard, UiPalette.BorderOuter, bodyAlpha: 242);
        _uiSkin.DrawCard(spriteBatch, in stageCard, UiPalette.BorderSubtle, bodyAlpha: 234);
        _uiSkin.DrawCard(spriteBatch, in rightCard, UiPalette.BorderSubtle, bodyAlpha: 234);

        if (_isCreatorMode)
        {
            _creator.DrawSkins(spriteBatch, _uiSkin);
        }
        else
        {
            for (int i = 0; i < CharacterRoster.MaxCharacters; i++)
            {
                bool occupied = i < _roster.Count;
                bool sel = occupied && i == _roster.SelectedIndex;
                ColorRgba border = sel ? UiPalette.BorderActive : i == _hoveredSlot ? MenuPalette.HoverBorder : UiPalette.BorderSubtle;
                ColorRgba body = sel ? UiPalette.SlotSelectedFill : new ColorRgba(UiPalette.SlotFill.R, UiPalette.SlotFill.G, UiPalette.SlotFill.B, occupied ? (byte)234 : (byte)175);
                _uiSkin.DrawPanel(spriteBatch, UiPanelStyle.DoubleCard, in _slotBounds[i], body, border);
                if (occupied)
                {
                    RectangleF pBox = CharacterSelectLayout.GetSlotPortraitRect(in _slotBounds[i]);
                    _uiSkin.DrawSlot(spriteBatch, in pBox, UiPalette.SlotFill, sel ? UiPalette.BorderActive : UiPalette.BorderOuter);
                }
            }

            if (_roster.HasFreeSlot)
            {
                _openCreatorButton.DrawSkin(spriteBatch, _uiSkin);
            }

            _enterWorldButton.DrawSkin(spriteBatch, _uiSkin);
        }

        _stage.DrawSkins(spriteBatch, _uiSkin);
        _logoutButton.DrawSkin(spriteBatch, _uiSkin);
        _uiSkin.DrawInset(spriteBatch, in statusPill, UiPalette.SlotFill, _requests.StatusIsError ? UiPalette.DangerBorder : UiPalette.BorderSubtle);
        spriteBatch.End();

        // Pass 3: Live Vector Hero Pedestal, Portraits & Cursor
        _geometryBatch.Begin(proj);
        CharacterLook previewLook = _isCreatorMode || !_roster.HasSelection
            ? _appearance.Look
            : _roster.Characters[_roster.SelectedIndex].Look;
        HeroArchetypeClass previewClass = !_isCreatorMode && _roster.HasSelection
            ? _roster.Characters[_roster.SelectedIndex].Class
            : HeroArchetypeClass.None;
        RaceCatalog? races = _session.Races.Current;
        _stage.DrawGeometry(_geometryBatch, in stageCard, _vectorArt, races, previewLook, previewClass, _elapsed);

        if (_isCreatorMode)
        {
            _creator.DrawGeometry(_geometryBatch, font);
        }
        else
        {
            for (int i = _roster.Count; i < CharacterRoster.MaxCharacters; i++)
            {
                // An empty slot invites a new hero: a "+" where the portrait would be.
                Vector2 c = CharacterSelectLayout.GetSlotPortraitCenter(in _slotBounds[i]);
                ColorRgba plus = i == _hoveredSlot ? UiPalette.BorderActive : MenuPalette.Icon;
                _geometryBatch.FillRectangle(new RectangleF(c.X - 9f, c.Y - 1.5f, 18f, 3f), plus);
                _geometryBatch.FillRectangle(new RectangleF(c.X - 1.5f, c.Y - 9f, 3f, 18f), plus);
            }

            if (_roster.HasFreeSlot)
            {
                _openCreatorButton.DrawOverlay(_geometryBatch);
            }

            _enterWorldButton.DrawOverlay(_geometryBatch);
        }

        _logoutButton.DrawOverlay(_geometryBatch);

        if (!_isCreatorMode && _vectorArt is not null)
        {
            for (int i = 0; i < _roster.Count; i++)
            {
                if (CharacterLookResolver.TryResolve(_vectorArt, races, _roster.Characters[i].Look, out CompiledVectorRig? cardRig, out CharacterPalette cardPalette) &&
                    cardRig is not null)
                {
                    VectorRigRenderer.DrawPortraitRig(
                        _geometryBatch,
                        cardRig,
                        CharacterSelectLayout.GetSlotPortraitCenter(in _slotBounds[i]),
                        boxSize: 42f,
                        Direction8.South,
                        "idle",
                        _elapsed + (i * 0.25f),
                        palette: cardPalette,
                        art: _vectorArt);
                }
            }
        }

        _geometryBatch.End();

        // Pass 4: Text & Typography
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
        ColorRgba black = UiPalette.TextOutline;

        string header = _isCreatorMode
            ? GameText.Get("character.header.creator")
            : _headerText.Format("character.header.roster", new TextArg("count", _roster.Count), new TextArg("max", CharacterRoster.MaxCharacters));
        spriteBatch.DrawOutlinedString(font, header, CharacterSelectLayout.GetHeaderPosition(origin), UiPalette.TextWarm, black, 2, 1.5f);

        if (_isCreatorMode)
        {
            _creator.DrawTexts(spriteBatch, font);
        }
        else
        {
            for (int i = 0; i < CharacterRoster.MaxCharacters; i++)
            {
                RectangleF b = _slotBounds[i];
                if (i < _roster.Count)
                {
                    CharacterRosterEntry c = _roster.Characters[i];
                    ColorRgba nc = i == _roster.SelectedIndex ? UiPalette.TextWarm : UiPalette.TextPrimary;
                    NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, c.Name, new Vector2(b.X + CharacterSelectLayout.SlotTextInset, b.Y + 14f), b.Width - CharacterSelectLayout.SlotTextInset - 12f, nc, black, 1.25f);
                    string rowSubtitle = c.Class == HeroArchetypeClass.None
                        ? _rosterRowText[i].Format("hud.level", new TextArg("level", c.Level))
                        : _rosterRowText[i].Format("character.roster_row", new TextArg("class", GameText.ClassName(c.Class)), new TextArg("level", c.Level));
                    spriteBatch.DrawOutlinedString(font, rowSubtitle, new Vector2(b.X + CharacterSelectLayout.SlotTextInset, b.Y + 42f), UiPalette.TextMuted, black, 1, 1f);
                }
                else
                {
                    NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("character.empty_slot"), new Vector2(b.X + CharacterSelectLayout.SlotTextInset, b.Y + 30f), b.Width - CharacterSelectLayout.SlotTextInset - 12f, i == _hoveredSlot ? UiPalette.TextWarm : UiPalette.TextMuted, black, 1f);
                }
            }

            spriteBatch.DrawOutlinedString(font, GameText.Get("character.dossier"), new Vector2(rightCard.X + 16f, rightCard.Y + 14f), UiPalette.TextWarm, black, 1, 1f);
            if (_roster.HasSelection)
            {
                CharacterRosterEntry sel = _roster.Characters[_roster.SelectedIndex];
                char[]? rentedUpper = null;
                Span<char> upperBuf = sel.Name.Length <= 64
                    ? stackalloc char[64]
                    : (rentedUpper = System.Buffers.ArrayPool<char>.Shared.Rent(sel.Name.Length));
                try
                {
                    int upperLen = sel.Name.AsSpan().ToUpperInvariant(upperBuf);
                    NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, upperBuf[..upperLen], new Vector2(rightCard.X + 16f, rightCard.Y + 44f), rightCard.Width - 32f, UiPalette.TextPrimary, black, 1.5f);
                }
                finally
                {
                    if (rentedUpper is not null)
                    {
                        System.Buffers.ArrayPool<char>.Shared.Return(rentedUpper);
                    }
                }
                string dossierLine = sel.Class == HeroArchetypeClass.None
                    ? _dossierText.Format("character.dossier_line_basic", new TextArg("level", sel.Level), new TextArg("tier", sel.ZoneTier))
                    : _dossierText.Format("character.dossier_line", new TextArg("class", GameText.ClassName(sel.Class)), new TextArg("level", sel.Level), new TextArg("tier", sel.ZoneTier));
                spriteBatch.DrawOutlinedString(font, dossierLine, new Vector2(rightCard.X + 16f, rightCard.Y + 78f), UiPalette.TextWarm, black, 1, 1f);
            }

            if (_roster.HasFreeSlot)
            {
                _openCreatorButton.DrawText(spriteBatch, font);
            }

            _enterWorldButton.DrawText(spriteBatch, font);
        }

        _stage.DrawTexts(spriteBatch, font, in stageCard);
        _logoutButton.DrawText(spriteBatch, font);

        ColorRgba statusColor = _requests.StatusIsError ? MenuPalette.ErrorText : UiPalette.TextPrimary;
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _requests.StatusMessage, new Vector2(statusPill.X + 10f, statusPill.Y + 7f), statusPill.Width - 20f, statusColor, black, 1f);
        spriteBatch.End();

        base.Render(context, spriteBatch, dt);

        _capture?.AfterRender(context, ready: !_requests.IsLoadingRoster && !_requests.IsCreating && _flow.Backdrop.IsSettled(expectWorld: true));
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.DetachInput();
            _vectorArt = null;
            _uiSkin?.Dispose();
            _uiSkin = null;
            _geometryBatch?.Dispose();
            _geometryBatch = null;
        }

        base.Dispose(disposing);
    }

    private void UpdateRosterMode(KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, bool busy)
    {
        _creator.ClearFocus();
        _hoveredSlot = -1;
        for (int i = 0; i < CharacterRoster.MaxCharacters; i++)
        {
            if (_slotBounds[i].Contains(mousePos))
            {
                _hoveredSlot = i;
            }
        }

        if (leftPressed && !busy)
        {
            for (int i = 0; i < CharacterRoster.MaxCharacters; i++)
            {
                if (_slotBounds[i].Contains(mousePos) && !_roster.TrySelect(i) && _roster.HasFreeSlot)
                {
                    _isCreatorMode = true;
                    _creator.EnterCreatorMode();
                    return;
                }
            }
        }

        bool hasSelection = _roster.HasSelection;
        _enterWorldButton.IsEnabled = !busy && hasSelection;
        _openCreatorButton.IsEnabled = !busy && _roster.HasFreeSlot;

        if (_roster.HasFreeSlot && _openCreatorButton.Update(mousePos, leftDown, leftPressed, _frameDt))
        {
            _isCreatorMode = true;
            _creator.EnterCreatorMode();
            return;
        }

        bool enterKey = !busy && (kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter));
        if ((_enterWorldButton.Update(mousePos, leftDown, leftPressed, _frameDt) || enterKey) && hasSelection)
        {
            _requests.EnterWorld(_roster.Selected);
        }
    }

    private void PollRequests(SceneContext context)
    {
        RosterPollOutcome result = _requests.Poll();
        if (result.Outcome == RosterRequestOutcome.SignedOut)
        {
            GameScene? next = null;
            try
            {
                next = _startedInSingleplayer ? new SingleplayerWorldScene(_flow) : new StartScene(_flow);
                context.Scenes.ChangeScene(next, transitionDuration: 0.15f);
                next = null;
            }
            finally
            {
                next?.Dispose();
            }

            return;
        }

        if (result.Outcome == RosterRequestOutcome.EnteredWorld)
        {
            WorldGameplayScene? next = null;
            try
            {
                next = new WorldGameplayScene(_flow);
                context.Scenes.ChangeScene(next, transitionDuration: 0.18f);
                _enteringWorld = true;
                next = null;
            }
            finally
            {
                next?.Dispose();
            }

            return;
        }

        if (result.CharacterCreated)
        {
            _isCreatorMode = false;
            _creator.ClearFocus();
        }

        if (result.RosterLoadedEmpty)
        {
            _isCreatorMode = true;
            _creator.EnterCreatorMode();
        }
    }

    /// <summary>
    /// Resolves the UI scale for the window (re-baking the font only when it changes) and the canvas it leaves.
    /// </summary>
    private void ApplyScale(int windowWidth, int windowHeight)
    {
        _flow.Ui.Resize(windowWidth, windowHeight);
        _ = _flow.Ui.Font; // re-bakes only when the scale changed

        if (_uiSkin is { } skin)
        {
            skin.PixelScale = _flow.Ui.Scale;
        }
    }

    private void LayoutControls(int width, int height)
    {
        Vector2 origin = CharacterSelectLayout.GetOrigin(width, height);
        this.PanelBounds = CharacterSelectLayout.GetPanelRect(origin);

        _logoutButton.Bounds = CharacterSelectLayout.GetBackButtonRect(origin);
        _stage.Layout(origin);

        for (int i = 0; i < CharacterRoster.MaxCharacters; i++)
        {
            _slotBounds[i] = CharacterSelectLayout.GetSlotRect(origin, i);
        }

        _openCreatorButton.Bounds = CharacterSelectLayout.GetNewCharacterButtonRect(origin);
        _enterWorldButton.Bounds = CharacterSelectLayout.GetEnterWorldButtonRect(origin);
        _creator.Layout(origin.X, origin.Y);
    }

    private void BeginLogout() => _requests.SignOut();

    private void HandleBackspaceRepeat(in KeyboardSnapshot kb, float dt)
    {
        if (kb.IsKeyPressed(Key.Backspace))
        {
            _creator.NameField.Backspace();
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
            return;
        }

        if (kb.IsKeyDown(Key.Backspace))
        {
            _backspaceHoldTime += dt;
            if (_backspaceHoldTime >= 0.38f)
            {
                _backspaceRepeatTime += dt;
                if (_backspaceRepeatTime >= 0.055f)
                {
                    _backspaceRepeatTime = 0f;
                    _creator.NameField.Backspace();
                }
            }
        }
        else
        {
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
        }
    }

    private void OnCharacterReceived(char ch)
    {
        if (_isCreatorMode && !_requests.IsCreating && !_requests.IsEnteringWorld && !_requests.IsSigningOut)
        {
            _creator.OnCharacterReceived(ch);
        }
    }

    private void AttachInput(IInputState input)
    {
        this.DetachInput();
        _boundInput = input;
        _boundInput.CharacterReceived += this.OnCharacterReceived;
    }

    private void DetachInput()
    {
        if (_boundInput is { } bound)
        {
            bound.CharacterReceived -= this.OnCharacterReceived;
            _boundInput = null;
        }
    }

    /// <summary>Gets the label and value keys of selector row <paramref name="row"/>, all from <c>races.json</c> (behaviour tests).</summary>
    internal (string LabelKey, string ValueKey) RowKeys(int row) => _creator.RowKeys(row);
}
