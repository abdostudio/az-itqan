import SwiftUI

// MARK: - همّتي: Quran memorisation plan + Umrah savings box (stays on this Mac)

final class HifzStore: ObservableObject {
    static let shared = HifzStore()
    private let d = UserDefaults.standard

    /// Goals (pages in the 604-page Madani mushaf).
    static let goals: [(id: String, title: String, pages: Double)] = [
        ("all", tr("القرآن كله"), 604), ("five", tr("٥ أجزاء"), 100), ("amma", tr("جزء عمّ"), 23), ("tabarak", tr("جزء تبارك"), 20),
    ]
    static let durations: [(months: Int, title: String)] = [
        (3, tr("٣ شهور")), (6, tr("٦ شهور")), (12, tr("سنة")), (24, tr("سنتين")), (36, tr("٣ سنين")), (60, tr("٥ سنين")),
    ]

    @Published var goal: String { didSet { d.set(goal, forKey: "hifz.goal") } }
    @Published var months: Int { didSet { d.set(months, forKey: "hifz.months") } }
    @Published var memorized: Double { didSet { d.set(memorized, forKey: "hifz.done") } }
    @Published var lastDay: String { didSet { d.set(lastDay, forKey: "hifz.last") } }

    private init() {
        goal = d.string(forKey: "hifz.goal") ?? ""
        months = d.integer(forKey: "hifz.months") == 0 ? 12 : d.integer(forKey: "hifz.months")
        memorized = d.double(forKey: "hifz.done")
        lastDay = d.string(forKey: "hifz.last") ?? ""
    }

    var total: Double { Self.goals.first { $0.id == goal }?.pages ?? 0 }
    var hasPlan: Bool { total > 0 }
    var progress: Double { total > 0 ? min(1, memorized / total) : 0 }

    /// Pages per day to finish on time (from today), at least a few lines.
    var pagesPerDay: Double {
        let left = max(0, total - memorized)
        let days = Double(max(1, months * 30))
        return max(0.2, left / days)
    }
    /// Lines per day (15 lines per page).
    var linesPerDay: Int { Int((pagesPerDay * 15).rounded(.up)) }

    var doneToday: Bool { lastDay == JournalStore.dayKey(Date()) }

    func logToday() {
        guard !doneToday else { return }
        d.set(memorized, forKey: "hifz.before")
        memorized = min(total, memorized + pagesPerDay)
        lastDay = JournalStore.dayKey(Date())
    }

    /// Takes back today's «حفظت».
    func undoToday() {
        guard doneToday else { return }
        // Without a saved figure (marked by an older build) subtract today's portion.
        memorized = d.object(forKey: "hifz.before") != nil ? d.double(forKey: "hifz.before") : max(0, memorized - pagesPerDay)
        d.removeObject(forKey: "hifz.before")
        lastDay = ""
    }

    /// Start over: no plan and nothing memorised.
    func reset() {
        goal = ""; months = 12; memorized = 0; lastDay = ""
        d.removeObject(forKey: "hifz.before")
    }

    var finishDate: Date? {
        guard hasPlan, memorized < total else { return nil }
        let days = (total - memorized) / pagesPerDay
        return Calendar.current.date(byAdding: .day, value: Int(days.rounded(.up)), to: Date())
    }
}

final class UmrahStore: ObservableObject {
    static let shared = UmrahStore()
    private let d = UserDefaults.standard
    @Published var cost: Double { didSet { d.set(cost, forKey: "umrah.cost") } }
    @Published var saved: Double { didSet { d.set(saved, forKey: "umrah.saved") } }
    @Published var monthly: Double { didSet { d.set(monthly, forKey: "umrah.monthly") } }

    private init() {
        cost = d.double(forKey: "umrah.cost")
        saved = d.double(forKey: "umrah.saved")
        monthly = d.double(forKey: "umrah.monthly")
    }

    var progress: Double { cost > 0 ? min(1, saved / cost) : 0 }
    func reset() { cost = 0; saved = 0; monthly = 0 }
    var monthsLeft: Int? {
        guard cost > 0, monthly > 0 else { return nil }
        return Int(ceil(max(0, cost - saved) / monthly))
    }
    var eta: Date? { monthsLeft.flatMap { Calendar.current.date(byAdding: .month, value: $0, to: Date()) } }
}

private func monthYear(_ d: Date) -> String {
    let f = DateFormatter(); f.locale = Lang.locale; f.dateFormat = "MMMM yyyy"
    return f.string(from: d)
}

