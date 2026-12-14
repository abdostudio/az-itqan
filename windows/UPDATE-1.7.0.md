# Windows 1.7.0: bring it level with Mac 1.7.0

Read `HANDOFF.md` first (how to work with the owner, build, release). This file lists only what changed on the Mac since 1.6.1. The Swift file named in each item is the source of truth for wording, sizes and timings. Reply to the owner in Egyptian Arabic, Arabic script.

Work in the order below. Build and let the owner try on this PC after each group. Nothing is published until he says so.

## 1. Must have

1. **Hadith of the day** (`Sources/AZSalah/Hadith.swift`, data `shared/hadith.json`)
   - `hadith.json`: list of `{id, ar:{title,text,source,explanation,hints[]}, en:{…}}`. Embed it as a resource.
   - One per calendar day, in order: `index = dayNumber % count`.
   - Today page: one row under the prayer times (title «حديث اليوم», the hadith title on one line, button «اقرأ الشرح»).
   - Reader inside the island: back, copy, hadith + source, «شرح الحديث», «من فوائد الحديث» folded by default, scroll area of fixed height.
   - Text is verbatim. Always show «النص والشرح من موسوعة الأحاديث النبوية HadeethEnc.com».
2. **Friday card** (`Friday.swift`, `PrayerEngine.fridayWindow`)
   - Visible only from Thursday Asr until the Jumu'ah (Dhuhr) time on Friday. Title «ليلة الجمعة» on Thursday.
   - Al-Kahf (open quran.com/18, «قرأتها ✓»), salawat counter, five sunnah chips, last-hour line with a reminder toggle.
   - Ticks belong to that Friday (Thursday evening counts for the next day).
   - Reminder one hour before Maghrib on Friday: «ساعة الإجابة قبل المغرب».
   - Friday Dhuhr is named «الجمعة» everywhere.
3. **Reminders are small and never mention when the prayer time ends** (`AlertNotch`, `AppDelegate.updateOwedUI`)
   - Strip: «لسه ما صلّيتش %@… قوم صلّي».
   - Card: «لسه ما صلّيتش %@» / «قوم صلّي… ولا صلّيت خلاص؟» with two buttons «صلّيت ✓» and «يلا أصلّي».
   - All popups are a short strip: 24 px icon, two lines, buttons side by side. Cards with no buttons are only as wide as their text.
4. **The island opens after the pointer rests 0.5 s** (setting `notchOpen`: `hover` default, `slow` = 1 s, `click`). A click opens at once. Setting row «النوتش يفتح»: «بعد نص ثانية» / «بعد ثانية» / «بالضغط بس».
5. **Share the app + feedback** (`ShareApp.swift`): footer of Today. Share: WhatsApp, Telegram, copy link (`https://github.com/abdostudio/az-itqan/releases/latest`). Feedback: `mailto:` the maker, subject «اقتراح لأداة إتقان (vX)».

## 2. Look

6. **White theme and theme choice** (`IslandTheme.swift`, `enum Ink`): the chosen theme colours the island, every popup, the app's windows and the lock screen. The closed island stays black.
7. **Settings side bar**: AZ mark (right) and the three social links stay at the bottom of the side bar, one row, no name.
8. **Update banner**: a full-width banner under the tabs, «فيه إصدار جديد %@» + «حدّث دلوقتي».

## 3. Smaller

9. Wird setup and «افتح المصحف» inside the island; undo and reset for wird, hifz and umrah (`WirdNotch.swift`, `NotchManage.swift`).
10. Journal: tap past days to read them; report: previous weeks and months (`Journal.swift`, `Giving.swift`).
11. Menus and text boxes must not close the island (rahim name + frequency).

## Release

Windows files go on the **same** GitHub release as Mac 1.7.0 (tag `v1.7.0`): Setup.exe, Download.zip, `version-windows.json` (`release-windows.ps1 -Version 1.7.0`). The Mac files are built on the owner's Mac in `dist/release-1.7.0/`; they are not on this PC.
