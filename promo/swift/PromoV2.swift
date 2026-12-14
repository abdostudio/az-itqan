import SwiftUI
import AppKit
import AVFoundation

/// Second promo (~52 s): a deadline hook, then the app's real views with animated transitions.
/// Silent except the takbeer in the hook — the owner's voiceover is added after.
/// `--promo2 <dir> [--vertical] [--preview]`
@MainActor
enum PromoV2 {
    /// Scene start times (seconds). Retime here to fit the recorded voice; the last value is the video's end.
    /// 0 hook · 1 logo · 2 island · 3 prayer screen · 4 drop adhkar · 5 family ties · 6 himma · 7 verses · 8 outro
    static let s: [Double] = [0, 11, 14.5, 32, 37.5, 41.5, 46.5, 51.5, 56.5, 62]
    static let captions: [String] = [
        "",
        "",
        "مواعيدك وأذكارك… *فوق شاشتك",
        "وقت الأذان الشاشة بتقفل… *قوم صلّي",
        "وبعد الصلاة… *أذكارك بتنزلك",
        "صلة الرحم… *بتفكّرك تسأل على أهلك",
        "وهمّتي… *لحفظ القرآن والعمرة",
        "وآيات… *تشاركها ستوري",
        "",
    ]
    /// The tour inside the island: each thing lights up with its own line. Rects are in the captured picture's points.
    static let tour: [(at: Double, rect: CGRect, text: String)] = [
        (1.9, CGRect(x: 134, y: 74, width: 492, height: 90), "مواعيد صلاتك… *والوقت الفاضل"),
        (3.2, CGRect(x: 382, y: 168, width: 242, height: 78), "رمضان… *العداد وخطتك"),
        (4.5, CGRect(x: 136, y: 168, width: 242, height: 78), "وفلسطين… *دايمًا في الدعاء"),
        (5.8, CGRect(x: 382, y: 251, width: 242, height: 60), "وردك اليومي… *من القرآن"),
        (7.1, CGRect(x: 136, y: 251, width: 242, height: 60), "أذكار الصباح *والمساء"),
        (8.4, CGRect(x: 382, y: 315, width: 242, height: 70), "يومياتك… *مع الصلاة"),
        (9.7, CGRect(x: 136, y: 315, width: 242, height: 70), "وشارك الخير *ستوري"),
    ]
    /// Pages after the tour: (start inside the scene, picture, line).
    static let pages: [(at: Double, shot: String, text: String)] = [
        (11.0, "giving", "العطاء… *صدقة وزكاة"),
        (13.2, "report", "تقرير صلاتك… *أسبوع بأسبوع"),
        (15.4, "reader", "وأذكارك تقراها… *من مكانها"),
    ]
    /// The real island, captured once per state; transitions are animated between these pictures.
    static var shots: [String: NSImage] = [:]
    static var cards: [NSImage] = []
    /// Paid-ad cut: leaves out topics ad platforms treat as political.
    static var forAd = false
    static var vertical = false
    static var size: CGSize { vertical ? CGSize(width: 1080, height: 1920) : CGSize(width: 1920, height: 1080) }

    static func scene(_ t: Double) -> Int { min(s.count - 2, s.lastIndex { $0 <= t } ?? 0) }

    static func stage(_ t: Double, _ c: PromoContext) {
        c.lock.stage = (scene(t) == 3 && t - s[3] >= 4.0) ? .proof : .main
    }

    private static func capture(_ c: PromoContext, tab: Int = 0, expanded: Bool = true, reader: Int? = nil) -> NSImage? {
        let n = c.notch
        n.alert = nil; n.ambient = nil; n.section = 0; n.floating = false; n.scale = 1
        n.notchWidth = 185; n.notchHeight = 34; n.hasNotch = true
        n.expanded = expanded; n.tall = expanded; n.tab = tab; n.reader = nil
        if let reader {
            n.reader = .morning
            AdhkarSession.shared.start(.morning)
            AdhkarSession.shared.index = reader
            AdhkarSession.shared.counts = reader > 0 ? [0: 1] : [:]
        }
        let r = ImageRenderer(content: NotchRootView(model: n, engine: c.engine)
            .frame(width: 760, height: 520, alignment: .top)
            .environment(\.layoutDirection, .rightToLeft))
        r.scale = 3
        return r.nsImage
    }

    private static func prepare(_ c: PromoContext) {
        let day = 86400.0
        shots["compact"] = capture(c, expanded: false)
        shots["today"] = capture(c)
        shots["report"] = capture(c, tab: 1)
        shots["giving"] = capture(c, tab: 2)
        shots["reader"] = capture(c, reader: 0)
        shots["rahim"] = capture(c, tab: 3)
        if let r = RahimStore.shared.people.first(where: { Date().timeIntervalSince($0.last ?? Date()) > 5 * day }) {
            RahimStore.shared.markContacted(r.id)
        }
        shots["rahimDone"] = capture(c, tab: 3)
        shots["himma"] = capture(c, tab: 4)
        HifzStore.shared.memorized = 40; UmrahStore.shared.saved = 27000
        shots["himmaDone"] = capture(c, tab: 4)
        // Verses exactly as the app ships them.
        cards = StoryPool.items(.ayah).filter { $0.text.count < 130 }.prefix(3).compactMap { item in
            let r = ImageRenderer(content: StoryCard(item: item).environment(\.layoutDirection, .rightToLeft))
            r.scale = 1
            return r.nsImage
        }
        print("states \(shots.count), verse cards \(cards.count)")
    }

