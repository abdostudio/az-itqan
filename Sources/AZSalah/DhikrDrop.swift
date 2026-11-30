import SwiftUI
import AppKit

/// After "I prayed": the adhkar drop out of the notch one by one, like a drop of ink that stretches
/// out of the notch, detaches, shows its words, then flows back in. Drawn with a "gooey" Canvas
/// (blur + alpha threshold) so the drop and the notch melt together.
///
/// - Each dhikr shows whole (up to 3 lines), for as long as it takes to read calmly.
/// - Hovering a drop pauses it.
/// - Counted adhkar (×10, ٣٣) wait for taps: every tap counts; they leave when the count is done
///   or on «بعدين». Short repeats (أستغفر الله ×3) drop again by themselves.
final class DhikrDrop: ObservableObject {
    static let shared = DhikrDrop()

    struct Line {
        let phrases: [String]
        var times = 1
        var badge: String? = nil
        /// Tap-to-count targets per phrase (e.g. [33, 33, 33] for the tasbih, [10] for the tahlil).
        var counts: [Int]? = nil
        init(_ phrases: [String], times: Int = 1, badge: String? = nil, counts: [Int]? = nil) {
            self.phrases = phrases; self.times = times; self.badge = badge; self.counts = counts
        }
    }

    struct Pill {
        let text: String          // the whole dhikr (or the current phrase for counted ones)
        let phrases: [String]
        let index: Int            // repeat index (auto repeats)
        let of: Int
        let size: CGSize
        let hold: Double          // seconds on screen
        let counts: [Int]?        // always nil now: everything leaves by itself
        var badge: String? = nil  // e.g. «٣٣ مرة», «١٠ مرات»
        var counted: Bool { counts != nil }
        var target: Int { counts?.reduce(0, +) ?? 0 }
    }

    static let down = 0.55, up = 0.42, gap = 0.06
    static let font = NSFont.systemFont(ofSize: 15, weight: .semibold)
    static let maxWidth: CGFloat = 520

    @Published private(set) var start: Date?
    @Published private(set) var pills: [Pill] = []
    @Published var tapped = 0               // taps on the current counted pill
    var onFinish: (() -> Void)?

    // A clock that can stop: hovering, or a counted dhikr waiting for taps, freezes it.
    /// True while the clock is stopped (hover / waiting for taps): the drawing pauses too, so it costs no CPU.
    @Published private(set) var frozen = false
    private var frozenSince: Date?
    private var accumulated: Double = 0
    private var resumedAt: Date?
    private var tick: Timer?
    var hovering = false { didSet { updateClock() } }

    var now: Double { accumulated + (resumedAt.map { Date().timeIntervalSince($0) } ?? 0) }

