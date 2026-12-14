import SwiftUI

/// Settings controls drawn in the app's own style: the label on one side, the control on the other.
struct SwitchStyle: ToggleStyle {
    func makeBody(configuration: Configuration) -> some View {
        Button { withAnimation(.spring(response: 0.28, dampingFraction: 0.75)) { configuration.isOn.toggle() } } label: {
            HStack(spacing: 12) {
                configuration.label.fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: 8)
                ZStack(alignment: configuration.isOn ? .trailing : .leading) {
                    Capsule().fill(configuration.isOn ? AnyShapeStyle(Ink.accentGradient) : AnyShapeStyle(Ink.wash(0.14)))
                    Circle().fill(configuration.isOn ? Ink.onAccent : .white).padding(2.5)
                }
                .frame(width: 36, height: 21)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(configuration.isOn ? .isSelected : [])
    }
}

/// − value + in one capsule.
struct StepperPill: View {
    @Binding var value: Int
    let range: ClosedRange<Int>
    let text: String

    var body: some View {
        HStack(spacing: 4) {
            button("minus", enabled: value > range.lowerBound) { value = max(range.lowerBound, value - 1) }
            Text(text).font(AZFont.ui(12, .semibold).monospacedDigit()).foregroundColor(Ink.accent)
                .frame(minWidth: 66).lineLimit(1).fixedSize()
            button("plus", enabled: value < range.upperBound) { value = min(range.upperBound, value + 1) }
        }
        .padding(2)
        .background(Capsule().fill(Ink.wash(0.07)))
    }

    private func button(_ icon: String, enabled: Bool, _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: icon).font(.system(size: 10, weight: .bold))
                .frame(width: 22, height: 22).background(Circle().fill(Ink.wash(enabled ? 0.12 : 0.04)))
                .contentShape(Circle())
        }
        .buttonStyle(.plain).disabled(!enabled).opacity(enabled ? 1 : 0.35)
    }
}

/// The closed island in each of its four idle looks, drawn by the real view; tap one to choose it.
struct IdleStylePicker: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var engine: PrayerEngine

    private static let samples: [NotchModel] = (0..<4).map { level in
        let m = NotchModel()
        m.notchWidth = 96; m.notchHeight = 24; m.hasNotch = true; m.idleLevel = level
        return m
    }

    var body: some View {
        let names = [tr("خط"), tr("نقطة"), tr("نص صغير"), tr("كاملة")]
        let notes = [tr("خط رفيع تحت الكاميرا"), tr("نقطة جنب الكاميرا"), tr("اسم الصلاة والوقت"), tr("الصلاة والعداد كاملين")]
        VStack(spacing: 8) {
            ForEach(0..<2, id: \.self) { row in
                HStack(spacing: 8) {
                    ForEach(row * 2..<row * 2 + 2, id: \.self) { i in tile(i, names[i], notes[i]) }
                }
            }
        }
    }

    private func tile(_ i: Int, _ name: String, _ note: String) -> some View {
        let on = settings.idleLevel == i
        let m = Self.samples[i]
        let shape = NotchShape(radius: 11, topFlare: 6)
        return Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.75)) { settings.idleLevel = i } } label: {
            VStack(spacing: 6) {
                ZStack(alignment: .top) {
                    LinearGradient(colors: [Color(hex: 0x8DA2C8), Color(hex: 0xC9B8D9)], startPoint: .top, endPoint: .bottom)
                    Rectangle().fill(Ink.wash(0.35)).frame(height: 24)
                    CompactNotch(model: m, engine: engine)
                        .frame(width: m.compactSize.width, height: m.compactSize.height)
                        .padding(.horizontal, 6)
                        .background(shape.fill(Color.black))
                    UnevenRoundedRectangle(bottomLeadingRadius: 7, bottomTrailingRadius: 7)
                        .fill(Color(hex: 0x1A1A1A))
                        .overlay(Circle().fill(Color(hex: 0x2B3550)).frame(width: 5, height: 5))
                        .frame(width: m.notchWidth, height: m.notchHeight)
                }
                .frame(height: 46)
                .clipShape(RoundedRectangle(cornerRadius: 9))
                HStack(spacing: 5) {
                    Image(systemName: on ? "checkmark.circle.fill" : "circle").font(.system(size: 11, weight: .semibold))
                        .foregroundColor(on ? Ink.accent : Ink.muted)
                    Text(name).font(AZFont.ui(12, on ? .bold : .medium))
                    Spacer(minLength: 2)
                    Text(note).font(AZFont.ui(9.5)).foregroundColor(Ink.muted).lineLimit(1).minimumScaleFactor(0.8)
                }
                .padding(.horizontal, 4)
            }
            .padding(6)
            .background(RoundedRectangle(cornerRadius: 13).fill(Ink.wash(on ? 0.10 : 0.04)))
            .overlay(RoundedRectangle(cornerRadius: 13).strokeBorder(on ? Ink.accent : Ink.line, lineWidth: on ? 1.5 : 0.6))
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }
}
