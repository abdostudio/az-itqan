# AZ Itqan for Windows — build spec

Goal: a Windows version that looks and behaves like the macOS app in `../AZ-Salah` (the source of truth — read its Swift files for exact behaviour, wording and timings). Arabic first (RTL), with English and a Saudi dialect. Light on CPU/RAM. Built entirely on this Mac.

## Tech (fixed)
- **C# / WPF on .NET Framework 4.8** (preinstalled on Windows 10/11 → tiny exe, nothing to install). WinForms only for `NotifyIcon` (tray).
- Build on the Mac: `~/.local/dotnet/dotnet build -c Release` with a csproj like `probe48/Probe48.csproj` (`net48`, `UseWPF`, `UseWindowsForms`, `EnableWindowsTargeting`, `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3, `LangVersion latest`). It already builds here.
- NuGet allowed only if net48-compatible and small (e.g. `QRCoder` for the buddy QR). No Electron, no WebView.
- Project folder: `AZ-Itqan-Windows/src/` (one csproj `AZItqan.csproj`, assembly name `AZ Itqan`, icon from `../AZ-Salah/Resources/icon-1024.png` converted to .ico).

## Shared content (do not retype)
`AZ-Itqan-Windows/shared/` — exported from the Mac app with `AZSalah --export`:
- `content.json`: motivation (general, byPrayer, friday, headlines), adhkar (reminders, dhikr, duas, tasbih), palestine, ummah, postPrayer (core/extras/tahlil10/fajrDua), morningEvening, rahim (hadith, ideas), prayerGuide (12 tips), buddy messages/motivation, shortSurahs, hijriMonths.
- `cities.json` (298 cities: id, name, nameEn, country, countryEn, lat, lng, tz (IANA), method).
- `strings.en.json`, `strings.sa.json`: Arabic(Egyptian) → English / Saudi. `tr(s)` = lookup else s. `%@` = positional placeholder (convert to `{0}` style at runtime, in order).
Embed these as resources. Adhan audio: `../AZ-Salah/Resources/adhan/*.m4a` (play with WPF `MediaPlayer`; ship next to the exe). Quran font: `../AZ-Salah/Resources/fonts/AmiriQuran.ttf` (OFL; embed + use for Quran text). UI font: Segoe UI (has Arabic). IANA → Windows time zones: map via a small table for the cities' zones (or use TimeZoneInfo with a converter table).

## Port exactly from Swift
- `PrayerCalculator.swift` → prayer times (16 methods, Asr school, high-latitude rules, per-prayer minute offsets, Hijri via `UmAlQuraCalendar` + day adjust). Verify Cairo 2026-11-30 matches `AZSalah --print-times cairo 2026-11-30`.
- `PrayerEngine.swift` → next prayer, fuel (1 − progress; empty after adhan until "prayed"), events: pre-alert, adhan, fasting (Content.swift `Fasting.status/tomorrowPhrase`), sleep reminder, hifz (daily after Asr), umrah (Friday after Dhuhr), sadaqa, rahim, nafl (duha/qiyam), ramadan, periodic dhikr.
- `Content.swift` `Rotator` (no repeats, persisted).

## Look (AZ identity — match the Mac screenshots in `../AZ-Salah` snapshots)
Colours: night #050B24, navy #061230, indigo #24308A, royal #004ACC, lime #D4FF24, gold #E9C46A, muted #A9B5D6. Deep navy gradients, black island, lime accents, gold for religious highlights. No tiled patterns (except none). Rounded, soft, premium. RTL in Arabic (`FlowDirection.RightToLeft`), text boxes typing from the right.

## Windows / features (all)
1. **Notch island** — borderless, transparent, topmost, `ShowInTaskbar=false`, top-centre of the primary screen (option: all screens). Click-through except over the visible island (WS_EX_TRANSPARENT toggling). Black shape with concave top shoulders (curve into the top edge). Idle: small pill with next prayer + countdown + a thin "fuel" line (lime→gold→coral as it empties). Hover opens in two stages (widen with a spring, then drop down), content fades in after; leaving closes in reverse. Inside: header with section switch «العبادة / العمل» (العمل = «قريبًا إن شاء الله» card with the hadith «إن الله يحب إذا عمل أحدكم عملًا أن يتقنه»), tabs in this order: اليوم · العطاء · صلة الرحم · همّتي · التقرير — the lime pill glides between tabs and the page slides in from that side. Today = 6 prayer cards (next highlighted), countdown + progress, Ramadan card, Palestine card, wird card, morning/evening adhkar card, journal card, fasting chip. Giving = sadaqa + easy zakat (chips: فلوس/دهب/ليك عند حد/ديون؛ karat menu; due date day+Hijri month at top; nisab 85g). Rahim = relatives list + «وصلته ✓» + add. Himma = Quran memorisation sentence + daily portion + Umrah sentence-calculator. Report = Sat→Fri week grid (5 prayers/day) + month heatmap.
2. **Alerts in the island**: peek dhikr (breathing, short), pre-adhan (+ jama'ah hint with tiny steps), fasting/sleep slim strip, owed («لسه ما صلّيتش» + «يلا… اقفل دلوقتي»), journal prompt, hifz/umrah reminders, update available.
3. **After «صلّيت»**: adhkar drop out of the island one by one (pill grows out of the notch, detaches, shows text, flows back) — core: أستغفر الله ×3 (3 drops), اللهم أنت السلام…, التهليل; then one rotating extra (Fajr/Maghrib: tahlil ×10 badge). Leave by themselves, 2–8 s each.
4. **Prayer screen (lock)** at adhan: full-screen topmost on every monitor, can't be closed except via «صلّيت» (hold 3 s, after N min), snooze (limited), emergency (hold). Mihrab arch fading at the bottom, prayer name large, headline + message + source, countdown ring, tip card with an animated line figure (12 motions, see `PrayerFigure.swift`), Fajr: darker + dawn glow + horizontal glowing steps to a mihrab, Palestine card, «صلّي مع صاحبك» QR (WhatsApp link). Proof sheet: «الحمد لله… صلّيت» + reflection question (rotates: قريت بإيه [surah chips]/آية لمستك/دعيت بإيه) saved to journal + today's 5 dots + streak. Block Alt+F4/Alt+Tab as far as reasonable; never trap the user (emergency always works).
5. **Windows**: Settings (4 tabs: الأساسي [city/GPS-less search, language العربية/English, dialect مصري/سعودي, prayer screen], التذكير, العطاء, متقدم [method, offsets, start with Windows]), Journal (3 questions + weekly report), Adhkar reader (morning/evening, big clear font, tap to count, «تقبّل الله» finish button), «إزاي أصلّي صح؟» (12 cards with figures), Ramadan plan.
6. **Tray**: next prayer in tooltip; menu = times, أذكار الصباح/المساء, يومياتي, إزاي أصلّي, خطة رمضان, الإعدادات, جرّب شاشة الصلاة, خروج.
7. **Storage**: `%APPDATA%\AZ Itqan\*.json` (settings, logs, journal, rahim, himma, zakat, sadaqa, prayer log). Single instance (named mutex; a new launch closes the old one).
8. **Updates**: check `https://github.com/abdostudio/az-itqan/releases/latest/download/version-windows.json` ({version,url,notes}) once a day; island shows «فيه تحديث جديد»; button downloads the zip to %TEMP%, extracts, swaps the app folder via a small updater step, relaunches.
9. **Install**: release zip `AZ-Itqan-<v>-Windows.zip` = app folder + `Install.cmd` (copies to `%LOCALAPPDATA%\Programs\AZ Itqan`, Start-menu shortcut, optional startup) + `Uninstall.cmd`. Plus `version-windows.json`.
10. **Lightness**: idle = one timer per minute (per second only while the island is open, an alert shows, or <2 min to adhan); no animations when hidden; target <1% CPU idle, <60 MB RAM.

## Done means
- `dotnet build -c Release` → 0 errors, 0 warnings that matter.
- `AZ-Itqan-Windows/dist/AZ-Itqan-<ver>-Windows.zip` + `version-windows.json` produced by a `release-windows.sh <ver>` script (mirrors `../AZ-Salah/release.sh`).
- A short `TESTING.md` for the owner: how to unzip, run Install.cmd, what to check (times for Cairo, island hover, test prayer screen from tray, drop adhkar, language switch).
