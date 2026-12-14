import SwiftUI
import AppKit
import AVFoundation

/// The full vertical promo, hand-drawn like the sample. `--promo4 <dir> [--preview]`
/// Sound is mixed by promo/mix.py into <dir>/mix.wav; this muxes it if present.
@MainActor
enum PromoFull {
    /// 0 hook · 1 logo · 2 island · 3 prayer screen · 4 drop adhkar · 5 family · 6 journal · 7 quran · 8 umrah · 9 verses · 10 outro
    static var s: [Double] = []
    /// Per scene: (real time inside the scene, time inside the drawn animation).
    static var keys: [[[Double]]] = []

    private struct Timeline: Decodable { let s: [Double]; let keys: [[[Double]]] }

    static func render(to dir: URL, previewOnly: Bool, times: [Double]) {
        RenderMode.offscreen = true
        AZFont.registerBundled()
        PromoV2.vertical = true
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        // scene lengths come from the voiceover (promo/mix.py)
        guard let data = try? Data(contentsOf: URL(fileURLWithPath: PromoV2.forAd ? "promo/v1.6/timeline-ad.json" : "promo/v1.6/timeline.json")),
              let timeline = try? JSONDecoder().decode(Timeline.self, from: data) else {
            print("run promo/mix.py first"); return
        }
        s = timeline.s; keys = timeline.keys
        let root = URL(fileURLWithPath: FileManager.default.currentDirectoryPath)
        let ctx = PromoContext(engine: PrayerEngine(settings: AppSettings.shared),
                               icon: NSImage(contentsOf: root.appendingPathComponent("Resources/icon-1024.png")))
        PromoV2.cards = StoryPool.items(.ayah).filter { $0.text.count < 130 }.prefix(3).compactMap { item in
            let r = ImageRenderer(content: StoryCard(item: item).environment(\.layoutDirection, .rightToLeft))
            r.scale = 1
            return r.nsImage
        }
        let drop = PromoDhikrDrop.shared
        drop.play(PostPrayer.lines(for: .asr)); drop.stop()

        func frame(_ t: Double) -> CGImage? {
            let r = ImageRenderer(content: FullFrame(t: t, c: ctx).environment(\.layoutDirection, .rightToLeft))
            r.scale = 1
            return r.cgImage
        }
        if previewOnly {
            for t in times {
                guard let img = frame(t) else { continue }
                try? NSBitmapImageRep(cgImage: img).representation(using: .jpeg, properties: [.compressionFactor: 0.8])?
                    .write(to: dir.appendingPathComponent(String(format: "v%04.1f.jpg", t)))
            }
            print("previews written")
            return
        }

        let silent = FileManager.default.temporaryDirectory.appendingPathComponent("promo4.mp4")
        try? FileManager.default.removeItem(at: silent)
        let W = 1080, H = 1920, fps: Int32 = 30
        guard let writer = try? AVAssetWriter(outputURL: silent, fileType: .mp4) else { return }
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
        let total = Int(s.last! * Double(fps))
        for i in 0..<total {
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
            if i % 300 == 0 { print("frame \(i)/\(total)") }
        }
        input.markAsFinished()
        let sem = DispatchSemaphore(value: 0)
        writer.finishWriting { sem.signal() }
        while sem.wait(timeout: .now() + 0.05) == .timedOut { RunLoop.current.run(until: Date().addingTimeInterval(0.05)) }
        guard writer.status == .completed else { print("failed: \(String(describing: writer.error))"); return }
        mux(video: silent, out: dir.appendingPathComponent("\(PromoV2.forAd ? "AZ-Itqan-reel-ad.mp4" : "AZ-Itqan-reel-voice.mp4")"))
    }