    static func render(to dir: URL, previewOnly: Bool) {
        RenderMode.offscreen = true
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let root = URL(fileURLWithPath: FileManager.default.currentDirectoryPath)
        let ctx = PromoContext(engine: PrayerEngine(settings: AppSettings.shared),
                               icon: NSImage(contentsOf: root.appendingPathComponent("Resources/icon-1024.png")))
        PromoVideo.setupLock(ctx)
        // Sample report data: this CLI run has its own defaults domain, never the installed app's.
        let tz = AppSettings.shared.location.timeZone
        for back in 0..<30 {
            let d = Calendar.current.date(byAdding: .day, value: -back, to: Date())!
            for (k, p) in Prayer.fard.enumerated() where (back * 3 + k) % 11 != 0 { PrayerLog.mark(p, on: d, tz: tz, .prayed) }
        }
        let day = 86400.0
        RahimStore.shared.people = [("ماما", 1, 0.0), ("خالو محمد", 7, 8), ("تيتة", 7, 3)]
            .map { Relative(name: $0.0, everyDays: $0.1, last: Date().addingTimeInterval(-$0.2 * day)) }
        HifzStore.shared.goal = HifzStore.goals.first?.id ?? ""
        HifzStore.shared.months = 6; HifzStore.shared.memorized = 6
        UmrahStore.shared.cost = 45000; UmrahStore.shared.saved = 18000; UmrahStore.shared.monthly = 3000
        prepare(ctx)
        let drop = PromoDhikrDrop.shared
        drop.play(PostPrayer.lines(for: .asr)); drop.stop()

        func frame(_ t: Double) -> CGImage? {
            stage(t, ctx)
            let r = ImageRenderer(content: PromoV2Frame(t: t, c: ctx))
            r.scale = 1
            return r.cgImage
        }
        let tag = vertical ? "v" : "h"

        if previewOnly {
            for t in [17.3, 20.0, 22.6, 25.0, 26.5, 31.0] {
                guard let img = frame(t) else { continue }
                try? NSBitmapImageRep(cgImage: img).representation(using: .jpeg, properties: [.compressionFactor: 0.8])?
                    .write(to: dir.appendingPathComponent(String(format: "%@%04.1f.jpg", tag, t)))
            }
            print("previews written")
            return
        }

        let final = dir.appendingPathComponent(vertical ? "AZ-Itqan-1.6-v3-vertical.mp4" : "AZ-Itqan-1.6-v3-wide.mp4")
        let out = FileManager.default.temporaryDirectory.appendingPathComponent("promo2-\(tag).mp4")
        try? FileManager.default.removeItem(at: out)
        let W = Int(size.width), H = Int(size.height), fps: Int32 = 30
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
            if i % 150 == 0 { print("frame \(i)/\(total)") }
        }
        input.markAsFinished()
        let sem = DispatchSemaphore(value: 0)
        writer.finishWriting { sem.signal() }
        while sem.wait(timeout: .now() + 0.05) == .timedOut { RunLoop.current.run(until: Date().addingTimeInterval(0.05)) }
        guard writer.status == .completed else { print("failed: \(String(describing: writer.error))"); return }
        addTakbeer(video: out, out: final)
    }

    /// The takbeer as the first adhan arrives in the hook, faded out before the next line.
    private static func addTakbeer(video: URL, out: URL) {
        let clip = URL(fileURLWithPath: FileManager.default.currentDirectoryPath).appendingPathComponent("Resources/adhan/v2-open.m4a")
        let comp = AVMutableComposition()
        let vAsset = AVURLAsset(url: video), aAsset = AVURLAsset(url: clip)
        guard let vSrc = vAsset.tracks(withMediaType: .video).first, let aSrc = aAsset.tracks(withMediaType: .audio).first,
              let vDst = comp.addMutableTrack(withMediaType: .video, preferredTrackID: kCMPersistentTrackID_Invalid),
              let aDst = comp.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid) else { return }
        try? vDst.insertTimeRange(CMTimeRange(start: .zero, duration: vAsset.duration), of: vSrc, at: .zero)
        func time(_ x: Double) -> CMTime { CMTime(seconds: x, preferredTimescale: 600) }
        try? aDst.insertTimeRange(CMTimeRange(start: .zero, duration: time(4.2)), of: aSrc, at: time(1.1))
        let params = AVMutableAudioMixInputParameters(track: aDst)
        params.setVolumeRamp(fromStartVolume: 0.75, toEndVolume: 0, timeRange: CMTimeRange(start: time(3.6), duration: time(1.7)))
        let mix = AVMutableAudioMix(); mix.inputParameters = [params]
        // Sound effects from promo/sfx.py, if they have been made.
        let sfx = AVURLAsset(url: URL(fileURLWithPath: FileManager.default.currentDirectoryPath).appendingPathComponent("promo/v1.6/sfx.wav"))
        if let src = sfx.tracks(withMediaType: .audio).first,
           let dst = comp.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid) {
            try? dst.insertTimeRange(CMTimeRange(start: .zero, duration: CMTimeMinimum(sfx.duration, vAsset.duration)), of: src, at: .zero)
        }
        try? FileManager.default.removeItem(at: out)
        guard let ex = AVAssetExportSession(asset: comp, presetName: AVAssetExportPresetHighestQuality) else { return }
        ex.outputURL = out; ex.outputFileType = .mp4; ex.audioMix = mix
        let sem = DispatchSemaphore(value: 0)
        ex.exportAsynchronously { sem.signal() }
        while sem.wait(timeout: .now() + 0.05) == .timedOut { RunLoop.current.run(until: Date().addingTimeInterval(0.05)) }
        print(ex.status == .completed ? "final: \(out.path)" : "audio mux failed: \(String(describing: ex.error))")
    }
}

