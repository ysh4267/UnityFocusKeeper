# UnityFocusKeeper

System tray utility for Windows that keeps a chosen process believing it still has the input focus, so that the OS / framework does **not** throttle it while you work in another window. Originally built to keep the Unity Editor from going into "background mode" while AI tooling worked in other windows, but works for any Windows process.

## How it works

Every second, the tool finds all visible top-level windows belonging to the target process (selected via the tray menu) and posts the following Win32 messages to each of them:

| Message | wParam | What it tells the window |
|---|---|---|
| `WM_ACTIVATEAPP` (0x001C) | 1 | "Some app just became active." |
| `WM_ACTIVATE` (0x0006) | `WA_ACTIVE` (1) | "You are the active window now." |
| `WM_NCACTIVATE` (0x0086) | 1 | "Keep your title bar in the active color." |

`SetForegroundWindow` and friends are **never** called — the real foreground window doesn't change, so your keystrokes and clicks stay in whatever window you're actually using. The target only gets a steady stream of "you're still active" lies in its message queue.

## Limits

If the target process determines its focus state by polling `GetForegroundWindow()` directly (rather than by responding to `WM_ACTIVATE`-family messages), this won't help. For Unity Editor and many WinForms / WPF apps that listen to those messages, it does.

## Install

Download `UnityFocusKeeper.exe` from the [Releases page](../../releases/latest) and run it. No installer, no .NET runtime needed (the runtime is bundled inside the .exe).

## Use

1. Run `UnityFocusKeeper.exe` — a tray icon appears.
2. Click the tray icon (left- or right-click — both open the menu).
3. `Select target process…` → pick from the list of visible processes.
4. `Enable Focus Keeping` should already be checked.

Hover the tray icon to see the version. The icon switches to the target process's icon once one is selected.

Settings are stored in `%APPDATA%\UnityFocusKeeper\config.json`.

## Build from source

Requires the .NET 8 SDK (or newer).

```powershell
git clone https://github.com/ysh4267/UnityFocusKeeper.git
cd UnityFocusKeeper
dotnet publish -c Release
```

Output: `bin\Release\net8.0-windows\win-x64\publish\UnityFocusKeeper.exe`

The .csproj is pre-configured for self-contained single-file publishing (`win-x64`, ~71 MB compressed).

## License

[MIT](LICENSE)
