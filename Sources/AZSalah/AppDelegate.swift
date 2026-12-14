import AppKit
import SwiftUI
import Combine
import ServiceManagement

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    let settings = AppSettings.shared
    lazy var engine = PrayerEngine(settings: settings)
    lazy var notch = NotchController(engine: engine, settings: settings)
    let lock = LockController()
    lazy var settingsWindow = SettingsWindowController(settings: settings, engine: engine)
    private var statusItem: NSStatusItem?
    private var pending: (prayer: Prayer, time: Date)?
    private var snoozesUsed: [Prayer: Int] = [:]
    private var meetingTimer: Timer?
    private var updateObserver: AnyCancellable?
    private var displayObserver: Any?
    private var ambientObserver: Any?
    private var floatObserver: Any?
    private var scaleObserver: Any?
    private var idleObserver: Any?

    /// A prayer skipped with "emergency": reminded in the notch, locked again once, and once more before its time ends.
    private struct Owed {
        let prayer: Prayer
        let adhan: Date
        let ends: Date
        var relockAt: Date
        var relockDone = false
        var finalDone = false
        var lastNudge = Date()
    }
    private var owed: Owed? { didSet { updateOwedUI() } }
    private var owedTimer: Timer?
    private var lastOwedCheck = Date()
    /// Prayers whose adhan wasn't seen on this Mac: asked about in the notch, never locked on their own.
    private var toAsk: [Prayer: Date] = [:]
    private let launchedAt = Date()
    private var askedAt = Date.distantPast
    private var askTimer: Timer?
    let ramadanWindow = RamadanWindowController()
    let storyWindow = StoryShareWindowController()
    let journalWindow = JournalWindowController()
    let modeWindow = ModeWindowController()
    let guideWindow = PrayerGuideWindowController()
    let adhkarWindow = AdhkarWindowController()
    private var ramadanTimer: Timer?
    private var breathWork: DispatchWorkItem?

    /// After an update the old copy may still be running (e.g. the app was replaced in /Applications while open).
    /// The copy launched last wins: ask the others to quit, and force them if they don't within 2 seconds.
    private func closeOtherCopies() {
        guard let id = Bundle.main.bundleIdentifier else { return }
        let me = ProcessInfo.processInfo.processIdentifier
        let others = NSRunningApplication.runningApplications(withBundleIdentifier: id).filter { $0.processIdentifier != me }
        guard !others.isEmpty else { return }
        LockLog.write("closing \(others.count) older copy/copies")
        others.forEach { $0.terminate() }
        DispatchQueue.main.asyncAfter(deadline: .now() + 2) {
            others.filter { !$0.isTerminated }.forEach { $0.forceTerminate() }
        }
    }

    private func refreshAmbient() {
        if owed != nil { updateOwedUI(); return }
        if settings.alwaysShowDhikr && settings.reminderMinutes > 0 {
            let r = engine.makeReminder()
            notch.ambient = .init(msg: r.0, palestine: r.1)
        } else {
            notch.ambient = nil
        }
    }

    static let meetingApps: Set<String> = [
        "us.zoom.xos", "com.microsoft.teams", "com.microsoft.teams2", "com.apple.FaceTime",
        "com.cisco.webexmeetingsapp", "com.cisco.webex.meetings", "com.webex.meetingmanager",
        "com.tinyspeck.slackmacgap.huddle", "com.skype.skype", "com.hnc.Discord",
    ]

    func applicationDidFinishLaunching(_ note: Notification) {
        closeOtherCopies()
        watchWindowsForDock()
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) { [weak self] in
            _ = self
            MoveToApplications.offerIfNeeded()
        }
        wire()
        notch.start()
        idleObserver = settings.$idleLevel.dropFirst().sink { [weak self] _ in
            DispatchQueue.main.async { self?.notch.updateWings() }
        }
        scaleObserver = settings.$islandScale.dropFirst()
            .debounce(for: .milliseconds(60), scheduler: RunLoop.main).sink { [weak self] _ in
                DispatchQueue.main.async { self?.notch.rebuild() }
            }
        floatObserver = settings.$islandFloating.dropFirst().receive(on: RunLoop.main).sink { [weak self] _ in
            DispatchQueue.main.async { self?.notch.rebuild() }
        }
        displayObserver = settings.$displayMode.dropFirst().receive(on: RunLoop.main).sink { [weak self] _ in
            DispatchQueue.main.async { self?.notch.rebuild() }
        }
        ambientObserver = settings.$alwaysShowDhikr.combineLatest(settings.$reminderMinutes).dropFirst()
            .receive(on: RunLoop.main).sink { [weak self] _ in
                DispatchQueue.main.async { self?.refreshAmbient() }
            }
        refreshAmbient()
        setupStatusItem()
        engine.start()
        watchUnrecorded()
        UpdateChecker.shared.start()
        enableOpenAtLoginByDefault()
        let rt = Timer(timeInterval: 15 * 60, repeats: true) { [weak self] _ in self?.checkRamadan(); self?.checkZakat(); self?.checkWeekly() }
        RunLoop.main.add(rt, forMode: .common)
        ramadanTimer = rt
        DispatchQueue.main.asyncAfter(deadline: .now() + 20) { [weak self] in self?.checkRamadan() }
        if CommandLine.arguments.contains("--test-lock") {
            DispatchQueue.main.asyncAfter(deadline: .now() + 1) { self.testLock() }
        }
        if CommandLine.arguments.contains("--demo") { runDemo() }
        if !settings.locationConfirmed || !settings.timeZoneMatches {
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) { self.settingsWindow.show() }
        }
        if !UserDefaults.standard.bool(forKey: "onboarded") {
            UserDefaults.standard.set(true, forKey: "onboarded")
            DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) { self.settingsWindow.show() }
        }
    }

    /// "Open at login" is on by default: registered once, only for the installed copy.
    /// Turning it off afterwards (here or in System Settings) is respected.
    private func enableOpenAtLoginByDefault() {
        let key = "loginDefaultApplied"
        guard !UserDefaults.standard.bool(forKey: key), Bundle.main.bundlePath.hasPrefix("/Applications/") else { return }
        do {
            if SMAppService.mainApp.status != .enabled { try SMAppService.mainApp.register() }
            UserDefaults.standard.set(true, forKey: key)
        } catch {
            LockLog.write("open at login: \(error.localizedDescription)")
        }
    }

    private func wire() {
        engine.onAdhan = { [weak self] p, t in self?.adhan(p, t) }
        engine.onPreAlert = { [weak self] p, t in
            // Every other reminder encourages praying in jama'ah (not for Fajr, which has its own screen).
            self?.notch.jamaahHint = p != .fajr && Bool.random()
            self?.notch.show(.pre(p, t), for: 14)
            NSSound(named: "Tink")?.play()
        }
        engine.onReminder = { [weak self] msg, pal in
            guard let self else { return }
            if self.settings.alwaysShowDhikr {
                guard self.owed == nil else { return } // the "not prayed yet" line stays put
                self.notch.ambient = .init(msg: msg, palestine: pal)
                return
            }
            guard !self.lock.isShowing, self.owed == nil, self.openItems.isEmpty else { return }
            // "Breathing": the notch grows with the dhikr for a few seconds, then folds back to its own size.
            self.breathWork?.cancel()
            self.notch.ambient = .init(msg: msg, palestine: pal)
            let w = DispatchWorkItem { [weak self] in
                guard let self, self.owed == nil, !self.settings.alwaysShowDhikr else { return }
                self.notch.ambient = nil
            }
            self.breathWork = w
            DispatchQueue.main.asyncAfter(deadline: .now() + TimeInterval(max(4, self.settings.peekSeconds)), execute: w)
        }
        engine.onFasting = { [weak self] reasons in
            guard let self else { return }
            let detail = reasons.first.map { r in r.source.map { "«\(r.detail)» — \($0)" } ?? r.detail } ?? ""
            let phrase = Fasting.tomorrowPhrase(after: self.engine.now, adjust: self.settings.hijriAdjust)
                ?? trf("بكرة إن شاء الله %@", reasons.map(\.title).joined(separator: " · "))
            self.notch.show(.fasting([phrase], detail), for: 12)
        }
        notch.onLockNow = { [weak self] p in
            guard let self else { return }
            let t = self.pending?.time ?? Date()
            self.pending = nil
            self.showLock(p, t, duration: self.remaining(from: t))
        }
        notch.onOpenSettings = { [weak self] in self?.settingsWindow.show() }
        notch.onConfirmOwed = { [weak self] in self?.confirmOwed() }
        notch.onLockOwed = { [weak self] in self?.lockOwedNow() }
        notch.onReviewDone = { [weak self] in self?.reviewDone() }
        notch.onAnswerAsk = { [weak self] p, t, prayed in self?.answerAsk(p, t, prayed: prayed) }
        notch.onOpenJournal = { [weak self] in self?.journalWindow.show() }
        engine.onHifz = { [weak self] in
            self?.whenUnlocked {
                let l = HifzStore.shared.linesPerDay
                self?.notch.show(.hifz(trf("وردك النهارده %@ سطر… حفظته؟ «وفي ذلك فليتنافس المتنافسون»", AR.num(l))), for: 30)
            }
        }
        engine.onUmrah = { [weak self] in
            self?.whenUnlocked {
                let u = UmrahStore.shared
                let left = ZakatStore.money(max(0, u.cost - u.saved))
                self?.notch.show(.umrah(trf("فاضلك %@ للعمرة… حطّيت حاجة في الحصّالة الأسبوع ده؟", left)), for: 30)
            }
        }
        engine.onSleep = { [weak self] fajr, hours in
            guard let self, !self.lock.isShowing else { return }
            let t = AR.time(fajr, tz: self.engine.tz, ampm: true)
            let text = hours >= 6 ? trf("الفجر الساعة %@… لو نمت دلوقتي هتاخد %@ ساعات نوم إن شاء الله", t, AR.num(hours))
                                  : trf("الفجر الساعة %@… نام دلوقتي عشان تلحقه إن شاء الله", t)
            self.notch.show(.sleep(text), for: 14)
        }
        notch.onOpenRamadan = { [weak self] in self?.ramadanWindow.show() }
        storyWindow.engine = engine
        notch.onShare = { [weak self] item in self?.storyWindow.show(item) }
        notch.onOpenAdhkar = { [weak self] k in self?.adhkarWindow.show(k) }
        engine.onAdhkar = { [weak self] k in
            self?.whenUnlocked {
                guard let self, !MorningEvening.isDone(k) else { return }
                let m = MorningEvening.rotator.pick(MorningEvening.motivation[k] ?? [])
                self.notch.show(.adhkar(k, m), for: 40)
            }
        }
        UpdateChecker.shared.onAvailable = { [weak self] r in
            self?.whenUnlocked { self?.notch.show(.update(r.version, r.notes), for: 30) }
        }
        engine.onSadaqa = { [weak self] in
            self?.whenUnlocked {
                guard let self, !SadaqaLog.shared.gave() else { return }
                SadaqaFlow.shared.reset()
                self.notch.show(.sadaqa(SadaqaLog.rotator.pick(SadaqaLog.motivation)), for: 40)
            }
        }
        engine.onRahim = { [weak self] id, msg in
            self?.whenUnlocked {
                guard let self else { return }
                RahimFlow.shared.stage = .main
                let idea = RahimStore.ideaRotator.pick(RahimStore.ideas.map { Msg($0) }).text
                LockLog.write("rahim reminder")
                self.notch.show(.rahim(id, msg, idea), for: 10 * 60)
            }
        }
        engine.onNafl = { [weak self] k in
            self?.whenUnlocked {
                guard let self, !Nafl.did(k, on: Date()) else { return }
                let m = Nafl.rotator.pick(Nafl.motivation[k] ?? [])
                LockLog.write("nafl reminder: \(k.rawValue)")
                // Stays until answered (up to 20 min) — a reminder, not a lock.
                self.notch.show(.nafl(k, m), for: 20 * 60)
            }
        }
        notch.onNaflCommit = { [weak self] k in
            guard let self else { return }
            self.notch.show(.info(tr("يلا… ربنا يتقبّل منك"), tr("نيّتك اتسجلت، هنسألك بعد ربع ساعة")), for: 6)
            DispatchQueue.main.asyncAfter(deadline: .now() + 15 * 60) { [weak self] in
                self?.whenUnlocked {
                    guard let self, !Nafl.did(k, on: Date()) else { return }
                    self.notch.show(.naflCheck(k), for: 15 * 60)
                }
            }
        }
        engine.onLastHour = { [weak self] in
            self?.whenUnlocked {
                self?.notch.show(.info(tr("ساعة الإجابة قبل المغرب"), tr("ادعي دلوقتي لنفسك ولأهلك… «فالتمسوها آخر ساعة بعد العصر»")), for: 60)
            }
        }
        engine.onWird = { [weak self] in
            self?.whenUnlocked {
                guard let self, !QuranWird.shared.doneToday else { return }
                self.notch.show(.wird(QuranWird.rotator.pick(QuranWird.motivation)), for: 40)
            }
        }
        settingsWindow.onTestLock = { [weak self] in self?.testLock() }
        lock.onEnd = { [weak self] reason in self?.lockEnded(reason) }
    }

    // MARK: adhan flow

    private func adhan(_ p: Prayer, _ t: Date) {
        LockLog.write("adhan event: \(p.rawValue) at \(t) tzMatch=\(settings.timeZoneMatches) confirmed=\(settings.locationConfirmed)")
        // Never lock on times that may belong to another place.
        guard settings.timeZoneMatches, settings.locationConfirmed else {
            notch.show(.info(tr("مواعيد الصلاة محتاجة تتظبط"),
                             settings.timeZoneMatches ? tr("أكّد مدينتك من الإعدادات… مش هنقفل الشاشة لحد كده")
                                                      : tr("المدينة المختارة توقيتها مختلف عن جهازك. اختار مدينتك من الإعدادات")), for: 30)
            return
        }
        // Opened or woken after the adhan, or the screen was locked: they may well have prayed already.
        let late = Date().timeIntervalSince(t) > Self.lateAfter
        if !late { SoundPlayer.play(settings, prayer: p) }
        snoozesUsed[p] = 0
        if PrayerLog.prayed(on: t, tz: engine.tz).contains(p) { return }
        if settings.locks(p) && (late || Presence.away) {
            LockLog.write("asking instead of locking: prayer=\(p.rawValue) late=\(late) away=\(Presence.away)")
            startAsking(p, t)
            return
        }
        guard settings.locks(p) else {
            notch.show(.info(trf("حان الآن موعد صلاة %@", p.arabic(friday: engine.isFriday)),
                                   MessagePicker.adhanMessage(for: p, friday: engine.isFriday).msg.text), for: 30)
            return
        }
        if settings.deferInMeetings && inMeeting {
            pending = (p, t)
            notch.show(.deferred(p), for: nil)
            watchMeeting()
            return
        }
        showLock(p, t, duration: remaining(from: t))
    }

    // MARK: missed adhan — ask, never lock

    /// Past this, the adhan was not seen live on this Mac.
    static let lateAfter: TimeInterval = 150

    private func startAsking(_ p: Prayer, _ t: Date) {
        toAsk[p] = t
        askedAt = .distantPast
        // A few seconds so the desktop is back after waking before the card drops.
        DispatchQueue.main.asyncAfter(deadline: .now() + 4) { [weak self] in self?.checkAsk() }
    }

    /// Keeps the question alive, and after a launch or a wake collects today's unrecorded prayers.
    private func watchUnrecorded() {
        let timer = Timer(timeInterval: 5, repeats: true) { [weak self] _ in self?.checkAsk() }
        RunLoop.main.add(timer, forMode: .common)
        askTimer = timer
        DispatchQueue.main.asyncAfter(deadline: .now() + 5) { [weak self] in self?.collectUnrecorded() }
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main) { [weak self] _ in
            DispatchQueue.main.asyncAfter(deadline: .now() + 6) { self?.collectUnrecorded() }
        }
        DistributedNotificationCenter.default().addObserver(forName: .init("com.apple.screenIsUnlocked"), object: nil, queue: .main) { [weak self] _ in
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) { self?.collectUnrecorded() }
        }
    }

    private func collectUnrecorded() {
        guard settings.timeZoneMatches, settings.locationConfirmed else { return }
        let now = Date()
        for p in Prayer.fard {
            guard let t = engine.today[p], now.timeIntervalSince(t) > Self.lateAfter else { continue }
            // Ones the app is already dealing with (snoozed, after a meeting, after an emergency) stay with that flow.
            if pending?.prayer == p || owed?.prayer == p || (snoozesUsed[p] ?? 0) > 0 && now < prayerEnds(p, adhan: t) { continue }
            toAsk[p] = t
        }
        checkAsk()
    }

    private static let skippedKey = "review.skipped"
    private func skipKey(_ p: Prayer, _ t: Date) -> String { "\(p.rawValue)@\(Int(t.timeIntervalSince1970 / 86400))" }

    /// What is still unanswered, oldest first.
    private var openItems: [DayReview.Item] {
        let now = Date()
        let skipped = Set(UserDefaults.standard.stringArray(forKey: Self.skippedKey) ?? [])
        return toAsk.sorted { $0.value < $1.value }.compactMap { p, t in
            let status = PrayerLog.status(p, on: t, tz: engine.tz)
            guard now.timeIntervalSince(t) < 86400, status == nil || status == .emergency, !skipped.contains(skipKey(p, t)) else { return nil }
            return DayReview.Item(prayer: p, adhan: t, open: now < prayerEnds(p, adhan: t))
        }
    }

    private func checkAsk() {
        let items = openItems
        guard !items.isEmpty, !lock.isShowing, !Presence.away,
              Date().timeIntervalSince(askedAt) >= 10 * 60, notch.alertIsEmpty, DhikrDrop.shared.current == nil else { return }
        askedAt = Date()
        if items.count == 1 && items[0].open {
            notch.show(.missed(items[0].prayer, items[0].adhan), for: 60)
        } else {
            DayReview.shared.load(items, tz: engine.tz, friday: engine.isFriday)
            notch.show(.review, for: 90)
        }
    }

    /// «تمام»: whatever was left blank is not asked again.
    private func reviewDone() {
        var skipped = UserDefaults.standard.stringArray(forKey: Self.skippedKey) ?? []
        for i in DayReview.shared.items { skipped.append(skipKey(i.prayer, i.adhan)); toAsk[i.prayer] = nil }
        UserDefaults.standard.set(Array(skipped.suffix(40)), forKey: Self.skippedKey)
        notch.dismissAlert()
        engine.objectWillChange.send()
    }

    private func answerAsk(_ p: Prayer, _ t: Date, prayed: Bool) {
        toAsk[p] = nil
        notch.dismissAlert()
        if prayed {
            record(p, t)
            LockLog.write("confirmed from the card: prayer=\(p.rawValue)")
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { [weak self] in
                self?.notch.show(.info(tr("تقبّل الله منك"), tr("اللهم اجعلنا من المقيمين الصلاة")), for: 5)
            }
        } else {
            let duration = min(TimeInterval(settings.lockMinutes * 60), max(90, prayerEnds(p, adhan: t).timeIntervalSinceNow))
            showLock(p, t, duration: duration, note: tr("يلا بينا… ربنا مستنيك"), allowEmergency: true)
        }
    }

    /// Records a confirmation made now: in its time, or late.
    private func record(_ p: Prayer, _ t: Date) {
        PrayerLog.set(p, on: t, tz: engine.tz, Date() < prayerEnds(p, adhan: t) ? .prayed : .late)
        if owed?.prayer == p { owed = nil }
        toAsk[p] = nil
        engine.objectWillChange.send()
    }

    /// Menu bar «صلّيت …»: e.g. prayed at the mosque before the Mac was opened.
    @objc private func confirmFromMenu() {
        guard let cur = engine.current else { return }
        record(cur.prayer, cur.time)
        notch.dismissAlert()
        notch.show(.info(tr("تقبّل الله منك"), tr("اللهم اجعلنا من المقيمين الصلاة")), for: 5)
    }

    // MARK: weekly summary

    /// Friday evening: how many of the week's prayers were in their time.
    private func checkWeekly() {
        let now = Date()
        let cal = Calendar.current
        guard !lock.isShowing, !Presence.away, notch.alertIsEmpty, cal.component(.weekday, from: now) == 6, cal.component(.hour, from: now) >= 19 else { return }
        let c = cal.dateComponents([.year, .month, .day], from: now)
        let key = "weekNotice.\(c.year!)-\(c.month!)-\(c.day!)"
        guard !UserDefaults.standard.bool(forKey: key) else { return }
        let days = ReportTab.arabWeek(now)
        let onTime = days.reduce(0) { $0 + PrayerLog.onTime(on: $1, tz: engine.tz).count }
        let all = days.reduce(0) { $0 + PrayerLog.prayed(on: $1, tz: engine.tz).count }
        guard all > 0 else { return }
        UserDefaults.standard.set(true, forKey: key)
        notch.show(.info(tr("ملخص أسبوعك"), trf("صلّيت %@ فرض في وقته، و%@ متأخر · التفاصيل في «التقرير»", AR.num(onTime), AR.num(all - onTime))), for: 25)
    }

    private func remaining(from t: Date) -> TimeInterval {
        let end = t.addingTimeInterval(TimeInterval(settings.lockMinutes * 60))
        return max(90, end.timeIntervalSinceNow)
    }

    private func showLock(_ p: Prayer, _ t: Date, duration: TimeInterval, note: String? = nil, allowEmergency: Bool = true) {
        // Last safety net: only inside this prayer's own time, and only for a city that matches this Mac.
        let now = Date()
        guard settings.timeZoneMatches, settings.locationConfirmed,
              now >= t.addingTimeInterval(-60), now < prayerEnds(p, adhan: t) else {
            LockLog.write("lock blocked: prayer=\(p.rawValue) adhan=\(t) now=\(now)")
            return
        }
        notch.dismissAlert()
        let used = snoozesUsed[p] ?? 0
        lock.show(prayer: p, adhanTime: t, duration: duration, settings: settings,
                  snoozesLeft: max(0, settings.effMaxSnoozes - used), friday: engine.isFriday && p == .dhuhr,
                  note: note, allowEmergency: allowEmergency)
    }

    // MARK: follow-up after an emergency

    /// When a prayer's time runs out.
    private func prayerEnds(_ p: Prayer, adhan: Date) -> Date {
        let t = engine.today, tm = engine.tomorrow
        let end: Date?
        switch p {
        case .fajr: end = t[.sunrise]
        case .dhuhr: end = t[.asr]
        case .asr: end = t[.maghrib]
        case .maghrib: end = t[.isha]
        case .isha: end = tm[.fajr]
        case .sunrise: end = nil
        }
        if let end, end > adhan { return end }
        return adhan.addingTimeInterval(2 * 3600)
    }

    private func startOwed(_ p: Prayer, _ t: Date) {
        owed = Owed(prayer: p, adhan: t, ends: prayerEnds(p, adhan: t),
                    relockAt: Date().addingTimeInterval(TimeInterval(settings.effFollowUpMinutes * 60)))
        owedTimer?.invalidate()
        lastOwedCheck = Date()
        let timer = Timer(timeInterval: 10, repeats: true) { [weak self] _ in self?.checkOwed() }
        RunLoop.main.add(timer, forMode: .common)
        owedTimer = timer
    }

    private func checkOwed() {
        guard var o = owed else { owedTimer?.invalidate(); owedTimer = nil; return }
        let now = Date()
        if now >= o.ends { owed = nil; return }
        // Gone for a while (asleep, or locked): ask when they're back instead of locking.
        let slept = now.timeIntervalSince(lastOwedCheck) > Self.lateAfter
        lastOwedCheck = now
        if slept { owed = nil; startAsking(o.prayer, o.adhan); return }
        guard !lock.isShowing, !Presence.away else { return }
        let name = o.prayer.arabic(friday: engine.isFriday && o.prayer == .dhuhr)
        let lastCall = o.ends.addingTimeInterval(-15 * 60)
        let duration = min(TimeInterval(settings.lockMinutes * 60), max(90, o.ends.timeIntervalSince(now)))
        if !o.finalDone && now >= lastCall {
            o.finalDone = true; o.relockDone = true; owed = o
            SoundPlayer.play(settings, prayer: o.prayer)
            showLock(o.prayer, o.adhan, duration: duration, note: trf("وقت %@ قرّب يخلص", name), allowEmergency: false)
        } else if now.timeIntervalSince(o.lastNudge) >= 10 * 60, notch.alertIsEmpty {
            // Every 10 minutes: the "not prayed yet" card again, with the lock-now button.
            o.lastNudge = now; owed = o
            notch.show(.owed(o.prayer, o.ends), for: 12)
        } else if !o.relockDone && now >= o.relockAt {
            o.relockDone = true; owed = o
            SoundPlayer.play(settings, prayer: o.prayer)
            showLock(o.prayer, o.adhan, duration: duration, note: trf("لسه ما صلّيتش %@", name), allowEmergency: false)
        }
    }

    private func updateOwedUI() {
        guard let o = owed else {
            notch.owedPrayer = nil
            if settings.alwaysShowDhikr && settings.reminderMinutes > 0 {
                let r = engine.makeReminder()
                notch.ambient = .init(msg: r.0, palestine: r.1)
            } else {
                notch.ambient = nil
            }
            return
        }
        let name = o.prayer.arabic(friday: engine.isFriday && o.prayer == .dhuhr)
        notch.owedPrayer = o.prayer
        notch.ambient = .init(msg: Msg(trf("لسه ما صلّيتش %@… قوم صلّي", name)),
                              palestine: false, owed: true)
    }

    /// Runs `f` now, or as soon as the prayer screen is gone (checks every 30 s, gives up after 2 h).
    private func whenUnlocked(_ f: @escaping () -> Void, tries: Int = 0) {
        if !lock.isShowing { f(); return }
        guard tries < 240 else { return }
        DispatchQueue.main.asyncAfter(deadline: .now() + 30) { [weak self] in self?.whenUnlocked(f, tries: tries + 1) }
    }

    // MARK: Zakat due reminder

    /// A week before the zakat date and on the day itself (once each).
    private func checkZakat() {
        guard !lock.isShowing, Calendar.current.component(.hour, from: Date()) >= 11,
              let n = ZakatStore.shared.daysUntilDue(adjust: settings.hijriAdjust), n == 7 || n == 0 else { return }
        let c = Calendar.current.dateComponents([.year, .month, .day], from: Date())
        let key = "zakatNotice.\(c.year!)-\(c.month!)-\(c.day!)"
        guard !UserDefaults.standard.bool(forKey: key) else { return }
        UserDefaults.standard.set(true, forKey: key)
        let z = ZakatStore.shared
        let amount = z.reachesNisab ? trf("زكاتك تقريبًا %@ %@", ZakatStore.money(z.zakat), z.currency) : tr("احسبها من قسم «العطاء» في النوتش")
        notch.show(.zakat(n == 0 ? tr("ميعاد زكاتك النهارده") : tr("زكاتك بعد أسبوع إن شاء الله"),
                          trf("«وأقيموا الصلاة وآتوا الزكاة» · %@", amount)), for: 40)
    }

    // MARK: Ramadan plan reminders

    /// Once a day: a countdown before Ramadan (on a few milestone days), and a goal from your plan during it.
    private func checkRamadan() {
        guard !lock.isShowing else { return }
        let cal = Calendar.current
        let now = Date()
        guard cal.component(.hour, from: now) >= 10 else { return }
        let c = cal.dateComponents([.year, .month, .day], from: now)
        let key = "ramadanNotice.\(c.year!)-\(c.month!)-\(c.day!)"
        guard !UserDefaults.standard.bool(forKey: key) else { return }

        let adjust = settings.hijriAdjust
        let plan = RamadanPlan.shared
        plan.reload()
        var alert: NotchModel.Alert?
        if let day = RamadanPlan.dayOfRamadan(now, adjust: adjust) {
            let goal = plan.pending.randomElement()?.text
            switch day {
            case 1:
                let list = plan.goals.prefix(2).map(\.text).joined(separator: " · ")
                alert = .ramadan(tr("رمضان كريم… أهلاً رمضان"),
                                 list.isEmpty ? tr("اكتب خطتك دلوقتي وابدأ من النهارده") : trf("دي خطتك اللي كتبتها: %@", list))
            case 21:
                alert = .ramadan(tr("العشر الأواخر بدأت"), tr("قيام وليلة القدر… راجع خطتك وكمّل اللي فاضل"))
            default:
                alert = .ramadan(trf("رمضان · اليوم %@", AR.num(day)),
                                 goal.map { trf("خطتك النهارده: %@", $0) } ?? tr("خلّصت خطتك؟ ما شاء الله… زوّد هدف جديد"))
            }
        } else {
            let days = RamadanPlan.daysUntil(from: now, adjust: adjust)
            if [30, 20, 15, 10, 7, 5, 3, 2, 1].contains(days) {
                alert = .ramadan(trf("رمضان بعد %@ يوم إن شاء الله", AR.num(days)),
                                 plan.goals.isEmpty ? tr("جهّزت خطتك؟ اكتبها من دلوقتي") : trf("عندك %@ أهداف مكتوبة… جاهز؟", AR.num(plan.goals.count)))
            }
        }
        guard let alert else { return }
        UserDefaults.standard.set(true, forKey: key)
        notch.show(alert, for: 25)
    }

    /// "يلا أصلّي": the person chose to pray now — bring the prayer screen back.
    private func lockOwedNow() {
        guard var o = owed, !lock.isShowing else { return }
        o.relockDone = true; owed = o
        let duration = min(TimeInterval(settings.lockMinutes * 60), max(90, o.ends.timeIntervalSinceNow))
        showLock(o.prayer, o.adhan, duration: duration, note: tr("يلا بينا… ربنا مستنيك"), allowEmergency: false)
    }

    /// "صلّيت" from the notch: straight to the testimony.
    private func confirmOwed() {
        guard let o = owed, !lock.isShowing else { return }
        showLock(o.prayer, o.adhan, duration: 120, note: tr("الحمد لله"), allowEmergency: false)
        lock.model.doneAfter = 0
        lock.model.openProof()
    }

    private func lockEnded(_ reason: LockEnd) {
        SoundPlayer.stop()
        let p = lock.model.prayer, t = lock.model.adhanTime
        LockLog.write("lock ended: \(reason) prayer=\(p.rawValue) test=\(lock.model.isTest)")
        // A test run from "جرّب شاشة الصلاة" must never schedule a real lock
        // (snoozing or "emergency" in a test used to bring the next prayer's screen back minutes later).
        if lock.model.isTest {
            if reason == .prayed {
                // Show the after-prayer adhkar in the test too, so it can be seen.
                DhikrDrop.shared.onFinish = { [weak self] in
                    self?.notch.show(.info(tr("خلصت التجربة"), tr("شاشة الصلاة هتظهر بجد في وقت الأذان بإذن الله")), for: 5)
                }
                DhikrDrop.shared.play(PostPrayer.lines(for: p))
            } else {
                notch.show(.info(tr("خلصت التجربة"), tr("شاشة الصلاة هتظهر بجد في وقت الأذان بإذن الله")), for: 5)
            }
            return
        }
        toAsk[p] = nil
        switch reason {
        case .snoozed:
            snoozesUsed[p, default: 0] += 1
            let mins = settings.snoozeMinutes
            let snoozedAt = Date()
            notch.show(.info(trf("اتأجّلت %@ دقايق", AR.num(mins)), trf("هنفكّرك بصلاة %@ تاني", p.arabic(friday: engine.isFriday))), for: 6)
            DispatchQueue.main.asyncAfter(deadline: .now() + TimeInterval(mins * 60)) { [weak self] in
                guard let self, !self.lock.isShowing else { return }
                if Presence.away || Date().timeIntervalSince(snoozedAt) > TimeInterval(mins * 60) + Self.lateAfter {
                    self.startAsking(p, t)
                } else {
                    self.showLock(p, t, duration: TimeInterval(max(3, self.settings.lockMinutes / 2) * 60))
                }
            }
        case .prayed:
            if Date() >= prayerEnds(p, adhan: t) { PrayerLog.set(p, on: t, tz: engine.tz, .late) }
            if owed?.prayer == p { owed = nil }
            toAsk[p] = nil
            engine.objectWillChange.send()      // refill the fuel line right away
            // The adhkar after the prayer drop out of the notch first; the "accepted" card follows.
            DhikrDrop.shared.onFinish = { [weak self] in
                guard let self else { return }
                // After Fajr and Isha: a gentle prompt for the journal (once a day, if not written yet).
                if (p == .fajr || p == .isha) && !JournalStore.shared.wroteToday {
                    self.notch.show(.journal(JournalStore.prompt(after: p)), for: 14)
                } else if StoryFeature.onMac && self.settings.shareHint {
                    self.notch.show(.share(tr("تقبّل الله منك"), tr("شارك ذِكر النهارده؟ الدال على الخير كفاعله")), for: 8)
                } else {
                    self.notch.show(.info(tr("تقبّل الله منك"), tr("اللهم اجعلنا من المقيمين الصلاة")), for: 6)
                }
            }
            DhikrDrop.shared.play(PostPrayer.lines(for: p))
        case .emergency:
            startOwed(p, t)
            if let o = owed { notch.show(.owed(p, o.ends), for: 12) }
        case .timeUp:
            break
        }
    }

    // MARK: meetings

    private var inMeeting: Bool {
        guard let id = NSWorkspace.shared.frontmostApplication?.bundleIdentifier else { return false }
        if Self.meetingApps.contains(id) { return true }
        // Google Meet in a browser: check the front window title.
        let browsers: Set<String> = ["com.google.Chrome", "com.apple.Safari", "company.thebrowser.Browser", "com.microsoft.edgemac", "com.brave.Browser"]
        if browsers.contains(id), let pid = NSWorkspace.shared.frontmostApplication?.processIdentifier {
            let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []
            for w in list where (w[kCGWindowOwnerPID as String] as? Int32) == pid {
                if let name = w[kCGWindowName as String] as? String, name.contains("Meet -") || name.hasPrefix("Meet ") { return true }
            }
        }
        return false
    }

    private func watchMeeting() {
        meetingTimer?.invalidate()
        let timer = Timer(timeInterval: 15, repeats: true) { [weak self] tm in
            guard let self, let pend = self.pending else { tm.invalidate(); return }
            let windowEnd = pend.time.addingTimeInterval(TimeInterval(self.settings.lockMinutes * 60 + 60 * 60))
            if Date() > windowEnd { self.pending = nil; self.notch.dismissAlert(); tm.invalidate(); return }
            if !self.inMeeting {
                tm.invalidate()
                self.pending = nil
                if Presence.away { self.notch.dismissAlert(); self.startAsking(pend.prayer, pend.time); return }
                self.showLock(pend.prayer, pend.time, duration: TimeInterval(self.settings.lockMinutes * 60))
            }
        }
        RunLoop.main.add(timer, forMode: .common)
        meetingTimer = timer
    }

    // MARK: test / demo

    func testLock() {
        let p = engine.next.prayer
        lock.show(prayer: p, adhanTime: Date(), duration: 30, settings: settings, snoozesLeft: 1, friday: false)
        lock.model.doneAfter = 5
        lock.model.isTest = true
        LockLog.write("test lock (from settings/menu)")
    }

    private func runDemo() {
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            self.notch.show(.fasting([Fasting.tomorrowPhrase(after: self.engine.now, adjust: self.settings.hijriAdjust) ?? tr("بكرة الخميس")],
                                           tr("«تُعرض الأعمال يوم الاثنين والخميس» — رواه الترمذي")), for: 6)
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 8) {
            self.notch.show(.peek(Palestine.items[1], palestine: true), for: 8)
        }
    }

    // MARK: menu bar

    private func setupStatusItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let b = item.button {
            let img = NSImage(systemSymbolName: "moon.stars", accessibilityDescription: "AZ Itqan")
            img?.isTemplate = true
            b.image = img
        }
        let menu = NSMenu()
        menu.delegate = self
        item.menu = menu
        statusItem = item
        // The menu bar icon turns into a download arrow while an update is waiting.
        updateObserver = UpdateChecker.shared.$latest.map { $0 != nil }.removeDuplicates()
            .receive(on: RunLoop.main).sink { [weak self] waiting in
                let img = NSImage(systemSymbolName: waiting ? "arrow.down.circle.fill" : "moon.stars", accessibilityDescription: "AZ Itqan")
                img?.isTemplate = true
                self?.statusItem?.button?.image = img
            }
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        if let r = UpdateChecker.shared.latest {
            let u = NSMenuItem(title: trf("حمّل التحديث %@…", r.version), action: #selector(downloadUpdate), keyEquivalent: "u")
            u.target = self
            u.image = NSImage(systemSymbolName: "arrow.down.circle.fill", accessibilityDescription: nil)
            menu.addItem(u)
            menu.addItem(.separator())
        }
        let n = engine.next
        let head = NSMenuItem(title: trf("%@ بعد %@", n.prayer.arabic(friday: engine.isFriday), AR.countdown(n.time.timeIntervalSinceNow)), action: nil, keyEquivalent: "")
        head.isEnabled = false
        menu.addItem(head)
        if let cur = engine.current, Date() < prayerEnds(cur.prayer, adhan: cur.time),
           !PrayerLog.prayed(on: cur.time, tz: engine.tz).contains(cur.prayer), !lock.isShowing {
            let done = NSMenuItem(title: trf("صلّيت %@، سجّلها", cur.prayer.arabic(friday: engine.isFriday && cur.prayer == .dhuhr)),
                                  action: #selector(confirmFromMenu), keyEquivalent: "")
            done.target = self
            menu.addItem(done)
        }
        for p in Prayer.allCases {
            let t = engine.today[p].map { AR.time($0, tz: engine.tz, ampm: true) } ?? "—"
            let i = NSMenuItem(title: "\(p.arabic(friday: engine.isFriday))    \(t)", action: nil, keyEquivalent: "")
            i.isEnabled = false
            menu.addItem(i)
        }
        if let line = Fasting.status(on: engine.now, adjust: settings.hijriAdjust)?.text
            ?? Fasting.tomorrowPhrase(after: engine.now, adjust: settings.hijriAdjust).map({ $0 + tr(" إن شاء الله") }) {
            let i = NSMenuItem(title: line, action: nil, keyEquivalent: "")
            i.isEnabled = false
            menu.addItem(.separator()); menu.addItem(i)
        }
        menu.addItem(.separator())
        menu.addItem(withTitle: tr("أذكار الصباح"), action: #selector(openMorning), keyEquivalent: "").target = self
        menu.addItem(withTitle: tr("أذكار المساء"), action: #selector(openEvening), keyEquivalent: "").target = self
        menu.addItem(withTitle: tr("خطتي لرمضان…"), action: #selector(openRamadan), keyEquivalent: "").target = self
        menu.addItem(withTitle: tr("يومياتي…"), action: #selector(openJournal), keyEquivalent: "").target = self
        menu.addItem(withTitle: tr("إزاي أصلّي صح؟…"), action: #selector(openGuide), keyEquivalent: "").target = self
        if StoryFeature.onMac {
            menu.addItem(withTitle: tr("شارك ستوري…"), action: #selector(openStory), keyEquivalent: "").target = self
        }
        menu.addItem(withTitle: tr("الإعدادات…"), action: #selector(openSettings), keyEquivalent: ",").target = self
        menu.addItem(withTitle: tr("جرّب شاشة الصلاة"), action: #selector(testLockAction), keyEquivalent: "").target = self
        menu.addItem(.separator())
        menu.addItem(withTitle: tr("خروج من AZ Itqan"), action: #selector(quit), keyEquivalent: "q").target = self
    }

    // MARK: Dock icon while a window is open

    /// The app lives in the notch (no Dock icon). While one of its windows is open (settings, share, adhkar,
    /// Ramadan) it shows in the Dock and Cmd+Tab so it can't get lost behind other apps; it hides again when they close.
    private func watchWindowsForDock() {
        let nc = NotificationCenter.default
        for name in [NSWindow.didBecomeKeyNotification, NSWindow.willCloseNotification,
                     NSWindow.didMiniaturizeNotification, NSWindow.didDeminiaturizeNotification] {
            nc.addObserver(forValue: name) { [weak self] in
                DispatchQueue.main.async { self?.updateDockIcon() }
            }
        }
    }

    private var appWindows: [NSWindow] {
        NSApp.windows.filter { !($0 is NSPanel) && $0.styleMask.contains(.titled) && ($0.isVisible || $0.isMiniaturized) }
    }

    private func updateDockIcon() {
        let want: NSApplication.ActivationPolicy = appWindows.isEmpty ? .accessory : .regular
        guard NSApp.activationPolicy() != want else { return }
        NSApp.setActivationPolicy(want)
        if want == .regular { NSApp.activate(ignoringOtherApps: true) }
    }

    /// Clicking the Dock icon brings the open windows back to the front;
    /// opening the app again with nothing open shows Settings.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if appWindows.isEmpty { settingsWindow.show() }
        for w in appWindows {
            if w.isMiniaturized { w.deminiaturize(nil) }
            w.makeKeyAndOrderFront(nil)
        }
        NSApp.activate(ignoringOtherApps: true)
        return false
    }

    @objc private func openSettings() { settingsWindow.show() }
    @objc private func openRamadan() { ramadanWindow.show() }
    @objc private func openStory() { storyWindow.show() }
    @objc private func openJournal() { journalWindow.show() }
    @objc private func openGuide() { guideWindow.show() }
    @objc private func downloadUpdate() { UpdateChecker.shared.download() }
    @objc private func openMorning() { adhkarWindow.show(.morning) }
    @objc private func openEvening() { adhkarWindow.show(.evening) }
    @objc private func testLockAction() { testLock() }
    @objc private func quit() { NSApp.terminate(nil) }
}

private extension NotificationCenter {
    func addObserver(forValue name: Notification.Name, _ run: @escaping () -> Void) {
        addObserver(forName: name, object: nil, queue: .main) { _ in run() }
    }
}
