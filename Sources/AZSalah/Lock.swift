import SwiftUI
import AppKit

final class LockModel: ObservableObject {
    enum Stage { case main, snooze, proof }

    @Published var prayer: Prayer = .dhuhr
    @Published var friday = false
    @Published var adhanTime = Date()
    @Published var shownAt = Date()
    @Published var endsAt = Date()
    @Published var headline = ""
    @Published var message = Msg("")
    @Published var palestine = Msg("")
    @Published var snoozesLeft = 1
    @Published var appear = false
    @Published var stage: Stage = .main
    /// The short reflection question on the "I prayed" screen; it changes every time.
    enum Reflect: Int { case read, ayah, dua }
    @Published var reflect: Reflect = .read
    @Published var reflectSurahs: [String] = []
    @Published var reflectText = ""
    @Published var snoozeUnlockAt = Date()
    @Published var snoozeLine = Msg("")
    @Published var snoozeHadith = Msg("")
    @Published var streak = 0
    @Published var todayDone: Set<Prayer> = []
    /// Replaces "حان الآن موعد صلاة" on follow-up locks (e.g. "وقت العصر قرّب يخلص").
    @Published var note: String?
    @Published var allowEmergency = true
    /// The "try the prayer screen" preview: nothing is written to the prayer log.
    @Published var isTest = false
    /// Prayer-buddy QR code revealed on the prayer screen.
    @Published var showBuddy = false
    @Published var proofDua = Msg("")
    static let proofDuas: [Msg] = [
        Msg(tr("ربنا تقبّل منّا إنك أنت السميع العليم"), tr("البقرة ١٢٧")),
        Msg(tr("ربِّ اجعلني مقيم الصلاة ومن ذريتي، ربنا وتقبّل دعاء"), tr("إبراهيم ٤٠")),
        Msg(tr("اللهم أعنّي على ذكرك وشكرك وحسن عبادتك"), tr("رواه أبو داود")),
        Msg(tr("اللهم اجعلها خالصة لوجهك الكريم")),
        Msg(tr("الحمد لله الذي هدانا لهذا وما كنا لنهتدي لولا أن هدانا الله"), tr("الأعراف ٤٣")),
    ]
    static let proofRotator = Rotator(key: "recent.proofDua", memory: 2)
    /// What the user affirms by holding the button — changes every time.
    @Published var pledge = tr("والله صلّيت")
    @Published var pledgeNote = Msg("")
    static let pledges = [
        tr("والله صلّيت"), tr("أُشهد الله إني صلّيت"), tr("الحمد لله… صلّيت"), tr("ربنا شاهد إني صلّيت"),
        tr("صلّيت، والله على ما أقول شهيد"), tr("قمت وصلّيت، الحمد لله"), tr("صلّيتها بفضل الله"),
        tr("أُشهد الله إني صلّيت في وقتها"), tr("والله قمت وصلّيت"), tr("الله يشهد إني صلّيت"),
    ]
    static let pledgeNotes: [Msg] = [
        Msg(tr("الصلاة بينك وبين ربنا… الأداة بتفكّرك بس")),
        Msg(tr("ألم يعلم بأن الله يرى"), tr("العلق ١٤")),
        Msg(tr("ما يلفظ من قول إلا لديه رقيب عتيد"), tr("ق ١٨")),
        Msg(tr("الكلمة دي أمانة… وربنا مطّلع")),
        Msg(tr("يعلم خائنة الأعين وما تخفي الصدور"), tr("غافر ١٩")),
        Msg(tr("لو لسه مصلّيتش، مفيش مشكلة… قوم صلّي وارجع")),
    ]
    static let pledgeRotator = Rotator(key: "recent.pledge", memory: 4)
    static let pledgeNoteRotator = Rotator(key: "recent.pledgeNote", memory: 3)
    var doneAfter: TimeInterval = 180
    var emergencyHold: Double = 2
    /// Which «إزاي أصلّي» tip this prayer screen shows (rotates every time).
    @Published var tipIndex = 0
    var snoozeMinutes = 5
    var snoozeWindowEnd = Date()
    var tz: TimeZone = .current

    /// Snooze is offered only while snoozes remain and we're still early after the adhan.
    func canSnooze(at now: Date) -> Bool { snoozesLeft > 0 && now < snoozeWindowEnd }

    func openSnooze() {
        snoozeLine = SnoozeMotivation.rotator.pick(SnoozeMotivation.lines)
        snoozeHadith = SnoozeMotivation.hadithRotator.pick(SnoozeMotivation.hadith)
        snoozeUnlockAt = Date().addingTimeInterval(8)
        withAnimation(.spring(response: 0.4, dampingFraction: 0.85)) { stage = .snooze }
    }

    func back() { withAnimation(.spring(response: 0.4, dampingFraction: 0.85)) { stage = .main } }
    func openProof() {
        // Next question in the rotation: قريت بإيه → آية لمستك → دعيت بإيه → …
        let n = UserDefaults.standard.integer(forKey: "reflect.next")
        UserDefaults.standard.set(n + 1, forKey: "reflect.next")
        reflect = Reflect(rawValue: n % 3) ?? .read
        reflectSurahs = []; reflectText = ""
        withAnimation(.spring(response: 0.4, dampingFraction: 0.85)) { stage = .proof }
    }