    private static func mux(video: URL, out: URL) {
        let comp = AVMutableComposition()
        let vAsset = AVURLAsset(url: video)
        let aAsset = AVURLAsset(url: out.deletingLastPathComponent().appendingPathComponent(PromoV2.forAd ? "mix-ad.wav" : "mix.wav"))
        guard let vSrc = vAsset.tracks(withMediaType: .video).first,
              let vDst = comp.addMutableTrack(withMediaType: .video, preferredTrackID: kCMPersistentTrackID_Invalid) else { return }
        try? vDst.insertTimeRange(CMTimeRange(start: .zero, duration: vAsset.duration), of: vSrc, at: .zero)
        if let aSrc = aAsset.tracks(withMediaType: .audio).first,
           let aDst = comp.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid) {
            try? aDst.insertTimeRange(CMTimeRange(start: .zero, duration: CMTimeMinimum(aAsset.duration, vAsset.duration)), of: aSrc, at: .zero)
        }
        try? FileManager.default.removeItem(at: out)
        guard let ex = AVAssetExportSession(asset: comp, presetName: AVAssetExportPresetHighestQuality) else { return }
        ex.outputURL = out; ex.outputFileType = .mp4
        let sem = DispatchSemaphore(value: 0)
        ex.exportAsynchronously { sem.signal() }
        while sem.wait(timeout: .now() + 0.05) == .timedOut { RunLoop.current.run(until: Date().addingTimeInterval(0.05)) }
        print(ex.status == .completed ? "final: \(out.path)" : "mux failed: \(String(describing: ex.error))")
    }
}

private func spring(_ x: Double) -> Double { x >= 1 ? 1 : x <= 0 ? 0 : 1 - exp(-6 * x) * cos(10 * x) }

struct FullFrame: View {
    let t: Double
    let c: PromoContext
    private var s: [Double] { PromoFull.s }
    private var i: Int { min(s.count - 2, s.lastIndex { $0 <= t } ?? 0) }
    /// Time inside the current scene's drawn animation, mapped so movements land on the spoken words.
    private var lt: Double {
        let x = t - s[i], k = PromoFull.keys[i]
        guard let j = k.firstIndex(where: { $0[0] >= x }), j > 0 else { return x <= 0 ? k[0][1] : k[k.count - 1][1] }
        let a = k[j - 1], b = k[j]
        return a[1] + (b[1] - a[1]) * (x - a[0]) / max(0.001, b[0] - a[0])
    }
    /// The drawing helpers shared with the sample.
    private var k: SampleFrame { SampleFrame(t: t) }

    var body: some View {
        ZStack {
            k.background
            scene
                // keep titles and captions clear of the app chrome that covers a Reel's top and bottom
                .scaleEffect(safe ? 0.86 : 1)
                .offset(y: safe ? -80 : 0)
                .scaleEffect(i >= 6 && i <= 8 ? 1 : 1 - 0.12 * leave)
                .offset(y: -700 * leave)
                .opacity(1 - leave)
                .blur(radius: 14 * leave)
            flash
        }
        .frame(width: 1080, height: 1920)
        .clipped()
        .foregroundColor(.white)
    }

    /// Scenes without their own full-screen backdrop can be tucked inside the safe area.
    private var safe: Bool { i == 2 || i >= 5 }

    /// Scenes fly up and away into the next one.
    private var leave: Double {
        // the sample scenes (6–7) already leave by themselves
        if i == 0 || i == 6 || i == 7 || i == 10 { return 0 }
        return M.inOut(M.p(t, s[i + 1] - 0.3, 0.3))
    }

    /// A soft light sweep on every cut.
    private var flash: some View {
        let x = M.p(t, s[i], 0.5)
        return LinearGradient(colors: [.clear, AZ.lime.opacity(0.22), .white.opacity(0.18), .clear], startPoint: .top, endPoint: .bottom)
            .frame(width: 1600, height: 500)
            .offset(y: 1300 - 2600 * M.inOut(x))
            .opacity(i == 0 || x >= 1 ? 0 : 1)
            .blendMode(.screen)
    }

