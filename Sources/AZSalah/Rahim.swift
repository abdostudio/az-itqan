import SwiftUI

// MARK: - Silat al-rahim (family ties) — names stay on this Mac only

struct Relative: Codable, Identifiable, Equatable {
    var id = UUID()
    var name: String
    var everyDays: Int
    var last: Date?
    var snoozedUntil: Date?
    var snoozes = 0
}

final class RahimStore: ObservableObject {
    static let shared = RahimStore()
    private let key = "rahim.people"
    @Published var people: [Relative] { didSet { save() } }

    private init() {
        if let data = UserDefaults.standard.data(forKey: key),
           let list = try? JSONDecoder().decode([Relative].self, from: data) { people = list } else { people = [] }
    }
    private func save() {
        if let data = try? JSONEncoder().encode(people) { UserDefaults.standard.set(data, forKey: key) }
    }

    func add() { people.append(Relative(name: "", everyDays: 7, last: Date())) }
    func remove(_ id: UUID) { people.removeAll { $0.id == id } }

    func daysSince(_ r: Relative, now: Date = Date()) -> Int? {
        guard let l = r.last else { return nil }
        return Calendar.current.dateComponents([.day], from: Calendar.current.startOfDay(for: l),
                                               to: Calendar.current.startOfDay(for: now)).day
    }

    /// The most overdue person whose turn has come (and who isn't snoozed right now).
    func due(now: Date = Date()) -> Relative? {
        people.filter { r in
            !r.name.trimmingCharacters(in: .whitespaces).isEmpty
                && (r.snoozedUntil.map { now >= $0 } ?? true)
                && (daysSince(r, now: now).map { $0 >= r.everyDays } ?? true)
        }
        .max { (daysSince($0, now: now) ?? 999) - $0.everyDays < (daysSince($1, now: now) ?? 999) - $1.everyDays }
    }

    func markContacted(_ id: UUID) {
        guard let i = people.firstIndex(where: { $0.id == id }) else { return }
        people[i].last = Date(); people[i].snoozedUntil = nil
    }
    /// "Remind me tonight": 8:30 pm, or in 3 hours if it's already late.
    func snooze(_ id: UUID) {
        guard let i = people.firstIndex(where: { $0.id == id }) else { return }
        let cal = Calendar.current
        var tonight = cal.date(bySettingHour: 20, minute: 30, second: 0, of: Date()) ?? Date()
        if tonight.timeIntervalSinceNow < 30 * 60 { tonight = Date().addingTimeInterval(3 * 3600) }
        people[i].snoozedUntil = tonight
        people[i].snoozes += 1
    }
    /// "Not today": back tomorrow.
    func skipToday(_ id: UUID) {
        guard let i = people.firstIndex(where: { $0.id == id }) else { return }
        people[i].snoozedUntil = Calendar.current.startOfDay(for: Date().addingTimeInterval(86400)).addingTimeInterval(10 * 3600)
        people[i].snoozes += 1
    }
    /// How many different relatives were contacted in the last `n` days.
    func contacted(lastDays n: Int) -> Int {
        let from = Date().addingTimeInterval(-Double(n) * 86400)
        return people.filter { ($0.last ?? .distantPast) >= from && !$0.name.isEmpty }.count
    }

    static let frequencies: [(Int, String)] = [(1, tr("كل يوم")), (3, tr("كل ٣ أيام")), (7, tr("كل أسبوع")), (14, tr("كل أسبوعين")), (30, tr("كل شهر"))]

    // MARK: content
    static let hadith: [Msg] = [
        Msg(tr("من سرّه أن يُبسط له في رزقه ويُنسأ له في أثره فليصل رحمه"), tr("متفق عليه")),
        Msg(tr("من كان يؤمن بالله واليوم الآخر فليصل رحمه"), tr("متفق عليه")),
        Msg(tr("ليس الواصل بالمكافئ، ولكن الواصل الذي إذا قُطعت رحمه وصلها"), tr("رواه البخاري")),
        Msg(tr("الرحم معلّقة بالعرش تقول: من وصلني وصله الله، ومن قطعني قطعه الله"), tr("متفق عليه")),
        Msg(tr("واتقوا الله الذي تساءلون به والأرحام"), tr("النساء ١")),
        Msg(tr("وآتِ ذا القربى حقه"), tr("الإسراء ٢٦")),
        Msg(tr("الصدقة على المسكين صدقة، وعلى ذي الرحم ثنتان: صدقة وصلة"), tr("رواه الترمذي")),
        Msg(tr("لا يدخل الجنة قاطع"), tr("متفق عليه")),
        Msg(tr("مكالمة دقيقتين ممكن تفرق مع حد بيستناك أكتر مما تتخيل")),
        Msg(tr("صلة الرحم مش مستنية مناسبة… رسالة النهارده كفاية")),
    ]
    static let ideas: [String] = [
        tr("كلّمه ولو دقيقتين"), tr("ابعتله رسالة صوتية"), tr("اسأله عن صحته وأحواله"), tr("ابعتله دعوة حلوة"),
        tr("ابعتله صورة قديمة تجمعكم"), tr("اعزمه على قهوة أو زورة قريب"), tr("اسأله لو محتاج أي حاجة"),
        tr("قوله إنك افتكرته ودعيتله"), tr("شاركه خبر حلو حصلك"), tr("اسأله عن ولاده"),
    ]
    static let rotator = Rotator(key: "recent.rahim", memory: 4)
    static let ideaRotator = Rotator(key: "recent.rahimIdea", memory: 5)
}