    /// Adds what was picked/written to today's journal (merging with anything already there).
    func saveReflection() {
        let text = reflectText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !reflectSurahs.isEmpty || !text.isEmpty else { return }
        var e = JournalStore.shared.entry()
        for n in reflectSurahs where !e.surahs.contains(n) { e.surahs.append(n) }
        func add(_ old: String) -> String { old.isEmpty ? text : (text.isEmpty ? old : old + "\n" + text) }
        switch reflect {
        case .read: if !text.isEmpty { e.readNext = add(e.readNext) }
        case .ayah: e.ayah = add(e.ayah)
        case .dua: e.duaSelf = add(e.duaSelf)
        }
        JournalStore.shared.save(e)
    }
}

enum LockEnd { case prayed, timeUp, snoozed, emergency }

/// A non-activating panel: it sits over another app's full-screen space and takes clicks and keys
/// without bringing AZ Itqan forward (activating made macOS switch spaces, leaving a screen nobody could press).
private final class LockPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
}

/// The very first click presses the button, even if the panel wasn't the key window yet.
private final class FirstClickHostingView<V: View>: NSHostingView<V> {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}

final class LockController {
    let model = LockModel()
    private var windows: [NSWindow] = []
    private var timer: Timer?
    private var screenObserver: Any?
    private var keyMonitor: Any?
    private var escSince: Date?
    var onEnd: ((LockEnd) -> Void)?
    var isShowing: Bool { !windows.isEmpty }

    func show(prayer: Prayer, adhanTime: Date, duration: TimeInterval, settings: AppSettings,
              snoozesLeft: Int, friday: Bool, note: String? = nil, allowEmergency: Bool = true) {
        let pick = MessagePicker.adhanMessage(for: prayer, friday: friday)
        let tz = settings.location.timeZone
        LockLog.write("lock shown: prayer=\(prayer.rawValue) adhan=\(adhanTime) note=\(note ?? "-")")
        model.prayer = prayer
        model.friday = friday
        model.adhanTime = adhanTime
        model.shownAt = Date()
        model.endsAt = Date().addingTimeInterval(duration)
        model.headline = pick.headline
        model.message = pick.msg
        model.palestine = MessagePicker.palestineRotator.pick(Palestine.items)
        model.snoozesLeft = snoozesLeft
        model.doneAfter = TimeInterval(settings.effDoneAfterMinutes * 60)
        model.emergencyHold = settings.emergencyHoldSeconds
        let n = UserDefaults.standard.integer(forKey: "guide.next")
        UserDefaults.standard.set(n + 1, forKey: "guide.next")
        model.tipIndex = n % PrayerGuide.motions.count
        model.snoozeMinutes = settings.snoozeMinutes
        model.snoozeWindowEnd = adhanTime.addingTimeInterval(TimeInterval(settings.snoozeWindowMinutes * 60))
        model.tz = tz
        model.stage = .main
        model.isTest = false
        model.showBuddy = false
        model.proofDua = LockModel.proofRotator.pick(LockModel.proofDuas)
        model.pledge = LockModel.pledgeRotator.pick(LockModel.pledges.map { Msg($0) }).text
        model.pledgeNote = LockModel.pledgeNoteRotator.pick(LockModel.pledgeNotes)
        model.note = note
        model.allowEmergency = allowEmergency
        model.streak = PrayerLog.streak(until: Date(), tz: tz)
        model.todayDone = PrayerLog.prayed(on: Date(), tz: tz)

        if windows.isEmpty {
            model.appear = false
            buildWindows(fade: true)
        }
        startGuards()
    }

