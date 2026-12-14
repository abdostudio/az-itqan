import SwiftUI
import AppKit

/// The island's colours. It always starts pure black at the top so it stays one piece with the camera
/// housing, then settles into the chosen shade; every shade is kept dark enough for white text.
struct IslandTheme: Identifiable, Equatable {
    let id: String
    let name: String
    let mid: Color
    let end: Color
    /// The lit edge around the open island.
    let glow: Color
    var isLight: Bool { id == "light" }

    static var presets: [IslandTheme] {
        [
            IslandTheme(id: "az", name: tr("كحلي AZ"), mid: AZ.navy, end: Color(hex: 0x1B2670), glow: AZ.violet),
            IslandTheme(id: "light", name: tr("أبيض"), mid: .white, end: Color(hex: 0xF1F3FA), glow: AZ.royal),
            IslandTheme(id: "royal", name: tr("أزرق ملكي"), mid: Color(hex: 0x04215E), end: Color(hex: 0x0043AC), glow: Color(hex: 0x6EA0FF)),
            IslandTheme(id: "lime", name: tr("ليموني الليل"), mid: Color(hex: 0x0A1730), end: Color(hex: 0x26400F), glow: AZ.lime),
            IslandTheme(id: "emerald", name: tr("زمرد"), mid: Color(hex: 0x04231F), end: Color(hex: 0x0A4F40), glow: Color(hex: 0x5EEAD4)),
            IslandTheme(id: "dawn", name: tr("فجر"), mid: Color(hex: 0x17103A), end: Color(hex: 0x40308C), glow: Color(hex: 0xB7A6FF)),
            IslandTheme(id: "maghrib", name: tr("مغرب"), mid: Color(hex: 0x231030), end: Color(hex: 0x6A2C3E), glow: Color(hex: 0xFFAE86)),
            IslandTheme(id: "gold", name: tr("ذهبي"), mid: Color(hex: 0x17130A), end: Color(hex: 0x4E3B10), glow: AZ.gold),
            IslandTheme(id: "black", name: tr("أسود أنيق"), mid: Color(hex: 0x07090E), end: Color(hex: 0x151A26), glow: Color(hex: 0x8A94AD)),
        ]
    }

    static var current: IslandTheme {
        let s = AppSettings.shared
        if s.islandTheme == "custom" { return custom(s.islandColorA, s.islandColorB) }
        return presets.first { $0.id == s.islandTheme } ?? presets[0]
    }

    static func custom(_ a: Int, _ b: Int) -> IslandTheme {
        IslandTheme(id: "custom", name: tr("لونك"), mid: darkened(a, to: 0.09), end: darkened(b, to: 0.20), glow: Color(hex: UInt32(b)))
    }

    /// Scales a picked colour down until its brightness leaves white text readable.
    private static func darkened(_ hex: Int, to limit: Double) -> Color {
        var r = Double((hex >> 16) & 0xFF) / 255, g = Double((hex >> 8) & 0xFF) / 255, b = Double(hex & 0xFF) / 255
        let light = 0.2126 * r + 0.7152 * g + 0.0722 * b
        if light > limit { let k = limit / light; r *= k; g *= k; b *= k }
        return Color(.sRGB, red: r, green: g, blue: b, opacity: 1)
    }

    /// One colour per tab of the open island.
    static func section(_ tab: Int) -> Color {
        if current.isLight {
            // Deeper shades of the same five, so they read on white.
            switch tab {
            case 1: return Color(hex: 0x0E7268)
            case 2: return Color(hex: 0x8A6100)
            case 3: return Color(hex: 0xB0432F)
            case 4: return Color(hex: 0x5B3FC4)
            default: return AZ.royal
            }
        }
        switch tab {
        case 1: return Color(hex: 0x5EEAD4)      // التقرير
        case 2: return AZ.gold                   // العطاء
        case 3: return Color(hex: 0xFF9E8A)      // صلة الرحم
        case 4: return Color(hex: 0x9DB0FF)      // همّتي
        default: return AZ.lime                  // اليوم
        }
    }
}

