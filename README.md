# LGTV Volume Companion

Use a Windows keyboard volume key or media wheel to adjust an LG webOS TV either at the Windows volume limits or at any Windows volume level. Each audio output can control a different television.

LGTV Volume Companion was developed entirely independently of the LGTV Companion project. It can pair directly with a webOS TV and run standalone. Existing LGTV Companion installations can also provide TV connections.

## Getting started

1. On 64-bit Windows, place the executable in a permanent folder, exit any earlier version from the notification area and launch the app.
2. With the TV powered on and reachable on the local network, open **TV devices → Pair direct TV...**, enter its name and IPv4 address, click **Pair**, and approve the connection on the TV. Direct connections use TLS on TCP port 3001. A previously selected device can supply the initial name and address. Overwrite those fields to add another TV.
3. In **Audio outputs**, choose a Windows playback device, select the **(direct)** entry for standalone operation, choose a **Volume mode**, and click **Save assignment**. Choose **None** to remove a link.
4. Under **TV devices**, set the number of TV volume steps per wheel notch. **Test connection** reads the current TV volume. Direct device addresses are stored locally. The MAC field is optional. For an existing **(Companion)** entry, address changes update LGTV Companion.

### Moving an existing assignment to standalone

Select the Companion TV in **TV devices**, pair it directly, then select the new **(direct)** entry in **Audio outputs** and save the assignment. Repeat for each output you want to migrate. Set the step size on the newly paired profile. Existing Companion assignments continue to use their original transport. Direct control works with LGTV Companion closed or uninstalled.

### Pairing and receiver compatibility

Reconnects verify the certificate from the initial TV-approved pairing. If the TV is reset or its certificate changes, pair it again at its current address. Absolute volume with an HDMI ARC receiver depends on the TV and receiver. Relative volume steps may work even when absolute changes have no effect on the receiver.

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

Device mappings, step sizes and the timer preference are stored in the current user's local application data under VolumeLink/settings.json. Standalone profiles store their TV address, certificate fingerprint and a pairing key encrypted with Windows DPAPI for the current user. Direct volume commands and readbacks use a reusable local-network WebSocket. Companion profiles use the installed [LGTV Companion](https://github.com/JPersson77/LGTVCompanion) service and its command-line tools. The optional startup entry is stored in the current user's Windows Run registry key.

## Build from source

Run **build.cmd** on 64-bit Windows with the .NET Framework 4.x compiler installed. It compiles the WinForms application and embeds its icon. Run the executable with the **--check** argument to exercise the UI, device import, keyboard hook and volume-routing rules.


## Contributors

- **SeatFX** — Project creator and maintainer.
- **OpenAI Codex** — AI coding assistant that helped implement the Windows app, test volume routing, and write the documentation.