    /// One panel per screen, above everything including full-screen apps.
    private func buildWindows(fade: Bool) {
        for (i, screen) in NSScreen.screens.enumerated() {
            let w = LockPanel(contentRect: screen.frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
            w.isFloatingPanel = true
            w.becomesKeyOnlyIfNeeded = false
            w.hidesOnDeactivate = false
            w.level = NSWindow.Level(rawValue: Int(CGShieldingWindowLevel()))
            w.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
            w.isOpaque = false
            w.backgroundColor = .clear
            w.hasShadow = false
            w.isReleasedWhenClosed = false
            w.animationBehavior = .none
            let scale = LockView.scale(for: screen.frame.height)
            let view = LockView(model: model, primary: i == 0, scale: scale) { [weak self] reason in self?.finish(reason) }
                .environment(\.layoutDirection, Lang.dir)
            w.contentView = FirstClickHostingView(rootView: view)
            w.setFrame(screen.frame, display: true)
            w.alphaValue = fade ? 0 : 1
            w.orderFrontRegardless()
            windows.append(w)
        }
        windows.first?.makeKey()
        if fade {
            NSAnimationContext.runAnimationGroup { ctx in
                ctx.duration = 0.6
                windows.forEach { $0.animator().alphaValue = 1 }
            }
        }
    }

    private func startGuards() {
        // Keep the screen on top and typable (space changes, other apps grabbing focus).
        // Nothing here unlocks by itself.
        timer?.invalidate()
        let t = Timer(timeInterval: 0.5, repeats: true) { [weak self] _ in self?.holdFront() }
        RunLoop.main.add(t, forMode: .common)
        timer = t
        if screenObserver == nil {
            screenObserver = NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification,
                                                                    object: nil, queue: .main) { [weak self] _ in
                guard let self, self.isShowing else { return }
                self.windows.forEach { $0.orderOut(nil) }
                self.windows = []
                self.buildWindows(fade: false)
            }
        }
        // A keyboard way out in case the pointer can't reach a button: hold Esc (same rule as the emergency button).
        if keyMonitor == nil {
            keyMonitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] e in
                guard let self, self.isShowing else { return e }
                // ⌘Q/W/H/M must not reach the app hidden behind the prayer screen.
                if e.modifierFlags.contains(.command), [12, 13, 4, 46].contains(e.keyCode) { return nil }
                guard e.keyCode == 53, self.model.allowEmergency || self.model.isTest else { return e }
                if e.type == .keyUp { self.escSince = nil; return nil }
                let since = self.escSince ?? Date()
                self.escSince = since
                let need = self.model.isTest ? 0 : max(3, self.model.emergencyHold)
                if Date().timeIntervalSince(since) >= need { self.escSince = nil; self.finish(.emergency) }
                return nil
            }
        }
    }

    private func holdFront() {
        guard isShowing else { return }
        windows.forEach { $0.orderFrontRegardless() }
        if !windows.contains(where: { $0.isKeyWindow }) { windows.first?.makeKey() }
        // Held Esc without key repeat (some keyboards): check the physical key.
        if let since = escSince {
            if !CGEventSource.keyState(.combinedSessionState, key: 53) { escSince = nil }
            else if Date().timeIntervalSince(since) >= max(3, model.emergencyHold) { escSince = nil; finish(.emergency) }
        }
    }

    func finish(_ reason: LockEnd) {
        guard isShowing else { return }
        switch reason {
        case _ where model.isTest: break
        case .prayed: PrayerLog.mark(model.prayer, on: model.adhanTime, tz: model.tz, .prayed)
        case .emergency: PrayerLog.mark(model.prayer, on: model.adhanTime, tz: model.tz, .emergency)
        default: break
        }
        timer?.invalidate(); timer = nil
        if let o = screenObserver { NotificationCenter.default.removeObserver(o); screenObserver = nil }
        if let m = keyMonitor { NSEvent.removeMonitor(m); keyMonitor = nil }
        escSince = nil
        let closing = windows
        windows = []
        NSAnimationContext.runAnimationGroup({ ctx in
            ctx.duration = 0.45
            closing.forEach { $0.animator().alphaValue = 0 }
        }, completionHandler: {
            closing.forEach { $0.orderOut(nil) }
        })
        onEnd?(reason)
    }
}

// MARK: - Press-and-hold control

final class HoldState: ObservableObject {
    @Published var progress: Double = 0
    var timer: Timer?
}

/// A capsule that fills while pressed and fires after `seconds`.
struct HoldButton: View {
    let title: String
    let holdingTitle: String
    var seconds: Double = 3
    var tint: Color = Ink.accent
    var prominent = true
    let action: () -> Void
    @StateObject private var hold = HoldState()

    var body: some View {
        ZStack {
            Capsule().fill(prominent ? Ink.wash(0.10) : tint.opacity(0.10))
            GeometryReader { g in
                Capsule().fill(prominent ? AnyShapeStyle(Ink.accentGradient) : AnyShapeStyle(tint.opacity(0.35)))
                    .frame(width: max(0, g.size.width * hold.progress))
                    .frame(maxWidth: .infinity, alignment: .trailing) // fills right-to-left
            }
            Text(hold.progress > 0 ? holdingTitle : title)
                .font(AZFont.ui(prominent ? 15 : 12, prominent ? .bold : .medium))
                .foregroundColor(prominent ? (hold.progress > 0.5 ? Ink.onAccent : Ink.text) : tint)
        }
        .frame(width: prominent ? 320 : 190, height: prominent ? 50 : 36)
        .clipShape(Capsule())
        .overlay(Capsule().strokeBorder(prominent ? Ink.accent.opacity(0.5) : tint.opacity(0.4), lineWidth: 0.8))
        .environment(\.layoutDirection, .leftToRight)
        .contentShape(Capsule())
        .onLongPressGesture(minimumDuration: seconds, maximumDistance: 40, pressing: { pressing in
            hold.timer?.invalidate()
            if pressing {
                let start = Date()
                let t = Timer(timeInterval: 1 / 30, repeats: true) { [weak hold] _ in
                    hold?.progress = min(1, Date().timeIntervalSince(start) / seconds)
                }
                RunLoop.main.add(t, forMode: .common)
                hold.timer = t
            } else {
                withAnimation(.easeOut(duration: 0.2)) { hold.progress = 0 }
            }
        }, perform: {
            hold.timer?.invalidate()
            action()
        })
    }
}

