// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Scenes.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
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
/// Direct multiplayer join &amp; in-world profile authentication gate (ADR-075):
/// probes the selected server with the name of the player's hero over encrypted TCP,
/// enters automatically on a matching Remember-Me token, or shows a compact floating Register / Login /
/// Change Name dialog directly over the title scene. It wires input to <see cref="JoinState"/> and
/// <see cref="JoinRunner"/>, and draws the card of the step.
/// </summary>
internal sealed class ServerJoinScene : MenuScene
{
    private static readonly ColorRgba s_backdropScrim = new(6, 10, 18, 96);

    private readonly JoinState _state;
    private readonly JoinRunner _runner;
    private readonly JoinCards _cards;

    public ServerJoinScene(MenuFlow flow)
        : base(nameof(ServerJoinScene), flow, "server_join")
    {
        _state = new JoinState(flow.Target.SelectedServer);
        _runner = new JoinRunner(flow, _state);
        _cards = new JoinCards(_state);
    }

    internal ServerJoinMode Mode => _state.Display.Step;

    internal ServerJoinFocus Focus => _state.Display.Form.Focus;

    internal MenuTextField NameField => _cards.ChangeName.NameField;

    internal MenuTextField PasswordField => _cards.SignIn.Secrets.Password;

    internal MenuTextField ConfirmField => _cards.SignIn.Secrets.Confirm;

    internal RectangleF PrimaryButtonBounds => _cards.Frame.PrimaryButton.Bounds;

    internal RectangleF BackButtonBounds => _cards.Frame.BackButton.Bounds;

    internal System.Threading.Tasks.Task PendingTask => _runner.PendingTask;

    /// <inheritdoc/>
    protected override bool ShowGlobalTitle => false;

    /// <inheritdoc/>
    protected override bool ShowCardWindow => true;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => false;

    /// <inheritdoc/>
    protected override ColorRgba BackdropScrim => s_backdropScrim;

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <inheritdoc/>
    protected override string? Header => _cards.Current.Title;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string? fileWarning = this.Flow.Notice.Take();
        base.Enter(context);
        this.AttachSounds(
            _cards.SignIn.RememberedRow.ContinueButton,
            _cards.SignIn.RememberedRow.ForgetButton,
            _cards.SignIn.Identity.ChangeNameButton,
            _cards.Frame.PrimaryButton,
            _cards.Frame.BackButton);

        GameServer server = this.Flow.Target.SelectedServer;
        _cards.Close();
        _ = this.Run(_state.Entered(
            server,
            this.Flow.Files.Heroes.Profile.Name,
            this.Flow.Accounts.LoadForServer(server.Host, server.Port),
            fileWarning,
            signOutRunning: !this.Flow.Leaving.IsCompleted));
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _runner.Cancel();
        base.Leave(context);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _runner.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height) => _cards.Frame.Layout(width, height, this.StatusMessage.Length > 0, _cards.Current);

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _cards.Frame.DrawSkins(spriteBatch, skin);
        _cards.Current.DrawSkins(spriteBatch, skin);
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _cards.Frame.DrawGeometry(geometry);
        _cards.Current.DrawGeometry(geometry, font, this.Elapsed);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        _cards.Frame.DrawTexts(spriteBatch, font, _state.Server);
        _cards.Current.DrawTexts(spriteBatch, font);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        ServerJoinMode shown = this.Mode;
        JoinExit arrived = _runner.Poll();
        this.Sync();
        if (arrived == JoinExit.World)
        {
            this.EnteringWorld = true;
            ChangeTo(context, () => new WorldGameplayScene(this.Flow));
            return;
        }

        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool canGoBack = _state.CanGoBack;
        if (kb.IsKeyPressed(Key.Escape) && canGoBack)
        {
            this.GoBack(context);
            return;
        }

        ServerJoinForm form = _state.Display.Form;
        if (kb.IsKeyPressed(Key.Tab) && canGoBack)
        {
            bool reverse = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
            form.Focus = JoinTabRing.Next(this.Mode, _state.OtherAccount is not null, form.Focus, reverse);
        }

        JoinCardInput input = JoinCardInput.Read(in kb, in mouse, this.PointerPosition(in mouse), dt, this.CapsLock.IsOn);
        JoinCard card = _cards.Current;
        card.SyncFocus();

        MenuButton back = _cards.Frame.BackButton;
        back.IsEnabled = canGoBack;
        if (back.Update(input.Pointer, input.LeftDown, input.LeftPressed, dt) ||
            (input.Activate && back.IsEnabled && form.Focus == ServerJoinFocus.Back))
        {
            this.GoBack(context);
            return;
        }

        // A card that an answer brought in this frame is not drawn yet, so its buttons take no click.
        if (this.Mode != shown)
        {
            input = input with { LeftPressed = false };
        }

        this.Answer(card, card.Update(in input));
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (!_state.Busy)
        {
            _cards.Current.Type(ch);
        }
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        if (!_state.Busy)
        {
            _cards.Current.Backspace();
        }
    }

    private void Answer(JoinCard card, JoinCardAction action)
    {
        if (action == JoinCardAction.None)
        {
            return;
        }

        _ = this.Run(_cards.Ask(card, action));

        // A send that left the card in place shows at once what is wrong with its fields.
        if (action == JoinCardAction.Submit && _state.Display.Form.SubmitAttempted)
        {
            card.Refresh(this.CapsLock.IsOn);
            card.SyncFocus();
        }
    }

    private void GoBack(SceneContext context)
    {
        if (this.Run(_state.Back()) == JoinExit.ServerList)
        {
            ChangeTo(context, () => new ServerSelectScene(this.Flow));
        }
    }

    private JoinExit Run(JoinRequest request)
    {
        JoinExit exit = _runner.Run(request);
        this.Sync();
        return exit;
    }

    // Brings the screen up to what the state shows.
    private void Sync()
    {
        this.SetStatus(_state.Display.Status, _state.Display.StatusIsError);
        _cards.Sync();
    }
}