    @ViewBuilder
    private var scene: some View {
        switch i {
        case 0: PromoV2Frame(t: lt, c: c).hook.opacity(1 - M.inOut(M.p(t, s[1] - 0.35, 0.35)))
        case 1: PromoFrame(t: 6 + lt, c: c).scene2.scaleEffect(1.15).frame(width: 1080, height: 1920).opacity(M.window(t, s[1], s[2], fade: 0.25))
        case 2: island
        case 3: prayerScreen
        case 4: drops
        case 5: family
        case 6: SampleFrame(t: lt).journal(lt).modifier(SampleLeave(t: t, at: s[7]))
        case 7: SampleFrame(t: lt).quran(lt).modifier(SampleLeave(t: t, at: s[8]))
        case 8: SampleFrame(t: lt).umrah(lt)
        case 9: PromoV2Frame(t: PromoV2.s[7] + lt, c: c).verses.overlay(alignment: .bottom) {
                    KineticText(text: "وآيات تشاركها ستوري *من الماك", t: lt - 0.3, size: 56).fixedSize().offset(y: 140)
                }
        default: PromoV2Frame(t: PromoV2.s[8] + lt, c: c).outro.scaleEffect(1.1)
        }
    }

    // MARK: 2 — the island, drawn: it drops from the notch and every piece arrives on its own