private func springy(_ x: Double) -> Double { x >= 1 ? 1 : 1 - exp(-5.5 * x) * cos(9 * x) }

struct PromoV2Frame: View {
    let t: Double
    let c: PromoContext

    private var v: Bool { PromoV2.vertical }
    private var i: Int { PromoV2.scene(t) }
    private var s: [Double] { PromoV2.s }
    private func fade(_ k: Int, _ f: Double = 0.4) -> Double { M.window(t, s[k], s[k + 1] + (k == 8 ? 1 : 0), fade: f) }

    var body: some View {
        ZStack {
            background
            if i == 0 { hook.opacity(1 - M.inOut(M.p(t, s[1] - 0.35, 0.35))) }
            if i == 1 { PromoFrame(t: 6 + (t - s[1]), c: c).scene2.scaleEffect(v ? 1.15 : 1).opacity(fade(1, 0.25)) }
            if i >= 2 && i <= 6 { laptop.opacity(min(M.out(M.p(t, s[2], 0.5)), 1 - M.inOut(M.p(t, s[7] - 0.4, 0.4)))) }
            if i == 7 { verses.opacity(fade(7)) }
            if i == 8 { outro.opacity(M.out(M.p(t, s[8], 0.4))) }
            caption
        }
        .frame(width: PromoV2.size.width, height: PromoV2.size.height)
        .clipped()
        .environment(\.layoutDirection, .rightToLeft)
        .foregroundColor(.white)
    }

    // Calm deep navy with two soft lights. No patterns.
    var background: some View {
        ZStack {
            LinearGradient(colors: [Color(hex: 0x02040E), Color(hex: 0x071238), Color(hex: 0x03061A)], startPoint: .top, endPoint: .bottom)
            RadialGradient(colors: [AZ.royal.opacity(0.30), .clear], center: UnitPoint(x: 0.5 + 0.07 * sin(t / 6), y: 0.4), startRadius: 0, endRadius: 900)
            RadialGradient(colors: [AZ.violet.opacity(0.14), .clear], center: UnitPoint(x: 0.15, y: 0.85), startRadius: 0, endRadius: 700)
        }
    }

    // MARK: hook — "after I deliver"… and the whole day goes

    /// (adhan time, prayer name, what he tells himself)
    private var calls: [(Double, String, String)] {
        [(1.1, "الظهر", "هقوم كمان شوية… أسلّم الشغل الأول"),
         (4.9, "العصر", "خمس دقايق بس…"),
         (6.3, "المغرب", "هخلّص الحتة دي وأقوم"),
         (7.5, "العشاء", "لما أسلّم… هصلّيهم كلهم")]
    }

