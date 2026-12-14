import SwiftUI
import AppKit
import AVFoundation

/// Hand-drawn vertical sample: the journal, the Quran plan and the Umrah savings box, every piece animated on its own.
/// `--promo3 <dir> [--preview]`
@MainActor
enum PromoSample {
    static let duration = 20.0

    static func render(to dir: URL, previewOnly: Bool) {
        RenderMode.offscreen = true
        AZFont.registerBundled()
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)

        func frame(_ t: Double) -> CGImage? {
            let r = ImageRenderer(content: SampleFrame(t: t).environment(\.layoutDirection, .rightToLeft))
            r.scale = 1
            return r.cgImage
        }
        if previewOnly {
            for t in [1.6, 4.2, 6.2, 7.9, 10.2, 12.8, 16.0, 19.0] {
                guard let img = frame(t) else { continue }
                try? NSBitmapImageRep(cgImage: img).representation(using: .jpeg, properties: [.compressionFactor: 0.8])?
                    .write(to: dir.appendingPathComponent(String(format: "v%04.1f.jpg", t)))
            }
            print("previews written")
            return
        }
        let out = dir.appendingPathComponent("AZ-Itqan-sample-vertical.mp4")
        try? FileManager.default.removeItem(at: out)
        let W = 1080, H = 1920, fps: Int32 = 30
        guard let writer = try? AVAssetWriter(outputURL: out, fileType: .mp4) else { return }
        let input = AVAssetWriterInput(mediaType: .video, outputSettings: [
            AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: W, AVVideoHeightKey: H,
            AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: 12_000_000, AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel],
        ])
        input.expectsMediaDataInRealTime = false
        let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: input, sourcePixelBufferAttributes: [
            kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA,
            kCVPixelBufferWidthKey as String: W, kCVPixelBufferHeightKey as String: H,
        ])
        writer.add(input)
        writer.startWriting()
        writer.startSession(atSourceTime: .zero)
        for i in 0..<Int(duration * Double(fps)) {
            autoreleasepool {
                guard let img = frame(Double(i) / Double(fps)), let pool = adaptor.pixelBufferPool else { return }
                var pb: CVPixelBuffer?
                CVPixelBufferPoolCreatePixelBuffer(nil, pool, &pb)
                guard let buf = pb else { return }
                CVPixelBufferLockBaseAddress(buf, [])
                let cg = CGContext(data: CVPixelBufferGetBaseAddress(buf), width: W, height: H, bitsPerComponent: 8,
                                   bytesPerRow: CVPixelBufferGetBytesPerRow(buf), space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                   bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
                cg?.draw(img, in: CGRect(x: 0, y: 0, width: W, height: H))
                CVPixelBufferUnlockBaseAddress(buf, [])
                while !input.isReadyForMoreMediaData { usleep(2000) }
                adaptor.append(buf, withPresentationTime: CMTime(value: CMTimeValue(i), timescale: fps))
            }
        }
        input.markAsFinished()
        let sem = DispatchSemaphore(value: 0)
        writer.finishWriting { sem.signal() }
        while sem.wait(timeout: .now() + 0.05) == .timedOut { RunLoop.current.run(until: Date().addingTimeInterval(0.05)) }
        print(writer.status == .completed ? "final: \(out.path)" : "failed: \(String(describing: writer.error))")
    }
}

private func spring(_ x: Double) -> Double { x >= 1 ? 1 : x <= 0 ? 0 : 1 - exp(-6 * x) * cos(10 * x) }
func promoFont(_ s: CGFloat, _ w: Font.Weight = .semibold) -> Font { .system(size: s, weight: w, design: .rounded) }

struct SampleFrame: View {
    let t: Double
    private let scenes: [Double] = [0, 8.6, 14.2, 20]

    var body: some View {
        ZStack {
            background
            if t < scenes[1] + 0.4 { journal(t).modifier(Leave(t: t, at: scenes[1])) }
            if t >= scenes[1] && t < scenes[2] + 0.4 { quran(t - scenes[1]).modifier(Leave(t: t, at: scenes[2])) }
            if t >= scenes[2] { umrah(t - scenes[2]) }
        }
        .frame(width: 1080, height: 1920)
        .clipped()
        .foregroundColor(.white)
    }

    /// A scene flies up and away as the next one comes.
    private struct Leave: ViewModifier {
        let t: Double, at: Double
        func body(content: Content) -> some View {
            let x = M.inOut(M.p(t, at - 0.25, 0.55))
            content.offset(y: -700 * x).scaleEffect(1 - 0.12 * x).opacity(1 - x).blur(radius: 14 * x)
        }
    }

