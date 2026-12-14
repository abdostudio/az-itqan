import SwiftUI
import AppKit

/// يومياتي: the ayah that touched you today, what you'll recite next, and what you asked Allah for
/// (for yourself and for your parents). Saved on this Mac only.
struct JournalEntry: Codable, Equatable {
    var ayah = ""          // الآية اللي لمستني
    var readNext = ""      // قريت بإيه (free text: surah or verses)
    var duaSelf = ""       // دعيت بإيه النهارده
    var duaParents = ""    // (old field, kept so saved data still loads)
    var surahs: [String] = []   // short surahs picked from the chips
    var isEmpty: Bool {
        surahs.isEmpty && [ayah, readNext, duaSelf, duaParents].allSatisfy { $0.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }
    }
    init(ayah: String = "", readNext: String = "", duaSelf: String = "", duaParents: String = "", surahs: [String] = []) {
        self.ayah = ayah; self.readNext = readNext; self.duaSelf = duaSelf; self.duaParents = duaParents; self.surahs = surahs
    }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        ayah = try c.decodeIfPresent(String.self, forKey: .ayah) ?? ""
        readNext = try c.decodeIfPresent(String.self, forKey: .readNext) ?? ""
        duaSelf = try c.decodeIfPresent(String.self, forKey: .duaSelf) ?? ""
        duaParents = try c.decodeIfPresent(String.self, forKey: .duaParents) ?? ""
        surahs = try c.decodeIfPresent([String].self, forKey: .surahs) ?? []
    }
}

/// Short surahs people often recite in prayer (name, number of verses).
enum ShortSurahs {
    static let all: [(name: String, ayat: Int)] = [
        ("الإخلاص", 4), ("الفلق", 5), ("الناس", 6), ("الكوثر", 3), ("العصر", 3), ("النصر", 3),
        ("الكافرون", 6), ("الفيل", 5), ("قريش", 4), ("الماعون", 7), ("المسد", 5), ("الضحى", 11),
        ("الشرح", 8), ("التين", 8), ("القدر", 5), ("الزلزلة", 8), ("العاديات", 11), ("القارعة", 11),
        ("التكاثر", 8), ("الهمزة", 9), ("البينة", 8), ("العلق", 19), ("الأعلى", 19), ("الشمس", 15),
        ("الانفطار", 19), ("الطارق", 17), ("البلد", 20), ("الليل", 21), ("الغاشية", 26),
    ]
    /// The chips shown first (the most common ones).
    static let chips = ["الإخلاص", "الفلق", "الناس", "الكوثر", "العصر", "النصر", "الكافرون", "الفيل", "قريش", "الماعون", "الضحى", "الشرح"]
    static func ayat(_ name: String) -> Int? { all.first { $0.name == name }?.ayat }
    /// Display name ("العصر" is also the prayer name, so it gets its own English).
    static func display(_ name: String) -> String { Lang.en && name == "العصر" ? "Al-'Asr" : tr(name) }
}

final class JournalStore: ObservableObject {
    static let shared = JournalStore()
    @Published private(set) var entries: [String: JournalEntry] = [:]
    private let key = "journal.entries"

    /// Preview store with a few sample days (snapshots only; never saved).
    init(sample: Bool) {
        let cal = Calendar.current
        for (i, e) in [JournalEntry(ayah: "ألا بذكر الله تطمئن القلوب", duaSelf: "اللهم ارزقني الإخلاص", surahs: ["الإخلاص", "الضحى"]),
                       JournalEntry(ayah: "إن مع العسر يسرا", duaSelf: "اللهم يسّر أمري", surahs: ["الإخلاص", "الكوثر"]),
                       JournalEntry(ayah: "واستعينوا بالصبر والصلاة", surahs: ["الإخلاص", "العصر"]),
                       JournalEntry(duaSelf: "اللهم إني أسألك علمًا نافعًا")].enumerated() {
            if let d = cal.date(byAdding: .day, value: -[0, 1, 3, 4][i], to: Date()) { entries[Self.dayKey(d)] = e }
        }
    }

    init() {
        if let d = UserDefaults.standard.data(forKey: key), let e = try? JSONDecoder().decode([String: JournalEntry].self, from: d) { entries = e }
    }

    static func dayKey(_ date: Date) -> String {
        let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyy-MM-dd"
        return f.string(from: date)
    }

    func entry(_ date: Date = Date()) -> JournalEntry { entries[Self.dayKey(date)] ?? JournalEntry() }

