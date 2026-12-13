# Sound Manager

Route Windows apps and microphones to speakers, headphones, or a stream. Drag wires to change the mix, watch the live meters, and save presets for different setups. Sound Manager runs independently of Wave Link.

![Sound Manager routing graph. Discord, system sounds and WoW feed the headphones. Spotify feeds the speakers. A second wire sends WoW to Stream.](docs/images/routing.png)

In this **Streaming** preset, you hear Discord and the game in your headphones. The audience gets only the game. Spotify plays through the speakers, and the microphone has no outgoing wire.

[Get started](#get-started) · [Routing](#route-audio) · [Presets](#save-and-switch-presets) · [Microphones](#microphones) · [Groups](#manage-apps-and-groups) · [Streaming](#stream-to-obs-or-discord) · [Troubleshooting](#troubleshooting)

## Get started

If you already have `SoundManager.exe`, open it. To build from source, download or clone this repository on Windows and run these commands in PowerShell from the project folder. The build uses the 64-bit .NET Framework 4.x compiler.

```powershell
.\build.cmd
.\SoundManager.exe
```

1. Start playback in an app. Find its card under **Sources** on the left. The segmented bar shows its peak level in dBFS.
2. Drag the round connector on the card to a device under **Outputs** on the right. The star marks the Windows default.
3. Drag the app knob up or down to balance it against other apps. The output knob changes the device’s master volume.
4. Click **Save as…** and give the mix a name. Use **Save** for later changes.

For a second mix, choose **Preset output** in the top dropdown, pick a different device, and click **Apply**. Adjust the wires, then use **Save as…** again to keep both mixes. Applying a preset changes the Windows defaults for media, notifications, and calls.

## Route audio

### Defaults

The **Defaults** card stays at the top of Sources as you scroll. Click its name to see the apps sharing its settings. Its meter shows the strongest peak among them.

![Expanded Defaults card with Browser and Music sharing 24% volume on desktop speakers. Discord has its own headphone route and the microphone stays disconnected.](docs/images/defaults.png)

- Drag **Defaults** to an output to route those apps together, including apps that start playing later. Shift-drag for another output. Right-click the card to return to the Windows default.
- **Auto** leaves existing app volumes alone until you adjust the knob. The knob sets a shared volume, and **Mute** controls mute independently. Use **Save** to remember these settings for this preset.
- For an exception, expand **Defaults** and adjust the individual app, or use **Manage apps → Add** to give it separate controls across presets. Apps with saved custom levels, device assignments, extra wires, or group membership stay separate. Hiding an app only changes visibility.
- Click **×** beside an app’s **Mute** button to return it to **Defaults**. This unpins it across presets. Click **Save** to keep the routing and level reset in this preset. Removing a group member also asks you to confirm the shared layout change.
- **System sounds** shares the Defaults knob, mute, and peak meter. Expand Defaults to adjust it separately. Click **×** beside its Mute button to return it to Defaults.
- Microphones stay separate until you connect them. A Stream wire on **Defaults** can send audio from future apps too, so give private apps their own controls first.

Sound Manager listens for new Windows playback sessions even while minimized. It applies the app’s own setting or the shared Defaults level as soon as Windows reports the session. A very short sound can start before that notification arrives.

### Wiring shortcuts

| To | Gesture |
| --- | --- |
| Move a source to one device | Drag to a physical output with **Add output** turned off. This replaces the source’s other wires. |
| Keep the first device and add another | Hold **Shift** while dragging, or turn on **+ Add output**. A **+** on a wire marks an extra destination. |
| Remove one connection | Hover over its wire and click the red **−**. |
| Return an app to the Windows default | Right-click its source card. |
| Fine-tune a level | Hold **Shift** while dragging a knob, or scroll over it. Choose **Knob response → Cubic** for finer control at low volumes. |
| See more cards | Scroll the source and output columns independently. Hover over a card to highlight its wires. |

![Hovering over the wire from WoW to Stream reveals a red minus. The separate wire to the headphones remains connected.](docs/images/remove-wire.png)

Clicking **−** here stops the game audio going to Stream. You’ll still hear it in the headphones.

If you remove an app’s primary connection, Sound Manager promotes another connected playback device when possible. A Stream copy needs a playback device.

**Removing an app’s last wire disconnects it, even while idle.** Sound Manager mutes its Windows sessions and keeps the card separate from Defaults. Click **Save** to keep it disconnected in this preset after a restart. Drag it to a playback device to reconnect, or click **×** to return it to Defaults. Windows may still list a device for a disconnected app.

**System sounds** uses the Windows notification device. When moving Defaults to a different playback device, choose **Yes** to move notifications too, **No** to move only apps, or **Cancel** to leave everything in place. Changing the Windows notification device may move games and media. The communications device stays unchanged. System sounds has one destination and is excluded from extra outputs and Stream.

## Save and switch presets

![Preset menu with Streaming checked, options for output, levels and knob response, and commands to rename or delete the preset.](docs/images/presets.png)

Select a preset in the dropdown to switch immediately. **Save \*** means you have unsaved changes. **Apply** uses the current edits without saving them. Discarding edits can leave live Windows settings in place.

| Menu item | What it controls |
| --- | --- |
| **Preset output** | The default playback device to use when you apply this mix. |
| **Preset levels** | Include the output volume and mute, capture current app levels, or choose which apps get their saved levels back. |
| **Knob response** | Linear, Quadratic (default), or Cubic. This preference applies across presets. |
| **Stop active preset** | Stop setting levels on new sessions. Current playback continues. |
| **Rename preset…** / **Delete preset…** | Manage the checked preset. Renaming keeps unsaved edits. Deleting leaves playback in place. At least one preset must remain. |

**What survives a restart?** Sound Manager restores the wires from the first preset matching the current Windows playback device. If none matches, choose a preset manually. Click **Apply** to recall the full mix, including saved levels.

- A wire you drag to a specific device stays tied to that device. When you save a visible app with one automatically detected playback destination, it follows the preset default if it was using the Windows default. Otherwise it keeps its device.
- Saved app wires stay visible while idle. Playback and extra copies resume when the app has an audio session.
- Microphone wires, gain, monitor level, and mute are saved per preset. Group layout and app visibility are shared across presets.

## Microphones

![Wave:3 input card showing the IN badge, Meter button, gain at plus 3 dB, peak meter and monitor knob.](docs/images/microphone.png)

**Check the signal.** Click **Meter** on an unconnected input to open it for live levels without sending audio anywhere. Click **Live** to stop. Right-click either button to enable or disable automatic metering for one microphone at startup. The microphone stays open while minimized.

**Listen through headphones.** Drag the input to your headphones and confirm. Start with a low monitor level to avoid feedback. Shift-drag to add another destination. The knob controls all monitor feeds from that input.

**Set gain.** Drag **Gain** or scroll in 1 dB steps from −24 to +24 dB. Right-click to reset to 0 dB. Gain affects the meter and monitor feeds before the knob. It leaves the Windows recording level unchanged. Reduce gain if peaks stay in the red.

> [!IMPORTANT]
> Saved microphone wires reopen automatically on preset recall and matching startup, including wires to Stream. **Stop live inputs** closes meters and monitors temporarily. To remove a send permanently, click **−** on its wire and **Save**. Right-click the input card to disconnect all its outputs.

## Manage apps and groups

Use **Manage apps** to pick a running app or enter a process name such as `Spotify.exe`. Click **Add**, then **Done** to keep it visible while idle. Uncheck an app to hide it, or choose **Show all**. Hidden apps keep playing and still respond to group controls. Sessions with the same process name share a setting.

![Expanded Game and chat group with a 72 percent group knob, WoW at 58 percent and Discord at 72 percent.](docs/images/group.png)

Click **+ Group**, name the group, select at least two sources, and click **Create group**. Click its name to expand or collapse it. Use **Edit** to change membership, rename, or ungroup.

- The group knob shows the highest member setting and scales the others proportionally. In this example, lowering the group keeps the WoW knob below the Discord knob. The meter shows the strongest peak.
- Group mute remembers which members were already muted. Grouping alone never opens a microphone.
- Drag the group connector to route its members together. Removing a group wire affects every member connected to that output. Expand the group to change just one member.

## Stream to OBS or Discord

To recreate the game-only stream shown above, keep your headphones as the playback device and send a copy of the game through [VB-CABLE](https://vb-audio.com/Cable/).

1. Click **+ Stream** for setup instructions if the cable is missing. After installing the driver, restart Windows if needed and click **Refresh**.
2. Click **Stream…** to locate **Stream · VB-CABLE**. Drag the game onto it. Stream automatically adds a copy, so the headphone wire stays connected.
3. In OBS, Discord, or another receiving app, select **CABLE Output (VB-Audio Virtual Cable)** as the recording input.
4. Check the receiving app’s meter, then click **Save** in Sound Manager. Keep Sound Manager running or minimized.

Every app listening to **CABLE Output** receives the same mix. Leave the receiving app out of its own mix to prevent echo. Add a microphone wire to Stream only if you want those listeners to hear it.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| A wire moved but the sound didn’t | An amber **!** means Windows still reports the old output. Hover over the source, restart playback, and check **Windows mixer** and the app’s own output setting. |
| An app is idle or missing | Start playback and click **Refresh**. Windows must expose an audio session before live metering and volume changes work. Check **Manage apps** for hidden entries. |
| A saved device is missing | Reconnect it and click **Refresh**. Sound Manager matches exact device IDs. If the device was reinstalled with a new ID, reconnect the wire and save. |
| A second output is silent or delayed | App copies require Windows process loopback support, available on Windows 11. Protected or exclusive audio may be silent. Wireless latency and independent device clocks can cause delay. |
| Extra outputs stop when the window closes | Keep Sound Manager open or minimized for copies, microphone monitoring, and level changes on new sessions. Windows retains device settings and app assignments after exit. |

## Files and development

Sound Manager stores presets in `%LOCALAPPDATA%\Sound Manager\Presets.xml`. The previous save is in `Presets.xml.bak`. Audio is processed live and never written to disk.

Run `.\test.cmd` for simulated mix checks, silent Windows routing and loopback tests, layout checks, and preset round trips. The hardware tests expect the configured playback devices to be available. They use temporary presets and a silent test app.

Windows Core Audio handles session levels. Switching playback devices uses the undocumented Windows `IPolicyConfig` interface. Device and session changes happen separately, so a failed change can leave earlier adjustments in place.

The screenshots show the Windows interface with example routes and simulated meter levels.