    var hook: some View {
        let red = Color(hex: 0xFF5A4E)
        let day = M.inOut(M.p(t, 4.4, 4.2))                    // the day running out
        let end = M.out(M.p(t, 8.7, 0.7))
        let clockKeys: [(Double, Double)] = [(0, 700), (1.1, 704), (4.4, 780), (4.9, 876), (6.3, 1015), (7.5, 1097), (8.7, 1425)]
        let j = clockKeys.firstIndex { $0.0 >= t } ?? clockKeys.count - 1
        let ca = clockKeys[max(0, j - 1)], cb = clockKeys[j]
        let minutes = Int(ca.1 + (cb.1 - ca.1) * min(1, max(0, (t - ca.0) / max(0.001, cb.0 - ca.0))))
        let hr = (minutes / 60) % 12, mn = minutes % 60
        let clock = "\(AR.num(hr == 0 ? 12 : hr)):\(mn < 10 ? AR.num(0) : "")\(AR.num(mn))"
        let cur = calls.lastIndex { $0.0 <= t }
        let typing = min(1, max(0, (t - 0.2) / 8))
        let shake = calls.reduce(0.0) { acc, c in
            let x = t - c.0
            return acc + (x > 0 && x < 0.5 ? (1 - x * 2) * sin(x * 60) * 9 : 0)
        }
        let sunset = max(0, 1 - abs(day - 0.55) * 2.6)

        return ZStack {
            // the sky outside: day → sunset → night
            LinearGradient(colors: [Color(hex: 0x3F7BD8).opacity(0.55 * (1 - day)), .clear], startPoint: .top, endPoint: .bottom)
            LinearGradient(colors: [.clear, Color(hex: 0xF08A4B).opacity(0.5 * sunset)], startPoint: .top, endPoint: .bottom)
            Color.black.opacity(0.35 * day)

            VStack(spacing: 30) {
                Text(clock)
                    .font(.system(size: 120, weight: .heavy, design: .rounded).monospacedDigit())
                    .environment(\.layoutDirection, .leftToRight)
                    .padding(.bottom, 62)

                // the work: a design window that keeps filling up
                VStack(spacing: 0) {
                    HStack(spacing: 10) {
                        ForEach([0xFF5F57, 0xFEBC2E, 0x28C840], id: \.self) { Circle().fill(Color(hex: UInt32($0))).frame(width: 15, height: 15) }
                        Spacer()
                        Text("المشروع — التسليم النهارده").font(.system(size: 24, weight: .semibold, design: .rounded))
                        Spacer()
                        Text("ديدلاين").font(.system(size: 20, weight: .bold, design: .rounded)).foregroundColor(.white)
                            .padding(.horizontal, 14).padding(.vertical, 5)
                            .background(Capsule().fill(red.opacity(0.55 + 0.45 * abs(sin(t * 4)))))
                    }
                    .environment(\.layoutDirection, .leftToRight)
                    .padding(.horizontal, 22).frame(height: 62).background(Color.white.opacity(0.06))
                    HStack(alignment: .top, spacing: 18) {
                        VStack(spacing: 14) {
                            ForEach(0..<6) { k in
                                RoundedRectangle(cornerRadius: 8).fill(Color.white.opacity(typing * 6 > Double(k) ? 0.14 : 0.04)).frame(width: 150, height: 34)
                            }
                        }
                        VStack(spacing: 16) {
                            RoundedRectangle(cornerRadius: 16)
                                .fill(LinearGradient(colors: [AZ.royal, AZ.violet], startPoint: .topLeading, endPoint: .bottomTrailing))
                                .frame(height: 170).opacity(0.35 + 0.65 * min(1, typing * 2))
                            HStack(spacing: 16) {
                                ForEach(0..<3) { k in
                                    RoundedRectangle(cornerRadius: 14).fill(Color.white.opacity(0.1)).frame(height: 90)
                                        .scaleEffect(M.back(M.p(t, 0.6 + Double(k) * 1.9, 0.5)))
                                }
                            }
                        }
                    }
                    .padding(22)
                    VStack(spacing: 8) {
                        HStack {
                            Text("التسليم").font(.system(size: 20, design: .rounded)).foregroundColor(AZ.muted)
                            Spacer()
                            Text("\(AR.num(Int(38 + typing * 55)))٪").font(.system(size: 22, weight: .bold, design: .rounded))
                        }
                        Capsule().fill(Color.white.opacity(0.08)).frame(height: 10)
                            .overlay(alignment: .leading) { Capsule().fill(AZ.accentGradient).frame(width: 796 * (0.38 + typing * 0.55)) }
                    }
                    .padding(.horizontal, 22).padding(.bottom, 22)
                }
                .frame(width: 840)
                .background(RoundedRectangle(cornerRadius: 26).fill(Color(hex: 0x0D1230)))
                .clipShape(RoundedRectangle(cornerRadius: 26))
                .overlay(RoundedRectangle(cornerRadius: 26).strokeBorder(Color.white.opacity(0.14), lineWidth: 1.5))
                .shadow(color: .black.opacity(0.6), radius: 50, y: 30)
                .rotation3DEffect(.degrees(9 - 5 * M.p(t, 0, 9)), axis: (x: 1, y: 0, z: 0), perspective: 0.5)
                .overlay(alignment: .top) {
                    // each adhan drops in over the work
                    if let cur {
                        let call = calls[cur], x = M.back(M.p(t, call.0, 0.55))
                        HStack(spacing: 16) {
                            ZStack {
                                ForEach(0..<2) { k in
                                    let w = (t * 0.9 + Double(k) * 0.5).truncatingRemainder(dividingBy: 1)
                                    Circle().strokeBorder(AZ.lime.opacity(0.7 * (1 - w)), lineWidth: 2).frame(width: 56 + 46 * w, height: 56 + 46 * w)
                                }
                                Image(systemName: "moon.stars.fill").font(.system(size: 30)).foregroundColor(AZ.lime)
                                    .frame(width: 62, height: 62).background(Circle().fill(AZ.navy))
                            }
                            .frame(width: 84, height: 84)
                            Text("حان الآن أذان \(call.1)").font(.system(size: 38, weight: .bold, design: .rounded))
                        }
                        .padding(.horizontal, 28).padding(.vertical, 12)
                        .background(Capsule().fill(Color.black.opacity(0.94)))
                        .overlay(Capsule().strokeBorder(AZ.lime.opacity(0.6), lineWidth: 1.5))
                        .shadow(color: AZ.royal.opacity(0.8), radius: 30)
                        .offset(y: -56 - (1 - x) * 190)
                        .opacity(min(1, x * 1.4))
                    }
                }
                .overlay(alignment: .bottom) {
                    // …and the answer, every time
                    if let cur, t >= calls[cur].0 + (cur == 0 ? 1.5 : 0.45) {
                        let at = calls[cur].0 + (cur == 0 ? 1.5 : 0.45)
                        Text("«\(calls[cur].2)»")
                            .font(.system(size: 36, weight: .bold, design: .rounded)).foregroundColor(AZ.navy)
                            .padding(.horizontal, 30).padding(.vertical, 18)
                            .background(RoundedRectangle(cornerRadius: 30).fill(Color.white))
                            .shadow(color: .black.opacity(0.5), radius: 24, y: 12)
                            .scaleEffect(0.6 + 0.4 * M.back(M.p(t, at, 0.45)))
                            .opacity(M.out(M.p(t, at, 0.2)))
                            .offset(y: 36)
                    }
                }
                .offset(x: shake)

                // five prayers, going red one by one
                HStack(spacing: 18) {
                    ForEach(Array(["الفجر", "الظهر", "العصر", "المغرب", "العشاء"].enumerated()), id: \.offset) { k, name in
                        let lost = M.out(M.p(t, [0.5, 4.7, 6.1, 7.3, 8.4][k], 0.35))
                        VStack(spacing: 8) {
                            Image(systemName: lost > 0.5 ? "xmark.circle.fill" : "circle").font(.system(size: 34))
                                .foregroundColor(lost > 0.5 ? red : .white.opacity(0.35)).scaleEffect(1 + 0.4 * sin(lost * .pi))
                            Text(name).font(.system(size: 24, weight: .semibold, design: .rounded)).foregroundColor(lost > 0.5 ? red : AZ.muted)
                        }
                        .frame(width: 120)
                    }
                }
                .padding(.top, 34)
            }
            .scaleEffect((v ? 1.12 : 0.9) * (1 + 0.06 * M.inOut(M.p(t, 0, 9))))
            .blur(radius: 18 * end)
            .opacity(1 - 0.8 * end)

            VStack(spacing: 18) {
                KineticText(text: "اليوم خلص…", t: t - 8.9, size: v ? 96 : 110)
                Text("وما صلّيتش.").font(.system(size: v ? 110 : 128, weight: .heavy, design: .rounded)).foregroundColor(red)
                    .scaleEffect(1.5 - 0.5 * M.out(M.p(t, 9.7, 0.4))).opacity(M.out(M.p(t, 9.7, 0.25)))
            }
            .opacity(t >= 8.9 ? 1 : 0)
        }
    }