    var background: some View {
        ZStack {
            LinearGradient(colors: [Color(hex: 0x02040E), Color(hex: 0x08143E), Color(hex: 0x030719)], startPoint: .top, endPoint: .bottom)
            Circle().fill(AZ.royal.opacity(0.45)).frame(width: 900).blur(radius: 170)
                .offset(x: 260 * sin(t / 2.6), y: -420 + 120 * cos(t / 3.1))
            Circle().fill(AZ.violet.opacity(0.30)).frame(width: 760).blur(radius: 170)
                .offset(x: -300 * cos(t / 3.4), y: 560 + 90 * sin(t / 2.2))
            // slow rising motes
            ForEach(0..<22) { k in
                let seed = Double(k)
                let y = 1000 - (t * (28 + seed.truncatingRemainder(dividingBy: 7) * 9) + seed * 191).truncatingRemainder(dividingBy: 2000)
                Circle().fill(k % 3 == 0 ? AZ.lime : Color.white)
                    .frame(width: 4 + CGFloat(k % 4) * 2)
                    .opacity(0.10 + 0.12 * sin(t * 1.7 + seed))
                    .offset(x: CGFloat((seed * 137).truncatingRemainder(dividingBy: 1040) - 520), y: y)
            }
        }
    }

    // MARK: shared pieces

    func title(_ small: String, _ big: String, _ lt: Double) -> some View {
        VStack(spacing: 10) {
            KineticText(text: small, t: lt - 0.05, size: 46, color: AZ.muted, weight: .semibold)
            KineticText(text: big, t: lt - 0.3, size: 78, weight: .heavy)
        }
    }

    func card<V: View>(_ lt: Double, _ delay: Double, tilt: Double = 1, @ViewBuilder _ content: () -> V) -> some View {
        let x = spring(M.p(lt, delay, 0.9))
        return content()
            .padding(36)
            .frame(width: 940, alignment: .leading)
            .background(RoundedRectangle(cornerRadius: 44, style: .continuous).fill(Color(hex: 0x0E1747).opacity(0.94)))
            .overlay(RoundedRectangle(cornerRadius: 44, style: .continuous)
                .strokeBorder(LinearGradient(colors: [.white.opacity(0.35), .white.opacity(0.04), AZ.lime.opacity(0.25)],
                                             startPoint: .topLeading, endPoint: .bottomTrailing), lineWidth: 2))
            .shadow(color: .black.opacity(0.5), radius: 36, y: 24)
            .rotation3DEffect(.degrees(34 * (1 - x) * tilt), axis: (x: 1, y: 0.15, z: 0), perspective: 0.5)
            .offset(y: 260 * (1 - x))
            .opacity(min(1, x * 1.5))
    }

    /// Words appear one by one, with a blinking caret.
    func typed(_ text: String, _ lt: Double, _ start: Double, per: Double, _ f: Font, _ color: Color = .white) -> some View {
        let words = text.split(separator: " ").map(String.init)
        let n = max(0, min(words.count, Int((lt - start) / per) + (lt >= start ? 1 : 0)))
        let typing = lt >= start && n < words.count
        return HStack(spacing: 6) {
            Text(words.prefix(n).joined(separator: " ")).font(f).foregroundColor(color)
                .multilineTextAlignment(.leading).lineSpacing(10)
            if typing { Capsule().fill(AZ.lime).frame(width: 5, height: 46).opacity(sin(lt * 14) > 0 ? 1 : 0.2) }
        }
    }

    func ripple(_ lt: Double, _ at: Double, _ color: Color = AZ.lime) -> some View {
        let x = M.p(lt, at, 0.6)
        return Circle().strokeBorder(color.opacity(1 - x), lineWidth: 5)
            .frame(width: 40 + 200 * M.out(x), height: 40 + 200 * M.out(x))
            .opacity(x > 0 && x < 1 ? 1 : 0)
            .allowsHitTesting(false)
    }

    // MARK: 1 — journal: what you recited, the verse that touched you, your du'a