// MARK: - View

struct LockView: View {
    @ObservedObject var model: LockModel
    @ObservedObject private var adhan = AdhanPlayer.shared
    let primary: Bool
    var scale: CGFloat = 1
    let onEnd: (LockEnd) -> Void

    /// The arch holds: name, message, countdown and the tip card. Everything under it (buttons, footer)
    /// needs ~330 pt, so the arch is scaled to whatever is left — no overlap on a 13–14" laptop screen.
    static let archHeight: CGFloat = 790
    static func scale(for screenHeight: CGFloat) -> CGFloat { min(1, max(0.55, (screenHeight - 330) / archHeight)) }

    var body: some View {
        TimelineView(.periodic(from: .now, by: 1)) { tl in
            let now = tl.date
            // Counts down to when "صلّيت" unlocks; the screen itself only opens after the testimony.
            let left = model.shownAt.addingTimeInterval(model.doneAfter).timeIntervalSince(now)
            let total = max(1, model.doneAfter)
            ZStack {
                background
                VStack(spacing: 0) {
                    Spacer(minLength: 30)
                    archContent(left: left, total: total)
                        .scaleEffect(scale)
                        .frame(width: 640 * scale, height: LockView.archHeight * scale)
                    Spacer(minLength: 20)
                    if primary { actions(now: now) }
                    Spacer(minLength: 24)
                    footer
                }
                .padding(.vertical, 28)
                .opacity(model.appear ? 1 : 0)
                .offset(y: model.appear ? 0 : 18)
                .blur(radius: primary && model.stage != .main ? 8 : 0)

                if primary && model.isTest {
                    VStack {
                        HStack {
                            Text(tr("تجربة · مش هتتسجل"))
                                .font(AZFont.ui(12, .semibold)).foregroundColor(Ink.onAccent)
                                .padding(.horizontal, 12).padding(.vertical, 6)
                                .background(Capsule().fill(Ink.gold))
                            Spacer()
                        }
                        Spacer()
                    }
                    .padding(28)
                }

                if primary && adhan.isPlaying {
                    VStack {
                        HStack {
                            Spacer()
                            Button { AdhanPlayer.shared.stop() } label: {
                                HStack(spacing: 6) { Image(systemName: "speaker.slash.fill"); Text(tr("اسكت الأذان")) }
                                    .font(AZFont.ui(12, .semibold)).foregroundColor(Ink.text)
                                    .padding(.horizontal, 14).padding(.vertical, 8)
                                    .background(Capsule().fill(Ink.wash(0.10)))
                                    .overlay(Capsule().strokeBorder(Ink.wash(0.18), lineWidth: 0.8))
                            }.buttonStyle(.plain)
                        }
                        Spacer()
                    }
                    .padding(28)
                    .transition(.opacity)
                }

                if primary && model.stage != .main {
                    Color.black.opacity(0.45).ignoresSafeArea()
                        .transition(.opacity)
                    Group {
                        if model.stage == .snooze { snoozeSheet(now: now) } else { proofSheet }
                    }
                    .transition(.scale(scale: 0.96).combined(with: .opacity))
                }
            }
        }
        .foregroundColor(Ink.text)
        .modifier(Themed())
        .onAppear { withAnimation(.easeOut(duration: 0.9).delay(0.1)) { model.appear = true } }
    }

    private var background: some View {
        ZStack {
            Ink.window
            RadialGradient(colors: [IslandTheme.current.glow.opacity(Ink.light ? 0.10 : 0.45), .clear], center: .center, startRadius: 10, endRadius: 620)
            RadialGradient(colors: [Ink.accent.opacity(0.10), .clear], center: UnitPoint(x: 0.5, y: 0.32), startRadius: 0, endRadius: 360)
            if model.prayer == .fajr {
                // Fajr: a darker night with the dawn rising from the bottom.
                Color.black.opacity(Ink.light ? 0 : 0.35)
                LinearGradient(stops: [.init(color: .clear, location: 0.55),
                                       .init(color: IslandTheme.current.glow.opacity(0.22), location: 0.8),
                                       .init(color: Ink.gold.opacity(0.22), location: 1)], startPoint: .top, endPoint: .bottom)
            }
        }
        .ignoresSafeArea()
    }

