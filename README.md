# Sound Manager

Choose where Windows apps play, set a starting volume for new apps, and save the mix as a preset. Sound Manager runs independently of Wave Link.

![Streaming preset with Defaults pinned at 15%. Discord and WoW go to headphones, WoW also goes to Stream, Spotify goes to speakers, and Chrome and the microphone have no wires.](docs/images/routing.png)

Follow the wires from **Sources** on the left to **Outputs** on the right. In this example, you hear the game and Discord in your headphones, but the audience hears only the game. Spotify plays through the speakers. Chrome is **Off**, and the microphone has no outgoing wire.

[Get started](#get-started) · [Defaults](#defaults) · [Routing](#route-audio) · [Disconnect an app](#disconnect-an-app) · [Presets](#save-and-switch-presets) · [Microphones](#microphones) · [Groups](#manage-apps-and-groups) · [Streaming](#stream-to-obs-or-discord) · [Troubleshooting](#troubleshooting)

## Get started

Run `SoundManagerSetup.exe` to install for your Windows account. Select the sign-in option to start in the system tray automatically. Open **Sound Manager** from Start or click the mint waveform near the clock. Windows may put it under **Show hidden icons**.

Closing or minimizing the window keeps routing, live inputs, and unsaved edits active. Right-click the tray icon to switch presets, open Windows mixer, stop live inputs, change **Start with Windows**, or **Exit Sound Manager**. Save edits before signing out. To uninstall, exit first and use Windows **Installed apps**. Your saved settings stay in place.

You can also run `SoundManager.exe` directly. To build from source, download or clone this repository on Windows and run these commands in PowerShell from the project folder. The build uses the 64-bit .NET Framework 4.x compiler.

```powershell
.\build.cmd
.\SoundManager.exe
```

1. **Set a starting level.** Drag the **Defaults** knob up or down. The example uses 15% so new apps and notifications start quietly. Leave it on **Auto** to keep each app’s Windows volume.
2. **Choose the shared output.** Drag the round connector on Defaults to your headphones or speakers. The star marks the Windows default device.
3. **Make an exception.** Start playback, expand **Defaults**, and drag an individual app to another output. Adjust its knob to balance it against the other sources. The knob on the output controls the whole device.
4. **Save the mix.** Click **Save as…** and give the preset a name. Click **Save** after later edits.

## Defaults

**Defaults** stays pinned at the top of Sources as you scroll. New apps join it automatically unless they have separate settings. Click the name to expand or collapse it. The number beside the name counts its members, and the meter shows the strongest peak.

![Defaults expanded to show PowerShell and System sounds at 15%. PowerShell is idle with a route selected, while the System sounds meter is active.](docs/images/defaults.png)

Both entries above share the **15%** knob. **Idle · Route selected** means PowerShell already has a destination for its next sound. The segmented bar shows the current peak in dBFS. **Mute** works independently of the volume knob.

- **Change the shared mix.** Adjust the top card. Its settings also apply to apps that start playing later.
- **Give an app its own settings.** Expand Defaults and change the individual app’s knob, mute, or wire. To keep an app separate across presets, click **Apps** or **Manage apps**, choose a process, then click **Add** and **Done**.
- **Control notifications.** System sounds shares the Defaults level, mute, and meter. Windows gives it one notification device. If moving Defaults would change that device, choose **Yes** to move notifications too, **No** to move only apps, or **Cancel** to leave the mix alone. Changing the notification device can move games and media. It leaves the communications device unchanged.
- **Keep microphones separate.** Recording inputs never join Defaults. Connect each one explicitly before monitoring or streaming it.

Sound Manager applies levels when Windows reports a new audio session, even while minimized. An individual app setting takes priority over Defaults. A short sound can begin before Windows reports the session, so the first few milliseconds may play at the previous volume.

## Route audio

| Goal | Action |
| --- | --- |
| Move a source to one device | Turn off **+ Add output** and drag to a physical output. This replaces the other wires. |
| Play on two devices | Hold **Shift** while dragging, or enable **+ Add output**. A **+** on the wire marks an extra destination. |
| Send a copy to OBS or Discord | Drag to **Stream · VB-CABLE**. The playback wire stays connected. [Set up streaming](#stream-to-obs-or-discord). |
| Follow the Windows playback device | Right-click an app or the Defaults card. This clears its extra outputs. |
| Fine-tune a level | Hold **Shift** while dragging a knob, or scroll over it. Choose **Knob response → Cubic** for finer control near zero. |
| Trace a wire | Hover over a source or output to highlight its connections. Scroll each column independently. |

### Disconnect an app

**Use − on a wire to stop sending audio. Use × on an app to send it back to Defaults.** Returning an app to Defaults can make it audible again.

![Red minus on the wire from WoW to Stream. A separate wire still connects WoW to the headphones.](docs/images/remove-wire.png)

Hover over a wire and click the red **−**. Here, removing the Stream wire leaves the game in your headphones. If you remove the primary playback wire, Sound Manager promotes another physical output when possible. A Stream copy needs a playback device, so remove the Stream wire first if it’s the only other destination.

![Chrome shows Off and Disconnected · Drag to reconnect. The highlighted × beside Off returns Chrome to Defaults.](docs/images/disconnected.png)

Removing the **last wire** from an app disconnects it, even if it’s idle. Click **Save** to keep it disconnected in this preset across restarts. Sound Manager mutes the app’s Windows sessions and keeps its card out of Defaults. Windows may still list a playback device for it.

| Control | Result |
| --- | --- |
| **Mute** on a connected app | Silences the app and keeps its wires. Click again to unmute. |
| **−** on the last wire | The card shows **Off**. Drag it to a playback device to reconnect. |
| **×** beside Mute or Off | Returns the app to Defaults and unpins it across presets. **Save** keeps the reset in the current preset. Removing a group member asks for confirmation because membership is shared. |
| Uncheck in **Manage apps** | Hides the card. Playback, routing, and group controls continue. |

## Save and switch presets

![Preset menu with Streaming checked, options for output, levels and knob response, and commands to rename or delete the preset.](docs/images/presets.png)

Select a preset in the dropdown to switch immediately. Applying a preset switches the Windows playback defaults for media, notifications, and calls. **Save \*** means you have unsaved changes. **Apply** uses the current edits without saving them. Discarding edits can leave live Windows settings in place.

| Menu item | What it controls |
| --- | --- |
| **Preset output** | Choose the device for the draft. Click **Apply** to switch playback, then **Save as…** to keep a second mix. |
| **Preset levels** | Include the output volume and mute, capture current app levels, or choose which apps get their saved levels back. |
| **Knob response** | Linear, Quadratic (default), or Cubic. This preference applies across presets. |
| **Stop active preset** | Stop setting levels on new sessions. Current playback continues. |
| **Rename preset…** / **Delete preset…** | Manage the checked preset. Renaming keeps unsaved edits. Deleting leaves playback in place. At least one preset must remain. |

**What survives a restart?** Sound Manager restores the wires from the first preset matching the current Windows playback device. If none matches, choose a preset manually. Click **Apply** to recall the full mix, including saved levels.

- Defaults keeps its own volume, mute, and destinations per preset. Apps that share these settings continue to follow the group when you save. A wire you drag to a specific device stays tied to that device.
- Saved app wires stay visible while idle. Extra copies resume when playback starts. Apps saved as **Off** stay disconnected in that preset.
- Microphone wires, gain, monitor level, and mute are saved per preset. Group layout and app visibility are shared across presets.

## Microphones

![Wave:3 input card showing the IN badge, Meter button, gain at 0 dB, peak meter and monitor knob.](docs/images/microphone.png)

**Check the signal.** Click **Meter** on an unconnected input to open it for live levels without sending audio anywhere. Click **Live** to stop. Right-click either button to enable or disable automatic metering for one microphone at startup. The microphone stays open while minimized.

**Listen through headphones.** Drag the input to your headphones and confirm. Start with a low monitor level to avoid feedback. Shift-drag to add another destination. The knob controls all monitor feeds from that input.

**Set gain.** Drag **Gain** or scroll in 1 dB steps from −24 to +24 dB. Right-click to reset to 0 dB. Gain affects the meter and monitor feeds before the knob. It leaves the Windows recording level unchanged. Reduce gain if peaks stay in the red.

> [!IMPORTANT]
> Saved microphone wires reopen automatically on preset recall and matching startup, including wires to Stream. **Stop live inputs** closes meters and monitors temporarily. To remove a send permanently, click **−** on its wire and **Save**. Right-click the input card to disconnect all its outputs.

## Manage apps and groups

Use **Manage apps** to pick a running app or enter a process name such as `Spotify.exe`. Click **Add**, then **Done** to keep it visible while idle. Uncheck an app to hide it, or choose **Show all**. Hidden apps keep playing and still respond to group controls. Sessions with the same process name share a setting.

![Pinned Defaults at 15% above an expanded Game and chat group. WoW is at 58% and Discord at 72%.](docs/images/group.png)

Use a custom group to keep different member volumes in proportion. Click **+ Group**, name the group, select at least two sources, and click **Create group**. Click its name to expand or collapse it. Use **Edit** to change membership, rename, or ungroup.

- The group knob shows the highest member setting and scales the others proportionally. In this example, lowering the group keeps the WoW knob below the Discord knob. The meter shows the strongest peak.
- Group mute remembers which members were already muted. Grouping alone never opens a microphone.
- Drag the group connector to route its members together. Removing a group wire affects every member connected to that output. Expand the group to change just one member.

## Stream to OBS or Discord

To recreate the game-only stream shown above, keep your headphones as the playback device and send a copy of the game through [VB-CABLE](https://vb-audio.com/Cable/).

1. Click **+ Stream** for setup instructions if the cable is missing. After installing the driver, restart Windows if needed and click **Refresh**.
2. Click **Stream…** to locate **Stream · VB-CABLE**. If the game is inside Defaults, expand the group and drag the game itself onto Stream. Stream automatically adds a copy, so the headphone wire stays connected.
3. In OBS, Discord, or another receiving app, select **CABLE Output (VB-Audio Virtual Cable)** as the recording input.
4. Check the receiving app’s meter, then click **Save** in Sound Manager. Keep Sound Manager running or minimized.

> [!IMPORTANT]
> Connecting **Defaults** to Stream can share audio from future apps, including private notifications played by those apps. Windows **System sounds** stays on its notification device and never goes to Stream or extra outputs.

Every app listening to **CABLE Output** receives the same mix. Leave the receiving app out of its own mix to prevent echo. Add a microphone wire to Stream only if you want those listeners to hear it.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| A wire moved but the sound didn’t | An amber **!** means Windows still reports the old output. Hover over the source, restart playback, and check **Windows mixer** and the app’s own output setting. |
| An app is idle or missing | Expand **Defaults** and any custom groups. Start playback and click **Refresh**. Windows must expose an audio session before live metering and volume changes work. Check **Manage apps** for hidden entries. |
| An app is silent after restarting | Check for **Off**. Drag the app to an output or click **×** to rejoin Defaults, then **Save**. |
| A saved device is missing | Reconnect it and click **Refresh**. Sound Manager matches exact device IDs. If the device was reinstalled with a new ID, reconnect the wire and save. |
| A second output is silent or delayed | App copies require Windows process loopback support, available on Windows 11. Protected or exclusive audio may be silent. Wireless latency and independent device clocks can cause delay. |
| Extra outputs stop after Exit | Keep Sound Manager running in the tray for copies, microphone monitoring, and level changes on new sessions. Windows retains device settings and app assignments after exit. |

## Files and development

To build the per-user installer, run `.\package.cmd` with Inno Setup 6 on your PATH or set the `ISCC` environment variable to the full path of `ISCC.exe`. This builds the mixer and produces `SoundManagerSetup.exe`. Pass `--tray` to the mixer to launch in the background.

Sound Manager stores presets in `%LOCALAPPDATA%\Sound Manager\Presets.xml`. The previous save is in `Presets.xml.bak`. Audio is processed live and never written to disk.

Run `.\test.cmd` for simulated mix checks, silent Windows routing and loopback tests, layout checks, and preset round trips. Choose **Exit Sound Manager** from the tray first so its live Defaults settings don’t override the test sessions. The hardware tests expect the configured playback devices to be available. They use temporary presets and a silent test app.

Windows Core Audio handles session levels. Switching playback devices uses the undocumented Windows `IPolicyConfig` interface. Device and session changes happen separately, so a failed change can leave earlier adjustments in place.

The screenshots show the Windows interface with example routes and simulated meter levels.