    func journal(_ lt: Double) -> some View {
        let saved = lt >= 7.0
        let savedX = spring(M.p(lt, 7.0, 0.7))
        return VStack(spacing: 30) {
            title("بعد صلاتك…", "اكتب *اللي في قلبك", lt)
                .padding(.bottom, 14)

            card(lt, 0.4) {
                VStack(alignment: .leading, spacing: 24) {
                    Label("قريت بإيه في صلاتك؟", systemImage: "book.fill").font(promoFont(40, .bold)).foregroundColor(AZ.lime)
                    HStack(spacing: 18) {
                        ForEach(Array(["الفاتحة", "الإخلاص", "الفلق", "الناس"].enumerated()), id: \.offset) { k, name in
                            let at = 1.25 + Double(k) * 0.28
                            let on = k < 3 && lt >= at
                            Text(name).font(promoFont(36, .bold)).foregroundColor(on ? AZ.navy : .white)
                                .padding(.horizontal, 28).padding(.vertical, 16)
                                .background(Capsule().fill(on ? AnyShapeStyle(AZ.accentGradient) : AnyShapeStyle(Color.white.opacity(0.09))))
                                .scaleEffect(on ? 1 + 0.18 * sin(M.p(lt, at, 0.4) * .pi) : spring(M.p(lt, 0.7 + Double(k) * 0.09, 0.6)))
                                .overlay { if k < 3 { ripple(lt, at) } }
                        }
                    }
                }
            }

            card(lt, 2.2) {
                VStack(alignment: .leading, spacing: 20) {
                    Label("آية لمستك", systemImage: "heart.fill").font(promoFont(40, .bold)).foregroundColor(AZ.gold)
                    typed("﴿أَلَا بِذِكْرِ اللَّهِ تَطْمَئِنُّ الْقُلُوبُ﴾", lt, 2.9, per: 0.27, AZFont.quran(56))
                        .frame(maxWidth: .infinity, minHeight: 110, alignment: .leading)
                    Text("سورة الرعد — آية ٢٨").font(promoFont(30, .medium)).foregroundColor(AZ.muted)
                        .opacity(M.out(M.p(lt, 4.1, 0.4)))
                }
            }

            card(lt, 4.2) {
                VStack(alignment: .leading, spacing: 20) {
                    Label("دعيت بإيه؟", systemImage: "hands.sparkles.fill").font(promoFont(40, .bold)).foregroundColor(AZ.violet)
                    typed("اللهم أعنّي على ذكرك وشكرك وحسن عبادتك", lt, 4.8, per: 0.22, promoFont(44, .semibold))
                        .frame(maxWidth: .infinity, minHeight: 120, alignment: .leading)
                }
            }

            ZStack {
                HStack(spacing: 14) {
                    Image(systemName: saved ? "checkmark.circle.fill" : "square.and.pencil").font(.system(size: 44, weight: .bold))
                    Text(saved ? "اتحفظت في يومياتك" : "احفظ").font(promoFont(44, .heavy))
                }
                .foregroundColor(AZ.navy)
                .frame(width: saved ? 640 : 340, height: 108)
                .background(Capsule().fill(AZ.accentGradient))
                .scaleEffect(saved ? 0.92 + 0.08 * savedX : 1 - 0.1 * sin(M.p(lt, 6.75, 0.25) * .pi))
                .shadow(color: AZ.lime.opacity(saved ? 0.6 * (1 - M.p(lt, 7.3, 1)) + 0.2 : 0), radius: 40)
                // sparks
                ForEach(0..<14) { k in
                    let x = M.out(M.p(lt, 7.0, 0.8)), a = Double(k) / 14 * 2 * .pi
                    Circle().fill(k % 2 == 0 ? AZ.lime : AZ.gold).frame(width: 14 * (1 - x) + 2)
                        .offset(x: cos(a) * (120 + 320 * x), y: sin(a) * (30 + 150 * x))
                        .opacity(saved ? 1 - x : 0)
                }
            }
            .opacity(M.out(M.p(lt, 5.6, 0.4)))
        }
        .offset(y: -10 - 26 * M.inOut(M.p(lt, 0, 8)))
    }

    // MARK: 2 — Quran memorisation plan

