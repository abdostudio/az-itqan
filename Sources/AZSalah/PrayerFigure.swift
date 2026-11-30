import SwiftUI

/// A simple line figure (no face) that shows one prayer movement, in the AZ colours.
/// Joints are in a 200×190 box; poses are blended over time. It only animates while on screen.
struct PrayerFigure: View {
    enum Motion { case takbir, gaze, qiyam, recite, ruku, itidal, sujud, betweenSujud, calm, imam, tashahhud, taslim }
    let motion: Motion

    typealias Pose = [String: CGPoint]
    static func p(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }
    static let stand: Pose = ["head": p(100, 38), "neck": p(100, 56), "hip": p(100, 108), "knee": p(100, 140), "ankle": p(100, 170),
                              "toe": p(88, 171), "sh": p(100, 62), "el": p(94, 84), "ha": p(96, 90)]
    static let takbir: Pose = stand.merging(["el": p(86, 70), "ha": p(88, 50)]) { $1 }
    static let lookDown: Pose = stand.merging(["head": p(97, 40)]) { $1 }
    static let ruku: Pose = ["head": p(46, 104), "neck": p(62, 108), "hip": p(112, 108), "knee": p(112, 140), "ankle": p(110, 170),
                             "toe": p(98, 171), "sh": p(66, 110), "el": p(86, 124), "ha": p(108, 136)]
    static let sujud: Pose = ["head": p(52, 158), "neck": p(70, 146), "hip": p(132, 118), "knee": p(112, 166), "ankle": p(150, 168),
                              "toe": p(146, 171), "sh": p(74, 148), "el": p(90, 150), "ha": p(68, 168)]
    static let sit: Pose = ["head": p(100, 76), "neck": p(100, 94), "hip": p(108, 146), "knee": p(70, 166), "ankle": p(118, 168),
                            "toe": p(130, 170), "sh": p(100, 100), "el": p(86, 128), "ha": p(70, 150)]
    static let sitRight: Pose = sit.merging(["head": p(108, 76)]) { $1 }
    static let sitLeft: Pose = sit.merging(["head": p(92, 76)]) { $1 }

    /// Keyframes: (pose, seconds to reach it, seconds to hold it) + what glows.
    private var keys: [(Pose, Double, Double)] {
        switch motion {
        case .takbir: return [(Self.stand, 0, 0.8), (Self.takbir, 0.7, 1.4), (Self.stand, 0.7, 0.8)]
        case .gaze: return [(Self.stand, 0, 0.8), (Self.lookDown, 0.6, 2.6), (Self.stand, 0.6, 0.4)]
        case .qiyam, .recite: return [(Self.stand, 0, 4.5)]
        case .ruku, .calm: return [(Self.stand, 0, 0.8), (Self.ruku, 1.0, 2.0), (Self.stand, 0.8, 0.6)]
        case .itidal: return [(Self.ruku, 0, 0.8), (Self.stand, 1.0, 2.0), (Self.ruku, 0.8, 0.4)]
        case .sujud: return [(Self.stand, 0, 0.6), (Self.sujud, 1.4, 2.4), (Self.stand, 0.9, 0.4)]
        case .betweenSujud: return [(Self.sujud, 0, 0.8), (Self.sit, 1.0, 1.8), (Self.sujud, 1.0, 0.6)]
        case .imam: return [(Self.stand, 0, 0.8), (Self.ruku, 1.0, 1.6), (Self.stand, 0.8, 0.6)]
        case .tashahhud: return [(Self.sit, 0, 4.5)]
        case .taslim: return [(Self.sit, 0, 0.8), (Self.sitRight, 0.6, 1.0), (Self.sit, 0.5, 0.2), (Self.sitLeft, 0.6, 1.0), (Self.sit, 0.5, 0.6)]
        }
    }

    var body: some View {
        TimelineView(.animation(minimumInterval: 1.0 / 30)) { tl in
            let total = keys.reduce(0) { $0 + $1.1 + $1.2 }
            let t = tl.date.timeIntervalSinceReferenceDate.truncatingRemainder(dividingBy: total)
            Canvas { ctx, size in draw(ctx, size, t) }
        }
        .allowsHitTesting(false)
    }