/// Swatches in Settings, plus two colour wells for your own shade.
struct IslandColorPicker: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(tr("لون النوتش")).font(AZFont.ui(12.5))
            HStack(spacing: 10) {
                ForEach(IslandTheme.presets) { swatch($0, label: $0.name) }
                swatch(IslandTheme.custom(settings.islandColorA, settings.islandColorB), label: tr("لونك"))
            }
            if settings.islandTheme == "custom" {
                hueBar(tr("اللون الأول"), \.islandColorA)
                hueBar(tr("اللون التاني"), \.islandColorB)
                Text(tr("اسحب على الشريط… وبنغمّق اللون شوية عشان الكلام يفضل واضح.")).font(AZFont.ui(11)).foregroundColor(AZ.muted)
            }
        }
    }

    /// Drag along the rainbow; the colour well beside it is there for an exact shade.
    private func hueBar(_ label: String, _ key: ReferenceWritableKeyPath<AppSettings, Int>) -> some View {
        let value = settings[keyPath: key]
        let hue = NSColor(Color(hex: UInt32(value))).usingColorSpace(.sRGB)?.hueComponent ?? 0
        return HStack(spacing: 10) {
            Text(label).font(AZFont.ui(11.5)).frame(width: 70, alignment: .leading)
            GeometryReader { g in
                ZStack(alignment: .leading) {
                    Capsule().fill(LinearGradient(colors: (0...12).map { Color(hue: Double($0) / 12, saturation: 0.78, brightness: 0.85) },
                                                  startPoint: .leading, endPoint: .trailing))
                        .frame(height: 12)
                    Circle().fill(Color(hex: UInt32(value)))
                        .frame(width: 20, height: 20)
                        .overlay(Circle().strokeBorder(Color.white, lineWidth: 2))
                        .shadow(radius: 3)
                        .offset(x: hue * max(0, g.size.width - 20))
                }
                .frame(maxHeight: .infinity)
                .contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0).onChanged { v in
                    let h = min(0.999, max(0, (v.location.x - 10) / max(1, g.size.width - 20)))
                    store(NSColor(hue: h, saturation: 0.78, brightness: 0.62, alpha: 1), in: key)
                })
            }
            .frame(height: 22)
            // The rainbow reads the same way in both languages.
            .environment(\.layoutDirection, .leftToRight)
            if !RenderMode.offscreen {
                ColorPicker("", selection: binding(key), supportsOpacity: false).labelsHidden()
            }
        }
    }

    private func store(_ c: NSColor, in key: ReferenceWritableKeyPath<AppSettings, Int>) {
        guard let n = c.usingColorSpace(.sRGB) else { return }
        settings[keyPath: key] = Int(n.redComponent * 255) << 16 | Int(n.greenComponent * 255) << 8 | Int(n.blueComponent * 255)
    }

    private func swatch(_ t: IslandTheme, label: String) -> some View {
        let on = settings.islandTheme == t.id
        return Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.7)) { settings.islandTheme = t.id } } label: {
            VStack(spacing: 4) {
                Circle()
                    .fill(LinearGradient(colors: t.isLight ? [.white, .white, t.end, t.glow.opacity(0.5)] : [.black, t.mid, t.end, t.glow.opacity(0.85)], startPoint: .top, endPoint: .bottom))
                    .frame(width: 30, height: 30)
                    .overlay(Circle().strokeBorder(on ? AZ.lime : Color.white.opacity(0.18), lineWidth: on ? 2.5 : 1))
                    .overlay { if t.id == "custom" { Image(systemName: "eyedropper").font(.system(size: 10, weight: .bold)) } }
                    .scaleEffect(on ? 1.08 : 1)
                Text(label).font(AZFont.ui(9)).foregroundColor(on ? AZ.lime : AZ.muted).lineLimit(1).fixedSize()
            }
            .frame(minWidth: 44)
        }.buttonStyle(.plain)
    }

    private func binding(_ key: ReferenceWritableKeyPath<AppSettings, Int>) -> Binding<Color> {
        Binding(get: { Color(hex: UInt32(settings[keyPath: key])) }, set: { store(NSColor($0), in: key) })
    }
}

