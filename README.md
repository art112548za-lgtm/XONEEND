# XONE UNCROWNED KINGS v3

Monochrome WPF (.NET 8) Windows optimization suite with animated background, Thai/English UI and system-tray mode.

Pages: Dashboard · PC Tweaks (10) · Network (5) · System Tools (9 + Junk Scanner) · Games (FiveM, Valorant, CS2, Minecraft, Roblox, Fortnite, Apex, LoL, Overwatch 2 + your own .exe) ·
Boost (close background apps, startup manager) · Profiles · Before/After Report · Hardware · Settings.

## Build
GitHub Actions (.github/workflows/build.yml) builds `XONE UNCROWNED KINGS.exe` (self-contained, win-x64, single file).
Or on Windows with the .NET 8 SDK: run `build.bat`.

## Safety
- Requires Administrator rights.
- Original values are saved to `%AppData%\XoneUncrownedKings\state.json` before any registry change.
- Every card has Revert; Settings > Restore defaults reverts everything.
- One-time actions (cleaning, network reset) cannot be reverted.
- Not included on purpose: disabling UAC, Defender, CPU vulnerability mitigations.

## Pop-up notifications
Every button reports its result with an animated toast (top right): a spinner while it works, then a check mark (success), a shake (error) or a warning. Batch actions show live progress ("7/22: ...") and lock the page until they finish.

## Health Check
The Health page reads the real values from this PC and compares them with what each active tweak should have set, so a setting reset by Windows Update shows as RESET with a one-click re-apply. A silent check also runs a few seconds after start-up.

## Startup
An animated splash (rising waves, glowing crown, rippling XONE letters) loads the app's data while it plays. Turn it off in Settings > Intro animation. It is skipped when the app starts minimized at sign-in.

## Banner animation
The Dashboard banner plays an animated black & white artwork (`Assets/hero.gif`, made for this app). Settings > Banner animation lets you choose your own anime GIF or MP4/WMV video (copied to %AppData%, never uploaded) or switch back to the built-in animated / static art. Prefer MP4 (H.264) for long or colourful clips; GIFs over 40 MB are refused.

## Customising
- Hero art: replace `Assets/hero.png` (about 1500x400) and rebuild.
- Background: Settings > Background (particles / still / your own MP4 or WMV video).
- Language: Settings > Language. Translations live in `Loc.cs`.