struct HimmaTab: View {
    @ObservedObject var hifz = HifzStore.shared
    @ObservedObject var umrah = UmrahStore.shared
    @ObservedObject var zakat = ZakatStore.shared

    @ObservedObject private var manage = NotchManage.shared

    var body: some View {
        VStack(spacing: 8) {
            WirdPanel(settings: AppSettings.shared)
            if manage.tab != 4 {
                hifzCard
                umrahCard
            }
        }
    }

    // MARK: حفظ القرآن — one sentence to set it, one big line to follow

    private var hifzCard: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label(tr("خطة حفظ القرآن"), systemImage: "book.closed.fill").font(AZFont.ui(12.5, .semibold))
            HStack(spacing: 6) {
                Text(tr("عاوز أحفظ")).font(AZFont.ui(11.5)).foregroundColor(Ink.muted)
                menu(HifzStore.goals.first { $0.id == hifz.goal }?.title ?? tr("اختار"),
                     HifzStore.goals.map { g in (g.title, { hifz.goal = g.id }) })
                Text(tr("في")).font(AZFont.ui(11.5)).foregroundColor(Ink.muted)
                menu(HifzStore.durations.first { $0.months == hifz.months }?.title ?? "",
                     HifzStore.durations.map { m in (m.title, { hifz.months = m.months }) })
                Spacer(minLength: 0)
            }
            if hifz.hasPlan {
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    Text(tr("وردك كل يوم:")).font(AZFont.ui(12)).foregroundColor(Ink.muted)
                    Text(linesText(hifz.linesPerDay)).font(AZFont.ui(16, .bold)).foregroundColor(Ink.accent)
                    Spacer(minLength: 4)
                    Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.7)) { hifz.logToday() } } label: {
                        Text(hifz.doneToday ? tr("حفظت النهارده ✓") : tr("حفظت وردي النهارده"))
                            .font(AZFont.ui(10.5, .bold)).foregroundColor(hifz.doneToday ? Ink.accent : Ink.onAccent)
                            .padding(.horizontal, 10).padding(.vertical, 4)
                            .background(Capsule().fill(hifz.doneToday ? AnyShapeStyle(Ink.wash(0.08)) : AnyShapeStyle(Ink.accentGradient)))
                    }.buttonStyle(.plain).disabled(hifz.doneToday)
                    if hifz.doneToday { UndoLink { hifz.undoToday() } }
                }
                bar(hifz.progress, Ink.accentGradient)
                HStack {
                    Text(trf("حفظت %@ من %@ صفحة", AR.num(Int(hifz.memorized)), AR.num(Int(hifz.total))))
                    Spacer()
                    if let f = hifz.finishDate { Text(trf("هتختم إن شاء الله في %@", monthYear(f))).foregroundColor(Ink.gold) }
                }
                .font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
                HStack { Spacer(); ResetLink { hifz.reset() } }
            } else {
                Text(tr("اختار عاوز تحفظ إيه وفي قد إيه… والأداة تحسبلك وردك كل يوم"))
                    .font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
            }
        }
        .padding(10)
        .background(RoundedRectangle(cornerRadius: 14).fill(LinearGradient(colors: [Ink.accent.opacity(0.08), Ink.wash(0.03)], startPoint: .topLeading, endPoint: .bottomTrailing)))
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.5))
    }

    /// «٦ أسطر» / «صفحة و٣ أسطر» / «٢ صفحة» (15 lines per page).
    private func linesText(_ lines: Int) -> String {
        if lines < 15 { return lines == 1 ? tr("سطر واحد") : trf("%@ أسطر", AR.num(lines)) }
        let pages = lines / 15, rest = lines % 15
        let p = pages == 1 ? tr("صفحة") : trf("%@ صفحة", AR.num(pages))
        return rest == 0 ? p : trf("%@ و%@ أسطر", p, AR.num(rest))
    }

    // MARK: حصّالة العمرة — fill the sentence, read the answer

    private var umrahCard: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label(tr("حصّالة العمرة"), systemImage: "building.columns.fill").font(AZFont.ui(12.5, .semibold))
            HStack(spacing: 6) {
                Text(tr("العمرة هتكلّف")).font(AZFont.ui(11.5)).foregroundColor(Ink.muted)
                money($umrah.cost)
                Text(tr("ومعايا")).font(AZFont.ui(11.5)).foregroundColor(Ink.muted)
                money($umrah.saved)
                Text(tr("وهحوّش كل شهر")).font(AZFont.ui(11.5)).foregroundColor(Ink.muted)
                money($umrah.monthly)
                Spacer(minLength: 0)
            }
            if umrah.cost > 0 {
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    Image(systemName: "airplane").foregroundColor(Ink.gold)
                    if umrah.saved >= umrah.cost {
                        Text(tr("المبلغ اكتمل… جاهز للعمرة، تقبّل الله")).font(AZFont.ui(13, .bold)).foregroundColor(Ink.accent)
                    } else if let eta = umrah.eta, let m = umrah.monthsLeft {
                        Text(trf("هتطلع العمرة إن شاء الله في %@", monthYear(eta))).font(AZFont.ui(13, .bold)).foregroundColor(Ink.gold)
                        Text(trf("(بعد %@ شهر)", AR.num(m))).font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
                    } else {
                        Text(tr("اكتب هتحوّش كام كل شهر… ونقولك إمتى تطلع إن شاء الله")).font(AZFont.ui(11)).foregroundColor(Ink.muted)
                    }
                    Spacer(minLength: 4)
                    if umrah.monthly > 0 && umrah.saved < umrah.cost {
                        Button { withAnimation { umrah.saved += umrah.monthly } } label: {
                            Text(tr("حوّشت مبلغ الشهر")).font(AZFont.ui(10.5, .bold)).foregroundColor(Ink.onAccent)
                                .padding(.horizontal, 10).padding(.vertical, 4)
                                .background(Capsule().fill(Ink.goldGradient))
                        }.buttonStyle(.plain)
                    }
                }
                bar(umrah.progress, Ink.goldGradient)
                Text(trf("معاك %@٪ من المبلغ · باقي %@ %@", AR.num(Int(umrah.progress * 100)), ZakatStore.money(max(0, umrah.cost - umrah.saved)), zakat.currency))
                    .font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
                HStack { Spacer(); ResetLink { umrah.reset() } }
            } else {
                Text(tr("اكتب تكلفة العمرة تقريبًا… والأداة تحسبلك إمتى تطلع")).font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
            }
        }
        .padding(10)
        .background(RoundedRectangle(cornerRadius: 14).fill(LinearGradient(colors: [Ink.gold.opacity(0.10), Ink.wash(0.03)], startPoint: .topLeading, endPoint: .bottomTrailing)))
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.5))
    }

    private func money(_ v: Binding<Double>) -> some View {
        Group {
            if RenderMode.offscreen { Text(v.wrappedValue == 0 ? tr("٠") : ZakatStore.money(v.wrappedValue)) }
            else { TextField(tr("٠"), value: v, format: .number).textFieldStyle(.plain).rtlField() }
        }
        .font(AZFont.ui(12, .semibold).monospacedDigit())
        .frame(width: 70)
        .padding(.horizontal, 6).padding(.vertical, 3)
        .background(RoundedRectangle(cornerRadius: 7).fill(Ink.wash(0.09)))
    }

    // MARK: pieces

    private func bar<S: ShapeStyle>(_ p: Double, _ fill: S) -> some View {
        GeometryReader { g in
            ZStack(alignment: .leading) {
                Capsule().fill(Ink.wash(0.08))
                Capsule().fill(fill).frame(width: max(6, g.size.width * p))
            }
        }
        .frame(height: 5)
    }

    @ViewBuilder private func menu(_ title: String, _ items: [(String, () -> Void)]) -> some View {
        if RenderMode.offscreen {
            Text(title).font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.text)
                .padding(.horizontal, 8).padding(.vertical, 3).background(Capsule().fill(Ink.wash(0.09)))
        } else {
        Menu {
            ForEach(Array(items.enumerated()), id: \.offset) { _, it in Button(it.0, action: it.1) }
        } label: {
            Text(title).font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.text)
                .padding(.horizontal, 8).padding(.vertical, 3)
                .background(Capsule().fill(Ink.wash(0.09)))
        }
        .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
        }
    }

    private func field(_ title: String, _ value: Binding<Double>) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(title).font(AZFont.ui(9.5)).foregroundColor(Ink.muted)
            Group {
                if RenderMode.offscreen {
                    Text(value.wrappedValue == 0 ? tr("٠") : ZakatStore.money(value.wrappedValue))
                } else {
                    TextField(tr("٠"), value: value, format: .number).textFieldStyle(.plain).rtlField()
                }
            }
            .font(AZFont.ui(11.5, .semibold).monospacedDigit())
            .padding(.horizontal, 7).padding(.vertical, 3)
            .frame(maxWidth: .infinity)
            .background(RoundedRectangle(cornerRadius: 7).fill(Ink.wash(0.08)))
        }
    }
}
