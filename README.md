# Sound Manager

Run SoundManager.exe on Windows. Wave Link is not required.

## Multiple outputs

**System sounds** shows the Windows notification output even between alerts. Drag normally to another output and confirm the Windows default change. This can move games and media apps using the default. The drag leaves the communications role alone. Each destination has its own notification volume and mute. If Windows links notifications and media, **Save** keeps the new playback device in the preset. Applying a preset still switches all playback roles. System sounds supports one destination and cannot be mirrored with Shift-drag.

Each recording input has a **Gain** control from −24 to +24 dB. Drag it up or down, scroll in 1 dB steps, or right-click it to reset to 0 dB. Click **Save** to keep each input's gain in the preset. Gain affects the routing meter and all monitored outputs before the listening volume knob. It leaves Windows recording levels, other apps and the detailed waveform unchanged. Start at 0 dB and reduce gain if peaks stay in the red.

Hover over a wire and click **−** to remove just that destination. On a collapsed group this affects every member connected to that output. Removing a primary app output promotes another connected output. Some apps need playback restarted before they move. Removing the last live app wire mutes the app and hides the wire until you unmute, reconnect or reload a preset. Windows retains the playback assignment. Saving the preset saves the mute setting. Removing the last input wire stops monitoring.

Drag normally to move an app, input or group to a single output. Hold **Shift** while dragging to add another destination without replacing the first one. Alternatively, turn on **+ Add output** above the output column and drag normally. The button stays highlighted until you turn it off. Repeat on the same extra output to remove just that connection. A **+** marks an additional cable. To keep only one destination, turn off Add output and drag to that destination without Shift.

Windows handles the primary app route. Sound Manager uses Windows process loopback to copy that app’s audio to additional outputs, without writing it to disk. Keep the app open or minimized. Click **Save** to include extra app outputs in the preset and **Apply** to restore them. Idle apps wait until they play. Input monitoring requires confirmation and is never reopened automatically. All monitored destinations share the input knob. Use each output's master knob for its overall level.

Mirroring requires Windows 11 or a Windows build supporting process loopback. Protected audio or exclusive streams may be silent. Different device clocks, processing and wireless latency can cause delay or echo. This is live monitoring, not sample-synchronized playback. System sounds use the Windows default.

## Groups

Click **+ Group** beside the source counts. Name the group, check two or more sources and choose **Create group**. Click **Save** to keep the layout in the current preset. Each source belongs to at most one group per preset. Mixed groups appear once in the combined source list. To add a closed app that is missing from the list, add its process name in Preset mixer first.

- Click a group name to expand or collapse it. Use **Edit** to rename it, change membership or ungroup. Ungrouping leaves playback and routing intact.
- The group knob shows the highest member knob position and scales the other members proportionally. The meter shows the strongest member peak. Group mute remembers which members were already muted. Expand the group to adjust individual levels and connections.
- Drag the group connector to route members to one output. Right-click it to reset app assignments and disconnect input monitors. System sounds follow the Windows default. Disconnected inputs are skipped. Shift-drag adds an output across the group. Expand the group to change one member.
- Grouping by itself never opens a microphone. When routing a group with inputs, confirm monitoring, choose No to route only apps, or cancel. Only currently monitored inputs respond to the group knob and mute. This controls the monitor feed, not the microphone sent to calls or recordings.

## Quick presets

Choose a preset from the top dropdown to load it and switch playback immediately. Save writes your edits to the selected preset. Save as creates a named copy. Apply recalls the current draft without saving. An asterisk marks unsaved changes. When switching with edits, choose whether to save, discard or cancel. Live audio changes can persist even when the draft is discarded.

Use **Rename preset…** or **Delete preset…** at the bottom of the dropdown for the checked preset. Rename saves the new name immediately and keeps mix edits unsaved. Delete asks for confirmation, discards the selected draft and leaves playback in place. Deleting the active preset stops automatic adjustments for new sessions. The last preset cannot be deleted. Both actions are also available in Preset mixer.