    func play(_ lines: [Line]) {
        var out: [Pill] = []
        for l in lines {
            let whole = l.phrases.joined(separator: l.counts == nil ? (Lang.en ? ", " : "، ") : " · ")
            // Repeated adhkar (×33, ×10) show once with a small badge and leave by themselves.
            let badge: String? = l.badge ?? l.counts.map { c in
                c.count > 1 ? tr("٣٣ مرة") : trf("%@ مرات", AR.num(c.first ?? 10))
            }
            let size = Self.measure(whole, extra: badge == nil ? 0 : 64)
            let words = whole.split(separator: " ").count
            let hold = max(2.0, min(8, 1.6 + Double(words) * 0.4))
            let reps = l.counts == nil ? max(1, l.times) : 1
            for i in 0..<reps {
                out.append(Pill(text: whole, phrases: l.phrases, index: i, of: reps,
                                size: size, hold: l.times > 1 && l.counts == nil ? 1.0 : hold, counts: nil, badge: badge))
            }
        }
        pills = out
        tapped = 0
        accumulated = 0
        resumedAt = Date()
        start = Date()
        tick?.invalidate()
        let t = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in self?.step() }
        RunLoop.main.add(t, forMode: .common)
        tick = t
    }

    func stop() {
        tick?.invalidate(); tick = nil
        resumedAt = nil
        start = nil
    }

    static func measure(_ text: String, extra: CGFloat) -> CGSize {
        let r = (text as NSString).boundingRect(with: NSSize(width: maxWidth - 48 - extra, height: 200),
                                               options: [.usesLineFragmentOrigin], attributes: [.font: font])
        let lines = max(1, min(3, Int(ceil(r.height / 19))))
        return CGSize(width: min(maxWidth, max(120, ceil(r.width) + 48 + extra)), height: 22 + CGFloat(lines) * 24)
    }

    private func len(_ p: Pill) -> Double { Self.down + p.hold + Self.up + Self.gap }

    /// The current pill and where in it we are.
    func state(at t: Double) -> (pill: Pill, i: Int, drop: Double, textAlpha: Double, holding: Bool)? {
        var t = t
        for (i, p) in pills.enumerated() {
            let l = len(p)
            if t < l {
                if t < Self.down { let x = t / Self.down; return (p, i, x, max(0, (x - 0.75) * 4), false) }
                if t < Self.down + p.hold { return (p, i, 1, 1, true) }
                let x = min(1, (t - Self.down - p.hold) / Self.up)
                return (p, i, 1 - x, max(0, 1 - x * 3), false)
            }
            t -= l
        }
        return nil
    }

    /// Runs 10×/s only while drops are on screen.
    private func step() {
        let t = now
        guard let s = state(at: t) else {
            stop()
            onFinish?()
            return
        }
        // A counted dhikr waits in its hold until the count is reached.
        if s.pill.counted && s.holding && tapped < s.pill.target {
            let holdEnd = start(of: s.i) + Self.down + s.pill.hold * 0.98
            if t >= holdEnd { freeze(at: holdEnd) }
        }
        updateClock()
    }

    private func start(of index: Int) -> Double { pills.prefix(index).reduce(0) { $0 + len($1) } }

    private var waitingForTaps: Bool {
        guard let s = state(at: now) else { return false }
        return s.pill.counted && s.holding && tapped < s.pill.target
    }

    private func freeze(at t: Double) { accumulated = t; resumedAt = nil }

    private func updateClock() {
        let shouldRun = !hovering && !(waitingForTaps && resumedAt == nil)
        if shouldRun && resumedAt == nil { resumedAt = Date() }
        if !shouldRun && resumedAt != nil { accumulated = now; resumedAt = nil }
        let f = resumedAt == nil
        if f != frozen { frozen = f; frozenSince = f ? Date() : nil }
        // A counted dhikr nobody touches for 40 s quietly goes back into the notch.
        if f, !hovering, let since = frozenSince, Date().timeIntervalSince(since) > 40 { skip() }
    }

    /// Tap on a counted dhikr: count one. When done, it flows back into the notch.
    func tap() {
        guard let s = state(at: now), s.pill.counted, tapped < s.pill.target else { return }
        tapped += 1
        if tapped >= s.pill.target { skip() }
    }

    /// «بعدين»: leave this dhikr now.
    func skip() {
        guard let s = state(at: now) else { return }
        accumulated = start(of: s.i) + Self.down + s.pill.hold
        resumedAt = hovering ? nil : Date()
        if !hovering { resumedAt = Date() }
        tappedReset(after: s.i)
    }

    private func tappedReset(after i: Int) {
        DispatchQueue.main.asyncAfter(deadline: .now() + Self.up + Self.gap) { [weak self] in self?.tapped = 0 }
    }

    /// Which phrase of a counted pill is current (e.g. tasbih: سبحان الله → الحمد لله → الله أكبر).
    func countedPhrase(_ p: Pill) -> (text: String, done: Int, of: Int) {
        guard let c = p.counts else { return (p.text, 0, 0) }
        var left = tapped
        for (i, n) in c.enumerated() {
            if left < n || i == c.count - 1 { return (p.phrases[min(i, p.phrases.count - 1)], min(left, n), n) }
            left -= n
        }
        return (p.text, 0, 0)
    }
}

/// The drop layer, placed over the notch panel (outside the island's clip).
struct DhikrDropLayer: View {
    @ObservedObject var drop: DhikrDrop
    let notchWidth: CGFloat
    let notchHeight: CGFloat

    var body: some View {
        if drop.start != nil {
            TimelineView(.animation(minimumInterval: nil, paused: drop.frozen)) { _ in
                if let s = drop.state(at: drop.now) {
                    DhikrDropFrame(pill: s.pill, drop: s.drop, textAlpha: s.textAlpha,
                                   notchWidth: notchWidth, notchHeight: notchHeight, live: drop)
                }
            }
            .transition(.opacity)
        }
    }
}

/// One frame of a drop (also used for snapshots).
struct DhikrDropFrame: View {
    let pill: DhikrDrop.Pill
    let drop: Double
    let textAlpha: Double
    let notchWidth: CGFloat
    let notchHeight: CGFloat
    var live: DhikrDrop? = nil

    private func backOut(_ x: Double) -> Double { let c = 1.5; return 1 + (c + 1) * pow(x - 1, 3) + c * pow(x - 1, 2) }