    private func archContent(left: TimeInterval, total: TimeInterval) -> some View {
        ZStack {
            // The arch fades out at the bottom instead of ending on a hard edge.
            ZStack {
                MihrabArch().fill(LinearGradient(colors: [Ink.wash(0.06), Ink.wash(0.015)], startPoint: .top, endPoint: .bottom))
                AccentBorder(shape: ArchInsettable(), width: 1.4)
            }
            .mask(LinearGradient(stops: [.init(color: .black, location: 0), .init(color: .black, location: 0.72),
                                         .init(color: .clear, location: 1)], startPoint: .top, endPoint: .bottom))
            VStack(spacing: 14) {
                Spacer(minLength: 84)
                ZStack {
                    Circle().fill(Ink.accent.opacity(0.12)).frame(width: 54, height: 54)
                    Image(systemName: "moon.stars.fill").font(.system(size: 20)).foregroundStyle(Ink.accentGradient)
                }
                Text(model.note ?? tr("حان الآن موعد صلاة")).font(AZFont.ui(17, .medium))
                    .foregroundColor(model.note == nil ? Ink.muted : Ink.gold)
                Text(model.prayer.arabic(friday: model.friday))
                    .font(AZFont.thuluth(86))
                    .foregroundStyle(LinearGradient(colors: [Ink.text, Ink.accent], startPoint: .top, endPoint: .bottom))
                    .shadow(color: Ink.accent.opacity(0.25), radius: 18)
                    .padding(.top, -8)
                Text(AR.time(model.adhanTime, tz: model.tz, ampm: true)).font(AZFont.ui(14, .medium)).foregroundColor(Ink.muted)
                ornament
                Text(model.headline).font(AZFont.ui(18, .semibold)).foregroundColor(Ink.accent)
                Text(model.message.text)
                    .font(AZFont.naskh(30))
                    .multilineTextAlignment(.center)
                    .lineSpacing(6)
                    .frame(maxWidth: 520)
                    .fixedSize(horizontal: false, vertical: true)
                if let s = model.message.source {
                    Text(s).font(AZFont.ui(13)).foregroundColor(Ink.muted)
                }
                if model.prayer == .fajr { FajrSteps().frame(width: 420, height: 46).padding(.top, 4) }
                countdown(left: left, total: total).padding(.top, 8)
                PrayerTipCard(index: model.tipIndex).padding(.top, 6)
                Spacer(minLength: 24)
            }
            .padding(.horizontal, 44)
        }
        .frame(width: 640, height: LockView.archHeight)
    }

    private var ornament: some View {
        HStack(spacing: 10) {
            LinearGradient(colors: [.clear, Ink.gold.opacity(0.7)], startPoint: .leading, endPoint: .trailing).frame(width: 90, height: 1)
            AZSwoosh().fill(Ink.gold).frame(width: 20, height: 12)
            LinearGradient(colors: [Ink.gold.opacity(0.7), .clear], startPoint: .leading, endPoint: .trailing).frame(width: 90, height: 1)
        }
    }

    private func countdown(left: TimeInterval, total: TimeInterval) -> some View {
        ZStack {
            Circle().stroke(Ink.wash(0.1), lineWidth: 5)
            Circle().trim(from: 0, to: CGFloat(max(0, left) / total))
                .stroke(AngularGradient(colors: [Ink.violet, Ink.accent, Ink.violet], center: .center),
                        style: StrokeStyle(lineWidth: 5, lineCap: .round))
                .rotationEffect(.degrees(-90))
                .animation(.linear(duration: 1), value: left)
            VStack(spacing: 2) {
                if left > 0 {
                    Text(AR.clock(left)).font(AZFont.ui(26, .bold).monospacedDigit()).foregroundColor(Ink.accent)
                    Text(tr("قوم اتوضّى")).font(AZFont.ui(10)).foregroundColor(Ink.muted)
                } else {
                    Image(systemName: "figure.stand").font(.system(size: 26)).foregroundColor(Ink.accent)
                    Text(tr("صلّيت؟ أكّد تحت")).font(AZFont.ui(10)).foregroundColor(Ink.muted)
                }
            }
        }
        .frame(width: 116, height: 116)
    }

    // MARK: main actions

