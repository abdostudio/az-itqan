import SwiftUI

/// The daily Quran portion on the «همّتي» page, with its setup right there.
struct WirdPanel: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var wird = QuranWird.shared
    @ObservedObject private var manage = NotchManage.shared

    var body: some View {
        if manage.tab == 4 { setup } else { overview }
    }

    private var overview: some View {
        let r = wird.range(pages: settings.wirdPages)
        return HStack(spacing: 10) {
            Image(systemName: "book.fill").font(.system(size: 14)).foregroundColor(Ink.accent)
                .frame(width: 32, height: 32).background(Circle().fill(Ink.accent.opacity(0.13)))
            VStack(alignment: .leading, spacing: 2) {
                Text(wird.doneToday ? tr("قرأت وردك ✓") : trf("وردك: %@ صفحات", AR.num(settings.wirdPages))).font(AZFont.ui(12.5, .semibold))
                Text(trf("من صفحة %@ لـ %@", AR.num(r.from), AR.num(r.to))).font(AZFont.ui(9.5)).foregroundColor(Ink.muted)
            }
            Spacer(minLength: 0)
            if !wird.doneToday {
                Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.7)) { wird.markRead(pages: settings.wirdPages) } } label: {
                    Text(tr("قرأت")).font(AZFont.ui(10.5, .bold)).foregroundColor(Ink.onAccent)
                        .padding(.horizontal, 10).padding(.vertical, 4)
                        .background(Capsule().fill(Ink.accentGradient))
                }.buttonStyle(.plain)
            } else {
                UndoLink { wird.undoToday(pages: settings.wirdPages) }
            }
            ManageButton(tab: 4)
        }
        .padding(10)
        .background(RoundedRectangle(cornerRadius: 14).fill(Ink.card))
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.5))
    }

    private var setup: some View {
        VStack(spacing: 8) {
            ManageHeader(tab: 4, title: tr("إعداد الورد اليومي"))
            VStack(spacing: 10) {
                row(tr("وردي كل يوم")) {
                    StepperPill(value: $settings.wirdPages, range: 1...40, text: "\(AR.num(settings.wirdPages)) \(tr("صفحة"))")
                }
                row(tr("أنا واقف عند صفحة")) {
                    StepperPill(value: Binding(get: { wird.page }, set: { wird.setPage($0) }),
                                range: 1...QuranWird.totalPages, text: AR.num(wird.page))
                }
                VStack(alignment: .leading, spacing: 6) {
                    Text(tr("فكّرني بعد صلاة")).font(AZFont.ui(11.5))
                    HStack(spacing: 5) {
                        ForEach(Prayer.fard, id: \.self) { p in
                            ManageChip(title: p.arabic(), on: settings.wirdAfter == p.rawValue, tint: Ink.accent) { settings.wirdAfter = p.rawValue }
                        }
                    }
                }
                Toggle(tr("تذكير بالورد اليومي في النوتش"), isOn: $settings.wirdEnabled)
                    .toggleStyle(SwitchStyle()).font(AZFont.ui(11.5))
                let days = Int((Double(QuranWird.totalPages) / Double(max(1, settings.wirdPages))).rounded(.up))
                Text(trf("بالمعدل ده هتختم كل %@ يوم تقريبًا بإذن الله", AR.num(days)))
                    .font(AZFont.ui(10.5)).foregroundColor(Ink.accent).frame(maxWidth: .infinity, alignment: .leading)
                HStack { Spacer(); ResetLink { wird.reset() } }
            }
            .padding(12)
            .background(RoundedRectangle(cornerRadius: 14).fill(Ink.card))
        }
    }

    private func row<C: View>(_ label: String, @ViewBuilder _ control: () -> C) -> some View {
        HStack { Text(label).font(AZFont.ui(11.5)); Spacer(); control() }
    }
}
