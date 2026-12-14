import SwiftUI
import AppKit

/// «حديث اليوم»: one hadith from al-Bukhari / Muslim a day with its explanation.
/// Text comes verbatim from HadeethEnc.com (bundled in Resources/hadith.json).
struct Hadith: Decodable {
    struct Body: Decodable { let title, text, source, explanation: String; let hints: [String] }
    let id: String
    let ar, en: Body
    var body: Body { Lang.en ? en : ar }

    static let all: [Hadith] = {
        let places = [Bundle.main.resourceURL?.appendingPathComponent("hadith.json"),
                      URL(fileURLWithPath: FileManager.default.currentDirectoryPath).appendingPathComponent("Resources/hadith.json")]
        for case let u? in places {
            if let d = try? Data(contentsOf: u), let list = try? JSONDecoder().decode([Hadith].self, from: d) { return list }
        }
        return []
    }()

    /// In order, one per calendar day, so none repeats until all have been shown.
    static func of(_ date: Date) -> Hadith? {
        guard !all.isEmpty else { return nil }
        let day = Calendar.current.ordinality(of: .day, in: .era, for: date) ?? 0
        return all[day % all.count]
    }
}

final class HadithState: ObservableObject {
    static let shared = HadithState()
    @Published var open = false
    @Published var copied = false
    @Published var lessons = false
}

/// The row on the Today page.
struct HadithRow: View {
    let hadith: Hadith
    var body: some View {
        Button { withAnimation(.spring(response: 0.35, dampingFraction: 0.86)) { HadithState.shared.open = true } } label: {
            HStack(spacing: 9) {
                Image(systemName: "text.book.closed.fill").font(.system(size: 13)).foregroundColor(Ink.gold)
                    .frame(width: 30, height: 30).background(Circle().fill(Ink.gold.opacity(0.14)))
                VStack(alignment: .leading, spacing: 1) {
                    Text(tr("حديث اليوم")).font(AZFont.ui(9.5, .semibold)).foregroundColor(Ink.gold)
                    Text(hadith.body.title).font(AZFont.ui(11.5, .semibold)).foregroundColor(Ink.text)
                        .lineLimit(1)
                }
                Spacer(minLength: 6)
                Text(tr("اقرأ الشرح")).font(AZFont.ui(10.5, .bold)).foregroundColor(Ink.accent)
                    .padding(.horizontal, 10).padding(.vertical, 4)
                    .background(Capsule().fill(Ink.accent.opacity(0.13)))
            }
            .padding(.horizontal, 10).padding(.vertical, 8)
            .background(RoundedRectangle(cornerRadius: 13).fill(Ink.card))
            .contentShape(Rectangle())
        }.buttonStyle(.plain)
    }
}

/// The whole hadith and its explanation, read inside the island.
struct HadithReader: View {
    let hadith: Hadith
    @ObservedObject private var state = HadithState.shared
    /// ImageRenderer can't draw a ScrollView, so snapshots lay the page out without one.
    private let snapshot = CommandLine.arguments.contains("--snapshot")

    var body: some View {
        VStack(spacing: 8) {
            HStack(spacing: 8) {
                Button { withAnimation(.spring(response: 0.35, dampingFraction: 0.86)) { state.open = false } } label: {
                    Label(tr("رجوع"), systemImage: "chevron.backward").font(AZFont.ui(11, .semibold)).foregroundColor(Ink.accent)
                        .padding(.horizontal, 10).padding(.vertical, 4).background(Capsule().fill(Ink.wash(0.07)))
                }.buttonStyle(.plain)
                Spacer()
                Text(tr("حديث اليوم")).font(AZFont.ui(12.5, .bold)).foregroundColor(Ink.gold)
                Spacer()
                Button {
                    NSPasteboard.general.clearContents()
                    let b = hadith.body
                    NSPasteboard.general.setString("\(b.text)\n\(b.source)\n\n\(b.explanation)\n\nHadeethEnc.com", forType: .string)
                    state.copied = true
                    DispatchQueue.main.asyncAfter(deadline: .now() + 2) { state.copied = false }
                } label: {
                    Text(state.copied ? tr("اتنسخ ✓") : tr("انسخ")).font(AZFont.ui(11, .semibold)).foregroundColor(Ink.muted)
                        .padding(.horizontal, 10).padding(.vertical, 4).background(Capsule().fill(Ink.wash(0.07)))
                }.buttonStyle(.plain)
            }
            if snapshot { page.frame(height: 260, alignment: .top).clipped() }
            else { ScrollView(.vertical, showsIndicators: true) { page }.frame(height: 260) }
            Text(tr("النص والشرح من موسوعة الأحاديث النبوية HadeethEnc.com"))
                .font(AZFont.ui(9)).foregroundColor(Ink.muted)
        }
    }

    private var page: some View {
        let b = hadith.body
        return VStack(alignment: .leading, spacing: 10) {
            VStack(alignment: .leading, spacing: 6) {
                Text(b.text).font(AZFont.ui(13.5, .medium)).lineSpacing(5)
                    .fixedSize(horizontal: false, vertical: true)
                Text(b.source).font(AZFont.ui(10, .bold)).foregroundColor(Ink.gold)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(11)
            .background(RoundedRectangle(cornerRadius: 12).fill(Ink.gold.opacity(0.10)))
            Text(tr("شرح الحديث")).font(AZFont.ui(12, .bold)).foregroundColor(Ink.accent)
            Text(b.explanation).font(AZFont.ui(12)).lineSpacing(4).fixedSize(horizontal: false, vertical: true)
            if !b.hints.isEmpty {
                Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.86)) { state.lessons.toggle() } } label: {
                    Label(tr("من فوائد الحديث"), systemImage: state.lessons ? "chevron.up" : "chevron.down")
                        .font(AZFont.ui(11, .bold)).foregroundColor(Ink.accent)
                        .padding(.horizontal, 10).padding(.vertical, 4).background(Capsule().fill(Ink.accent.opacity(0.12)))
                }.buttonStyle(.plain)
                if state.lessons {
                ForEach(Array(b.hints.enumerated()), id: \.offset) { _, h in
                    HStack(alignment: .firstTextBaseline, spacing: 6) {
                        Circle().fill(Ink.accent).frame(width: 4, height: 4)
                        Text(h).font(AZFont.ui(11.5)).lineSpacing(3).fixedSize(horizontal: false, vertical: true)
                    }
                }
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, 4)
        .textSelection(.enabled)
    }
}