    private func actions(now: Date) -> some View {
        let waitDone = model.shownAt.addingTimeInterval(model.doneAfter).timeIntervalSince(now)
        return VStack(spacing: 12) {
            Button { if waitDone <= 0 { model.openProof() } } label: {
                HStack(spacing: 7) {
                    Image(systemName: "checkmark.seal.fill")
                    Text(waitDone > 0 ? trf("صلّيت (متاح بعد %@)", AR.clock(waitDone)) : tr("صلّيت، الحمد لله"))
                }
                .font(AZFont.ui(15, .bold))
                .foregroundColor(Ink.onAccent)
                .padding(.horizontal, 24).padding(.vertical, 12)
                .background(Capsule().fill(waitDone > 0 ? AnyShapeStyle(Ink.wash(0.3)) : AnyShapeStyle(Ink.accentGradient)))
            }
            .buttonStyle(.plain)

            HStack(spacing: 16) {
                if model.canSnooze(at: now) {
                    Button { model.openSnooze() } label: {
                        Text(tr("محتاج تأجّل؟")).underline()
                    }
                    .buttonStyle(.plain)
                    if model.allowEmergency { Text("·") }
                }
                if model.allowEmergency {
                    HoldButton(title: model.emergencyHold > 2 ? trf("طوارئ حقيقية (اضغط %@ ثواني)", AR.num(Int(model.emergencyHold))) : tr("طوارئ حقيقية (اضغط مطوّل)"),
                               holdingTitle: tr("استمر…"), seconds: model.emergencyHold,
                               tint: Ink.tint(0xFFB4A6), prominent: false) { onEnd(.emergency) }
                }
            }
            .font(AZFont.ui(12, .medium))
            .foregroundColor(Ink.muted.opacity(0.85))

            if model.showBuddy {
                EmptyView()       // make room for the QR card
            } else if model.canSnooze(at: now) {
                Text(trf("التأجيل مرة واحدة بس، ولحد %@ دقايق", AR.num(model.snoozeMinutes)))
                    .font(AZFont.ui(11)).foregroundColor(Ink.muted.opacity(0.6))
            } else {
                Text(tr("مفيش تأجيل… قوم صلّي دلوقتي")).font(AZFont.ui(11)).foregroundColor(Ink.muted.opacity(0.6))
            }

            // Prayer buddy: a small button that reveals the QR code for the phone.
            if primary && Buddy.enabled {
                if model.showBuddy {
                    BuddyQRCard(prayer: model.prayer, friday: model.friday)
                        .transition(.opacity.combined(with: .scale(scale: 0.95)))
                } else {
                    Button { withAnimation(.spring(response: 0.4, dampingFraction: 0.8)) { model.showBuddy = true } } label: {
                        HStack(spacing: 6) {
                            Image(systemName: "person.2.fill").font(.system(size: 11))
                            Text(Buddy.name.isEmpty ? tr("صلّي مع صاحبك") : trf("صلّي مع %@", Buddy.name))
                                .font(AZFont.ui(12, .medium))
                        }
                        .foregroundColor(Ink.text)
                        .padding(.horizontal, 14).padding(.vertical, 6)
                        .background(Capsule().fill(Ink.violet.opacity(0.2)))
                        .overlay(Capsule().strokeBorder(Ink.sky.opacity(0.5), lineWidth: 0.6))
                    }
                    .buttonStyle(.plain)
                    .padding(.top, 4)
                }
            }
        }
    }

    // MARK: sheets

    private func sheet<C: View>(@ViewBuilder _ content: () -> C) -> some View {
        VStack(spacing: 16) { content() }
            .padding(34)
            .frame(width: 600)
            .background(RoundedRectangle(cornerRadius: 26).fill(Ink.light ? Color.white.opacity(0.97) : (IslandTheme.current.id == "az" ? AZ.night : IslandTheme.current.mid).opacity(0.94)))
            .overlay(RoundedRectangle(cornerRadius: 26).strokeBorder(Ink.wash(0.12), lineWidth: 0.8))
    }

    private func snoozeSheet(now: Date) -> some View {
        let wait = model.snoozeUnlockAt.timeIntervalSince(now)
        return sheet {
            Image(systemName: "hourglass").font(.system(size: 26)).foregroundColor(Ink.accent)
            Text(tr("مفيش حاجة أهم من الصلاة دلوقتي")).font(AZFont.ui(22, .bold))
            VStack(spacing: 4) {
                Text(model.snoozeLine.text)
                if let s = model.snoozeLine.source { Text(s) }
            }
            .font(AZFont.ui(15)).foregroundColor(Ink.muted).multilineTextAlignment(.center)
            VStack(spacing: 2) {
                Text(model.snoozeHadith.text)
                    .font(AZFont.naskh(22)).foregroundColor(Ink.text.opacity(0.92)).multilineTextAlignment(.center)
                if let src = model.snoozeHadith.source {
                    Text(src).font(AZFont.ui(11)).foregroundColor(Ink.muted)
                }
            }
            .padding(.top, 4)
            HStack(spacing: 12) {
                Button { model.back() } label: {
                    HStack(spacing: 7) { Image(systemName: "figure.stand"); Text(tr("هقوم أصلّي")) }
                        .font(AZFont.ui(15, .bold)).foregroundColor(Ink.onAccent)
                        .padding(.horizontal, 24).padding(.vertical, 12)
                        .background(Capsule().fill(Ink.accentGradient))
                }
                .buttonStyle(.plain)
                Button { if wait <= 0 { onEnd(.snoozed) } } label: {
                    Text(wait > 0 ? trf("أأجّل %@ دقايق (استنى %@)", AR.num(model.snoozeMinutes), AR.num(Int(ceil(wait))))
                                  : trf("أأجّل %@ دقايق", AR.num(model.snoozeMinutes)))
                        .font(AZFont.ui(13, .semibold))
                        .foregroundColor(Ink.muted.opacity(wait > 0 ? 0.5 : 1))
                        .padding(.horizontal, 18).padding(.vertical, 10)
                        .background(Capsule().fill(Ink.wash(0.06)))
                        .overlay(Capsule().strokeBorder(Ink.wash(0.14), lineWidth: 0.8))
                }
                .buttonStyle(.plain)
            }
            .padding(.top, 8)
            Text(model.snoozesLeft <= 1 ? tr("ده التأجيل الوحيد في الصلاة دي") : trf("باقي %@ تأجيل في الصلاة دي", AR.num(model.snoozesLeft)))
                .font(AZFont.ui(11)).foregroundColor(Ink.muted.opacity(0.7))
        }
    }