    func quran(_ lt: Double) -> some View {
        // the user tries 24, then 12 months; the daily portion follows
        let months = lt < 1.9 ? 24 : lt < 3.2 ? 12 : 6
        func lines(_ m: Int) -> Int { Int((604.0 / Double(m * 30) * 15).rounded(.up)) }
        let from = lt < 1.9 ? lines(24) : lt < 3.2 ? lines(24) : lines(12)
        let at = lt < 1.9 ? 0.6 : lt < 3.2 ? 1.9 : 3.2
        let shown = Int(Double(from) + Double(lines(months) - from) * M.out(M.p(lt, at, 0.6)) + 0.5)
        let filled = M.inOut(M.p(lt, 0.8, 4.4)) * 30

        return VStack(spacing: 34) {
            title("خطة حفظ القرآن", "قول *هتخلّص إمتى", lt)

            card(lt, 0.3) {
                VStack(alignment: .leading, spacing: 26) {
                    Text("عاوز أحفظ القرآن كله في").font(promoFont(42, .bold))
                    HStack(spacing: 20) {
                        ForEach([24, 12, 6], id: \.self) { m in
                            let on = m == months
                            Text("\u{200F}\(AR.num(m)) \(m <= 10 ? "شهور" : "شهر")").font(promoFont(40, .heavy)).foregroundColor(on ? AZ.navy : .white)
                                .frame(maxWidth: .infinity).padding(.vertical, 20)
                                .background(Capsule().fill(on ? AnyShapeStyle(AZ.accentGradient) : AnyShapeStyle(Color.white.opacity(0.09))))
                                .scaleEffect(on ? 1 + 0.1 * sin(M.p(lt, m == 24 ? 0.6 : m == 12 ? 1.9 : 3.2, 0.45) * .pi) : 1)
                                .overlay { ripple(lt, m == 12 ? 1.9 : m == 6 ? 3.2 : -9) }
                        }
                    }
                }
            }

            card(lt, 0.55) {
                VStack(spacing: 8) {
                    Text("وردك كل يوم").font(promoFont(40, .semibold)).foregroundColor(AZ.muted)
                    Text(shown >= 15 ? "\(AR.num(shown / 15)) \((3...10).contains(shown / 15) ? "صفحات" : "صفحة") و\(AR.num(shown % 15)) \((3...10).contains(shown % 15) ? "سطور" : "سطر")" : "\(AR.num(shown)) \((3...10).contains(shown) ? "سطور" : "سطر")")
                        .font(promoFont(86, .heavy)).foregroundColor(AZ.lime)
                        .scaleEffect(1 + 0.08 * sin(M.p(lt, at + 0.2, 0.45) * .pi))
                }
                .frame(maxWidth: .infinity)
            }

            card(lt, 0.8) {
                VStack(alignment: .leading, spacing: 24) {
                    HStack {
                        Text("الأجزاء").font(promoFont(38, .bold))
                        Spacer()
                        Text("\(AR.num(Int(filled))) من ٣٠").font(promoFont(38, .heavy)).foregroundColor(AZ.lime)
                    }
                    VStack(spacing: 16) {
                        ForEach(0..<5) { row in
                            HStack(spacing: 16) {
                                ForEach(0..<6) { col in
                                    let k = row * 6 + col
                                    let f = min(1, max(0, filled - Double(k)))
                                    ZStack {
                                        RoundedRectangle(cornerRadius: 22).fill(Color.white.opacity(0.07))
                                        RoundedRectangle(cornerRadius: 22).fill(AZ.accentGradient).opacity(f).scaleEffect(spring(f))
                                        Text(AR.num(k + 1)).font(promoFont(32, .heavy)).foregroundColor(f > 0.5 ? AZ.navy : AZ.muted)
                                    }
                                    .frame(height: 92)
                                    .scaleEffect((1 + 0.25 * sin(f * .pi)) * spring(M.p(lt, 0.9 + Double(k) * 0.016, 0.5)))
                                }
                            }
                        }
                    }
                    Text("بإذن الله تختم في ميعادك").font(promoFont(34, .semibold)).foregroundColor(AZ.gold)
                        .opacity(M.out(M.p(lt, 4.4, 0.5)))
                }
            }
        }
    }

    // MARK: 3 — Umrah savings box