// MARK: - Notch card

struct RahimNotch: View {
    @ObservedObject var model: NotchModel
    let personID: UUID?
    let msg: Msg
    let idea: String
    @ObservedObject var flow = RahimFlow.shared

    var body: some View {
        let store = RahimStore.shared
        let person = personID.flatMap { id in store.people.first { $0.id == id } }
        VStack(spacing: 0) {
            Color.clear.frame(height: model.notchHeight)
            VStack(alignment: .leading, spacing: 0) {
                switch flow.stage {
                case .main:
                    if let p = person {
                        let d = store.daysSince(p)
                        CardUI.row(icon: "person.2.fill", tint: Ink.sky, title: tr("صلة الرحم"), titleColor: Ink.accent,
                                   text: d.map { $0 >= 2 ? trf("بقالك %@ يوم مكلّمتش %@… %@", AR.num($0), p.name, idea) : trf("النهارده دور %@… %@", p.name, idea) }
                                        ?? trf("النهارده دور %@… %@", p.name, idea),
                                   source: "\(msg.text)\(msg.source.map { " — \($0)" } ?? "")")
                        CardUI.bar {
                            CardUI.pill(tr("كلّمته"), "checkmark", primary: true) {
                                store.markContacted(p.id); finish(.done)
                            }
                            CardUI.pill(tr("فكّرني بالليل"), "moon", primary: false) {
                                store.snooze(p.id); finish(.later)
                            }
                            Spacer(minLength: 0)
                            CardUI.link(tr("مش النهارده")) { store.skipToday(p.id); finish(.skip) }
                        }
                    } else {
                        CardUI.row(icon: "person.2.fill", tint: Ink.sky, title: tr("صلة الرحم"), titleColor: Ink.accent,
                                   text: msg.text, source: msg.source)
                        CardUI.bar {
                            CardUI.pill(tr("هكلّم حد النهارده"), "phone", primary: true) { finish(.done) }
                            Spacer(minLength: 0)
                            CardUI.link(tr("تمام")) { model.dismissAlert() }
                        }
                    }
                case .done:
                    CardUI.row(icon: "checkmark.seal.fill", tint: Ink.accent, title: nil, titleColor: .clear,
                               text: tr("ما شاء الله… ربنا يبارك فيكم"), source: tr("وصلت رحمك، ربنا يوصلك"))
                case .later:
                    CardUI.row(icon: "moon.fill", tint: Ink.violet, title: nil, titleColor: .clear,
                               text: tr("تمام… هنفكّرك بالليل إن شاء الله"), source: nil)
                case .skip:
                    CardUI.row(icon: "heart.fill", tint: Ink.sky, title: nil, titleColor: .clear,
                               text: tr("ولا يهمك… بكرة إن شاء الله"), source: nil)
                }
            }
            .padding(.horizontal, 18)
            .padding(.top, 6)
            Spacer(minLength: 0)
        }
    }

    private func finish(_ s: RahimFlow.Stage) {
        withAnimation(.easeOut(duration: 0.2)) { flow.stage = s }
        DispatchQueue.main.asyncAfter(deadline: .now() + 4) { [weak model] in
            if model?.isRahim == true { model?.dismissAlert() }
        }
    }
}

final class RahimFlow: ObservableObject {
    static let shared = RahimFlow()
    enum Stage { case main, done, later, skip }
    @Published var stage: Stage = .main
}

