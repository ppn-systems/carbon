// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu.Launching;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Browsing.Servers;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests;

/// <summary>What the tests ask of the browsing and loading screens, told through the parts that hold it.</summary>
internal static class MenuSceneDrive
{
    extension(ServerSelectScene scene)
    {
        /// <summary>Gets the focus as one number: a server's row, then Back, then the buttons in Tab order.</summary>
        public int FocusIndex
        {
            get
            {
                ArgumentNullException.ThrowIfNull(scene);
                int servers = scene.Browser.Servers.Count;
                if (scene.List.Focus == ServerStop.List)
                {
                    return scene.List.FocusedRow;
                }

                return scene.List.Focus == ServerStop.Back ? servers : servers + (int)scene.List.Focus;
            }
        }

        public bool IsConfirmingDelete => scene.List.View.Question.IsOpen;

        public RectangleF DeleteButtonBounds => scene.List.Footer.DeleteBounds;

        public void EnterDirectConnectMode()
        {
            scene.Form.Entry.OpenDirect(scene.Browser.Selected);
            scene.Take(null, MenuStep.Form);
        }

        public void EnterAddMode()
        {
            scene.Form.Entry.OpenAdd();
            scene.Take(null, MenuStep.Form);
        }

        public void EnterEditMode(GameServer server)
        {
            scene.Form.Entry.OpenEdit(server);
            scene.Take(null, MenuStep.Form);
        }
    }

    extension(SingleplayerWorldScene scene)
    {
        public bool IsCreateMode => scene.Page == scene.Form && !scene.Form.Draft.IsEdit;

        public bool IsEditMode => scene.Page == scene.Form && scene.Form.Draft.IsEdit;

        public bool IsConfirmingDelete => scene.List.View.Question.IsOpen;

        public IReadOnlyList<LocalWorldEntry> Worlds => scene.List.Worlds.Items;

        public MenuTextField SearchField => scene.List.SearchField;

        public MenuTextField NameField => scene.Form.Controls.Name;

        public MenuTextField SeedField => scene.Form.Controls.Seed;

        public GameMode SelectedGameMode => scene.Form.Draft.Mode;

        public bool AllowCheatsChecked
        {
            get => scene.Form.Controls.Cheats.IsChecked;
            set
            {
                scene.Form.Draft.AllowCheats = value;
                scene.Form.Controls.Follow();
            }
        }

        public RectangleF PlayButtonBounds => scene.List.Footer.PlayBounds;

        public RectangleF DeleteButtonBounds => scene.List.Footer.DeleteBounds;

        public void OpenCreateMode()
        {
            scene.Form.Draft.OpenCreate();
            scene.Take(null, MenuStep.Form);
        }

        public void OpenRecreateMode(LocalWorldEntry source)
        {
            scene.Form.Draft.OpenRecreate(source);
            scene.Take(null, MenuStep.Form);
        }

        public void OpenEditMode(LocalWorldEntry world)
        {
            scene.Form.Draft.OpenEdit(world);
            scene.Take(null, MenuStep.Form);
        }
    }

    extension(WorldLoadingScene scene)
    {
        public float Progress => scene.Bar.Value;

        public bool HasFailed => scene.Start.Phase == LocalStartPhase.Failed;

        public string ErrorMessage => scene.Start.ErrorMessage;

        public Task LaunchTask => scene.Start.Running;
    }
}