    func save(_ e: JournalEntry, for date: Date = Date()) {
        entries[Self.dayKey(date)] = e.isEmpty ? nil : e
        if let d = try? JSONEncoder().encode(entries) { UserDefaults.standard.set(d, forKey: key) }
    }

    /// One short question for the notch, different each time so it never feels like a routine form.
    static func prompt(after p: Prayer) -> String {
        let qs = [tr("إيه الآية اللي لمستك النهارده؟"), tr("دعيت بإيه النهارده؟"), tr("قريت بإيه في صلاتك النهارده؟")]
        if p == .fajr { return [tr("إيه الآية اللي لمستك في صلاة الفجر؟"), qs[1], qs[2]].randomElement()! }
        return qs.randomElement()!
    }

    /// The last 7 days, newest first.
    var week: [(date: Date, entry: JournalEntry)] {
        (0..<7).compactMap { Calendar.current.date(byAdding: .day, value: -$0, to: Date()) }.map { ($0, entry($0)) }
    }
    /// How many times each surah was read this week (chips only).
    var surahCounts: [(name: String, count: Int)] {
        var c: [String: Int] = [:]
        for d in week { for n in d.entry.surahs { c[n, default: 0] += 1 } }
        return c.map { ($0.key, $0.value) }.sorted { $0.count > $1.count }
    }
    /// Surahs read this week that weren't read in the 3 weeks before.
    var newSurahsThisWeek: [String] {
        let cal = Calendar.current
        var before = Set<String>()
        for i in 7..<28 { if let d = cal.date(byAdding: .day, value: -i, to: Date()) { before.formUnion(entry(d).surahs) } }
        return Array(Set(week.flatMap(\.entry.surahs)).subtracting(before)).sorted()
    }
    /// A gentle suggestion for something new, when one surah keeps repeating.
    var suggestion: String? {
        guard let top = surahCounts.first, top.count >= 3 else { return nil }
        let read = Set(week.flatMap(\.entry.surahs))
        guard let next = ShortSurahs.all.first(where: { !read.contains($0.name) }) else { return nil }
        return trf("الأسبوع ده قريت %@ %@ مرات… جرّب سورة %@ (%@ آية)؟", ShortSurahs.display(top.name), AR.num(top.count), ShortSurahs.display(next.name), AR.num(next.ayat))
    }

    var daysWrittenThisWeek: Int { week.filter { !$0.entry.isEmpty }.count }
    var wroteToday: Bool { !entry().isEmpty }
}

// MARK: - Window

final class JournalWindowController {
    private var window: NSWindow?
    func show() {
        if window == nil {
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 520, height: 680),
                             styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
            w.titlebarAppearsTransparent = true
            w.titleVisibility = .hidden
            w.isMovableByWindowBackground = true
            w.appearance = Ink.appearance
            w.animationBehavior = .none
            w.isReleasedWhenClosed = false
            w.contentView = NSHostingView(rootView: JournalView(store: .shared).environment(\.layoutDirection, Lang.dir))
            w.center()
            window = w
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.appearance = Ink.appearance
        window?.makeKeyAndOrderFront(nil)
    }
}

final class JournalDraft: ObservableObject {
    @Published var e = JournalStore.shared.entry()
    @Published var saved = false
}

/// Which week and day of the journal is being looked at.
final class JournalBrowse: ObservableObject {
    @Published var back = 0
    @Published var day = Date()
    static func week(back: Int) -> [Date] {
        ReportTab.arabWeek(Calendar.current.date(byAdding: .day, value: -7 * back, to: Date())!)
    }
}

struct JournalView: View {
    @ObservedObject var store: JournalStore
    @StateObject private var d = JournalDraft()
    @StateObject private var browse = JournalBrowse()
    var scrollable = true

    var body: some View {
        ZStack {
            Ink.window.ignoresSafeArea()
            RadialGradient(colors: [Ink.gold.opacity(0.12), .clear], center: UnitPoint(x: 0.5, y: 0.05), startRadius: 0, endRadius: 300)
            if scrollable { ScrollView { content } } else { content }
        }
        .foregroundColor(Ink.text)
        .modifier(Themed())
        .frame(width: 520, height: scrollable ? 680 : nil)
        .tint(Ink.accent)
    }

