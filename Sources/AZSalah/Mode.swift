import SwiftUI
import AppKit

/// لايت / مُلتزم — chosen on first launch, changeable in settings and from the notch.
struct ModePicker: View {
    @ObservedObject var settings: AppSettings
    var compact = false
    var body: some View {
        HStack(spacing: 10) {
            card(strict: false, icon: "leaf.fill", title: tr("لايت"),
                 lines: [tr("تأجيل مرة في الصلاة"), tr("«صلّيت» بعد ٣ دقايق"), tr("طوارئ بضغطة مطوّلة")])
            card(strict: true, icon: "flame.fill", title: tr("مُلتزم"),
                 lines: [tr("من غير تأجيل"), tr("«صلّيت» بعد ٦ دقايق"), tr("الشاشة ترجع بعد ١٠ دقايق لو أجّلت بالطوارئ"), tr("الطوارئ موجودة بس أصعب (٦ ثواني)")])
        }
    }
    private func card(strict: Bool, icon: String, title: String, lines: [String]) -> some View {
        let on = settings.strictMode == strict
        return Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.8)) { settings.strictMode = strict; settings.modeChosen = true } } label: {
            VStack(alignment: .leading, spacing: 6) {
                HStack(spacing: 7) {
                    Image(systemName: icon).foregroundColor(strict ? AZ.gold : AZ.lime)
                    Text(title).font(AZFont.ui(compact ? 14 : 16, .bold))
                    Spacer()
                    Image(systemName: on ? "checkmark.circle.fill" : "circle").foregroundColor(on ? AZ.lime : AZ.muted)
                }
                if !compact {
                    ForEach(lines, id: \.self) { l in
                        Text("• " + l).font(AZFont.ui(11.5)).foregroundColor(AZ.muted).fixedSize(horizontal: false, vertical: true)
                    }
                }
            }
            .padding(12)
            .frame(maxWidth: .infinity, alignment: .topLeading)
            .background(RoundedRectangle(cornerRadius: 14).fill(on ? (strict ? AZ.gold : AZ.lime).opacity(0.12) : Color.white.opacity(0.05)))
            .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(on ? (strict ? AZ.gold : AZ.lime) : AZ.line, lineWidth: on ? 1.2 : 0.6))
            .contentShape(Rectangle())
        }.buttonStyle(.plain)
    }
}

/// Small chip in the notch: «لايت» / «مُلتزم», tap to switch.
struct ModeChip: View {
    @ObservedObject var settings: AppSettings
    var body: some View {
        Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.8)) { settings.strictMode.toggle(); settings.modeChosen = true } } label: {
            HStack(spacing: 4) {
                Image(systemName: settings.strictMode ? "flame.fill" : "leaf.fill").font(.system(size: 9.5))
                Text(settings.strictMode ? tr("مُلتزم") : tr("لايت")).font(AZFont.ui(10.5, .bold))
            }
            .foregroundColor(settings.strictMode ? AZ.gold : AZ.lime)
            .padding(.horizontal, 8).padding(.vertical, 3)
            .background(Capsule().fill((settings.strictMode ? AZ.gold : AZ.lime).opacity(0.12)))
            .overlay(Capsule().strokeBorder((settings.strictMode ? AZ.gold : AZ.lime).opacity(0.4), lineWidth: 0.6))
        }
        .buttonStyle(.plain)
        .help(tr("وضع شاشة الصلاة — دوس عشان تغيّره"))
    }
}

/// First launch: choose the mode (and the dialect).
final class ModeWindowController {
    private var window: NSWindow?
    func show() {
        if window == nil {
            let view = ModeWelcome(settings: .shared) { [weak self] in self?.window?.close() }
                .environment(\.layoutDirection, Lang.dir)
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 560, height: 430),
                             styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
            w.titlebarAppearsTransparent = true; w.titleVisibility = .hidden
            w.isMovableByWindowBackground = true; w.appearance = NSAppearance(named: .darkAqua)
            w.animationBehavior = .none; w.isReleasedWhenClosed = false
            w.contentView = NSHostingView(rootView: view)
            w.center(); window = w
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }
}

struct ModeWelcome: View {
    @ObservedObject var settings: AppSettings
    let done: () -> Void
    var body: some View {
        ZStack {
            AZ.deepGradient.ignoresSafeArea()
            VStack(alignment: .leading, spacing: 16) {
                Text(tr("أهلًا بيك في إتقان")).font(AZFont.ui(22, .bold))
                Text(tr("اختار إزاي شاشة الصلاة تتعامل معاك… وتقدر تغيّره في أي وقت.")).font(AZFont.ui(12.5)).foregroundColor(AZ.muted)
                ModePicker(settings: settings)
                if !Lang.en {
                    HStack {
                        Text(tr("اللهجة")).font(AZFont.ui(12.5, .semibold))
                        Spacer()
                        DialectPicker(settings: settings)
                    }
                }
                Button {
                    settings.modeChosen = true
                    done()
                } label: {
                    Text(tr("يلا نبدأ")).font(AZFont.ui(14, .bold)).foregroundColor(AZ.navy)
                        .frame(maxWidth: .infinity).padding(.vertical, 10)
                        .background(Capsule().fill(AZ.accentGradient))
                }.buttonStyle(.plain)
            }
            .padding(28)
        }
        .foregroundColor(.white)
        .frame(width: 560, height: 430)
    }
}

/// مصري / سعودي — the app's own wording. Quran, hadith and adhkar never change.
struct DialectPicker: View {
    @ObservedObject var settings: AppSettings
    var body: some View {
        Picker("", selection: Binding(get: { settings.dialect }, set: { Lang.switchDialect($0) })) {
            Text("مصري").tag("eg")
            Text("سعودي").tag("sa")
        }
        .pickerStyle(.segmented).labelsHidden().frame(width: 170)
    }
}