    var body: some View {
        let d = drop
        let e = CGFloat(backOut(pow(d, 1.7)))   // slow start: it stretches out of the notch before it lets go
        let H = pill.size.height + (pill.counted ? 6 : 0)
        let w = 34 + (pill.size.width - 34) * CGFloat(min(1, d * 1.35))
        let pillH = 22 + (H - 22) * CGFloat(min(1, d * 1.2))
        let cy = notchHeight - 8 + e * (H / 2 + 26)
        let radius = min(pillH / 2, 20)
        GeometryReader { g in
            let cx = g.size.width / 2
            ZStack(alignment: .topLeading) {
                Canvas { ctx, _ in
                    ctx.addFilter(.alphaThreshold(min: 0.5, color: .black))
                    ctx.addFilter(.blur(radius: 8))
                    ctx.drawLayer { l in
                        let stub = CGRect(x: cx - notchWidth * 0.32, y: -10, width: notchWidth * 0.64, height: notchHeight + 10)
                        l.fill(Path(roundedRect: stub, cornerRadius: 12), with: .color(.black))
                        let r = CGRect(x: cx - w / 2, y: cy - pillH / 2, width: w, height: pillH)
                        l.fill(Path(roundedRect: r, cornerRadius: radius), with: .color(.black))
                    }
                }
                .allowsHitTesting(false)
                RoundedRectangle(cornerRadius: radius, style: .continuous)
                    .strokeBorder(AZ.lime.opacity(0.85 * max(0, (d - 0.6) * 2.5)), lineWidth: 1)
                    .frame(width: w, height: pillH)
                    .position(x: cx, y: cy)
                    .allowsHitTesting(false)
                content
                    .frame(width: max(0, pill.size.width - 28), height: max(0, pillH - 6))
                    .opacity(textAlpha)
                    .blur(radius: (1 - textAlpha) * 3)
                    .position(x: cx, y: cy)
                if pill.of > 1 && !pill.counted {
                    HStack(spacing: 5) {
                        ForEach(0..<pill.of, id: \.self) { i in
                            Circle()
                                .fill(i <= pill.index ? AnyShapeStyle(AZ.lime) : AnyShapeStyle(Color.clear))
                                .overlay(Circle().strokeBorder(AZ.lime, lineWidth: 1))
                                .frame(width: 6, height: 6)
                        }
                    }
                    .environment(\.layoutDirection, Lang.dir)
                    .opacity(textAlpha)
                    .position(x: cx, y: cy + pillH / 2 + 12)
                    .allowsHitTesting(false)
                }
            }
        }
    }

    @ViewBuilder private var content: some View {
        if pill.counted, let live {
            let c = live.countedPhrase(pill)
            HStack(spacing: 10) {
                Button { live.tap() } label: {
                    HStack(spacing: 9) {
                        ZStack {
                            Circle().stroke(AZ.lime.opacity(0.2), lineWidth: 3)
                            Circle().trim(from: 0, to: CGFloat(c.done) / CGFloat(max(1, c.of)))
                                .stroke(AZ.lime, style: StrokeStyle(lineWidth: 3, lineCap: .round)).rotationEffect(.degrees(-90))
                            Text(AR.num(c.done)).font(AZFont.ui(10, .bold)).foregroundColor(AZ.gold)
                        }
                        .frame(width: 28, height: 28)
                        Text(c.text).font(Font(DhikrDrop.font)).foregroundColor(.white).lineLimit(3)
                            .multilineTextAlignment(.leading)
                        Spacer(minLength: 0)
                    }
                    .contentShape(Rectangle())
                }.buttonStyle(.plain)
                Button { live.skip() } label: {
                    Text(tr("بعدين")).font(AZFont.ui(10.5, .semibold)).foregroundColor(AZ.muted)
                        .padding(.horizontal, 8).padding(.vertical, 3)
                        .background(Capsule().fill(Color.white.opacity(0.08)))
                }.buttonStyle(.plain)
            }
            .environment(\.layoutDirection, Lang.dir)
        } else {
            HStack(spacing: 8) {
                Text(pill.text)
                    .font(Font(DhikrDrop.font))
                    .foregroundColor(.white)
                    .multilineTextAlignment(.center)
                    .lineLimit(3)
                    .lineSpacing(6)
                if let b = pill.badge {
                    Text(b).font(AZFont.ui(10.5, .bold)).foregroundColor(AZ.gold)
                        .padding(.horizontal, 7).padding(.vertical, 2)
                        .background(Capsule().fill(AZ.gold.opacity(0.15)))
                        .fixedSize()
                }
            }
            .environment(\.layoutDirection, Lang.dir)
            .allowsHitTesting(false)
        }
    }
}