    private var island: some View {
        let open = spring(M.p(lt, 0.35, 1.0)), tall = spring(M.p(lt, 0.75, 1.1))
        let w = M.lerp(330, 1000, open), h = M.lerp(70, 1270, tall)
        let prayers = [("الفجر", "٥:٠١"), ("الظهر", "١١:٤٤"), ("العصر", "٢:٣٦"), ("المغرب", "٤:٥٥"), ("العشاء", "٦:١٧")]
        let secs = max(0, 2 * 3600 + 52 * 60 - Int(lt * 97))
        let ring = 0.34 + 0.28 * M.inOut(M.p(lt, 1.4, 6))
        var cards: [(String, String, String, Color)] = [
            ("moon.stars.fill", "رمضان", "العداد وخطتك", AZ.gold),
            ("heart.fill", "فلسطين", "دايمًا في الدعاء", Color(hex: 0xFF6B5E)),
            ("book.fill", "وردك اليومي", "٤ صفحات", AZ.lime),
            ("sunrise.fill", "الأذكار", "الصباح والمساء", AZ.violet),
        ]
        var lines: [(String, String)] = [("رمضان… *العداد وخطتك", "b"), ("وفلسطين… *دايمًا في الدعاء", "c"), ("وردك… *من القرآن", "d"), ("وأذكار *الصباح والمساء", "e")]
        if PromoV2.forAd { cards.remove(at: 1); lines.remove(at: 1) }
        // each card gets its moment
        let spot = lt < 3.6 ? -1 : min(cards.count - 1, Int((lt - 3.6) / 1.45))
        let line: (String, String) = lt < 3.6 ? ("مواعيد صلاتك… *فوق شاشتك", "a")
            : lines[max(0, spot)]
        let lineStart = lt < 3.6 ? 0.9 : 3.6 + Double(max(0, spot)) * 1.45

        return ZStack(alignment: .top) {
            ZStack(alignment: .top) {
                UnevenRoundedRectangle(bottomLeadingRadius: 80, bottomTrailingRadius: 80, style: .continuous)
                    .fill(LinearGradient(stops: [.init(color: .black, location: 0), .init(color: .black, location: 0.18),
                                                 .init(color: AZ.navy, location: 0.65), .init(color: AZ.indigo, location: 1)],
                                         startPoint: .top, endPoint: .bottom))
                    .overlay(UnevenRoundedRectangle(bottomLeadingRadius: 80, bottomTrailingRadius: 80, style: .continuous)
                        .strokeBorder(LinearGradient(colors: [.clear, Color(hex: 0x7FA8FF).opacity(0.5), AZ.lime.opacity(0.5)], startPoint: .top, endPoint: .bottom), lineWidth: 3))
                    .shadow(color: AZ.royal.opacity(0.8), radius: 70, y: 24)
                VStack(spacing: 34) {
                    // countdown ring
                    ZStack {
                        Circle().stroke(Color.white.opacity(0.08), lineWidth: 22)
                        Circle().trim(from: 0, to: ring * spring(M.p(lt, 1.0, 1.0)))
                            .stroke(AngularGradient(colors: [AZ.violet, AZ.lime], center: .center), style: StrokeStyle(lineWidth: 22, lineCap: .round))
                            .rotationEffect(.degrees(-90))
                        Circle().fill(AZ.lime).frame(width: 34, height: 34).shadow(color: AZ.lime, radius: 18)
                            .offset(y: -170).rotationEffect(.degrees(360 * ring)).opacity(lt > 1.6 ? 1 : 0)
                        VStack(spacing: 4) {
                            Text("الظهر بعد").font(promoFont(36, .semibold)).foregroundColor(AZ.muted)
                            Text("\(AR.num(secs / 3600)):\(secs / 60 % 60 < 10 ? AR.num(0) : "")\(AR.num(secs / 60 % 60)):\(secs % 60 < 10 ? AR.num(0) : "")\(AR.num(secs % 60))")
                                .font(promoFont(60, .heavy).monospacedDigit()).foregroundColor(AZ.lime)
                                .environment(\.layoutDirection, .leftToRight)
                        }
                    }
                    .frame(width: 340, height: 340)
                    .scaleEffect(spring(M.p(lt, 0.9, 0.8)))
                    HStack(spacing: 14) {
                        ForEach(0..<5) { j in
                            let x = spring(M.p(lt, 1.35 + Double(j) * 0.12, 0.7))
                            let next = j == 1
                            VStack(spacing: 8) {
                                Text(prayers[j].0).font(promoFont(28, .bold)).foregroundColor(next ? .white : AZ.muted)
                                Text(prayers[j].1).font(promoFont(34, .heavy).monospacedDigit()).foregroundColor(next ? AZ.lime : .white)
                            }
                            .frame(maxWidth: .infinity).padding(.vertical, 22)
                            .background(RoundedRectangle(cornerRadius: 28).fill(next ? AnyShapeStyle(LinearGradient(colors: [AZ.royal, AZ.indigo.opacity(0.5)], startPoint: .top, endPoint: .bottom)) : AnyShapeStyle(Color.white.opacity(0.06))))
                            .overlay(RoundedRectangle(cornerRadius: 28).strokeBorder(AZ.lime.opacity(next ? 0.5 + 0.4 * sin(lt * 5) : 0), lineWidth: 3))
                            .offset(y: (1 - x) * 90 - (next ? 12 * spring(M.p(lt, 2.3, 0.6)) : 0))
                            .opacity(min(1, x))
                        }
                    }
                    VStack(spacing: 20) {
                        ForEach(0..<cards.count, id: \.self) { j in
                            let x = spring(M.p(lt, 2.2 + Double(j) * 0.18, 0.8))
                            let on = spot == j
                            let pop = on ? spring(M.p(lt, 3.6 + Double(j) * 1.45, 0.6)) : 0
                            HStack(spacing: 26) {
                                Image(systemName: cards[j].0).font(.system(size: 46, weight: .bold)).foregroundColor(on ? AZ.navy : cards[j].3)
                                    .frame(width: 96, height: 96).background(Circle().fill(on ? cards[j].3 : cards[j].3.opacity(0.16)))
                                    .rotationEffect(.degrees(on ? 14 * sin(M.p(lt, 3.6 + Double(j) * 1.45, 0.8) * .pi * 3) : 0))
                                VStack(alignment: .leading, spacing: 4) {
                                    Text(cards[j].1).font(promoFont(40, .heavy))
                                    Text(cards[j].2).font(promoFont(30, .medium)).foregroundColor(AZ.muted)
                                }
                                Spacer()
                            }
                            .padding(.horizontal, 26).padding(.vertical, 18)
                            .background(RoundedRectangle(cornerRadius: 36).fill(Color.white.opacity(on ? 0.14 : 0.06)))
                            .overlay(RoundedRectangle(cornerRadius: 36).strokeBorder(cards[j].3.opacity(on ? 0.9 : 0), lineWidth: 3))
                            .shadow(color: cards[j].3.opacity(on ? 0.55 : 0), radius: 30)
                            .scaleEffect(1 + 0.06 * pop)
                            .opacity(min(1, x) * (spot < 0 || on ? 1 : 0.38))
                            .offset(x: (1 - x) * (j % 2 == 0 ? 500 : -500))
                        }
                    }
                }
                .padding(.horizontal, 44).padding(.top, 100)
                .frame(width: 1000, height: 1270, alignment: .top)
                // camera
                Capsule().fill(Color.black).frame(width: 260, height: 62).padding(.top, 8)
                    .overlay(Circle().fill(Color(hex: 0x27345C)).frame(width: 18, height: 18).offset(x: 60, y: 4))
            }
            .frame(width: w, height: h, alignment: .top)
            .clipShape(UnevenRoundedRectangle(bottomLeadingRadius: 80, bottomTrailingRadius: 80, style: .continuous))
            .shadow(color: AZ.royal.opacity(0.5), radius: 50)
            .padding(.top, 110)

            KineticText(text: line.0, t: lt - lineStart, size: 60)
                .id(line.1)
                .frame(maxHeight: .infinity, alignment: .bottom).padding(.bottom, 330)
        }
        .frame(width: 1080, height: 1920)
    }