    // MARK: laptop — one continuous camera over scenes 2…5

    /// (time, zoom, vertical offset of the laptop's top edge)
    private var camera: (CGFloat, CGFloat) {
        let wide: (CGFloat, CGFloat) = v ? (0.68, 560) : (0.76, 50)
        let near: (CGFloat, CGFloat) = v ? (1.9, 330) : (1.72, 24)
        let mid: (CGFloat, CGFloat) = v ? (2.1, 520) : (2.2, 130)
        let keys: [(Double, (CGFloat, CGFloat))] = [
            (s[2], wide), (s[2] + 0.6, near),
            (s[3], v ? (1.24, 190) : (0.86, 20)),   // closer, so the prayer screen reads well
            (s[4], mid),
            (s[5], near),
            (s[6], v ? (1.98, 300) : (1.86, 10)),
        ]
        let k = keys.lastIndex { $0.0 <= t } ?? 0
        let cur = keys[k], prev = keys[max(0, k - 1)]
        let x = M.inOut(M.p(t, cur.0, 1.2))
        return (M.lerp(prev.1.0, cur.1.0, x), M.lerp(prev.1.1, cur.1.1, x))
    }

    private var laptop: some View {
        let (zoom, top) = camera
        let drift = 1 + 0.015 * sin(t / 3)
        return MacBookMockup { screen }
            .shadow(color: AZ.royal.opacity(0.45), radius: 90, y: 10)
            .shadow(color: .black.opacity(0.7), radius: 45, y: 45)
            .rotation3DEffect(.degrees(3.5 * sin(t / 2.2)), axis: (x: 0, y: 1, z: 0), perspective: 0.35)
            .scaleEffect(zoom * drift, anchor: .top)
            .offset(y: top)
            .frame(width: PromoV2.size.width, height: PromoV2.size.height, alignment: .top)
    }