    private var proofSheet: some View {
        sheet {
            Text(trf("الحمد لله… صلّيت %@", model.prayer.arabic(friday: model.friday))).font(AZFont.naskh(36))
            VStack(spacing: 3) {
                Text(model.proofDua.text).font(AZFont.naskh(22)).foregroundColor(Ink.gold).multilineTextAlignment(.center)
                if let s = model.proofDua.source { Text(s).font(AZFont.ui(11)).foregroundColor(Ink.muted) }
            }
            ReflectCard(model: model)
            HoldButton(title: trf("اضغط ٣ ثواني: «%@»", model.pledge), holdingTitle: tr("تقبّل الله…"), seconds: 3) {
                model.saveReflection(); onEnd(.prayed)
            }
            HStack(spacing: 12) {
                ForEach(Prayer.fard, id: \.self) { p in
                    let done = model.todayDone.contains(p)
                    VStack(spacing: 4) {
                        Circle().fill(done ? AnyShapeStyle(Ink.accent) : AnyShapeStyle(Ink.wash(0.12)))
                            .overlay(Circle().strokeBorder(p == model.prayer ? Ink.accent : .clear, lineWidth: 1.2))
                            .frame(width: 12, height: 12)
                        Text(p.arabic(friday: model.friday)).font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
                    }
                }
            }
            .padding(.top, 4)
            Text(model.streak > 0 ? trf("%@ أيام متتالية ما فاتتكش صلاة — الحمد لله", AR.num(model.streak))
                                  : tr("ابدأ سلسلتك النهارده… خمس صلوات في وقتها"))
                .font(AZFont.ui(12.5, .semibold)).foregroundColor(Ink.accent)
            Text(tr("السجل ده على جهازك بس، ومحدش بيشوفه غيرك")).font(AZFont.ui(10.5)).foregroundColor(Ink.muted.opacity(0.7))
            Button { model.back() } label: { Text(tr("لسه هصلّي")).underline() }
                .buttonStyle(.plain).font(AZFont.ui(12)).foregroundColor(Ink.muted)
        }
    }

    // MARK: footer

    private var footer: some View {
        HStack(alignment: .center, spacing: 14) {
            if primary {
                AZMark(letterColor: Ink.text, slashColor: Ink.accent).frame(width: 46, height: 32)
            } else {
                Color.clear.frame(width: 46, height: 32)
            }
            Spacer()
            HStack(spacing: 10) {
                PalestineFlag().frame(width: 30, height: 20)
                VStack(alignment: .leading, spacing: 2) {
                    Text(tr("لا تنسَ فلسطين في سجودك")).font(AZFont.ui(12, .semibold))
                    Text(model.palestine.text).font(AZFont.ui(12)).foregroundColor(Ink.muted).lineLimit(1)
                }
            }
            .padding(.horizontal, 14).padding(.vertical, 9)
            .background(RoundedRectangle(cornerRadius: 14).fill(Ink.wash(0.06)))
            .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.wash(0.1), lineWidth: 0.6))
            Spacer()
            Color.clear.frame(width: 46, height: 46)
        }
        .padding(.horizontal, 40)
    }
}

/// Insettable wrapper so the arch can use AccentBorder.
struct ArchInsettable: InsettableShape {
    var amount: CGFloat = 0
    func path(in rect: CGRect) -> Path { MihrabArch().path(in: rect.insetBy(dx: amount, dy: amount)) }
    func inset(by a: CGFloat) -> ArchInsettable { ArchInsettable(amount: amount + a) }
}

/// On the "I prayed" screen: one short question that changes each time (what you recited / a verse that
/// touched you / what you asked for). Optional — it never blocks closing. Answers go to يومياتي.
struct ReflectCard: View {
    @ObservedObject var model: LockModel
    var body: some View {
        VStack(alignment: .leading, spacing: 9) {
            HStack {
                Label(title, systemImage: icon).font(AZFont.ui(13.5, .semibold)).foregroundColor(Ink.accent)
                Spacer()
                Text(tr("اختياري · بيتحفظ في يومياتك")).font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
            }
            if model.reflect == .read {
                ToggleChips(items: ShortSurahs.chips, selected: Set(model.reflectSurahs)) { n in
                    if let i = model.reflectSurahs.firstIndex(of: n) { model.reflectSurahs.remove(at: i) } else { model.reflectSurahs.append(n) }
                }
            }
            Group {
                if RenderMode.offscreen {
                    Text(hint).foregroundColor(Ink.muted).frame(maxWidth: .infinity, alignment: .leading)
                } else {
                    TextField(hint, text: $model.reflectText).textFieldStyle(.plain).rtlField()
                }
            }
            .font(AZFont.ui(13))
            .padding(9)
            .background(RoundedRectangle(cornerRadius: 10).fill(Ink.wash(0.06)))
            .overlay(RoundedRectangle(cornerRadius: 10).strokeBorder(Ink.line, lineWidth: 0.6))
        }
        .padding(14)
        .background(RoundedRectangle(cornerRadius: 16).fill(Ink.wash(0.05)))
        .overlay(RoundedRectangle(cornerRadius: 16).strokeBorder(Ink.line, lineWidth: 0.6))
    }
    private var title: String {
        switch model.reflect {
        case .read: return tr("قريت بإيه في الصلاة دي؟")
        case .ayah: return tr("في آية لمستك في الصلاة دي؟")
        case .dua: return tr("دعيت بإيه في الصلاة دي؟")
        }
    }
    private var icon: String {
        switch model.reflect { case .read: return "book.fill"; case .ayah: return "sparkles"; case .dua: return "hands.sparkles.fill" }
    }
    private var hint: String {
        switch model.reflect {
        case .read: return tr("أو اكتب سورة / آيات تانية…")
        case .ayah: return tr("اكتب الآية أو معناها…")
        case .dua: return tr("اكتب دعوتك…")
        }
    }
}

