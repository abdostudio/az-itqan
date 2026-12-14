import SwiftUI
import AppKit

/// Friday's own card: al-Kahf, salawat, the sunan of the day and the last hour before Maghrib.
/// What is ticked belongs to that Friday only; the next one starts clean.
final class FridayStore: ObservableObject {
    static let shared = FridayStore()
    private let d = UserDefaults.standard

    static let sunan: [(id: String, title: String)] = [
        ("ghusl", tr("الغُسل")), ("siwak", tr("السواك")), ("scent", tr("الطيب")), ("clothes", tr("أحسن لبس")), ("early", tr("التبكير")),
    ]

    @Published private(set) var kahf = false
    @Published private(set) var salawat = 0
    @Published private(set) var done: Set<String> = []
    @Published var remindLastHour: Bool { didSet { d.set(remindLastHour, forKey: "friday.lastHour") } }
    private var day = ""

    private init() {
        remindLastHour = d.object(forKey: "friday.lastHour") as? Bool ?? true
        load()
    }

    /// Reads the current day's ticks (cheap; called whenever the card is shown or touched).
    func load() {
        // Thursday evening already belongs to the coming Friday, so its ticks carry over.
        let thursday = Calendar.current.component(.weekday, from: Date()) == 5
        let today = JournalStore.dayKey(thursday ? Date().addingTimeInterval(86400) : Date())
        guard today != day else { return }
        day = today
        let fresh = d.string(forKey: "friday.day") == today
        kahf = fresh && d.bool(forKey: "friday.kahf")
        salawat = fresh ? d.integer(forKey: "friday.salawat") : 0
        done = fresh ? Set(d.stringArray(forKey: "friday.sunan") ?? []) : []
    }

    private func save() {
        d.set(day, forKey: "friday.day")
        d.set(kahf, forKey: "friday.kahf")
        d.set(salawat, forKey: "friday.salawat")
        d.set(Array(done), forKey: "friday.sunan")
    }

    func toggleKahf() { load(); kahf.toggle(); save() }
    func addSalawat() { load(); salawat += 1; save() }
    func clearSalawat() { load(); salawat = 0; save() }
    func toggle(_ id: String) { load(); if done.remove(id) == nil { done.insert(id) }; save() }

    /// `-fridayPreview YES` shows the card on any day, to try it out.
    static func shows(_ window: Bool) -> Bool { window || UserDefaults.standard.bool(forKey: "fridayPreview") }
}

struct FridayCard: View {
    @ObservedObject var engine: PrayerEngine
    @ObservedObject private var store = FridayStore.shared