    private var screen: some View {
        let lt = t - s[i]
        return ZStack(alignment: .top) {
            ZStack {
                LinearGradient(colors: [Color(hex: 0x1B2A6B), Color(hex: 0x3B3C8F), Color(hex: 0x0B1440)], startPoint: .topLeading, endPoint: .bottomTrailing)
                RadialGradient(colors: [Color(hex: 0x8FB0FF).opacity(0.45), .clear], center: UnitPoint(x: 0.75 + 0.05 * sin(t / 3), y: 0.72), startRadius: 0, endRadius: 800)
                RadialGradient(colors: [Color(hex: 0xB79CFF).opacity(0.30), .clear], center: UnitPoint(x: 0.18, y: 0.85), startRadius: 0, endRadius: 640)
            }
            if i == 2 {
                island([(s[2], "compact"), (s[2] + 0.6, "today")] + PromoV2.pages.map { (s[2] + $0.at, $0.shot) })
                    .overlay(alignment: .top) { spotlight(lt) }
            }
            if i == 5 || i == 6 {
                island([(s[5], "today"), (s[5] + 0.35, "rahim"), (s[5] + 2.6, "rahimDone"), (s[6], "himma"), (s[6] + 2.4, "himmaDone")])
            }
            if i == 3 {
                // the notch swells until it becomes the prayer screen
                let grow = M.inOut(M.p(lt, 0.25, 0.8))
                LockView(model: c.lock, primary: true, scale: 0.9) { _ in }
                    .frame(width: 1512, height: 982)
                    .mask(alignment: .top) {
                        UnevenRoundedRectangle(bottomLeadingRadius: 60 * (1 - grow), bottomTrailingRadius: 60 * (1 - grow))
                            .frame(width: M.lerp(185, 1512, grow), height: M.lerp(34, 982, grow))
                    }
                    .opacity(lt > 0.25 ? 1 : 0)
            }
            if i == 4 { dropping(lt) }
            UnevenRoundedRectangle(bottomLeadingRadius: 10, bottomTrailingRadius: 10).fill(Color.black)
                .frame(width: 185, height: 34)
                .opacity(i == 3 ? 1 - M.p(lt, 0.5, 0.4) : 1)
        }
        .frame(width: 1512, height: 982)
    }

    /// Springs between captured island states: opening from the notch, pages sliding, rows popping in one by one.
    private func island(_ steps: [(Double, String)]) -> some View {
        let k = steps.lastIndex { $0.0 <= t } ?? 0
        let cur = steps[k], prev = steps[max(0, k - 1)]
        let lt = t - cur.0
        let opening = prev.1 == "compact" && k > 0
        let sameTab = cur.1.hasPrefix(prev.1) && cur.1 != prev.1            // e.g. rahim → rahimDone
        let full = c.notch.expandedSize
        let e = CGFloat(springy(M.p(t, cur.0, 1.0)))
        let w: CGFloat = opening ? M.lerp(230, full.width + 70, Double(e)) : full.width + 70
        let h: CGFloat = opening ? max(40, M.lerp(40, full.height + 40, Double(e))) : full.height + 40
        let dir: CGFloat = k % 2 == 0 ? 1 : -1
        let pulse = opening || sameTab || k == 0 ? 0 : sin(M.p(t, cur.0, 0.55) * .pi)
        // rows of the island, top to bottom (points)
        let rows: [(CGFloat, CGFloat)] = [(0, 76), (76, 150), (150, 196), (196, 262), (262, 322), (322, 390), (390, 520)]

        func shot(_ name: String) -> some View {
            Image(nsImage: PromoV2.shots[name] ?? NSImage()).resizable().interpolation(.high).frame(width: 760, height: 520)
        }

        return ZStack(alignment: .top) {
            if k == 0 || prev.1 == "compact" && lt < 0.05 {
                shot(prev.1)
            } else if sameTab {
                shot(prev.1)
                shot(cur.1).opacity(M.inOut(M.p(lt, 0, 0.35)))
            } else {
                // the island body stays put while its pages move
                UnevenRoundedRectangle(bottomLeadingRadius: 34, bottomTrailingRadius: 34)
                    .fill(LinearGradient(stops: [.init(color: .black, location: 0), .init(color: .black, location: 0.1),
                                                 .init(color: AZ.navy, location: 0.62), .init(color: AZ.indigo, location: 1)],
                                         startPoint: .top, endPoint: .bottom))
                    .frame(width: min(w, full.width), height: min(h, full.height))
                if !opening {
                    let out = M.inOut(M.p(lt, 0, 0.35))
                    shot(prev.1).offset(x: dir * 190 * out).blur(radius: 10 * out).opacity(1 - out)
                }
                ForEach(Array(rows.enumerated()), id: \.offset) { r, row in
                    let delay = Double(r) * (opening ? 0.085 : 0.05) + (opening ? 0.2 : 0.08)
                    let x = M.p(lt, delay, 0.55)
                    let pop = CGFloat(M.back(x))
                    shot(cur.1)
                        .mask(alignment: .top) { Rectangle().frame(height: row.1 - row.0).offset(y: row.0) }
                        .offset(x: opening ? 0 : -dir * 150 * (1 - pop), y: opening ? -26 * (1 - pop) : 0)
                        .scaleEffect(opening && r > 0 ? 0.9 + 0.1 * pop : 1, anchor: UnitPoint(x: 0.5, y: Double(row.0 + row.1) / 2 / 520))
                        .opacity(M.out(x))
                        .blur(radius: 8 * (1 - M.out(x)))
                }
            }
        }
        .frame(width: 760, height: 520, alignment: .top)
        .mask(alignment: .top) {
            if opening && lt < 1.0 {
                UnevenRoundedRectangle(bottomLeadingRadius: 34, bottomTrailingRadius: 34).frame(width: w, height: h)
            } else {
                Rectangle()
            }
        }
        .scaleEffect(x: 1 + 0.025 * pulse, y: 1 + 0.045 * pulse, anchor: .top)
        .shadow(color: AZ.lime.opacity(0.35 * pulse), radius: 22)
        .overlay(alignment: .top) {
            // a tap ripple where something gets ticked off
            if sameTab && lt < 0.7 {
                Circle().strokeBorder(AZ.lime.opacity(1 - M.p(lt, 0, 0.7)), lineWidth: 3)
                    .frame(width: 20 + 150 * M.out(M.p(lt, 0, 0.7)), height: 20 + 150 * M.out(M.p(lt, 0, 0.7)))
                    .offset(y: cur.1 == "rahimDone" ? 100 : 140)
            }
        }
    }