/// Shared pieces for the action cards in the notch (sadaqa, family ties).
enum CardUI {
    static func row(icon: String, tint: Color, title: String?, titleColor: Color, text: String, source: String?) -> some View {
        HStack(alignment: .top, spacing: 9) {
            ZStack {
                RoundedRectangle(cornerRadius: 8).fill(tint.opacity(0.14))
                Image(systemName: icon).font(.system(size: 12)).foregroundColor(tint)
            }
            .frame(width: 26, height: 26)
            VStack(alignment: .leading, spacing: 1) {
                if let title { Text(title).font(AZFont.ui(10, .bold)).foregroundColor(titleColor) }
                Text(text).font(AZFont.ui(12, .medium)).lineLimit(2).minimumScaleFactor(0.8)
                    .multilineTextAlignment(.leading).fixedSize(horizontal: false, vertical: true)
                if let source { Text(source).font(AZFont.ui(9)).foregroundColor(Ink.muted).lineLimit(1).minimumScaleFactor(0.8) }
            }
            Spacer(minLength: 0)
        }
    }

    static func bar<C: View>(@ViewBuilder _ c: () -> C) -> some View {
        HStack(spacing: 7) { c() }
            .padding(.top, 7)
    }

    static func pill(_ title: String, _ icon: String, primary: Bool, _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 5) {
                Image(systemName: icon).font(.system(size: 9, weight: .bold))
                Text(title).font(AZFont.ui(10.5, primary ? .bold : .medium))
            }
            .foregroundColor(primary ? Ink.onAccent : Ink.text)
            .padding(.horizontal, 11).padding(.vertical, 4)
            .background(Capsule().fill(primary ? AnyShapeStyle(Ink.accent) : AnyShapeStyle(Ink.violet.opacity(0.18))))
            .overlay(Capsule().strokeBorder(primary ? Color.clear : Ink.sky.opacity(0.45), lineWidth: 0.6))
        }
        .buttonStyle(.plain)
    }

    static func link(_ title: String, _ action: @escaping () -> Void) -> some View {
        Button(action: action) { Text(title).font(AZFont.ui(11)).foregroundColor(Ink.muted) }.buttonStyle(.plain)
    }
}

// MARK: - Settings section

struct RahimSettings: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var store = RahimStore.shared

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Toggle(tr("فكّرني أكلّم أهلي حسب المواعيد اللي تحت (بالليل بعد العصر)"), isOn: $settings.rahimReminders).font(AZFont.ui(12.5))
            Toggle(tr("تذكير كل جمعة بفضل صلة الرحم"), isOn: $settings.rahimWeekly).font(AZFont.ui(12.5))
            Toggle(tr("تذكير بمعايدة الأهل في أول رمضان والعيدين"), isOn: $settings.rahimSeasons).font(AZFont.ui(12.5))
            ForEach($store.people) { $p in
                HStack(spacing: 8) {
                    Group {
                        if RenderMode.offscreen { Text(p.name.isEmpty ? tr("الاسم") : p.name) }
                        else { TextField(tr("الاسم (ماما، خالي، جدتي…)"), text: $p.name).textFieldStyle(.plain).rtlField() }
                    }
                    .font(AZFont.ui(12))
                    .padding(.horizontal, 8).padding(.vertical, 4)
                    .background(RoundedRectangle(cornerRadius: 7).fill(Ink.wash(0.06)))
                    .frame(width: 170)
                    Picker("", selection: $p.everyDays) {
                        ForEach(RahimStore.frequencies, id: \.0) { Text($0.1).tag($0.0) }
                    }.labelsHidden().frame(width: 110)
                    Text(lastText(p)).font(AZFont.ui(10.5)).foregroundColor(Ink.muted).frame(width: 90, alignment: .leading)
                    Button { store.markContacted(p.id) } label: { Image(systemName: "checkmark.circle") }
                        .buttonStyle(.plain).foregroundColor(Ink.accent).help(tr("كلّمته النهارده"))
                    Button { store.remove(p.id) } label: { Image(systemName: "trash") }
                        .buttonStyle(.plain).foregroundColor(Ink.muted)
                }
            }
            Button { store.add() } label: { Label(tr("ضيف حد من أهلك"), systemImage: "plus.circle.fill") }
            Text(tr("الأسماء دي على جهازك بس، ومحدش بيشوفها غيرك.")).font(AZFont.ui(11)).foregroundColor(Ink.muted)
        }
    }

    private func lastText(_ p: Relative) -> String {
        guard let d = store.daysSince(p) else { return tr("لسه") }
        return d == 0 ? tr("كلّمته النهارده") : trf("من %@ يوم", AR.num(d))
    }
}

// MARK: - Notch tab (next to اليوم / التقرير / العطاء)

/// Kept for the life of the app, so a half-typed name survives the island closing.
final class RahimDraft: ObservableObject {
    static let shared = RahimDraft()
    @Published var name = ""
    @Published var every = 7
}