The graph saves app connections you explicitly drag, per-app volume and mute edits, and output knobs you adjust. Other live Windows routes are not captured automatically. Switching away from a managed route during a session returns the app to Windows default unless the next preset specifies a destination. Idle apps wait for playback. Input monitoring remains session-only. Open Preset mixer to change the main playback device, manage the app list or delete a preset.

## Routing view

Sound Manager opens on a graph of Windows playback sessions. The left column combines apps and recording inputs marked **IN**. Detected apps stay listed when idle for the rest of the session. Source cards shrink to fit and scroll when necessary. Playback devices are on the right. The star marks the Windows multimedia default. Scroll each column independently, maximize for more rows, and hover over a node for details. Elgato virtual outputs are excluded from destination lists.

- Drag an app's round connector onto an output card. Windows saves that app assignment across launches, including its communications role. Right-click an active app to return it to Windows default. An idle app waits for playback while Sound Manager stays open. Right-click to cancel a pending drag.
- Wires show selected destinations immediately. Windows receives the assignment on drop for active apps and paused apps with an audio session. If no session exists, Sound Manager applies it when playback starts. An amber **!** means Windows still reports playback on another output. Hover over the app to see where, then restart playback if necessary.
- Drag a knob up or down, hold Shift for finer steps, or use the wheel over the knob. The segmented meters show the strongest session peak per app in dBFS, with a short peak hold. Output knobs control device master volume. App knobs use the curve selected in Preset mixer.
- Click **Meter** on an unrouted input to open it for live levels without sending sound to an output. Click **Live** to stop for this session. Right-click either button to select one microphone for automatic metering at startup or disable it. This device preference is local to your Windows account and independent of presets. A live meter keeps the mic open while minimized. Windows may show its microphone indicator. Audio is never saved.
- Drag a recording device to a physical output and confirm to start live monitoring. Use headphones to prevent feedback. Shift-drag to monitor on additional devices. The knob controls the monitor feed only. Right-click the source to disconnect monitoring. **Stop live inputs** closes all routing meters and monitors for this session. Detailed waveforms in Preset mixer are controlled separately. Monitoring continues while minimized or editing presets and ends on disconnect or exit. Playback monitoring is never restored automatically.
- Open Preset mixer for preset editing, master recall, detailed input waveforms and app curves. Use Routing to return. Saved app connections use Windows per-app pins. An explicit pin can override a default-device change.

## Master output

The app initially selects the first preset matching the current Windows playback device when possible. The master strip always controls the device shown in Playback output, even when a different device is playing. Its meter shows the signal on that device. Moving the slider or toggling Mute immediately changes Windows device volume or mute without altering app levels. The display follows changes from Windows and volume keys.

Check Include in preset to copy the current master volume and mute into the draft, then Save. With the box checked, live edits in Sound Manager also update the draft. External volume changes update the live display only. The text beside the checkbox shows what Apply will restore. Selecting another device clears the draft master setting. Existing presets leave device levels alone unless you opt in. Master settings are applied once before switching output, so if switching fails the selected device may retain its new level.

## App slider curve

Choose a Curve above the app list. Quadratic is the default. The percentage beside each slider shows its position. With Quadratic, 1% gives 0.01% gain, 10% gives 1% gain and 50% gives 25% gain. Cubic gives even finer control at low levels. Linear restores the original response. Use the arrow keys on a focused slider to move one step.

Changing the curve preserves the actual levels and updates the displayed positions. The choice is remembered in Presets.xml.curve. Presets store actual gain, including fractional percentages, so a previously saved 25% gain displays as 50% on the quadratic slider. Master output is unchanged.

## Live app controls

Move an app slider or toggle Mute to change matching live sessions immediately, including sessions playing through another output. Moving a slider preserves mute. Toggling mute preserves volume. Unchecked rows follow the first active session detected. A live edit checks the row and updates the draft. Save to keep it. Closing or discarding a draft does not undo live changes.

If no active session matches, Sound Manager tries existing idle sessions on the selected output. If the app has no session yet, apply the preset to watch for playback on that device. When editing the running preset on the same output, live edits also update the levels used when the app restarts.