    /// Dims the island except the thing being explained; the lime frame glides from one to the next.
    @ViewBuilder
    private func spotlight(_ lt: Double) -> some View {
        let tour = PromoV2.tour, end = PromoV2.pages[0].at
        if lt >= tour[0].at && lt < end {
            let k = tour.lastIndex { $0.at <= lt } ?? 0
            let a = tour[max(0, k - 1)].rect, b = tour[k].rect
            let x = M.inOut(M.p(lt, tour[k].at, 0.45))
            let r = CGRect(x: M.lerp(a.minX, b.minX, x), y: M.lerp(a.minY, b.minY, x),
                           width: M.lerp(a.width, b.width, x), height: M.lerp(a.height, b.height, x))
            let on = min(M.out(M.p(lt, tour[0].at, 0.3)), 1 - M.p(lt, end - 0.3, 0.3))
            let pop = CGFloat(sin(M.p(lt, tour[k].at + 0.35, 0.5) * .pi))
            ZStack(alignment: .topLeading) {
                Path { p in
                    p.addRoundedRect(in: CGRect(x: 121, y: 70, width: 518, height: 376), cornerSize: CGSize(width: 30, height: 30))
                    p.addRoundedRect(in: r, cornerSize: CGSize(width: 16, height: 16))
                }
                .fill(Color.black.opacity(0.62), style: FillStyle(eoFill: true))
                // the lit piece lifts a little towards the viewer
                Image(nsImage: PromoV2.shots["today"] ?? NSImage()).resizable().interpolation(.high).frame(width: 760, height: 520)
                    .mask(alignment: .topLeading) { RoundedRectangle(cornerRadius: 16).frame(width: r.width, height: r.height).offset(x: r.minX, y: r.minY) }
                    .scaleEffect(1 + 0.05 * pop + 0.025 * CGFloat(x), anchor: UnitPoint(x: r.midX / 760, y: r.midY / 520))
                RoundedRectangle(cornerRadius: 17).strokeBorder(AZ.lime, lineWidth: 2.2)
                    .frame(width: r.width, height: r.height)
                    .scaleEffect(1 + 0.05 * pop + 0.025 * CGFloat(x))
                    .shadow(color: AZ.lime.opacity(0.8), radius: 12)
                    .offset(x: r.minX, y: r.minY)
            }
            .frame(width: 760, height: 520, alignment: .topLeading)
            .environment(\.layoutDirection, .leftToRight)
            .opacity(on)
        }
    }

    private func dropping(_ lt: Double) -> some View {
        let dd = PromoDhikrDrop.shared
        // Jump from drop to drop so each one is seen in 5 s.
        let starts = dd.pills.indices.map { k in dd.pills.prefix(k).reduce(0.0) { $0 + PromoDhikrDrop.down + $1.hold + PromoDhikrDrop.up + PromoDhikrDrop.gap } }
        let picks = [0, 3, 4].filter { $0 < dd.pills.count }
        let slot = (s[5] - s[4]) / Double(picks.count)
        let k = min(picks.count - 1, Int(lt / slot))
        let local = lt - Double(k) * slot
        let hold = dd.pills[picks[k]].hold
        // down at normal speed, a short hold, then back up
        let at: Double = local < PromoDhikrDrop.down + 0.5 ? local
            : local > slot - PromoDhikrDrop.up ? PromoDhikrDrop.down + hold + (local - (slot - PromoDhikrDrop.up))
            : PromoDhikrDrop.down + 0.5
        return Group {
            if let st = dd.state(at: starts[picks[k]] + at) {
                PromoDropFrame(pill: st.pill, drop: st.drop, textAlpha: st.textAlpha, notchWidth: 185, notchHeight: 34)
                    .frame(width: 760, height: 220)
            }
        }
    }