/// A small live copy of the open island, so a colour can be judged without leaving Settings.
struct IslandPreview: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var engine: PrayerEngine

    var body: some View {
        let theme = IslandTheme.current
        let shape = NotchShape(radius: 20, topFlare: 10)
        ZStack(alignment: .top) {
            LinearGradient(colors: [Color(hex: 0x8DA2C8), Color(hex: 0xC9B8D9)], startPoint: .top, endPoint: .bottom)
            VStack(spacing: 9) {
                RoundedRectangle(cornerRadius: 7).fill(Color(hex: 0x1A1A1A)).frame(width: 96, height: 18).offset(y: -5)
                HStack(spacing: 3) {
                    ForEach([0, 2, 3, 4, 1], id: \.self) { i in
                        Capsule().fill(IslandTheme.section(i).opacity(i == 0 ? 1 : 0.28)).frame(width: 40, height: 12)
                    }
                }
                HStack(spacing: 5) {
                    ForEach(Prayer.fard, id: \.self) { p in
                        VStack(spacing: 2) {
                            Text(p.arabic(friday: engine.isFriday)).font(AZFont.ui(9)).foregroundColor(Ink.muted)
                            Text(engine.today[p].map { AR.time($0, tz: engine.tz) } ?? "—").font(AZFont.ui(11, .semibold).monospacedDigit())
                        }
                        .frame(width: 50).padding(.vertical, 4)
                        .background(RoundedRectangle(cornerRadius: 8).fill(Ink.card))
                    }
                }
            }
            .frame(width: 330, height: 108, alignment: .top)
            .background(shape.fill(LinearGradient(colors: [theme.isLight ? .white : .black, theme.mid, theme.end], startPoint: .top, endPoint: .bottom)))
            .overlay(shape.strokeBorder(LinearGradient(colors: [.clear, theme.glow.opacity(0.8)], startPoint: .center, endPoint: .bottom), lineWidth: 1))
            .shadow(color: theme.glow.opacity(theme.isLight ? 0.18 : 0.4), radius: 14, y: 4)
            .foregroundColor(Ink.text)
        }
        .frame(height: 132)
        .frame(maxWidth: .infinity)
        .clipShape(RoundedRectangle(cornerRadius: 12))
        .animation(.easeInOut(duration: 0.25), value: settings.islandTheme)
    }
}

/// Text and accent colours of the open island. The dark themes keep the AZ values; the white one
/// swaps them for deep blues. The closed notch never uses these: it stays black.
enum Ink {
    static var light: Bool { IslandTheme.current.isLight }
    static var appearance: NSAppearance? { NSAppearance(named: light ? .aqua : .darkAqua) }
    /// Background of the app's own windows and the prayer screen, in the chosen theme.
    static var window: LinearGradient {
        let t = IslandTheme.current
        let colors: [Color]
        switch t.id {
        case "az": return AZ.deepGradient
        case "light": colors = [.white, Color(hex: 0xF3F5FC), Color(hex: 0xE6EAF8)]
        default: colors = [Color(hex: 0x05060A), t.mid, t.end]
        }
        return LinearGradient(colors: colors, startPoint: .top, endPoint: .bottom)
    }
    /// A soft tint, deepened on white so it stays readable.
    static func tint(_ hex: UInt32) -> Color {
        let k = light ? 0.55 : 1.0
        return Color(.sRGB, red: Double((hex >> 16) & 0xFF) / 255 * k, green: Double((hex >> 8) & 0xFF) / 255 * k,
                     blue: Double(hex & 0xFF) / 255 * k, opacity: 1)
    }
    private static let dark = Color(hex: 0x0B1436)

    static var text: Color { light ? dark : .white }
    static var muted: Color { light ? Color(hex: 0x58607F) : AZ.muted }
    static var line: Color { wash(0.10) }
    /// A faint layer over the background: white on dark themes, navy on white.
    static func wash(_ o: Double) -> Color { light ? dark.opacity(o * 0.7) : Color.white.opacity(o) }
    static var accent: Color { light ? AZ.royal : AZ.lime }
    static var onAccent: Color { light ? .white : AZ.navy }
    static var gold: Color { light ? Color(hex: 0x8A6100) : AZ.gold }
    static var violet: Color { light ? Color(hex: 0x4352D9) : AZ.violet }
    static var sky: Color { light ? Color(hex: 0x2A5BC7) : Color(hex: 0x7FA8FF) }
    static var accentGradient: LinearGradient {
        light ? LinearGradient(colors: [AZ.royal, Color(hex: 0x2F6BEB)], startPoint: .leading, endPoint: .trailing) : AZ.accentGradient
    }
    static var goldGradient: LinearGradient {
        LinearGradient(colors: light ? [Color(hex: 0x8A6100), Color(hex: 0xA87B10)] : [AZ.gold, AZ.lime], startPoint: .leading, endPoint: .trailing)
    }
    static var card: LinearGradient {
        light ? LinearGradient(colors: [dark.opacity(0.055), dark.opacity(0.03)], startPoint: .topLeading, endPoint: .bottomTrailing) : AZ.cardGradient
    }
}

/// Puts a window or screen in the chosen theme and redraws it when the theme changes.
struct Themed: ViewModifier {
    @ObservedObject private var settings = AppSettings.shared
    func body(content: Content) -> some View {
        content
            .environment(\.colorScheme, Ink.light ? .light : .dark)
            .id(settings.islandTheme)
    }
}
