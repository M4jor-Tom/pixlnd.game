# Pixlnd Expedition — candidate desktop build

Unzip the **entire** archive to a writable folder; keep the executable, `.pck` and
`data_*` folder together. Windows: open `pixlnd.exe`. Linux: `chmod +x pixlnd` then
`./pixlnd`. No Godot editor, .NET SDK or .NET runtime installation is needed.
Windows x64 / Linux x64 only; a desktop graphics driver with OpenGL 3.3 support is
required. Linux needs a glibc-based distribution and normal desktop libraries
(X11/Wayland, libGL, libfontconfig, libasound, libudev). NixOS needs its normal
foreign-executable loader/graphics environment; the archive is not NixOS-specific.

This is a candidate, **not an accepted release**. Native Windows has not been tested
on Windows. Full expedition, co-op reliability and frontend resume/menu acceptance
remain pending. Back up saves. Linux interactive checks have encountered startup and
snapshot-consumer timeouts, an out-of-range vendor approach, and native focus/shutdown
diagnostics. A confirmed owned-host shutdown deadlock is corrected in this build;
that does not resolve the other failures. Packaged two-player sale/cold-resume
qualification is still pending; these archives are useful test candidates, not a
verified trouble-free playthrough.

## Play with friends

- Select appearance, class, name and seed. Scroll to the launcher buttons.
  **Solo · NEW hero** starts a private dedicated child. **Host · NEW hero** starts
  one at the entered bind address and UDP port. The default bind is loopback;
  use your trusted LAN interface address or secure tunnel address for friends.
- Share your reachable IP/DNS and the selected UDP port (default **12345**).
  Friends enter these under **Join · NEW hero**. The host must stay running.
  Allow that selected UDP port only where appropriate for your trusted network;
  the game does not configure firewalls, port forwarding or NAT traversal.
- **ENet is unencrypted. Trusted LAN or secure tunnel only.** Never expose bearer
  credentials over the public Internet. Do not share private profile JSON/logs.
- WASD moves, mouse orbits, Shift sprints, Space jumps. M1 attacks, M2 blocks/charges,
  M3 dodges, E interacts, Q consumes, 1–4/R use purchased skills. B inventory,
  X skills, M overview, F1 help, Escape closes a panel or opens the live menu.

## Save and return

Escape → **Save now** waits for durable acknowledgement. The SAVE strip reports
committed revision/pending/error. **Save + Leave** or **Save + Quit** waits for
persistence and stops an owned child; leaving a Host disconnects its guests.
Do not force-kill while saving. If Escape closes a panel, press it again for menu.

The launcher displays the actual worlds and profiles folders. Defaults are under
`%APPDATA%/pixlnd-csharp` on Windows and
`~/.local/share/pixlnd-csharp` on Linux (XDG overrides apply).
Back up **worlds and profiles together privately**. No legacy saves are imported.
A lost capability loses automatic reconnect access; restore a trusted backup.
Corrupt/unavailable profiles produce errors, not replacement heroes.

Restart a local world with **Start local world + Resume selected hero**, using the
same world folder, bind and port. Guests use **Resume at saved address** after the
host restarts. Saved dropdown entries bind exact endpoint/world/hero; a seed alone
does not identify a world. Rejoining a stopped host fails until it is restarted.

## Integrity

Compare the archive SHA256 with its adjacent `.zip.sha256` before extraction.
Linux: `sha256sum -c pixlnd-linux-x64.zip.sha256`. Windows PowerShell:
`Get-FileHash .\pixlnd-win-x64.zip -Algorithm SHA256`.
Inside the extracted folder `SHA256SUMS` lists every payload file; Linux can run
`sha256sum -c SHA256SUMS`. `manifest.json` records target/toolchain/domain hashes.
Checksums establish integrity, not a signature or gameplay/platform acceptance.

## Rebuild from checkout (developers only)

Use the locked project shell / SDK 8.0.427 / Godot .NET 4.7.2. Preparation downloads
public integrity-pinned matching templates into ignored `build/csharp/cache`:
`python3 scripts/prepare_csharp_export.py`. Then export each target separately:
`bash scripts/export_csharp.sh --target linux-x64 --output build/csharp/linux-x64`
(or `win-x64`). Output must be fresh. No upload/publication occurs.
Each export runs serially in its own 2 GiB, zero-swap, 240-second service with a
225-second payload and cleanup/owner margins; do not run the legacy full gate.
The manual artifact-only workflow retains per-OS candidates, not release acceptance.