    // MARK: verses — the app's own story cards, fanning in

    var verses: some View {
        let lt = t - s[7]
        return ZStack {
            ForEach(Array(PromoV2.cards.enumerated()), id: \.offset) { k, card in
                let x = CGFloat(M.back(M.p(lt, 0.15 + Double(k) * 0.3, 0.8)))
                let side = CGFloat(k == 0 ? 0 : k == 1 ? -1 : 1)
                let float = CGFloat(sin(lt * 1.4 + Double(k) * 2)) * 10
                let h: CGFloat = v ? (k == 0 ? 1050 : 880) : (k == 0 ? 860 : 730)
                Image(nsImage: card).resizable().aspectRatio(contentMode: .fit).frame(height: h)
                    .blur(radius: k == 0 ? 0 : 16)
                    .clipShape(RoundedRectangle(cornerRadius: 40, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 40, style: .continuous).strokeBorder(Color.white.opacity(0.18), lineWidth: 1.5))
                    .shadow(color: .black.opacity(0.65), radius: 40, y: 30)
                    .rotation3DEffect(.degrees(Double(-side) * 24 * Double(x)), axis: (x: 0, y: 1, z: 0), perspective: 0.5)
                    .rotationEffect(.degrees(Double(side) * 5 * Double(x)))
                    .offset(x: side * (v ? 300 : 520) * x, y: (1 - x) * 700 + float + abs(side) * 30)
                    .opacity(Double(min(1, x * 1.3)))
                    .zIndex(k == 0 ? 2 : 1)
            }
        }
        .environment(\.layoutDirection, .leftToRight)
        .scaleEffect(1 + 0.05 * M.inOut(M.p(lt, 0, 5)))
        .offset(y: v ? -110 : -50)
    }

    // MARK: outro

    var outro: some View {
        let lt = t - s[8]
        let a = M.back(M.p(lt, 0.1, 0.7)), b = M.out(M.p(lt, 0.6, 0.6)), d = M.out(M.p(lt, 1.1, 0.6))
        return VStack(spacing: 28) {
            if let icon = c.icon {
                Image(nsImage: icon).resizable().frame(width: 200, height: 200).scaleEffect(0.7 + 0.3 * a).opacity(min(1, a))
            }
            Text("AZ Itqan").font(.system(size: 90, weight: .heavy, design: .rounded)).opacity(b)
                .environment(\.layoutDirection, .leftToRight)
            Text("متوفرة مجانًا للماك والويندوز").font(.system(size: 44, weight: .bold, design: .rounded)).foregroundColor(AZ.lime).opacity(b)
            Text("خلّي شغلك متقن… وصلاتك أتقن").font(.system(size: 36, weight: .medium, design: .rounded)).opacity(b)
            Text("github.com/abdostudio/az-itqan")
                .font(.system(size: 34, weight: .semibold, design: .monospaced))
                .padding(.horizontal, 26).padding(.vertical, 12)
                .background(Capsule().fill(Color.white.opacity(0.08)))
                .overlay(Capsule().strokeBorder(AZ.lime.opacity(0.5), lineWidth: 1.5))
                .environment(\.layoutDirection, .leftToRight).opacity(d)
            HStack(spacing: 10) {
                if !PromoV2.forAd { PalestineFlag().frame(width: 42, height: 28) }
                Text(PromoV2.forAd ? "" : "فلسطين في القلب").font(.system(size: 26, weight: .semibold, design: .rounded))
            }
            .opacity(d).padding(.top, 10)
        }
    }

    // MARK: captions

    private var caption: some View {
        var text = PromoV2.captions[i], from = s[i], to = s[i + 1]
        if i == 2 {
            let lines = [(0.0, text)] + PromoV2.tour.map { ($0.at, $0.text) } + PromoV2.pages.map { ($0.at, $0.text) }
            let k = lines.lastIndex { s[2] + $0.0 <= t } ?? 0
            text = lines[k].1; from = s[2] + lines[k].0
            to = k + 1 < lines.count ? s[2] + lines[k + 1].0 : s[3]
        }
        return Group { if !text.isEmpty {
            let lt = t - from - 0.15
            let parts = v ? text.components(separatedBy: "… ") : [text]
            VStack(spacing: 8) {
                ForEach(Array(parts.enumerated()), id: \.offset) { k, part in
                    KineticText(text: k < parts.count - 1 ? part + "…" : part, t: lt - Double(k) * 0.3, size: v ? 58 : 52)
                }
            }
            .padding(.horizontal, 34).padding(.vertical, 16)
            .background(RoundedRectangle(cornerRadius: 40).fill(Color(hex: 0x040A20).opacity(0.78 * M.out(M.p(lt, 0, 0.3)))))
            .opacity(1 - M.inOut(M.p(t, to - 0.2, 0.2)))
            .frame(maxHeight: .infinity, alignment: .bottom)
            .padding(.bottom, v ? 250 : 44)
        } }
    }
}