    // MARK: 3 — the prayer screen

    private var prayerScreen: some View {
        let grow = M.inOut(M.p(lt, 0, 0.7))
        let arch = M.inOut(M.p(lt, 0.4, 1.4))
        let press = M.inOut(M.p(lt, 3.3, 1.6))
        let done = lt >= 4.9
        let doneX = spring(M.p(lt, 4.9, 0.8))
        return ZStack {
            ZStack {
                LinearGradient(colors: [Color(hex: 0x030722), Color(hex: 0x0B1A5C), Color(hex: 0x060B2A)], startPoint: .top, endPoint: .bottom)
                // glow behind the arch
                Circle().fill(AZ.royal.opacity(0.7)).frame(width: 700).blur(radius: 150).offset(y: -260 + 30 * sin(lt * 2))
                // stars
                ForEach(0..<40) { j in
                    let a = Double(j)
                    Circle().fill(Color.white).frame(width: 3 + CGFloat(j % 3) * 2)
                        .opacity(0.25 + 0.55 * abs(sin(lt * 2 + a)))
                        .offset(x: CGFloat((a * 173).truncatingRemainder(dividingBy: 1000) - 500), y: CGFloat((a * 97).truncatingRemainder(dividingBy: 700) - 880))
                }
                Mihrab().trim(from: 0, to: arch)
                    .stroke(LinearGradient(colors: [AZ.lime, AZ.gold], startPoint: .top, endPoint: .bottom), style: StrokeStyle(lineWidth: 6, lineCap: .round))
                    .frame(width: 780, height: 1100).offset(y: -300)
                    .shadow(color: AZ.lime.opacity(0.7), radius: 22)
                Mihrab().fill(LinearGradient(colors: [AZ.royal.opacity(0.35), .clear], startPoint: .top, endPoint: .bottom))
                    .frame(width: 780, height: 1100).offset(y: -300).opacity(arch)
                VStack(spacing: 20) {
                    Image(systemName: "moon.stars.fill").font(.system(size: 80)).foregroundColor(AZ.lime)
                        .scaleEffect(spring(M.p(lt, 0.8, 0.8))).rotationEffect(.degrees(8 * sin(lt * 2.4)))
                    Text("حان الآن موعد صلاة").font(promoFont(44, .semibold)).foregroundColor(AZ.muted).opacity(M.out(M.p(lt, 1.0, 0.5)))
                    Text("العصر").font(AZFont.quran(190)).foregroundColor(AZ.gold)
                        .scaleEffect(0.5 + 0.5 * spring(M.p(lt, 1.2, 0.9))).opacity(M.out(M.p(lt, 1.2, 0.3)))
                        .shadow(color: AZ.gold.opacity(0.5 + 0.3 * sin(lt * 3)), radius: 36)
                    Text("﴿حَافِظُوا عَلَى الصَّلَوَاتِ وَالصَّلَاةِ الْوُسْطَىٰ﴾").font(AZFont.quran(46)).opacity(M.out(M.p(lt, 1.8, 0.7)))
                    Text("البقرة ٢٣٨").font(promoFont(28, .medium)).foregroundColor(AZ.muted).opacity(M.out(M.p(lt, 2.0, 0.6)))
                }
                .offset(y: -300)
                // hold to confirm
                ZStack {
                    ZStack(alignment: .leading) {
                        Capsule().fill(Color.white.opacity(0.1))
                        Capsule().fill(AZ.accentGradient).frame(width: done ? 640 : max(120, 640 * press)).opacity(press > 0 ? 1 : 0)
                    }
                    .frame(width: 640, height: 130)
                    .environment(\.layoutDirection, .rightToLeft)
                    Text(done ? "تقبّل الله ✓" : "صلّيت… الحمد لله").font(promoFont(48, .heavy)).foregroundColor(press > 0.6 ? AZ.navy : .white)
                        .shadow(color: .black.opacity(press > 0.6 ? 0 : 0.8), radius: 8)
                    ForEach(0..<18) { j in
                        let x = M.out(M.p(lt, 4.9, 0.9)), a = Double(j) / 18 * 2 * .pi
                        Circle().fill(j % 2 == 0 ? AZ.lime : AZ.gold).frame(width: 18 * (1 - x) + 2)
                            .offset(x: cos(a) * (200 + 320 * x), y: sin(a) * (60 + 260 * x)).opacity(done ? 1 - x : 0)
                    }
                    // the finger
                    Circle().fill(Color.white.opacity(0.35)).overlay(Circle().strokeBorder(.white, lineWidth: 4))
                        .frame(width: 90, height: 90).offset(x: -270, y: 20 + 200 * (1 - M.out(M.p(lt, 2.7, 0.6))))
                        .opacity(M.out(M.p(lt, 2.7, 0.3)) * (done ? 0 : 1))
                }
                .scaleEffect(spring(M.p(lt, 2.2, 0.8)) * (1 + 0.05 * sin(doneX * .pi)))
                .offset(y: 330)
            }
            .frame(width: 1080, height: 1920)
            .mask { RoundedRectangle(cornerRadius: 90 * (1 - grow)).frame(width: M.lerp(300, 1080, grow), height: M.lerp(70, 1920, grow)).offset(y: -900 * (1 - grow)) }
            KineticText(text: "الشاشة بتقفل… *قوم صلّي", t: lt - 0.9, size: 62).offset(y: 480)
        }
    }