struct RahimTab: View {
    @ObservedObject var store: RahimStore
    @ObservedObject private var draft = RahimDraft.shared
    @ObservedObject private var manage = NotchManage.shared
    @ObservedObject private var settings = AppSettings.shared
    /// Only encouraging lines here (no «قاطع» warnings) — this card should feel warm.
    @StateObject private var line = LineHolder(msg: RahimStore.rotator.pick(RahimStore.hadith.filter {
        $0.text != tr("لا يدخل الجنة قاطع")
            && $0.text != tr("الرحم معلّقة بالعرش تقول: من وصلني وصله الله، ومن قطعني قطعه الله")
    }))

    var body: some View {
        if manage.tab == 3 { setup } else { overview }
    }

    /// Everything about family ties, edited right here in the island.
    private var setup: some View {
        VStack(spacing: 8) {
            ManageHeader(tab: 3, title: tr("أهلك ومواعيدهم"))
            if store.people.isEmpty {
                Text(tr("ضيف اللي عاوز تفتكر تكلّمهم… أمك، أبوك، أخواتك، خالتك")).font(AZFont.ui(11)).foregroundColor(Ink.muted)
                    .frame(maxWidth: .infinity).padding(.vertical, 6)
            } else if store.people.count > 5 && !RenderMode.offscreen {
                ScrollView { editList }.frame(height: 186)
            } else {
                editList
            }
            addRow
            HStack(spacing: 6) {
                ManageChip(title: tr("تذكير بالمواعيد"), on: settings.rahimReminders, tint: IslandTheme.section(3)) { settings.rahimReminders.toggle() }
                ManageChip(title: tr("تذكير كل جمعة"), on: settings.rahimWeekly, tint: IslandTheme.section(3)) { settings.rahimWeekly.toggle() }
                ManageChip(title: tr("معايدة رمضان والعيدين"), on: settings.rahimSeasons, tint: IslandTheme.section(3)) { settings.rahimSeasons.toggle() }
            }
            Text(tr("الأسماء دي على جهازك بس، ومحدش بيشوفها غيرك.")).font(AZFont.ui(9)).foregroundColor(Ink.muted.opacity(0.8))
        }
    }

