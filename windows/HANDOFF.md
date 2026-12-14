# Handoff — continuing AZ Itqan for Windows on a Windows PC

Read this first (Claude on Windows). The owner is Abdelrahman Ahmed (AZ Creative).

> **Current job (2026-12-14): [UPDATE-1.7.0.md](UPDATE-1.7.0.md)** — bring Windows level with Mac 1.7.0. The "State" section below is older.

## How to work with the owner
- **Always reply in Egyptian Arabic, in Arabic script** (never Franco, never English unless asked).
- Talk and **show before applying** big changes (mockups/screenshots), then build.
- Keep it **light on the device** (≈0% CPU idle). No tiled background patterns.
- Wording: future = «إن شاء الله / بإذن الله», achieved = «ما شاء الله / الحمد لله».
- Religious text: Quran verbatim (from the shared content), hadith with sources — never invent.
- Credits matter: use cheaper models/agents for routine work.

## Where things are
- Repo: `github.com/abdostudio/az-itqan`. Mac app = repo root (`Sources/AZSalah/*.swift` is the **source of truth** for behaviour, wording and timings). Windows app = `windows/`.
- `windows/WINDOWS_SPEC.md` — the full feature/design spec. `windows/TESTING.md` — what to test.
- `windows/src/` — C# / WPF on **.NET Framework 4.8**, UI built in code (no XAML). Core/ = calc, engine, storage; UI/ = island, lock screen, windows.
- `windows/shared/` — content JSON exported from the Mac app (`AZSalah --export windows/shared`, Mac only). Don't edit by hand; ask the owner to re-export on the Mac if content changes.
- `REQUIREMENTS.md` (repo root) — the full checklist of what the owner asked for.

## Build / run on Windows
1. Install Git and the .NET SDK 8 (`winget install Microsoft.DotNet.SDK.8`). .NET Framework 4.8 is already in Windows 10/11.
2. `git clone https://github.com/abdostudio/az-itqan` then `cd az-itqan\windows`
3. `dotnet build src\AZItqan.csproj -c Release` → `src\bin\Release\net48\AZ Itqan.exe` — run it directly to test.
4. Logs/settings: `%APPDATA%\AZ Itqan\`.

## State (2026-12-01)
- Windows 1.6.0 was built on the Mac (it compiled, prayer times verified to the minute vs the Mac for Cairo/London/Oslo/NY/Jakarta/Casablanca/Istanbul) but **had never run on Windows**. The owner tried it: **many errors** → the Windows files were removed from the GitHub release. Mac 1.6.0 is released and fine — don't touch the Mac release files.
- First job here: run it, collect every error (screens, logs, crashes), fix them all, then test again with the owner.
- Known gaps vs Mac: drop-from-notch animation is approximate (no gooey), island on primary screen only, no GPS, no story cards, exe unsigned (SmartScreen warning), jama'ah mini-steps are text only.
- Riskiest areas: transparent click-through island + DPI (125%/150%) + multi-monitor; lock screen keyboard hook and multi-monitor cover; m4a playback via MediaPlayer; fonts folder next to the exe; the self-update `update.cmd`; IANA→Windows time zones (`Core/TzMap.cs`).

## Releasing (when it's good)
- Mac latest is **1.6.1** (2026-12-01), tag `v1.6.1`, files: `AZ-Itqan-1.6.1-Mac-Download.dmg`, `AZ-Itqan-1.6.1-update-only.zip`, `version.json`, `appcast.xml`. Never remove or rename these.
- `windows/release-windows.sh <ver> "notes"` (use Git Bash) → `dist/AZ-Itqan-<ver>-Windows.zip` + `dist/version-windows.json`. Name the download clearly (e.g. `AZ-Itqan-<ver>-Windows-Download.zip`) and update the URL inside `version-windows.json` to match.
- Add them to the **latest** release (Edit, next to the Mac files). The app reads `releases/latest/download/version-windows.json`, so every later Mac release must carry the Windows files too (or Windows update checks will 404).
- Test on this PC before publishing. Always give the owner: upload link, tag, title, files, and an Arabic + English "what's new".
- Never put signing keys, tokens or passwords in the repo.
