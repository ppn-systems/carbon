# ADR-221: The app stands apart from the machine it runs on

- **Date**: 2027-01-01
- **Status**: Accepted (the owner accepted it on 2027-01-01)
- **Amends**: [ADR-003](ADR-003-native-aot-backend-and-desktop-architecture.md) (where the client's projects stand), [ADR-216](ADR-216-the-same-levels-in-the-client.md) (the names of the client's projects), [ADR-064](ADR-064-offline-singleplayer-and-multiplayer-server-browser.md) (a second way to run the local server)
- **Scope**: `desktop/`, `graphics/`, `server/Carbon.Host`, a new layer `app/`, `tests/`, `tools/`, `.github/workflows/`
- **Amended by**: [ADR-222](ADR-222-the-servers-library-is-carbon-runtime.md), which names the library of D8 `Carbon.Runtime`

## Context

Everything a player sees and presses stands in `desktop/`. The screens, the menus and the input of the world are inside
`Carbon.Desktop`, which is the executable of the PC, beside the window, the message box of Windows and the process of the
local server. A program for another kind of machine could not take the screens without taking all of that.

Other machines are planned, and none is built here. The point is that the line between the app and the machine exists and
is held by a guard before a second machine needs it.

## Decision

- **D1 — A new layer `app/` holds the app: what the player sees, hears and presses, and the session with the server.**
  The projects of `desktop/` move there and are renamed:

  | Today | Becomes |
  | :--- | :--- |
  | `Carbon.Desktop.Abstractions` | `Carbon.App.Abstractions` |
  | `Carbon.Desktop.Audio` | `Carbon.App.Audio` |
  | `Carbon.Desktop.Hud` | `Carbon.App.Hud` |
  | `Carbon.Desktop.Networking` | `Carbon.App.Networking` |
  | `Carbon.Desktop.Rendering` | `Carbon.App.Rendering` |
  | `Carbon.Desktop.Ui` | `Carbon.App.Ui` |
  | `Carbon.Desktop.VectorArt` | `Carbon.App.VectorArt` |
  | the screens, menus, input and composition in `Carbon.Desktop` | `Carbon.App`, a library |

  The rules of play stay in `engine/`.
- **D2 — `desktop/` holds one project, `Carbon.Desktop`, the executable of the PC.** It keeps its name, so the installer,
  the release and the player's shortcuts do not change. It holds what only a PC has: the start and the command line, the
  window, the console and the message box of Windows, opening a folder, and starting and stopping the local server.
- **D3 — Layer edges.** `app/` consumes `contracts/`, `engine/` and `graphics/`. `desktop/`, and `wasm/` when it comes,
  consume those and `app/`. Nothing below names `app/`, and `server/` never references it. No project of a machine
  references another machine's.
- **D4 — `app/` names no machine.** It does not name the windowing or input library, does not start a process, does not
  ask which operating system it runs on, and does not look for files beside the executable. The machine hands it a window
  (`IGameWindow`), the folder of the resources, a folder to write to, and, where the machine can, the local world
  (`ILocalWorld`). Without a local world the app does not offer one.
- **D5 — The window is an interface and an implementation.** `Carbon.Graphics.Windowing` keeps the interface, the
  snapshots and our own keys and buttons, and needs no package. What is built on Silk.NET windowing and input goes to a
  new project `Carbon.Graphics.Windowing.Silk`, which only a project of a machine references.
- **D6 — The OpenGL profile is chosen by the window.** The header of a shader is written in one place from that profile:
  OpenGL 3.3 core, or OpenGL ES 3.0. Shaders keep to what both can do.
- **D7 — The names move once, in a change that does nothing else.** No old name is kept beside the new one. What the
  player has saved is read as before: no folder, file, setting or stored name changes.

- **D8 — The local server runs in a process of its own on the PC, and inside the app where a machine has no such
  processes.** Both stand behind `ILocalWorld`, and `app/` cannot tell which one it has.
  - On the PC nothing changes: `Carbon.Desktop` starts `Carbon.Host` as a separate program, so a fault of the world does
    not take the window with it.
  - On a phone the project of the machine starts the same server inside the app. It is the same server with the same
    rules: the app reaches it over loopback with the secret of the launch (ADR-064), and never by a direct call.
  - For this `Carbon.Host` is divided. A library `Carbon.Hosting` starts, steers and stops a server as an object: it is
    handed its settings, reports that it is ready, and takes the requests of ADR-064, ADR-199 and ADR-203 (pause,
    cheats, the door to the local network) as calls. `Carbon.Host` stays the executable and turns arguments, environment,
    standard input and output, signals and the watch on the parent process into those calls.
  - The library touches nothing that belongs to the whole process, or shares it on purpose with a client beside it: the
    packet registry, the pools and the configuration of Nalix, the console, the exit of the process. Stopping a world
    and starting another in the same process works.
  - Only a project of a machine without processes of its own may reference `server/`, and there only `Carbon.Hosting`.
    `app/` and `desktop/` still may not.

## Order of work

1. Our own keys and buttons (prompt 432; it needs no new layer).
2. The move and the new names of D1, for the seven libraries.
3. `Carbon.App` taken out of the executable (D2), with the guard of D4 and a list of what still breaks it.
4. The window's implementation apart (D5), the folders and the local world handed in; the list of D4 is emptied.
5. The OpenGL profile (D6).
6. `Carbon.Hosting` taken out of `Carbon.Host` (D8), with a test that runs a client and two worlds, one after the other,
   in one process. It touches only `server/` and its tests, so it may run beside any of the others.

## Alternatives considered

- **Keep the names and let another machine reference `desktop/`.** Rejected: the executable cannot be referenced in any
  useful way, and a program for a phone that is built on "desktop" misleads everyone who reads it.
- **Name the layer `client/` or `game/`.** Rejected: the owner prefers `app/`; `game/` would also claim the rules of
  play, which stand in `engine/`.
- **Split when the second machine is built.** Rejected: the split would then be tested only together with everything else
  that is new, and each prompt until then adds names that have to move.
- **Several executables from one project by conditional compilation.** Rejected: the compiler would check one machine at
  a time, and no guard could hold the line.

- **Run the server inside the app on the PC too.** Rejected: the owner wants the separate program to stay there. It also
  keeps a crash and the memory of the world out of the window.
- **No local worlds on a phone.** Rejected by the owner.
- **Call the server directly when it runs inside the app.** Rejected: it would be a second way into the world, past the
  checks that make the server the authority.

## Consequences

- Every branch that touches `desktop/` conflicts with step 2. It runs alone, with no other prompt open in the client.
- `Carbon.App` and `Carbon.Application` (the server) are close in name. The layer folder tells them apart, and neither
  may reference the other.
- The guards, the areas of ADR-216 and ADR-220, the CI scope and the test projects change with the names. Accepted ADRs
  keep the old names; the table of D1 is the key to them.
- On a phone a fault of the world ends the app, the two share memory and processor, and the system may halt both when the
  app leaves the screen. Saving before that moment belongs to the decision that brings the first phone.
- Touch, the layout on a small screen and the projects of other machines are decisions of their own.