/// Fajr only: footsteps walking across to the mihrab, each one lighting up then leaving a soft glow.
/// Horizontal only, calm, and it runs only while the prayer screen is on screen.
struct FajrSteps: View {
    var count = 14
    var mini = false
    static let step = 0.26, rest = 2.4
    var body: some View {
        TimelineView(.animation(minimumInterval: 1.0 / 30)) { tl in
            let cycle = Double(count) * Self.step + Self.rest
            let t = tl.date.timeIntervalSinceReferenceDate.truncatingRemainder(dividingBy: cycle)
            GeometryReader { g in
                let w = g.size.width, h = g.size.height
                let edge: CGFloat = mini ? 8 : 22
                let mihrabX: CGFloat = Lang.en ? w - edge : edge          // walking towards the mihrab
                let startX: CGFloat = Lang.en ? 6 : w - 6
                ZStack {
                    ForEach(0..<count, id: \.self) { i in
                        let b = brightness(t - Double(i) * Self.step)
                        let x = startX + (mihrabX - startX) * CGFloat(i) / CGFloat(count) * 0.85
                        Capsule()
                            .fill(b > 0.6 ? Ink.accent : Ink.gold)
                            .frame(width: mini ? 9 : 16, height: mini ? 5 : 9)
                            .rotationEffect(.degrees(Lang.en ? 0 : 180))
                            .opacity(b)
                            .shadow(color: Ink.accent.opacity(b > 0.6 ? 0.8 : 0), radius: 6)
                            .position(x: x, y: h / 2 + (i % 2 == 0 ? (mini ? -3 : -6) : (mini ? 4 : 8)))
                    }
                    let lit = t >= Double(count) * Self.step && t < Double(count) * Self.step + 1.8
                    MihrabMini()
                        .stroke(Ink.gold, lineWidth: 1.6)
                        .frame(width: mini ? 14 : 26, height: mini ? 19 : 34)
                        .shadow(color: Ink.gold.opacity(lit ? 0.9 : 0.2), radius: lit ? 12 : 3)
                        .position(x: mihrabX, y: h / 2)
                }
            }
        }
        .environment(\.layoutDirection, .leftToRight)
        .allowsHitTesting(false)
    }

    private func brightness(_ local: Double) -> Double {
        if local < 0 { return 0 }
        if local < 0.25 { return local / 0.25 }
        if local < 1.6 { return 1 - (local - 0.25) / 1.35 * 0.62 }
        return max(0, 0.38 * (1 - (local - 1.6) / 1.2))
    }
}

/// A small mihrab arch outline.
struct MihrabMini: Shape {
    func path(in r: CGRect) -> Path {
        var p = Path()
        p.move(to: CGPoint(x: r.minX, y: r.maxY))
        p.addLine(to: CGPoint(x: r.minX, y: r.minY + r.height * 0.45))
        p.addQuadCurve(to: CGPoint(x: r.midX, y: r.minY), control: CGPoint(x: r.minX, y: r.minY + r.height * 0.05))
        p.addQuadCurve(to: CGPoint(x: r.maxX, y: r.minY + r.height * 0.45), control: CGPoint(x: r.maxX, y: r.minY + r.height * 0.05))
        p.addLine(to: CGPoint(x: r.maxX, y: r.maxY))
        return p
    }
}

/// Small card under the countdown: one «إزاي أصلّي» tip with its moving figure. Changes every prayer.
struct PrayerTipCard: View {
    let index: Int
    var body: some View {
        let t = PrayerGuide.tips[index % PrayerGuide.tips.count]
        HStack(spacing: 10) {
            PrayerFigure(motion: PrayerGuide.motions[index % PrayerGuide.motions.count]).frame(width: 74, height: 70)
            VStack(alignment: .leading, spacing: 2) {
                Text(t.title).font(AZFont.ui(11.5, .bold)).foregroundColor(Ink.gold)
                Text(t.tip).font(AZFont.ui(13, .semibold)).foregroundColor(Ink.text).fixedSize(horizontal: false, vertical: true)
                Text(t.source).font(AZFont.ui(9.5)).foregroundColor(Ink.muted)
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 12).padding(.vertical, 8)
        .frame(width: 340)
        .background(RoundedRectangle(cornerRadius: 16).fill(Ink.wash(0.05)))
        .overlay(RoundedRectangle(cornerRadius: 16).strokeBorder(Ink.tint(0x3BC79A).opacity(0.4), lineWidth: 1))
    }
}