    private var content: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack(spacing: 12) {
                ZStack {
                    Circle().fill(Ink.gold.opacity(0.15))
                    Image(systemName: "book.pages.fill").font(.system(size: 19)).foregroundColor(Ink.gold)
                }.frame(width: 46, height: 46)
                VStack(alignment: .leading, spacing: 3) {
                    Text(tr("يومياتي مع الصلاة")).font(AZFont.ui(19, .bold))
                    Text(tr("دقيقة كل يوم… تجدّد بيها صلاتك ودعاك")).font(AZFont.ui(11.5)).foregroundColor(Ink.muted)
                }
            }

            field(tr("إيه الآية اللي لمستك النهارده؟"), "sparkles", $d.e.ayah, tr("مثلًا: «ألا بذكر الله تطمئن القلوب»"))
            readSection
            field(tr("دعيت بإيه النهارده؟"), "hands.sparkles.fill", $d.e.duaSelf, tr("اكتب دعوتك…"))

            Button {
                store.save(d.e)
                withAnimation(.spring(response: 0.35, dampingFraction: 0.8)) { d.saved = true }
                DispatchQueue.main.asyncAfter(deadline: .now() + 2) { withAnimation { d.saved = false } }
            } label: {
                HStack(spacing: 6) {
                    Image(systemName: d.saved ? "checkmark.seal.fill" : "square.and.arrow.down.fill")
                    Text(d.saved ? tr("اتحفظت… تقبّل الله") : tr("احفظ"))
                }
                .font(AZFont.ui(13, .bold)).foregroundColor(Ink.onAccent)
                .frame(maxWidth: .infinity).padding(.vertical, 9)
                .background(Capsule().fill(Ink.accentGradient))
            }.buttonStyle(.plain)

