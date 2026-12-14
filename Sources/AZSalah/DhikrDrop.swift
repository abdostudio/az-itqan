import SwiftUI
import AppKit

/// After "I prayed": the island grows just enough to hold one dhikr, morphs to the next, then closes.
/// Hovering pauses, a tap moves on, × closes.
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

    struct Pill: Equatable {
        let id: Int
        let text: String
        let badge: String?        // e.g. «٣٣ مرة», «×٣»
        let hold: Double          // seconds on screen
        let step: Int             // which dhikr of the set
        let steps: Int
    }

    static let fontSize: CGFloat = 13
    static let maxWidth: CGFloat = 400

    @Published private(set) var current: Pill?
    private(set) var pills: [Pill] = []
    var onFinish: (() -> Void)?
    var hovering = false
    private var index = 0
    private var left: Double = 0
    private var tick: Timer?

    func play(_ lines: [Line]) {
        var out: [Pill] = []
        for (n, l) in lines.enumerated() {
            let whole = l.phrases.joined(separator: l.counts == nil ? (Lang.en ? ", " : "، ") : " · ")
            // Repeated adhkar show once with a small badge.
            var badge = l.badge ?? l.counts.map { c in c.count > 1 ? tr("٣٣ مرة") : trf("%@ مرات", AR.num(c.first ?? 10)) }
            if badge == nil && l.times > 1 { badge = "×" + AR.num(l.times) }
            let words = whole.split(separator: " ").count
            let hold = max(3.0, min(9, 1.8 + Double(words) * 0.4))
            out.append(Pill(id: n, text: whole, badge: badge, hold: hold, step: n, steps: lines.count))
        }
        stop()
        pills = out
        index = 0
        show()
        let t = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in self?.step() }
        RunLoop.main.add(t, forMode: .common)
        tick = t
    }

    private func show() {
        guard index < pills.count else { finish(); return }
        left = pills[index].hold
        current = pills[index]
    }

    private func step() {
        guard !hovering else { return }
        left -= 0.1
        if left <= 0 { next() }
    }

    func next() {
        guard current != nil else { return }
        index += 1
        show()
    }

    func finish() {
        stop()
        onFinish?()
    }

    func stop() {
        tick?.invalidate(); tick = nil
        current = nil
        hovering = false
    }

    /// Island size for a dhikr: as wide as the line needs (up to `maxWidth`), one to three lines.
    static func size(of p: Pill, notchWidth: CGFloat, notchHeight: CGFloat) -> CGSize {
        let font = NSFont.systemFont(ofSize: fontSize, weight: .semibold)
        let badge: CGFloat = p.badge == nil ? 0 : 56
        let one = (p.text as NSString).size(withAttributes: [.font: font]).width
        let width = max(notchWidth + 60, min(maxWidth, ceil(one) + 56 + badge))
        let box = (p.text as NSString).boundingRect(with: NSSize(width: width - 56 - badge, height: 200),
                                                    options: [.usesLineFragmentOrigin], attributes: [.font: font])
        let lines = max(1, min(3, ceil(box.height / 16)))
        return CGSize(width: width, height: notchHeight + 16 + lines * 20)
    }
}

/// The dhikr inside the island.
struct DhikrIsland: View {
    let pill: DhikrDrop.Pill
    let notchHeight: CGFloat

    var body: some View {
        VStack(spacing: 0) {
            Color.clear.frame(height: notchHeight)
            HStack(spacing: 8) {
                Button { DhikrDrop.shared.finish() } label: {
                    Image(systemName: "xmark").font(.system(size: 8, weight: .bold)).foregroundColor(Ink.muted)
                        .frame(width: 16, height: 16).background(Circle().fill(Ink.wash(0.08)))
                }.buttonStyle(.plain)
                Text(pill.text)
                    .font(.system(size: DhikrDrop.fontSize, weight: .semibold))
                    .multilineTextAlignment(.center)
                    .lineLimit(3)
                    .minimumScaleFactor(0.85)
                    .frame(maxWidth: .infinity)
                    .id(pill.id)
                    .transition(.opacity)
                if let b = pill.badge {
                    Text(b).font(AZFont.ui(10, .bold)).foregroundColor(Ink.gold)
                        .padding(.horizontal, 6).padding(.vertical, 1)
                        .background(Capsule().fill(Ink.gold.opacity(0.15)))
                        .fixedSize()
                }
            }
            .padding(.horizontal, 14)
            .frame(maxHeight: .infinity)
            .environment(\.layoutDirection, Lang.dir)
            // How far through the set.
            HStack(spacing: 3) {
                ForEach(0..<pill.steps, id: \.self) { i in
                    Capsule().fill(i <= pill.step ? Ink.accent : Ink.wash(0.14))
                        .frame(width: i == pill.step ? 10 : 4, height: 2.5)
                }
            }
            .environment(\.layoutDirection, Lang.dir)
            .padding(.bottom, 5)
        }
        .contentShape(Rectangle())
        .onTapGesture { DhikrDrop.shared.next() }
        .onHover { DhikrDrop.shared.hovering = $0 }
    }
}