    var body: some View {
        VStack(spacing: 7) {
            HStack(spacing: 6) {
                Image(systemName: "sparkles").font(.system(size: 11, weight: .bold)).foregroundColor(Ink.gold)
                Text(engine.fridayWindow && !engine.isFriday ? tr("ليلة الجمعة") : tr("يوم الجمعة")).font(AZFont.ui(12.5, .bold)).foregroundColor(Ink.gold)
                Text(tr("خير يومٍ طلعت عليه الشمس يوم الجمعة") + " · " + tr("رواه مسلم"))
                    .font(AZFont.ui(9.5)).foregroundColor(Ink.muted).lineLimit(1).minimumScaleFactor(0.7)
                Spacer(minLength: 0)
            }
            HStack(spacing: 7) {
                kahfTile
                salawatTile
            }
            HStack(spacing: 5) {
                ForEach(FridayStore.sunan, id: \.id) { s in
                    ManageChip(title: s.title, on: store.done.contains(s.id), tint: Ink.accent) { store.toggle(s.id) }
                }
            }
            lastHour
        }
        .padding(10)
        .background(RoundedRectangle(cornerRadius: 14).fill(LinearGradient(colors: [Ink.gold.opacity(0.14), Ink.wash(0.03)], startPoint: .topLeading, endPoint: .bottomTrailing)))
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.gold.opacity(0.35), lineWidth: 0.7))
        .onAppear { store.load() }
    }

    private var kahfTile: some View {
        VStack(alignment: .leading, spacing: 6) {
            VStack(alignment: .leading, spacing: 1) {
                Text(tr("سورة الكهف")).font(AZFont.ui(12, .semibold))
                Text(tr("نور ما بين الجمعتين")).font(AZFont.ui(9.5)).foregroundColor(Ink.muted)
            }
            HStack(spacing: 6) {
                Button { if let u = URL(string: "https://quran.com/18") { NSWorkspace.shared.open(u) } } label: {
                    Text(tr("افتحها")).font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.text)
                        .padding(.horizontal, 10).padding(.vertical, 4).background(Capsule().fill(Ink.wash(0.09)))
                }.buttonStyle(.plain)
                Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.75)) { store.toggleKahf() } } label: {
                    Text(store.kahf ? tr("قرأتها ✓") : tr("قرأتها")).font(AZFont.ui(10.5, .bold))
                        .foregroundColor(store.kahf ? Ink.accent : Ink.onAccent)
                        .padding(.horizontal, 10).padding(.vertical, 4)
                        .background(Capsule().fill(store.kahf ? AnyShapeStyle(Ink.accent.opacity(0.14)) : AnyShapeStyle(Ink.accentGradient)))
                }.buttonStyle(.plain)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(9)
        .background(RoundedRectangle(cornerRadius: 11).fill(Ink.card))
    }

    private var salawatTile: some View {
        HStack(spacing: 9) {
            VStack(alignment: .leading, spacing: 1) {
                Text(tr("الصلاة على النبي ﷺ")).font(AZFont.ui(12, .semibold)).lineLimit(1).minimumScaleFactor(0.75)
                Text(tr("«أكثِروا من الصلاة عليّ»")).font(AZFont.ui(9.5)).foregroundColor(Ink.muted).lineLimit(1)
                if store.salawat > 0 {
                    Button { store.clearSalawat() } label: {
                        Text(tr("صفّر")).font(AZFont.ui(9.5)).foregroundColor(Ink.muted).underline()
                    }.buttonStyle(.plain)
                }
            }
            Spacer(minLength: 0)
            Button { store.addSalawat() } label: {
                Text(store.salawat == 0 ? tr("ابدأ") : AR.num(store.salawat)).font(AZFont.ui(store.salawat == 0 ? 11.5 : 17, .bold).monospacedDigit()).foregroundColor(Ink.onAccent)
                    .lineLimit(1).minimumScaleFactor(0.6)
                    .frame(width: 48, height: 48).background(Circle().fill(Ink.accentGradient))
                    .contentShape(Circle())
            }
            .buttonStyle(.plain).help(tr("دوس مع كل صلاة على النبي"))
        }
        .frame(maxWidth: .infinity, minHeight: 52)
        .padding(9)
        .background(RoundedRectangle(cornerRadius: 11).fill(Ink.card))
    }

    private var lastHour: some View {
        let from = (engine.isFriday ? engine.today[.maghrib] : nil).map { AR.time($0.addingTimeInterval(-3600), tz: engine.tz) }
        return HStack(spacing: 7) {
            Image(systemName: "hands.sparkles.fill").font(.system(size: 11)).foregroundColor(Ink.gold)
            VStack(alignment: .leading, spacing: 1) {
                Text(from.map { trf("ساعة الإجابة: من %@ للمغرب", $0) } ?? tr("ساعة الإجابة: آخر ساعة يوم الجمعة قبل المغرب"))
                    .font(AZFont.ui(11, .semibold))
                Text(tr("«فالتمسوها آخر ساعة بعد العصر» · أبو داود والنسائي")).font(AZFont.ui(9)).foregroundColor(Ink.muted)
                    .lineLimit(1).minimumScaleFactor(0.75)
            }
            Spacer(minLength: 4)
            Button { store.remindLastHour.toggle() } label: {
                Label(store.remindLastHour ? tr("هفكّرك") : tr("فكّرني"), systemImage: store.remindLastHour ? "bell.fill" : "bell")
                    .font(AZFont.ui(10.5, .semibold)).foregroundColor(store.remindLastHour ? Ink.accent : Ink.muted)
                    .padding(.horizontal, 9).padding(.vertical, 4)
                    .background(Capsule().fill(Ink.wash(0.08))).contentShape(Capsule())
            }.buttonStyle(.plain).fixedSize()
        }
        .padding(.horizontal, 4)
    }
}