## First use

1. Check your physical output volume before switching. Master volume and mute are live controls for the selected output. Select Speakers (Audioengine 2+) or Headphones (BTD 600). Use Refresh after reconnecting a device.
2. Choose Apply preset to change the Windows playback defaults for media, system audio and calls. Starter profiles leave all app levels untouched until you check a row or adjust its controls.
3. If audio still goes to Wave Link, open Windows mixer and choose Default for each affected app’s output. Check the app’s own output setting too, especially Discord. Restart playback if needed. If leaving Wave Link, select a physical mic in Windows and your calling apps before closing Wave Link. Sound Manager does not change recording devices.
4. Play audio, then choose Capture from output to copy available session levels and mutes into the draft. This includes idle sessions. Check the list before applying. You can also add a process name from Task Manager’s Details tab. For example, add Spotify.exe. A new entry starts at 70% gain until a session is detected or you adjust it. Uncheck any apps you want left alone.
5. Save keeps your edits. A new name creates a copy. Apply preset uses the current draft immediately, including unsaved edits. Select a different preset and click Apply preset to switch again.

Keep Sound Manager open so it can apply the mix to new sessions every 1.5 seconds. Audio may start before the first check. Stop preset or close the window to stop monitoring. Existing Windows settings remain in effect. To revert, select your previous output in Windows and restore the levels you prefer. Changing the Windows default externally stops monitoring.

## Scope

Each preset has one default playback device and can include additional destinations per app. All sessions with the same process name share one setting. Capture uses the first session per process name. Separate browser tabs, virtual inputs, microphone processing and separate per-destination mixes are outside this version. The active label identifies the last applied draft. Live app controls update the matching running preset. Apply again for other draft changes.

Presets are stored in %LOCALAPPDATA%\Sound Manager\Presets.xml after the first save. The preceding save is kept as Presets.xml.bak. No installer, network access or startup service is required.

## Development

Run build.cmd to compile using the Windows .NET Framework 4.x compiler. Run test.cmd for a silent two-output loopback and recall test, simulated control tests and a silent slider and drag test that adjusts only its own session and restores its default route, plus a read-only audio capture and temporary-file roundtrip check on the two configured devices. Windows Core Audio handles session levels. Default playback selection uses the undocumented Windows IPolicyConfig interface, which may change with OS updates. Switching and session writes are separate operations. If a write fails, earlier changes can remain applied.

## Live activity

The Inputs panel scrolls through all connected Windows recording endpoints, including virtual mixes. Each strip displays about five seconds of peak history. Some Windows meters stay flat until an app opens the device. Check Show detailed waveform to open that input in shared mode and display the positive and negative sample extremes across all channels. This can activate a headset microphone and change Bluetooth playback quality. Windows microphone access must be enabled. No audio is saved or transmitted.

Uncheck the box, click Refresh, or exit to close the input. Minimizing keeps enabled inputs open. Stop preset only stops automatic app level changes. Refresh also detects connected or disconnected devices.

Playback excludes Elgato virtual channels. Green names indicate open streams. The trace shows actual signal. App strips show the strongest matching live session across all outputs. Idle means no active matching session meter was found. Preset volume changes and Capture from output still use only the selected device. Switch to Inputs for microphones. Detailed input streams remain open when switching tabs. Teal shows activity and orange marks peaks at or above 98 percent of full scale. Quiet signals are visually enlarged.


## Moving apps from Wave Link

Quit Wave Link before switching. It can restore its own Windows app assignments while running. Select a preset and click Apply preset. Apps already using Windows Default follow the new device. If an app stays on an Elgato virtual channel, start playback, check its app row, review its level and mute setting, then select the one-time reset option and apply again. This removes Elgato output pins for checked running processes, including calls if pinned to Elgato. The change persists after closing Sound Manager. Use Windows mixer to reassign an app manually. The reset uses the Windows 11 internal audio policy interface. Other device pins and app-specific output settings may still require selecting Default in the app. The status line flags active streams on other devices, which can include silent sessions.