    func umrah(_ lt: Double) -> some View {
        let cost = 45_000.0, monthly = 3_000.0
        let drops: [Double] = [0.9, 1.45, 2.0, 2.55, 3.1]
        let done = drops.reduce(0.0) { $0 + M.out(M.p(lt, $1 + 0.55, 0.4)) } / Double(drops.count)
        let saved = 18_000 + (cost - 18_000) * done
        let level = saved / cost
        let left = Int(((cost - saved) / monthly).rounded(.up))
        let full = lt >= 4.05
        let fly = M.inOut(M.p(lt, 4.1, 1.5))

        return VStack(spacing: 30) {
            title("حصّالة العمرة", full ? "اتجمع *المبلغ" : "حوّش *شهر بشهر", full ? lt - 4.0 : lt)
                .frame(height: 170)

            ZStack {
                // coins falling in
                ForEach(Array(drops.enumerated()), id: \.offset) { k, at in
                    let x = M.p(lt, at, 0.6)
                    let land = 300 - 520 * (18_000 + 5_400 * Double(k)) / cost
                    Circle()
                        .fill(LinearGradient(colors: [Color(hex: 0xFFE9A8), AZ.gold, Color(hex: 0xA77F25)], startPoint: .topLeading, endPoint: .bottomTrailing))
                        .overlay(Circle().strokeBorder(.white.opacity(0.5), lineWidth: 4).padding(8))
                        .overlay(Image(systemName: "star.fill").font(.system(size: 34)).foregroundColor(Color(hex: 0x8A6618)))
                        .frame(width: 110, height: 110)
                        .rotation3DEffect(.degrees(720 * x), axis: (x: 0, y: 1, z: 0))
                        .offset(x: CGFloat([-60, 70, -20, 45, 0][k]), y: -430 + (430 + land) * x * x)
                        .opacity(x > 0 && x < 1 ? 1 : 0)
                        .zIndex(1)
                    ripple(lt, at + 0.58, AZ.gold).scaleEffect(1.5).offset(y: land)
                }
                // the jar
                ZStack(alignment: .bottom) {
                    RoundedRectangle(cornerRadius: 110, style: .continuous).fill(Color.white.opacity(0.05))
                    Wave(phase: lt * 4, amp: full ? 8 : 18)
                        .fill(LinearGradient(colors: [AZ.lime, Color(hex: 0x6FE3C9), AZ.royal], startPoint: .top, endPoint: .bottom))
                        .frame(height: 600 * level)
                    VStack(spacing: 2) {
                        Text(ZakatStore.money(saved)).font(promoFont(104, .heavy).monospacedDigit())
                        Text("من \(ZakatStore.money(cost)) جنيه").font(promoFont(44, .heavy))
                            .padding(.horizontal, 22).padding(.vertical, 8).background(Capsule().fill(Color(hex: 0x050B24).opacity(0.75)))
                    }
                    .shadow(color: .black.opacity(0.55), radius: 12)
                    .frame(maxHeight: .infinity)
                }
                .frame(width: 600, height: 600)
                .clipShape(RoundedRectangle(cornerRadius: 110, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 110, style: .continuous)
                    .strokeBorder(LinearGradient(colors: [.white.opacity(0.75), .white.opacity(0.12), .white.opacity(0.4)], startPoint: .topLeading, endPoint: .bottomTrailing), lineWidth: 5))
                .shadow(color: AZ.lime.opacity(full ? 0.55 : 0.15), radius: 70)
                .scaleEffect(spring(M.p(lt, 0.2, 0.9)) * (1 + (drops.map { 0.05 * sin(M.p(lt, $0 + 0.55, 0.35) * .pi) }.reduce(0, +))))
                // plane taking off once it's full
                Image(systemName: "airplane").font(.system(size: 110, weight: .bold)).foregroundColor(AZ.gold)
                    .rotationEffect(.degrees(180 + 28))
                    .shadow(color: AZ.gold.opacity(0.7), radius: 24)
                    .offset(x: 620 - 1240 * fly, y: 60 - 250 * sin(fly * .pi * 0.8))
                    .opacity(fly > 0 && fly < 1 ? 1 : 0)
            }
            .frame(height: 640)
            .padding(.top, 90)

            card(lt, 0.7) {
                HStack(spacing: 28) {
                    Image(systemName: full ? "airplane.departure" : "calendar").font(.system(size: 64, weight: .bold))
                        .foregroundColor(full ? AZ.lime : AZ.gold)
                    VStack(alignment: .leading, spacing: 8) {
                        Text(full ? "ما شاء الله… جاهز تحجز" : "فاضل \(left == 1 ? "شهر" : left == 2 ? "شهرين" : "\(AR.num(left)) \(left <= 10 ? "شهور" : "شهر")") بإذن الله")
                            .font(promoFont(48, .heavy))
                        Text("بتحوّش \(ZakatStore.money(monthly)) جنيه كل شهر").font(promoFont(34, .medium)).foregroundColor(AZ.muted)
                    }
                    Spacer()
                }
            }
        }
    }
}

private struct Wave: Shape {
    var phase: Double
    var amp: CGFloat
    func path(in r: CGRect) -> Path {
        var p = Path()
        p.move(to: CGPoint(x: r.minX, y: r.maxY))
        for x in stride(from: r.minX, through: r.maxX, by: 8) {
            p.addLine(to: CGPoint(x: x, y: r.minY + amp * CGFloat(sin(Double(x) / 70 + phase))))
        }
        p.addLine(to: CGPoint(x: r.maxX, y: r.maxY))
        p.closeSubpath()
        return p
    }
}