    private var editList: some View {
        VStack(spacing: 5) {
            ForEach($store.people) { $p in
                HStack(spacing: 8) {
                    Group {
                        if RenderMode.offscreen { Text(p.name.isEmpty ? tr("الاسم") : p.name).frame(maxWidth: .infinity, alignment: .leading) }
                        else { TextField(tr("الاسم (ماما، خالي، جدتي…)"), text: $p.name).textFieldStyle(.plain).rtlField() }
                    }
                    .font(AZFont.ui(12, .semibold))
                    Menu {
                        ForEach(RahimStore.frequencies, id: \.0) { f in Button(f.1) { p.everyDays = f.0 } }
                    } label: {
                        Text(RahimStore.frequencies.first { $0.0 == p.everyDays }?.1 ?? "").font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.text)
                            .padding(.horizontal, 8).padding(.vertical, 3).background(Capsule().fill(Ink.wash(0.09)))
                    }
                    .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
                    Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.8)) { store.remove(p.id) } } label: {
                        Image(systemName: "trash").font(.system(size: 11)).foregroundColor(Color(hex: 0xFF9E8A))
                            .frame(width: 22, height: 22).background(Circle().fill(Ink.wash(0.07)))
                    }.buttonStyle(.plain).help(tr("امسح"))
                }
                .padding(.horizontal, 10).padding(.vertical, 4)
                .background(RoundedRectangle(cornerRadius: 11).fill(Ink.card))
            }
        }
    }

    private var overview: some View {
        VStack(spacing: 8) {
            HStack(spacing: 10) {
                Image(systemName: "person.2.fill").font(.system(size: 14)).foregroundColor(Ink.gold)
                    .frame(width: 32, height: 32).background(Circle().fill(Ink.gold.opacity(0.14)))
                VStack(alignment: .leading, spacing: 2) {
                    let n = store.contacted(lastDays: 7)
                    Text(n == 0 ? tr("مين من أهلك هتكلّمه النهارده؟") : trf("وصلت %@ من أهلك الأسبوع ده… ما شاء الله", AR.num(n)))
                        .font(AZFont.ui(12.5, .semibold))
                    Text(line.msg.text + (line.msg.source.map { " · \($0)" } ?? "")).font(AZFont.ui(9.5)).foregroundColor(Ink.muted)
                        .lineLimit(2).fixedSize(horizontal: false, vertical: true)
                }
                Spacer(minLength: 0)
                ManageButton(tab: 3)
            }
            .padding(10)
            .background(RoundedRectangle(cornerRadius: 14).fill(LinearGradient(colors: [Ink.gold.opacity(0.12), Ink.wash(0.03)], startPoint: .topLeading, endPoint: .bottomTrailing)))
            .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.5))

            let people = store.people.filter { !$0.name.trimmingCharacters(in: .whitespaces).isEmpty }
            if people.isEmpty {
                Text(tr("ضيف اللي عاوز تفتكر تكلّمهم… أمك، أبوك، أخواتك، خالتك")).font(AZFont.ui(11)).foregroundColor(Ink.muted)
                    .frame(maxWidth: .infinity).padding(.vertical, 6)
            } else {
                VStack(spacing: 5) {
                    ForEach(people.sorted { overdue($0) > overdue($1) }.prefix(4)) { r in row(r) }
                }
                if people.count > 4 {
                    Button { manage.open(3) } label: {
                        Text(trf("شوف الكل (%@)", AR.num(people.count))).font(AZFont.ui(10.5, .semibold)).foregroundColor(IslandTheme.section(3))
                    }.buttonStyle(.plain)
                }
            }
            addRow
        }
    }

    private func overdue(_ r: Relative) -> Int { (store.daysSince(r) ?? 999) - r.everyDays }

    private func row(_ r: Relative) -> some View {
        let days = store.daysSince(r)
        let due = overdue(r) >= 0
        return HStack(spacing: 8) {
            Circle().fill(due ? Ink.gold : Ink.accent).frame(width: 7, height: 7)
            Text(r.name).font(AZFont.ui(12, .semibold)).lineLimit(1)
            Text(days.map { $0 == 0 ? tr("كلّمته النهارده") : trf("من %@ يوم", AR.num($0)) } ?? tr("لسه"))
                .font(AZFont.ui(10)).foregroundColor(due ? Ink.gold : Ink.muted)
            Spacer(minLength: 4)
            if days != 0 {
                Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.75)) { store.markContacted(r.id) } } label: {
                    Text(tr("وصلته ✓")).font(AZFont.ui(10.5, .bold)).foregroundColor(Ink.onAccent)
                        .padding(.horizontal, 10).padding(.vertical, 4)
                        .background(Capsule().fill(Ink.accentGradient))
                }.buttonStyle(.plain)
            } else {
                Text(tr("تقبّل الله")).font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.accent)
            }
        }
        .padding(.horizontal, 10).padding(.vertical, 6)
        .background(RoundedRectangle(cornerRadius: 11).fill(Ink.card))
        .overlay(RoundedRectangle(cornerRadius: 11).strokeBorder(Ink.line, lineWidth: 0.5))
    }

    private var addRow: some View {
        HStack(spacing: 6) {
            Group {
                if RenderMode.offscreen { Text(tr("اسم جديد…")).foregroundColor(Ink.muted).frame(maxWidth: .infinity, alignment: .leading) }
                else { TextField(tr("اسم جديد…"), text: $draft.name).textFieldStyle(.plain).rtlField().onSubmit(add) }
            }
            .font(AZFont.ui(11.5))
            .padding(.horizontal, 9).padding(.vertical, 5)
            .background(RoundedRectangle(cornerRadius: 8).fill(Ink.wash(0.07)))
            if RenderMode.offscreen {
                Text(RahimStore.frequencies.first { $0.0 == draft.every }?.1 ?? "").font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.text)
                    .padding(.horizontal, 8).padding(.vertical, 4).background(Capsule().fill(Ink.wash(0.09)))
            } else {
            Menu {
                ForEach(RahimStore.frequencies, id: \.0) { f in Button(f.1) { draft.every = f.0 } }
            } label: {
                Text(RahimStore.frequencies.first { $0.0 == draft.every }?.1 ?? "").font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.text)
                    .padding(.horizontal, 8).padding(.vertical, 4).background(Capsule().fill(Ink.wash(0.09)))
            }
            .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
            }
            Button(action: add) {
                Image(systemName: "plus").font(.system(size: 11, weight: .bold)).foregroundColor(Ink.onAccent)
                    .frame(width: 24, height: 24).background(Circle().fill(Ink.accentGradient))
            }.buttonStyle(.plain)
        }
    }

    private func add() {
        let n = draft.name.trimmingCharacters(in: .whitespaces)
        guard !n.isEmpty else { return }
        store.people.append(Relative(name: n, everyDays: draft.every, last: Date()))
        draft.name = ""
    }
}
