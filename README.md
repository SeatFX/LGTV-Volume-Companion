# LGTV Volume Companion

Use a Windows keyboard volume key or media wheel to adjust an LG webOS TV either at the Windows volume limits or at any Windows volume level. Each audio output can control a different television.

LGTV Volume Companion was developed entirely independently of the LGTV Companion project. It requires an installed, paired copy of LGTV Companion to communicate with the TV.

## Getting started

1. On 64-bit Windows, install [LGTV Companion](https://github.com/JPersson77/LGTVCompanion) in its default location and pair each TV there.
2. Place the executable in a permanent folder. Exit any earlier version from the notification area before launching **LGTV Volume Companion.exe**.
3. In **Audio outputs**, choose a Windows playback device, select the TV, choose a **Volume mode**, and click **Save assignment**. Choose **None** to remove a link.
4. Under **TV devices**, set the number of TV volume steps per wheel notch. **Test connection** reads the current TV volume. Saving IP or MAC addresses updates the selected device in LGTV Companion.

## Per-output volume modes

**TV at Windows limits** is the default, including for assignments saved by earlier versions. Windows handles normal volume changes. At a limit, the wheel controls the linked TV as shown below. The optional two-second window applies to this mode.

**Always control TV** sends both volume directions to the linked TV at any Windows level. Windows master gain is set to 100% when the output becomes active. Drag the Windows taskbar master slider to a percentage and release it to set the TV to that level. For example, 25% requests TV volume 25. The native slider briefly changes Windows gain during the drag, then returns to 100%. The last TV readback appears in the app. Other software changing the same endpoint master gain is handled the same way. Per-app mixer sliders remain independent. For example, one HDMI output can always control its TV while another uses the limits mode. Select **None** for headphones or any output that should use normal Windows controls.

## Volume controls in limits mode

| Input on a linked output | Result |
| --- | --- |
| Volume up at 100% | Raises the linked TV volume |
| Volume down at 0% | Lowers the linked TV volume |
| Volume down within two seconds of reaching 100%, with the option enabled | Lowers the TV volume while Windows stays at 100% |
| Volume down after the two-second window expires at 100% | Lowers Windows volume |

During the two-second window each volume step renews the timer. Unlinked outputs use normal Windows controls. The app handles volume keys and wheels that send Windows media-key events. The status area distinguishes the Windows level from the last volume reported by the TV.

## Updating from an earlier version

Exit the running app from its tray menu and replace the executable in its existing folder. Saved assignments, step sizes and the two-second preference carry over. Keeping the same path also preserves an existing startup entry.

## Start with Windows

Right-click the notification-area icon and select **Start with Windows**. The app starts in the notification area at your next Windows sign-in. Select the item again to turn it off. Double-click the icon to open settings. Closing the window keeps the app running. Choose **Exit** to stop it. If you move the executable, enable startup again from its new location.

## Local data

Device mappings, step sizes and the timer preference are stored in the current user's local application data under VolumeLink/settings.json. TV addresses and pairing information come from the installed LGTV Companion configuration. Volume changes use the installed LGTV Companion executable to dispatch commands to its service. Keep that service running. To read the actual TV volume, Test connection and the delayed status check after a burst of input use LGTVcli.exe. The optional startup entry is stored in the current user's Windows Run registry key.

## Build from source

Run **build.cmd** on 64-bit Windows with the .NET Framework 4.x compiler installed. It compiles the WinForms application and embeds its icon. With LGTV Companion configured, run the executable with the **--check** argument to exercise the UI, device import, keyboard hook and volume-routing rules.


## Contributors

- **SeatFX** — Project creator and maintainer.
- **OpenAI Codex** — AI coding assistant that helped implement the Windows app, test volume routing, and write the documentation.