            weekReport
            Text(tr("يومياتك محفوظة على جهازك بس، ومحدش يقدر يشوفها.")).font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
        }
        .padding(.horizontal, 24).padding(.top, 34).padding(.bottom, 22)
    }

    /// «قريت بإيه في صلاتك النهارده؟» — tap the surahs, or type any surah or verses.
    private var readSection: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label(tr("قريت بإيه في صلاتك النهارده؟"), systemImage: "book.fill").font(AZFont.ui(12.5, .semibold)).foregroundColor(Ink.accent)
            ToggleChips(items: ShortSurahs.chips, selected: Set(d.e.surahs)) { n in
                if let i = d.e.surahs.firstIndex(of: n) { d.e.surahs.remove(at: i) } else { d.e.surahs.append(n) }
            }
            Group {
                if RenderMode.offscreen {
                    Text(d.e.readNext.isEmpty ? tr("أو اكتب سورة / آيات تانية…") : d.e.readNext).foregroundColor(d.e.readNext.isEmpty ? Ink.muted : Ink.text)
                        .frame(maxWidth: .infinity, alignment: .leading)
                } else {
                    TextField(tr("أو اكتب سورة / آيات تانية…"), text: $d.e.readNext).textFieldStyle(.plain).rtlField()
                }
            }
            .font(AZFont.ui(13))
            .padding(9)
            .background(RoundedRectangle(cornerRadius: 10).fill(Ink.wash(0.06)))
            .overlay(RoundedRectangle(cornerRadius: 10).strokeBorder(Ink.line, lineWidth: 0.6))
            if let tip = store.suggestion {
                Label(tip, systemImage: "lightbulb.fill").font(AZFont.ui(11.5)).foregroundColor(Ink.gold)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    private func field(_ title: String, _ icon: String, _ text: Binding<String>, _ hint: String) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Label(title, systemImage: icon).font(AZFont.ui(12.5, .semibold)).foregroundColor(Ink.accent)
            Group {
                if RenderMode.offscreen {
                    Text(text.wrappedValue.isEmpty ? hint : text.wrappedValue).foregroundColor(text.wrappedValue.isEmpty ? Ink.muted : Ink.text)
                        .frame(maxWidth: .infinity, minHeight: 34, alignment: .topLeading)
                } else {
                    TextField(hint, text: text, axis: .vertical).textFieldStyle(.plain).lineLimit(1...4).rtlField()
                }
            }
            .font(AZFont.ui(13.5))
            .padding(10)
            .background(RoundedRectangle(cornerRadius: 10).fill(Ink.wash(0.06)))
            .overlay(RoundedRectangle(cornerRadius: 10).strokeBorder(Ink.line, lineWidth: 0.6))
        }
    }

    /// Week by week: tap a day to read what you wrote then.
    private var weekReport: some View {
        let cal = Calendar.current
        let dates = JournalBrowse.week(back: browse.back)
        let week = dates.map { (date: $0, entry: store.entry($0)) }
        let written = week.filter { !$0.entry.isEmpty }.count
        var counts: [String: Int] = [:]
        for d in week { for n in d.entry.surahs { counts[n, default: 0] += 1 } }
        let top = counts.sorted { $0.value > $1.value }
        return VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                arrow("chevron.backward", tr("الأسبوع اللي قبله"), enabled: browse.back < 104) { go(1) }
                Label(Self.weekTitle(browse.back), systemImage: "calendar").font(AZFont.ui(13, .bold)).foregroundColor(Ink.gold)
                arrow("chevron.forward", tr("الأسبوع اللي بعده"), enabled: browse.back > 0) { go(-1) }
                Spacer()
                Text(trf("كتبت %@ من ٧ أيام", AR.num(written))).font(AZFont.ui(11.5, .semibold))
                    .foregroundColor(written >= 5 ? Ink.accent : Ink.muted)
            }
            HStack(spacing: 6) {
                ForEach(week, id: \.date) { day in
                    let future = day.date > Date()
                    let on = cal.isDate(day.date, inSameDayAs: browse.day)
                    Button { withAnimation(.easeOut(duration: 0.18)) { browse.day = day.date } } label: {
                        VStack(spacing: 4) {
                            Circle().fill(day.entry.isEmpty ? AnyShapeStyle(Ink.wash(0.08)) : AnyShapeStyle(Ink.accentGradient))
                                .frame(width: 22, height: 22)
                                .overlay(Image(systemName: "checkmark").font(.system(size: 9, weight: .bold)).foregroundColor(Ink.onAccent)
                                    .opacity(day.entry.isEmpty ? 0 : 1))
                                .overlay(Circle().strokeBorder(on ? Ink.gold : .clear, lineWidth: 2))
                            Text(ReportTab.shortDay(day.date)).font(AZFont.ui(9.5, on ? .bold : .regular))
                                .foregroundColor(on ? Ink.gold : cal.isDateInToday(day.date) ? Ink.accent : Ink.muted)
                        }
                        .frame(maxWidth: .infinity)
                        .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain).disabled(future).opacity(future ? 0.4 : 1)
                }
            }
            dayCard
            if !top.isEmpty {
                Text(trf("قريت %@ سور مختلفة في الأسبوع ده، ما شاء الله", AR.num(top.count))).font(AZFont.ui(11.5, .semibold)).foregroundColor(Ink.text)
                HStack(spacing: 6) {
                    ForEach(top.prefix(5), id: \.key) { c in
                        Text("\(ShortSurahs.display(c.key)) ×\(AR.num(c.value))").font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
                            .padding(.horizontal, 8).padding(.vertical, 3)
                            .background(Capsule().fill(Ink.wash(0.06)))
                    }
                }
            }
            let fresh = store.newSurahsThisWeek
            if browse.back == 0 && !fresh.isEmpty {
                Text(trf("جديد الأسبوع ده: %@", fresh.map(ShortSurahs.display).joined(separator: Lang.en ? ", " : "، "))).font(AZFont.ui(11)).foregroundColor(Ink.accent)
            }
        }
        .padding(14)
        .background(RoundedRectangle(cornerRadius: 14).fill(Ink.wash(0.05)))
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.6))
    }

    /// What was written on the chosen day.
    private var dayCard: some View {
        let e = store.entry(browse.day)
        let today = Calendar.current.isDateInToday(browse.day)
        return VStack(alignment: .leading, spacing: 6) {
            Text(today ? tr("النهارده") : Self.longDay(browse.day)).font(AZFont.ui(12, .bold)).foregroundColor(Ink.gold)
            if e.isEmpty {
                Text(tr("ما كتبتش حاجة في اليوم ده.")).font(AZFont.ui(11.5)).foregroundColor(Ink.muted)
            } else {
                if !e.ayah.isEmpty { line(tr("الآية اللي لمستك"), e.ayah) }
                let read = e.surahs.map(ShortSurahs.display) + (e.readNext.isEmpty ? [] : [e.readNext])
                if !read.isEmpty { line(tr("قريت"), read.joined(separator: Lang.en ? ", " : "، ")) }
                if !e.duaSelf.isEmpty { line(tr("دعوتك"), e.duaSelf) }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(10)
        .background(RoundedRectangle(cornerRadius: 10).fill(Ink.wash(0.05)))
    }

    private func line(_ label: String, _ text: String) -> some View {
        VStack(alignment: .leading, spacing: 1) {
            Text(label).font(AZFont.ui(10)).foregroundColor(Ink.muted)
            Text(text).font(AZFont.ui(13)).foregroundColor(Ink.text).textSelection(.enabled)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private func go(_ weeks: Int) {
        let back = max(0, browse.back + weeks)
        withAnimation(.easeInOut(duration: 0.2)) {
            browse.back = back
            browse.day = back == 0 ? Date() : JournalBrowse.week(back: back)[0]
        }
    }

    private func arrow(_ icon: String, _ help: String, enabled: Bool, _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: icon).font(.system(size: 10, weight: .bold))
                .frame(width: 22, height: 22).background(Circle().fill(Ink.wash(0.09))).contentShape(Circle())
        }
        .buttonStyle(.plain).disabled(!enabled).opacity(enabled ? 1 : 0.3).help(help)
    }

    static func weekTitle(_ back: Int) -> String {
        if back == 0 { return tr("الأسبوع ده") }
        if back == 1 { return tr("الأسبوع اللي فات") }
        let w = JournalBrowse.week(back: back)
        let f = DateFormatter(); f.locale = Lang.locale; f.dateFormat = "d MMM"
        return "\(f.string(from: w[0])) – \(f.string(from: w[6]))"
    }

    private static func longDay(_ d: Date) -> String {
        let f = DateFormatter(); f.locale = Lang.locale; f.dateFormat = "EEEE d MMMM"
        return f.string(from: d)
    }

    private func shortDay(_ d: Date) -> String {
        let f = DateFormatter(); f.locale = Lang.locale; f.dateFormat = "EEE"
        return f.string(from: d)
    }
}

/// Small card in the Today tab.
struct JournalCard: View {
    @ObservedObject var store: JournalStore
    let open: () -> Void
    var body: some View {
        Button(action: open) {
            HStack(spacing: 9) {
                Image(systemName: "book.pages.fill").font(.system(size: 14)).foregroundColor(Ink.gold)
                    .frame(width: 30, height: 30).background(Circle().fill(Ink.gold.opacity(0.15)))
                VStack(alignment: .leading, spacing: 2) {
                    Text(tr("يومياتي")).font(AZFont.ui(12, .semibold))
                    Text(store.wroteToday ? trf("كتبت النهارده ✓ · %@ من ٧ الأسبوع ده", AR.num(store.daysWrittenThisWeek))
                                          : tr("آية لمستك… ودعوة"))
                        .font(AZFont.ui(9.5)).foregroundColor(store.wroteToday ? Ink.accent : Ink.muted).lineLimit(1)
                }
                Spacer(minLength: 0)
                Image(systemName: Lang.en ? "chevron.right" : "chevron.left").font(.system(size: 10, weight: .bold)).foregroundColor(Ink.muted)
            }
            .padding(.horizontal, 10).padding(.vertical, 8)
            .frame(maxWidth: .infinity, minHeight: 54)
            .background(RoundedRectangle(cornerRadius: 14).fill(Ink.card))
            .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.5))
            .contentShape(Rectangle())
        }.buttonStyle(.plain)
    }
}

/// Wrapping row of toggle chips.
struct ToggleChips: View {
    let items: [String]
    let selected: Set<String>
    let toggle: (String) -> Void
    var body: some View {
        let rows = stride(from: 0, to: items.count, by: 6).map { Array(items[$0..<min($0 + 6, items.count)]) }
        VStack(alignment: .leading, spacing: 6) {
            ForEach(rows, id: \.self) { row in
                HStack(spacing: 6) {
                    ForEach(row, id: \.self) { n in
                        let on = selected.contains(n)
                        Button { withAnimation(.easeOut(duration: 0.15)) { toggle(n) } } label: {
                            Text(ShortSurahs.display(n)).font(AZFont.ui(11.5, on ? .bold : .medium))
                                .foregroundColor(on ? Ink.onAccent : Ink.text)
                                .padding(.horizontal, 10).padding(.vertical, 5)
                                .background(Capsule().fill(on ? AnyShapeStyle(Ink.accentGradient) : AnyShapeStyle(Ink.wash(0.07))))
                        }.buttonStyle(.plain)
                    }
                }
            }
        }
    }
}
