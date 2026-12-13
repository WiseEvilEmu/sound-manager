# Sound Manager

Run SoundManager.exe on Windows. Wave Link is not required.

## Stream to OBS or Discord

With [VB-CABLE](https://vb-audio.com/Cable/) installed, click **Stream…** to locate the **Stream · VB-CABLE** output. If it is missing, **+ Stream** opens setup instructions. Drag an app, group or input to Stream to send a copy while keeping its existing playback. Select **CABLE Output (VB-Audio Virtual Cable)** as the recording input in the receiving app. Any app listening to this cable receives the same mix. Avoid sending the receiver back into its own mix.

Keep Sound Manager running. Use **−** on the Stream wire to stop a send. An app needs a playback output to copy from. App sends can be saved with presets. Saved microphone sends reconnect automatically, including sends to Stream. Any app listening to CABLE Output can receive them. The cable return and alternate 16-channel endpoint stay out of the graph. Keep physical devices as your Windows defaults.

## Multiple outputs

**System sounds** shows the Windows notification output even between alerts. Drag normally to another output and confirm the Windows default change. This can move games and media apps using the default. The drag leaves the communications role alone. Each destination has its own notification volume and mute. If Windows links notifications and media, **Save** keeps the new playback device in the preset. Applying a preset still switches all playback roles. System sounds supports one destination and cannot be mirrored with Shift-drag.

Each recording input has a **Gain** control from −24 to +24 dB. Drag it up or down, scroll in 1 dB steps, or right-click it to reset to 0 dB. Click **Save** to keep each input's gain in the preset. Gain affects the routing meter and all monitored outputs before the listening volume knob. It leaves Windows recording levels and other apps unchanged. Start at 0 dB and reduce gain if peaks stay in the red.

Hover over a wire and click **−** to remove just that destination. On a collapsed group this affects every member connected to that output. Removing a primary app output promotes another connected output. Some apps need playback restarted before they move. Removing the last live app wire mutes the app and hides the wire until you unmute, reconnect or reload a preset. Windows retains the playback assignment. Saving the preset saves the mute setting. Removing the last input wire stops monitoring.

Drag normally to move an app, input or group to a single output. Hold **Shift** while dragging to add another destination without replacing the first one. Alternatively, turn on **+ Add output** above the output column and drag normally. The button stays highlighted until you turn it off. Repeat on the same extra output to remove just that connection. A **+** marks an additional cable. To keep only one destination, turn off Add output and drag to that destination without Shift.

Windows handles the primary app route. Sound Manager uses Windows process loopback to copy that app’s audio to additional outputs, without writing it to disk. Keep the app open or minimized. Click **Save** to include extra app outputs in the preset and **Apply** to restore them. Idle apps wait until they play. Confirm new microphone connections before monitoring. All monitored destinations share the input knob. Use each output's master knob for its overall level.

Mirroring requires Windows 11 or a Windows build supporting process loopback. Protected audio or exclusive streams may be silent. Different device clocks, processing and wireless latency can cause delay or echo. This is live monitoring, not sample-synchronized playback. System sounds use the Windows default.

## Manage apps

Click **Manage apps** beside Sources. Pick a running window or type a process name such as **ChatGPT.exe**, then click **Add** and **Done**. Added apps stay visible when idle. A new node can only show a signal or change live volume when Windows exposes an audio session under that name.

Uncheck an app to hide it, check it again to restore it, or choose **Show all**. **Done** remembers the list across presets and restarts. **Cancel** discards list edits. Hiding leaves playback, routing and group controls intact. Newly detected apps still appear automatically.

## Groups

Click **+ Group** beside **Manage apps**. Name the group, check two or more sources and choose **Create group**. Group names, order, membership and expansion are saved automatically across every preset. Each source belongs to at most one group. Volume, mute, input gain and app routing remain specific to the preset. Click **Save** to keep those audio edits.

- Click a group name to expand or collapse it. Use **Edit** to rename it, change membership or ungroup. Ungrouping leaves playback and routing intact.
- The group knob shows the highest member knob position and scales the other members proportionally. The meter shows the strongest member peak. Group mute remembers which members were already muted. Expand the group to adjust individual levels and connections.
- Drag the group connector to route members to one output. Right-click it to reset app assignments and disconnect input monitors. System sounds follow the Windows default. Disconnected inputs are skipped. Shift-drag adds an output across the group. Expand the group to change one member.
- Grouping by itself never opens a microphone. When routing a group with inputs, confirm monitoring, choose No to route only apps, or cancel. Only currently monitored inputs respond to the group knob and mute. This controls the monitor feed, not the microphone sent to calls or recordings.

## Quick presets

Choose a preset from the top dropdown to load it and switch playback immediately. Save writes your edits to the selected preset. Save as creates a named copy. Apply recalls the current draft without saving. An asterisk marks unsaved changes. When switching with edits, choose whether to save, discard or cancel. Live audio changes can persist even when the draft is discarded.

Use **Rename preset…** or **Delete preset…** at the bottom of the dropdown for the checked preset. Rename saves the new name immediately and keeps mix edits unsaved. Delete asks for confirmation, discards the selected draft and leaves playback in place. Deleting the active preset stops automatic adjustments for new sessions. The last preset cannot be deleted.

Click **Save** after editing connections, volume or mute. Dragged app wires keep the exact device. Save also captures visible apps with a single Windows playback destination. Apps on the Windows default follow the preset default, while apps on another device keep that destination. Saved wires stay visible while idle. Extra outputs, including Stream, resume when playback starts. Group membership is shared, and each preset stores the individual members’ connections.

## Microphone recall

On startup, the first preset matching the current Windows playback device restores its app wires and microphone destinations, including Stream, with the stored microphone monitor level, mute and gain. If no preset matches, select the desired preset. Reconnect missing devices and click **Refresh**. For older presets, save once with the desired app wires visible and reconnect any missing microphone wires before saving. Loading a preset with no microphone connections stops those sends. A live meter alone does not send audio.

Sound Manager uses exact device IDs. If an input or output is unavailable, reconnect it and click **Refresh** to retry. No substitute is selected. **Stop live inputs** temporarily closes monitoring until **Apply**, a preset change or restart. To remove a connection permanently, click **−** on the wire or right-click the input to disconnect all of its outputs, then save.

- **Preset output** selects the device for the draft. Choose **Apply** to switch the Windows playback defaults for media, notifications and calls.
- **Preset levels** lets you include the current output volume and mute, capture session levels from the selected device, and check which apps should have their levels restored. Use **Save** to keep changes.
- **Knob response** changes the control curve. Quadratic is the default. Cubic gives finer control near zero. The setting is stored in Presets.xml.curve.
- **Stop active preset** stops applying levels to new sessions. Current playback stays in place.

## Routing view

Sound Manager opens on a graph of Windows playback sessions. The left column combines apps and recording inputs marked **IN**. Detected apps stay listed when idle for the rest of the session. Source cards shrink to fit and scroll when necessary. Playback devices are on the right. The star marks the Windows multimedia default. Scroll each column independently, maximize for more rows, and hover over a node for details. Elgato virtual outputs are excluded from destination lists.

- Drag an app's round connector onto an output card. Windows saves that app assignment across launches, including its communications role. Right-click an active app to return it to Windows default. An idle app waits for playback while Sound Manager stays open. Right-click to cancel a pending drag.
- Wires show selected destinations immediately. Windows receives the assignment on drop for active apps and paused apps with an audio session. If no session exists, Sound Manager applies it when playback starts. An amber **!** means Windows still reports playback on another output. Hover over the app to see where, then restart playback if necessary.
- Drag a knob up or down, hold Shift for finer steps, or use the wheel over the knob. The segmented meters show the strongest session peak per app in dBFS, with a short peak hold. Output knobs control device master volume. The preset dropdown controls knob response.
- Click **Meter** on an unrouted input to open it for live levels without sending sound to an output. Click **Live** to stop for this session. Right-click either button to select one microphone for automatic metering at startup or disable it. This device preference is local to your Windows account and independent of presets. A live meter keeps the mic open while minimized. Windows may show its microphone indicator. Audio is never saved.
- Drag a recording device to a physical output and confirm to start live monitoring. Use headphones to prevent feedback. Shift-drag to monitor on additional devices. The knob controls the monitor feed only. Right-click the source to disconnect monitoring. **Stop live inputs** closes all routing meters and monitors for this session. Monitoring continues while minimized or editing presets and ends on disconnect or exit. Saved connections resume on preset recall.
- **Windows mixer** opens Windows volume settings. If an app stays on a previous device, check its output assignment there and in the app itself.

## Playback and storage

Output knobs control device master levels. Sound Manager remembers edits per device. External volume changes update the display only. Each preset has one default playback device and can include additional destinations per app. App sessions with the same process name share a setting.

Keep Sound Manager open to apply saved levels to new sessions. Closing the app stops monitoring and extra output copies. Windows device settings and app assignments remain in place.

Presets are stored in %LOCALAPPDATA%\Sound Manager\Presets.xml after the first save. The preceding save is kept as Presets.xml.bak. No installer, network access or startup service is required.

## Development

Run build.cmd to compile using the Windows .NET Framework 4.x compiler. Run test.cmd for a silent two-output loopback and recall test, simulated control tests and a silent knob and drag test that adjusts only its own session and restores its default route, plus a read-only audio capture and temporary-file roundtrip check on the two configured devices. Windows Core Audio handles session levels. Default playback selection uses the undocumented Windows IPolicyConfig interface, which may change with OS updates. Switching and session writes are separate operations. If a write fails, earlier changes can remain applied.