    private func draw(_ ctx: GraphicsContext, _ size: CGSize, _ t: Double) {
                let s = min(size.width / 200, size.height / 190)
                func pt(_ q: CGPoint) -> CGPoint { CGPoint(x: q.x * s + (size.width - 200 * s) / 2, y: q.y * s) }
                let (cur, holding) = pose(at: t)
                // The follower behind the imam lags half a second.
                if motion == .imam {
                    let (lag, _) = pose(at: max(0, t - 0.6))
                    figure(ctx, lag, pt, s, offset: 46, glowBack: false, alpha: 0.55)
                }
                figure(ctx, cur, pt, s, offset: 0, glowBack: holding && (motion == .ruku || motion == .itidal), alpha: 1)
                // Highlights
                let lime = Color(hex: 0xD4FF24)
                if motion == .sujud && holding {
                    for q in [p(48, 168), p(68, 169), p(112, 169), p(146, 171)] {
                        let c = pt(q); ctx.fill(Path(ellipseIn: CGRect(x: c.x - 4 * s * 1.4, y: c.y - 4 * s * 1.4, width: 8 * s * 1.4, height: 8 * s * 1.4)), with: .color(lime))
                    }
                }
                if motion == .gaze && holding {
                    let c = pt(p(70, 172)); ctx.fill(Path(ellipseIn: CGRect(x: c.x - 5 * s, y: c.y - 3 * s, width: 10 * s, height: 6 * s)), with: .color(lime))
                }
                if motion == .recite {
                    let n = Int(t / 0.9) % 4
                    for i in 0...n { let c = pt(p(70 - CGFloat(i) * 12, 40)); ctx.fill(Path(ellipseIn: CGRect(x: c.x - 3 * s, y: c.y - 3 * s, width: 6 * s, height: 6 * s)), with: .color(lime)) }
                }
                if motion == .calm && holding {
                    let c = pt(p(100, 70)), r = 70 * s
                    var arc = Path(); arc.addArc(center: c, radius: r, startAngle: .degrees(-90), endAngle: .degrees(-90 + 360 * min(1, holdProgress(t))), clockwise: false)
                    ctx.stroke(arc, with: .color(lime), lineWidth: 3 * s)
                }
                if motion == .tashahhud {
                    let c = pt(p(70, 140)); ctx.stroke(Path { $0.move(to: pt(p(70, 150))); $0.addLine(to: c) }, with: .color(lime), lineWidth: 5 * s)
                }
                }

    private func p(_ x: CGFloat, _ y: CGFloat) -> CGPoint { Self.p(x, y) }

    private func pose(at t: Double) -> (Pose, Bool) {
        var t = t
        var prev = keys[0].0
        for (pose, move, hold) in keys {
            if t < move { let x = ease(t / max(0.001, move)); return (blend(prev, pose, x), false) }
            t -= move
            if t < hold { return (pose, true) }
            t -= hold
            prev = pose
        }
        return (keys.last!.0, false)
    }

    private func holdProgress(_ t: Double) -> Double {
        // ruku hold is the 2nd key: 0.8 + 1.0 → 2.0 long
        (t - 1.8) / 2.0
    }

    private func ease(_ x: Double) -> CGFloat { CGFloat(x < 0.5 ? 2 * x * x : 1 - pow(-2 * x + 2, 2) / 2) }

    private func blend(_ a: Pose, _ b: Pose, _ x: CGFloat) -> Pose {
        var o = Pose()
        for (k, v) in a { let w = b[k] ?? v; o[k] = CGPoint(x: v.x + (w.x - v.x) * x, y: v.y + (w.y - v.y) * x) }
        return o
    }

    private func figure(_ ctx: GraphicsContext, _ q: Pose, _ pt: (CGPoint) -> CGPoint, _ s: CGFloat, offset: CGFloat, glowBack: Bool, alpha: Double) {
        func P(_ k: String) -> CGPoint { var c = pt(q[k]!); c.x += offset * s; return c }
        let white = Color.white.opacity(alpha), lime = Color(hex: 0xD4FF24)
        func line(_ a: String, _ b: String, _ w: CGFloat, _ c: Color) {
            ctx.stroke(Path { $0.move(to: P(a)); $0.addLine(to: P(b)) }, with: .color(c), style: StrokeStyle(lineWidth: max(2.2, w * s * 1.7), lineCap: .round))
        }
        line("neck", "hip", 6, glowBack ? lime : white)
        line("hip", "knee", 6, white); line("knee", "ankle", 6, white); line("ankle", "toe", 5, white)
        line("sh", "el", 5, white); line("el", "ha", 5, white)
        let h = P("head"); let r = max(4.5, 12 * s * 1.3)
        ctx.fill(Path(ellipseIn: CGRect(x: h.x - r, y: h.y - r, width: 2 * r, height: 2 * r)), with: .color(white))
    }
}

extension PrayerGuide {
    static let motions: [PrayerFigure.Motion] = [.takbir, .gaze, .qiyam, .recite, .ruku, .itidal, .sujud, .betweenSujud, .calm, .imam, .tashahhud, .taslim]
}