    // MARK: 4 — adhkar dropping out of the notch (the app's own drop animation, close up)

    private var drops: some View {
        let dd = PromoDhikrDrop.shared
        let starts = dd.pills.indices.map { k in dd.pills.prefix(k).reduce(0.0) { $0 + PromoDhikrDrop.down + $1.hold + PromoDhikrDrop.up + PromoDhikrDrop.gap } }
        let picks = [0, 4].filter { $0 < dd.pills.count }
        let slot = 4.0 / Double(picks.count)
        let n = min(picks.count - 1, Int(lt / slot))
        let local = lt - Double(n) * slot
        let hold = dd.pills[picks[n]].hold
        let at: Double = local < PromoDhikrDrop.down + 0.5 ? local
            : local > slot - PromoDhikrDrop.up ? PromoDhikrDrop.down + hold + (local - (slot - PromoDhikrDrop.up)) : PromoDhikrDrop.down + 0.5
        // short phrases can be shown bigger than the long one
        let zoom: CGFloat = picks[n] == 4 ? 1.75 : 2.6
        return ZStack(alignment: .top) {
            if let st = dd.state(at: starts[picks[n]] + at) {
                PromoDropFrame(pill: st.pill, drop: st.drop, textAlpha: st.textAlpha, notchWidth: 140, notchHeight: 30)
                    .frame(width: 600, height: 220)
                    .scaleEffect(zoom, anchor: .top)
                    .offset(y: 380)
            }
            KineticText(text: "وبعد الصلاة… *أذكارك بتنزلك", t: lt - 0.2, size: 62)
                .frame(maxHeight: .infinity, alignment: .bottom).padding(.bottom, 560)
        }
        .frame(width: 1080, height: 1920)
    }

    // MARK: 5 — family ties

    private var family: some View {
        let people: [(String, String, Int, CGPoint)] = [
            ("ماما", "م", 1, CGPoint(x: 0, y: -390)),
            ("خالو", "خ", 8, CGPoint(x: 330, y: 120)),
            ("تيتة", "ت", 3, CGPoint(x: -330, y: 120)),
        ]
        let tap = [2.4, 3.5, 4.6]
        let all = lt >= 4.6
        return ZStack {
            VStack(spacing: 10) {
                KineticText(text: "صلة الرحم", t: lt - 0.1, size: 52, color: AZ.muted)
                KineticText(text: "اسأل *على أهلك", t: lt - 0.35, size: 84, weight: .heavy)
            }
            .offset(y: -720)
            ZStack {
                // lines of connection: faint until you call
                ForEach(0..<3) { j in
                    let p = people[j].3, grow = M.inOut(M.p(lt, 0.8 + Double(j) * 0.2, 0.7))
                    let lit = M.inOut(M.p(lt, tap[j], 0.5))
                    Path { path in path.move(to: CGPoint(x: 540, y: 600)); path.addLine(to: CGPoint(x: 540 + p.x * grow, y: 600 + p.y * grow)) }
                        .stroke(Color.white.opacity(0.18), style: StrokeStyle(lineWidth: 6, dash: [14, 14], dashPhase: lt * 40))
                    Path { path in path.move(to: CGPoint(x: 540, y: 600)); path.addLine(to: CGPoint(x: 540 + p.x * lit, y: 600 + p.y * lit)) }
                        .stroke(AZ.accentGradient, style: StrokeStyle(lineWidth: 12, lineCap: .round))
                        .shadow(color: AZ.lime, radius: 16).opacity(lit > 0 ? 1 : 0)
                    // a pulse travelling to them
                    let q = M.p(lt, tap[j], 0.7)
                    Image(systemName: "heart.fill").font(.system(size: 54)).foregroundColor(AZ.lime)
                        .position(x: 540 + p.x * q, y: 600 + p.y * q).opacity(q > 0 && q < 1 ? 1 : 0)
                }
                // you, in the middle
                ZStack {
                    ForEach(0..<3) { j in
                        let w = (lt * 0.55 + Double(j) / 3).truncatingRemainder(dividingBy: 1)
                        Circle().strokeBorder(AZ.lime.opacity(0.5 * (1 - w)), lineWidth: 3).frame(width: 200 + 260 * w, height: 200 + 260 * w)
                    }
                    Circle().fill(AZ.accentGradient).frame(width: 200, height: 200)
                    Image(systemName: "heart.fill").font(.system(size: 90)).foregroundColor(AZ.navy)
                        .scaleEffect(1 + 0.14 * abs(sin(lt * 3.4)))
                }
                .scaleEffect(spring(M.p(lt, 0.3, 0.9)))
                .position(x: 540, y: 600)
                ForEach(0..<3) { j in
                    let p = people[j].3, done = lt >= tap[j]
                    let x = spring(M.p(lt, 1.2 + Double(j) * 0.2, 0.8)), hit = M.p(lt, tap[j] + 0.4, 0.5)
                    VStack(spacing: 16) {
                        ZStack {
                            Circle().fill(LinearGradient(colors: [AZ.royal, AZ.violet], startPoint: .topLeading, endPoint: .bottomTrailing))
                            Text(people[j].1).font(promoFont(78, .heavy))
                            Circle().strokeBorder(done ? AZ.lime : Color.white.opacity(0.25), lineWidth: done ? 10 : 4)
                        }
                        .frame(width: 180, height: 180)
                        .scaleEffect(1 + 0.2 * sin(hit * .pi))
                        Text(people[j].0).font(promoFont(44, .heavy))
                        Text(lt >= tap[j] + 0.4 ? "وصلته ✓" : people[j].2 == 1 ? "من امبارح" : "من \(AR.num(people[j].2)) أيام")
                            .font(promoFont(42, .heavy)).foregroundColor(lt >= tap[j] + 0.4 ? AZ.navy : AZ.gold)
                            .padding(.horizontal, 22).padding(.vertical, 8)
                            .background(Capsule().fill(lt >= tap[j] + 0.4 ? AnyShapeStyle(AZ.accentGradient) : AnyShapeStyle(Color.white.opacity(0.08))))
                    }
                    .scaleEffect(x)
                    .position(x: 540 + p.x, y: 600 + p.y + 55)
                }
            }
            .environment(\.layoutDirection, .leftToRight)
            .frame(width: 1080, height: 1200)
            .offset(y: -20)
            VStack(spacing: 14) {
                Text(all ? "ما شاء الله… وصلت أهلك" : "«من سرّه أن يُبسط له في رزقه… فليصل رحمه»")
                    .font(promoFont(all ? 54 : 40, .heavy)).foregroundColor(all ? AZ.lime : .white)
                    .multilineTextAlignment(.center)
                Text(all ? "" : "متفق عليه").font(promoFont(40, .semibold)).foregroundColor(AZ.muted)
            }
            .frame(width: 960)
            .offset(y: 540)
            .opacity(M.out(M.p(lt, 1.8, 0.6)))
            .scaleEffect(all ? 0.9 + 0.1 * spring(M.p(lt, 4.6, 0.7)) : 1)
        }
        .frame(width: 1080, height: 1920)
    }
}

private struct SampleLeave: ViewModifier {
    let t: Double, at: Double
    func body(content: Content) -> some View {
        let x = M.inOut(M.p(t, at - 0.3, 0.3))
        content.frame(width: 1080, height: 1920).offset(y: -700 * x).opacity(1 - x).blur(radius: 14 * x)
    }
}

/// A pointed prayer-niche arch.
private struct Mihrab: Shape {
    func path(in r: CGRect) -> Path {
        var p = Path()
        p.move(to: CGPoint(x: r.minX, y: r.maxY))
        p.addLine(to: CGPoint(x: r.minX, y: r.minY + r.height * 0.34))
        p.addCurve(to: CGPoint(x: r.midX, y: r.minY),
                   control1: CGPoint(x: r.minX, y: r.minY + r.height * 0.14), control2: CGPoint(x: r.midX - r.width * 0.2, y: r.minY + r.height * 0.09))
        p.addCurve(to: CGPoint(x: r.maxX, y: r.minY + r.height * 0.34),
                   control1: CGPoint(x: r.midX + r.width * 0.2, y: r.minY + r.height * 0.09), control2: CGPoint(x: r.maxX, y: r.minY + r.height * 0.14))
        p.addLine(to: CGPoint(x: r.maxX, y: r.maxY))
        return p
    }
}
