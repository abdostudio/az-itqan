import SwiftUI
import AppKit

// MARK: - Sadaqa (private, on-device)

final class SadaqaLog: ObservableObject {
    static let shared = SadaqaLog()
    @Published private(set) var revision = 0

    private static func key(_ date: Date) -> String {
        let c = Calendar.current.dateComponents([.year, .month, .day], from: date)
        return "sadaqa.\(c.year!)-\(c.month!)-\(c.day!)"
    }
    func gave(on date: Date = Date()) -> Bool { UserDefaults.standard.bool(forKey: Self.key(date)) }
    func markGiven(_ on: Bool = true) {
        UserDefaults.standard.set(on, forKey: Self.key(Date()))
        revision += 1
    }
    func count(lastDays n: Int) -> Int {
        (0..<n).filter { gave(on: Calendar.current.date(byAdding: .day, value: -$0, to: Date())!) }.count
    }

    static let motivation: [Msg] = [
        Msg(tr("ما نقصت صدقةٌ من مال"), tr("رواه مسلم")),
        Msg(tr("اتقوا النار ولو بشقّ تمرة"), tr("متفق عليه")),
        Msg(tr("الصدقة تطفئ الخطيئة كما يطفئ الماء النار"), tr("رواه الترمذي")),
        Msg(tr("مثل الذين ينفقون أموالهم في سبيل الله كمثل حبة أنبتت سبع سنابل"), tr("البقرة ٢٦١")),
        Msg(tr("صدقة صغيرة كل يوم أحسن من كبيرة مرة… والقليل الدائم أحب إلى الله")),
        Msg(tr("فكّر في أهل غزة النهارده… ولو بالقليل من جهة موثوقة")),
    ]
    static let rotator = Rotator(key: "recent.sadaqa", memory: 3)

    /// Sadaqa without money — small, real things from the Sunnah and daily life.
    static let freeIdeas: [Msg] = [
        Msg(tr("تبسّمك في وجه أخيك صدقة"), tr("رواه الترمذي")),
        Msg(tr("الكلمة الطيبة صدقة"), tr("متفق عليه")),
        Msg(tr("كل تسبيحة صدقة، وكل تحميدة صدقة، وكل تهليلة صدقة"), tr("رواه مسلم")),
        Msg(tr("إماطة الأذى عن الطريق صدقة"), tr("متفق عليه")),
        Msg(tr("أمرٌ بالمعروف صدقة، ونهيٌ عن المنكر صدقة"), tr("رواه مسلم")),
        Msg(tr("تعين الرجل في دابته فتحمله عليها صدقة"), tr("متفق عليه")),
        Msg(tr("إرشادك الرجل في أرض الضلال صدقة"), tr("رواه الترمذي")),
        Msg(tr("كل معروف صدقة"), tr("رواه البخاري")),
        Msg(tr("وفي بُضع أحدكم صدقة… حتى نيّتك الحلوة في بيتك أجر"), tr("رواه مسلم")),
        Msg(tr("ما أطعمت نفسك وأهلك فهو لك صدقة"), tr("رواه أحمد")),
        Msg(tr("ابعت رسالة حلوة لحد زعلان أو تعبان")),
        Msg(tr("كلّم حد كبير في عيلتك واسأل عليه")),
        Msg(tr("ادعي لحد بظهر الغيب… دعوة المسلم لأخيه مستجابة"), tr("رواه مسلم")),
        Msg(tr("علّم حد حاجة بتعرفها في شغلك")),
        Msg(tr("ساعد زميل في حاجة واقف فيها")),
        Msg(tr("سامح حد زعّلك… والعفو صدقة على نفسك")),
        Msg(tr("شارك محتوى نافع أو آية… الدال على الخير كفاعله"), tr("رواه مسلم")),
        Msg(tr("حط مية للطيور أو القطط في البلكونة")),
        Msg(tr("اسمع لحد محتاج يتكلم… من غير ما تقاطعه")),
        Msg(tr("قول كلمة شكر لحد بيخدمك: عامل، سواق، بواب")),
        Msg(tr("فرّح طفل بحاجة بسيطة")),
        Msg(tr("اكتب تقييم حلو لحد شغله عاجبك… وادعيله")),
        Msg(tr("صلّي ركعتين الضحى… تجزئ عن صدقة كل مفاصلك"), tr("رواه مسلم")),
        Msg(tr("انصح حد بلطف في حاجة ممكن تنفعه")),
    ]
    static let freeRotator = Rotator(key: "recent.freeSadaqa", memory: 10)
}

// MARK: - Zakat

final class ZakatStore: ObservableObject {
    static let shared = ZakatStore()
    private let d = UserDefaults.standard

    @Published var cash: Double { didSet { d.set(cash, forKey: "zakat.cash") } }
    @Published var gold24: Double { didSet { d.set(gold24, forKey: "zakat.gold24") } }
    @Published var gold21: Double { didSet { d.set(gold21, forKey: "zakat.gold21") } }
    @Published var gold18: Double { didSet { d.set(gold18, forKey: "zakat.gold18") } }
    @Published var goldPrice: Double { didSet { d.set(goldPrice, forKey: "zakat.goldPrice") } }
    @Published var receivables: Double { didSet { d.set(receivables, forKey: "zakat.receivables") } }
    @Published var debts: Double { didSet { d.set(debts, forKey: "zakat.debts") } }
    @Published var currency: String { didSet { d.set(currency, forKey: "zakat.currency") } }
    /// Hijri date (month/day) the zakat year completes — 0 = not set.
    @Published var dueMonth: Int { didSet { d.set(dueMonth, forKey: "zakat.dueMonth") } }
    @Published var dueDay: Int { didSet { d.set(dueDay, forKey: "zakat.dueDay") } }

    private init() {
        cash = d.double(forKey: "zakat.cash")
        gold24 = d.double(forKey: "zakat.gold24")
        gold21 = d.double(forKey: "zakat.gold21")
        gold18 = d.double(forKey: "zakat.gold18")
        goldPrice = d.double(forKey: "zakat.goldPrice")
        receivables = d.double(forKey: "zakat.receivables")
        debts = d.double(forKey: "zakat.debts")
        currency = d.string(forKey: "zakat.currency") ?? tr("جنيه")
        dueMonth = d.integer(forKey: "zakat.dueMonth")
        dueDay = d.integer(forKey: "zakat.dueDay")
    }

    /// Gold valued as 24k equivalent; nisab = 85 g of 24k gold.
    var goldValue: Double { (gold24 + gold21 * 21 / 24 + gold18 * 18 / 24) * goldPrice }
    var total: Double { max(0, cash + goldValue + receivables - debts) }
    var nisab: Double { 85 * goldPrice }
    var reachesNisab: Bool { goldPrice > 0 && total >= nisab }
    var zakat: Double { reachesNisab ? total * 0.025 : 0 }

    /// Days until the next due date (nil if not set).
    func daysUntilDue(adjust: Int) -> Int? {
        guard dueMonth > 0, dueDay > 0 else { return nil }
        let cal = Calendar.current
        for n in 0...400 {
            let day = cal.date(byAdding: .day, value: n, to: Date())!
            let h = Hijri.components(day, adjust: adjust)
            if h.month == dueMonth && h.day == dueDay { return n }
        }
        return nil
    }

    static func money(_ v: Double) -> String {
        let f = NumberFormatter(); f.locale = AR.locale; f.numberStyle = .decimal; f.maximumFractionDigits = 0
        return f.string(from: NSNumber(value: v)) ?? "\(Int(v))"
    }
}

// MARK: - Giving tab (Sadaqa + Zakat)

struct GivingTab: View {
    @ObservedObject var sadaqa = SadaqaLog.shared
    @ObservedObject var zakat = ZakatStore.shared
    @ObservedObject private var manage = NotchManage.shared
    @ObservedObject private var settings = AppSettings.shared
    let adjust: Int
    @StateObject private var line = LineHolder(msg: SadaqaLog.rotator.pick(SadaqaLog.motivation))

    var body: some View {
        if manage.tab == 2 { setup } else { overview }
    }

    private var setup: some View {
        VStack(spacing: 8) {
            ManageHeader(tab: 2, title: tr("إعداد العطاء"))
            VStack(alignment: .leading, spacing: 8) {
                Text(tr("تذكير بالصدقة")).font(AZFont.ui(11.5, .semibold)).foregroundColor(Ink.gold)
                HStack(spacing: 6) {
                    ForEach([("daily", tr("كل يوم (بعد الظهر)")), ("friday", tr("كل جمعة")), ("off", tr("مقفول"))], id: \.0) { v in
                        ManageChip(title: v.1, on: settings.sadaqaReminder == v.0, tint: Ink.gold) { settings.sadaqaReminder = v.0 }
                    }
                }
            }
            .padding(10)
            .background(RoundedRectangle(cornerRadius: 14).fill(Ink.card))
            VStack(alignment: .leading, spacing: 8) {
                Text(tr("الزكاة")).font(AZFont.ui(11.5, .semibold)).foregroundColor(Ink.gold)
                HStack(spacing: 8) {
                    Text(tr("ميعاد زكاتك:")).font(AZFont.ui(11))
                    ZakatDueMenus(zakat: zakat)
                    Spacer(minLength: 0)
                    Text(tr("العملة")).font(AZFont.ui(11))
                    Group {
                        if RenderMode.offscreen { Text(zakat.currency) }
                        else { TextField(tr("العملة"), text: $zakat.currency).textFieldStyle(.plain).rtlField() }
                    }
                    .font(AZFont.ui(11.5, .semibold)).frame(width: 54)
                    .padding(.horizontal, 8).padding(.vertical, 3)
                    .background(RoundedRectangle(cornerRadius: 7).fill(Ink.wash(0.09)))
                }
            }
            .padding(10)
            .background(RoundedRectangle(cornerRadius: 14).fill(Ink.card))
        }
    }

    private var overview: some View {
        VStack(spacing: 8) {
            // Sadaqa
            HStack(spacing: 10) {
                Image(systemName: "hands.and.sparkles.fill").font(.system(size: 15)).foregroundColor(Ink.gold)
                    .frame(width: 32, height: 32).background(Circle().fill(Ink.gold.opacity(0.14)))
                VStack(alignment: .leading, spacing: 2) {
                    Text(sadaqa.gave() ? tr("طلّعت صدقة النهارده ✓ تقبّل الله") : tr("صدقة النهارده")).font(AZFont.ui(12.5, .semibold))
                    Text(line.msg.text + (line.msg.source.map { " · \($0)" } ?? ""))
                        .font(AZFont.ui(9.5)).foregroundColor(Ink.muted).lineLimit(2).fixedSize(horizontal: false, vertical: true)
                }
                Spacer(minLength: 0)
                Text(trf("%@/٧ أيام", AR.num(sadaqa.count(lastDays: 7))))
                    .font(AZFont.ui(10, .semibold)).foregroundColor(Ink.gold)
                Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.7)) { sadaqa.markGiven(!sadaqa.gave()) } } label: {
                    Text(sadaqa.gave() ? tr("تراجع") : tr("طلّعت ✓")).font(AZFont.ui(10.5, .bold))
                        .foregroundColor(sadaqa.gave() ? Ink.muted : Ink.onAccent)
                        .padding(.horizontal, 10).padding(.vertical, 4)
                        .background(Capsule().fill(sadaqa.gave() ? AnyShapeStyle(Ink.wash(0.08)) : AnyShapeStyle(Ink.accentGradient)))
                }.buttonStyle(.plain)
                ManageButton(tab: 2)
            }
            .padding(10)
            .background(RoundedRectangle(cornerRadius: 14).fill(LinearGradient(colors: [Ink.gold.opacity(0.12), Ink.wash(0.03)], startPoint: .topLeading, endPoint: .bottomTrailing)))
            .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.5))

            // Zakat calculator
            VStack(alignment: .leading, spacing: 7) {
                Label(tr("حاسبة الزكاة"), systemImage: "scalemass.fill").font(AZFont.ui(12.5, .semibold)).foregroundColor(Ink.text)
                // Zakat date, right at the top so it's easy to set and see.
                HStack(spacing: 6) {
                    Text(tr("ميعاد زكاتك:")).font(AZFont.ui(11, .semibold)).foregroundColor(Ink.gold)
                    ZakatDueMenus(zakat: zakat)
                    Spacer(minLength: 4)
                    if let n = zakat.daysUntilDue(adjust: adjust) {
                        Text(n == 0 ? tr("ميعاد زكاتك النهارده") : trf("بعد %@ يوم إن شاء الله", AR.num(n)))
                            .font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.accent)
                    } else {
                        Text(tr("اختار اليوم والشهر الهجري")).font(AZFont.ui(10)).foregroundColor(Ink.muted)
                    }
                }
                .padding(.horizontal, 8).padding(.vertical, 5)
                .background(RoundedRectangle(cornerRadius: 9).fill(Ink.gold.opacity(0.08)))
                ZakatEasyInput(zakat: zakat)
                HStack(spacing: 6) {
                    if zakat.goldPrice <= 0 {
                        Text(tr("اكتب سعر جرام الدهب عشان نحسب النصاب")).foregroundColor(Ink.muted)
                    } else if zakat.reachesNisab {
                        Text(tr("زكاتك:")).foregroundColor(Ink.muted)
                        Text("\(ZakatStore.money(zakat.zakat)) \(zakat.currency)").font(AZFont.ui(14, .bold)).foregroundColor(Ink.accent)
                        Text(trf("· ٢٫٥٪ من %@", ZakatStore.money(zakat.total))).foregroundColor(Ink.muted)
                    } else {
                        Text(trf("مالك أقل من النصاب (%@ %@)… مفيش زكاة", ZakatStore.money(zakat.nisab), zakat.currency)).foregroundColor(Ink.muted)
                    }
                    Spacer(minLength: 0)
                }
                .font(AZFont.ui(10.5, .medium))
                .lineLimit(1).minimumScaleFactor(0.8)
            }
            .padding(10)
            .background(RoundedRectangle(cornerRadius: 14).fill(Ink.card))
            .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Ink.line, lineWidth: 0.5))

            Text(tr("حساب تقريبي على نصاب الدهب (٨٥ جرام). في الحالات الخاصة اسأل أهل العلم."))
                .font(AZFont.ui(9)).foregroundColor(Ink.muted.opacity(0.8))
        }
    }

    private func field(_ title: String, _ value: Binding<Double>) -> some View {
        HStack(spacing: 6) {
            Text(title).font(AZFont.ui(9.5)).foregroundColor(Ink.muted).lineLimit(1).minimumScaleFactor(0.8)
            Spacer(minLength: 2)
            Group {
                if RenderMode.offscreen {
                    // AppKit text fields can't be drawn offscreen (snapshots / promo video)
                    Text(value.wrappedValue == 0 ? tr("٠") : ZakatStore.money(value.wrappedValue))
                } else {
                    TextField(tr("٠"), value: value, format: .number).textFieldStyle(.plain).rtlField()
                }
            }
                .font(AZFont.ui(11.5, .semibold).monospacedDigit())
                .multilineTextAlignment(.leading)
                .frame(width: 78)
                .padding(.horizontal, 7).padding(.vertical, 3)
                .background(RoundedRectangle(cornerRadius: 7).fill(Ink.wash(0.08)))
        }
    }
}

/// Simpler zakat input: pick what you have (money / gold / owed to you / debts), then one field for it.
final class ZakatPick: ObservableObject { @Published var kind = 0; @Published var karat = 24 }

struct ZakatEasyInput: View {
    @ObservedObject var zakat: ZakatStore
    @StateObject private var pick = ZakatPick()

    private var kinds: [(String, String, Double)] {
        [(tr("فلوس"), "banknote.fill", zakat.cash),
         (tr("دهب"), "circle.hexagongrid.fill", zakat.gold24 + zakat.gold21 + zakat.gold18),
         (tr("فلوس ليك عند حد"), "arrow.down.left.circle.fill", zakat.receivables),
         (tr("ديون عليك"), "arrow.up.right.circle.fill", zakat.debts)]
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 7) {
            HStack(spacing: 5) {
                Text(tr("عندك إيه؟")).font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.muted)
                ForEach(Array(kinds.enumerated()), id: \.offset) { i, k in
                    let on = pick.kind == i
                    Button { withAnimation(.easeOut(duration: 0.15)) { pick.kind = i } } label: {
                        HStack(spacing: 4) {
                            Image(systemName: k.1).font(.system(size: 9.5))
                            Text(k.0).font(AZFont.ui(10.5, on ? .bold : .medium)).lineLimit(1)
                            if k.2 > 0 { Circle().fill(on ? Ink.onAccent : Ink.accent).frame(width: 5, height: 5) }
                        }
                        .foregroundColor(on ? Ink.onAccent : Ink.text)
                        .padding(.horizontal, 8).padding(.vertical, 4)
                        .background(Capsule().fill(on ? AnyShapeStyle(Ink.accentGradient) : AnyShapeStyle(Ink.wash(0.07))))
                    }.buttonStyle(.plain)
                }
            }
            HStack(spacing: 8) {
                switch pick.kind {
                case 0: amount(tr("المبلغ"), $zakat.cash, unit: zakat.currency)
                case 1:
                    Menu {
                        ForEach([24, 21, 18], id: \.self) { k in Button(trf("عيار %@", AR.num(k))) { pick.karat = k } }
                    } label: {
                        Text(trf("عيار %@", AR.num(pick.karat))).font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.text)
                            .padding(.horizontal, 8).padding(.vertical, 4).background(Capsule().fill(Ink.wash(0.09)))
                    }
                    .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
                    amount(tr("الوزن"), pick.karat == 24 ? $zakat.gold24 : pick.karat == 21 ? $zakat.gold21 : $zakat.gold18, unit: tr("جرام"))
                    amount(tr("سعر جرام ٢٤"), $zakat.goldPrice, unit: zakat.currency)
                case 2: amount(tr("المبلغ"), $zakat.receivables, unit: zakat.currency)
                default: amount(tr("المبلغ"), $zakat.debts, unit: zakat.currency)
                }
            }
            if pick.kind != 1 && zakat.goldPrice <= 0 {
                HStack(spacing: 8) { amount(tr("سعر جرام دهب ٢٤ (عشان النصاب)"), $zakat.goldPrice, unit: zakat.currency) }
            }
        }
    }

    private func amount(_ title: String, _ v: Binding<Double>, unit: String) -> some View {
        HStack(spacing: 6) {
            Text(title).font(AZFont.ui(10)).foregroundColor(Ink.muted).lineLimit(1).fixedSize()
            Group {
                if RenderMode.offscreen { Text(v.wrappedValue == 0 ? tr("٠") : ZakatStore.money(v.wrappedValue)) }
                else { TextField(tr("٠"), value: v, format: .number).textFieldStyle(.plain).rtlField() }
            }
            .font(AZFont.ui(12, .semibold).monospacedDigit())
            .frame(minWidth: 70, maxWidth: 110)
            .padding(.horizontal, 7).padding(.vertical, 3)
            .background(RoundedRectangle(cornerRadius: 7).fill(Ink.wash(0.08)))
            Text(unit).font(AZFont.ui(9.5)).foregroundColor(Ink.muted).lineLimit(1).fixedSize()
        }
    }
}

/// «ميعاد زكاتك» right in the notch: Hijri day + month menus.
struct ZakatDueMenus: View {
    @ObservedObject var zakat: ZakatStore
    var body: some View {
        HStack(spacing: 4) {
            Image(systemName: "calendar").font(.system(size: 10)).foregroundColor(Ink.gold)
            // AppKit menus can't be drawn offscreen (snapshots and the video).
            if RenderMode.offscreen { chip(zakat.dueDay == 0 ? tr("اليوم") : AR.num(zakat.dueDay)) } else {
            Menu {
                ForEach(1...30, id: \.self) { d in Button(AR.num(d)) { zakat.dueDay = d } }
            } label: { chip(zakat.dueDay == 0 ? tr("اليوم") : AR.num(zakat.dueDay)) }
            .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
            }
            // AppKit menus can't be drawn offscreen (snapshots and the video).
            if RenderMode.offscreen { chip(zakat.dueMonth == 0 ? tr("الشهر الهجري") : Hijri.monthNames[zakat.dueMonth - 1]) } else {
            Menu {
                ForEach(1...12, id: \.self) { m in Button(Hijri.monthNames[m - 1]) { zakat.dueMonth = m } }
            } label: { chip(zakat.dueMonth == 0 ? tr("الشهر الهجري") : Hijri.monthNames[zakat.dueMonth - 1]) }
            .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
            }
        }
        .help(tr("ميعاد زكاتك (هجري)"))
    }
    private func chip(_ t: String) -> some View {
        Text(t).font(AZFont.ui(10, .semibold)).foregroundColor(Ink.text)
            .padding(.horizontal, 7).padding(.vertical, 2)
            .background(Capsule().fill(Ink.wash(0.09)))
    }
}

/// True while rendering images/video offscreen.
enum RenderMode { static var offscreen = false }

final class EditTick: ObservableObject { @Published var n = 0 }

final class LineHolder: ObservableObject {
    @Published var msg: Msg
    init(msg: Msg) { self.msg = msg }
}

// MARK: - Weekly / monthly report

struct ReportTab: View {
    /// This week as people count it here: Saturday → Friday (shown right to left in Arabic).
    static func arabWeek(_ now: Date) -> [Date] {
        let cal = Calendar.current
        let back = cal.component(.weekday, from: now) % 7          // Sat=0, Sun=1 … Fri=6
        let sat = cal.date(byAdding: .day, value: -back, to: cal.startOfDay(for: now))!
        return (0..<7).map { cal.date(byAdding: .day, value: $0, to: sat)! }
    }

    static func shortDay(_ d: Date) -> String {
        [tr("أحد"), tr("اتنين"), tr("تلات"), tr("أربع"), tr("خميس"), tr("جمعة"), tr("سبت")][Calendar.current.component(.weekday, from: d) - 1]
    }
    @ObservedObject var engine: PrayerEngine
    static var initialMode = "week"
    @StateObject private var mode = LineHolder(msg: Msg(ReportTab.initialMode))
    @StateObject private var edits = EditTick()
    /// How many weeks (or 30-day stretches) back the report is looking.
    @StateObject private var past = EditTick()

    /// Tap on a prayer square: on time → late → not recorded.
    private func cycle(_ p: Prayer, on d: Date) {
        let tz = engine.tz
        switch PrayerLog.status(p, on: d, tz: tz) {
        case .prayed: PrayerLog.set(p, on: d, tz: tz, .late)
        case .late: PrayerLog.set(p, on: d, tz: tz, nil)
        default: PrayerLog.set(p, on: d, tz: tz, .prayed)
        }
        edits.n += 1
        engine.objectWillChange.send()
    }

    var body: some View {
        let _ = edits.n
        let weekly = mode.msg.text == "week"
        let tz = engine.tz
        let cal = Calendar.current
        let back = past.n
        let end = cal.date(byAdding: .day, value: -back * (weekly ? 7 : 30), to: engine.now)!
        // A week runs Saturday → Friday; only the days that have already come are counted.
        let week = Self.arabWeek(end)
        let dates: [Date] = weekly ? week.filter { $0 <= engine.now }
                                   : (0..<30).reversed().map { cal.date(byAdding: .day, value: -$0, to: end)! }
        let days = dates.count
        // Prayers already due: full days + today's prayers whose time has passed.
        let dueToday = Prayer.fard.filter { (engine.today[$0] ?? .distantFuture) <= engine.now }.count
        let expected = back == 0 ? 5 * (days - 1) + dueToday : 5 * days
        let prayed = min(expected, dates.reduce(0) { $0 + PrayerLog.prayed(on: $1, tz: tz).count })
        let onTime = min(expected, dates.reduce(0) { $0 + PrayerLog.onTime(on: $1, tz: tz).count })
        let rate = expected > 0 ? Double(onTime) / Double(expected) : 0
        let sadaqa = dates.filter { SadaqaLog.shared.gave(on: $0) }.count
        let duha = dates.filter { Nafl.did(.duha, on: $0) }.count
        let qiyam = dates.filter { Nafl.did(.qiyam, on: $0) }.count
        let streak = PrayerLog.streak(until: engine.now, tz: tz)

        VStack(spacing: 9) {
            HStack(spacing: 2) {
                ForEach(["week", "month"], id: \.self) { m in
                    Button { withAnimation(.easeInOut(duration: 0.2)) { mode.msg = Msg(m); past.n = 0 } } label: {
                        Text(m == "week" ? tr("الأسبوع") : tr("الشهر"))
                            .font(AZFont.ui(11, .semibold))
                            .foregroundColor(mode.msg.text == m ? Ink.onAccent : Ink.muted)
                            .padding(.horizontal, 14).padding(.vertical, 4)
                            .background(Capsule().fill(mode.msg.text == m ? AnyShapeStyle(Ink.accentGradient) : AnyShapeStyle(Color.clear)))
                    }.buttonStyle(.plain)
                }
            }
            .padding(2).background(Capsule().fill(Ink.wash(0.06)))

            HStack(spacing: 10) {
                pager("chevron.backward", enabled: back < (weekly ? 104 : 24)) { past.n += 1 }
                Text(periodTitle(back, weekly: weekly, dates: dates)).font(AZFont.ui(11.5, .semibold))
                    .foregroundColor(Ink.text).frame(minWidth: 130)
                pager("chevron.forward", enabled: back > 0) { past.n -= 1 }
            }

            HStack(spacing: 14) {
                ZStack {
                    Circle().stroke(Ink.wash(0.1), lineWidth: 6)
                    Circle().trim(from: 0, to: rate).stroke(Ink.accentGradient, style: StrokeStyle(lineWidth: 6, lineCap: .round))
                        .rotationEffect(.degrees(-90))
                    Text(trf("%@٪", AR.num(Int((rate * 100).rounded())))).font(AZFont.ui(15, .bold))
                }
                .frame(width: 66, height: 66)
                VStack(alignment: .leading, spacing: 4) {
                    Text(trf("%@ من %@ صلاة في وقتها", AR.num(onTime), AR.num(expected))).font(AZFont.ui(13, .semibold))
                    Text(trf("متأخر %@ · مش متسجلة %@", AR.num(max(0, prayed - onTime)), AR.num(max(0, expected - prayed))))
                        .font(AZFont.ui(10.5)).foregroundColor(Ink.muted)
                    Text(back > 0 && prayed == 0 ? tr("مفيش صلوات متسجلة في الفترة دي")
                         : rate >= 0.9 ? tr("ما شاء الله… الحمد لله على التوفيق") : rate >= 0.6 ? tr("قريب جدًا… كمّل وربنا يعينك") : tr("ابدأ من الصلاة الجاية… ربنا يعينك"))
                        .font(AZFont.ui(10.5)).foregroundColor(rate >= 0.9 ? Ink.accent : Ink.muted)
                    VStack(alignment: .leading, spacing: 3) {
                    HStack(spacing: 14) {
                        if back == 0 { Label(trf("%@ أيام متتالية", AR.num(streak)), systemImage: "flame.fill") }
                        Label(trf("صدقة %@ من %@ يوم", AR.num(sadaqa), AR.num(days)), systemImage: "hands.and.sparkles.fill")
                    }
                    HStack(spacing: 14) {
                        Label(trf("الضحى %@ · القيام %@", AR.num(duha), AR.num(qiyam)), systemImage: "sun.max.fill")
                        if back == 0 && !RahimStore.shared.people.isEmpty {
                            Label(trf("وصلت %@ من أهلك", AR.num(RahimStore.shared.contacted(lastDays: days))), systemImage: "person.2.fill")
                        }
                    }
                    }
                    .lineLimit(1)
                    .font(AZFont.ui(10)).foregroundColor(Ink.gold)
                }
                Spacer(minLength: 0)
            }
            .padding(.horizontal, 6)

            if weekly {
                // 7 days × 5 prayers
                HStack(spacing: 6) {
                    ForEach(week, id: \.self) { d in
                        let future = d > engine.now
                        VStack(spacing: 4) {
                            Text(Self.shortDay(d)).font(AZFont.ui(9.5, cal.isDateInToday(d) ? .bold : .regular))
                                .foregroundColor(cal.isDateInToday(d) ? Ink.accent : Ink.muted)
                            ForEach(Prayer.fard, id: \.self) { p in
                                let s = PrayerLog.status(p, on: d, tz: tz)
                                let due = !future && (!cal.isDate(d, inSameDayAs: engine.now) || (engine.today[p] ?? .distantFuture) <= engine.now)
                                RoundedRectangle(cornerRadius: 3)
                                    .fill(s == .prayed ? AnyShapeStyle(Ink.accentGradient)
                                          : AnyShapeStyle(s == .late ? Ink.gold.opacity(0.75) : Ink.wash(0.08)))
                                    .frame(height: 9)
                                    .contentShape(Rectangle())
                                    .onTapGesture { if due { cycle(p, on: d) } }
                            }
                            Circle().fill(SadaqaLog.shared.gave(on: d) ? Ink.gold : Ink.wash(0.06)).frame(width: 6, height: 6)
                        }
                        .frame(maxWidth: .infinity)
                        .opacity(future ? 0.45 : 1)
                    }
                }
                .padding(.horizontal, 4)
            } else {
                // 30-day heatmap: brightness = prayers confirmed that day
                // Two plain rows of 15: a lazy grid can report the wrong height to the island.
                VStack(spacing: 4) {
                ForEach(0..<2, id: \.self) { half in
                HStack(spacing: 4) {
                    ForEach(Array(dates.dropFirst(half * 15).prefix(15)), id: \.self) { d in
                        let n = PrayerLog.prayed(on: d, tz: tz).count
                        RoundedRectangle(cornerRadius: 4)
                            .fill(n == 0 ? AnyShapeStyle(Ink.wash(0.07)) : AnyShapeStyle(Ink.accent.opacity(0.2 + 0.16 * Double(n))))
                            .frame(height: 22)
                            .overlay(alignment: .bottomTrailing) {
                                if SadaqaLog.shared.gave(on: d) { Circle().fill(Ink.gold).frame(width: 5, height: 5).padding(3) }
                            }
                    }
                }
                }
                }
                .padding(.horizontal, 4)
            }
            HStack(spacing: 12) {
                Label(tr("في وقتها"), systemImage: "square.fill").foregroundColor(Ink.accent)
                Label(tr("متأخر"), systemImage: "square.fill").foregroundColor(Ink.gold.opacity(0.75))
                Label(tr("يوم فيه صدقة"), systemImage: "circle.fill").foregroundColor(Ink.gold)
                Spacer()
                Text(tr("السجل على جهازك بس")).foregroundColor(Ink.muted)
            }
            .font(AZFont.ui(9))
            .padding(.horizontal, 6)
        }
    }

    private func pager(_ icon: String, enabled: Bool, _ action: @escaping () -> Void) -> some View {
        Button { withAnimation(.easeInOut(duration: 0.2)) { action() } } label: {
            Image(systemName: icon).font(.system(size: 9.5, weight: .bold)).foregroundColor(Ink.text)
                .frame(width: 20, height: 20).background(Circle().fill(Ink.wash(0.08))).contentShape(Circle())
        }
        .buttonStyle(.plain).disabled(!enabled).opacity(enabled ? 1 : 0.3)
    }

    private func periodTitle(_ back: Int, weekly: Bool, dates: [Date]) -> String {
        if back == 0 { return weekly ? tr("الأسبوع ده") : tr("آخر ٣٠ يوم") }
        if weekly && back == 1 { return tr("الأسبوع اللي فات") }
        let f = DateFormatter(); f.locale = Lang.locale; f.dateFormat = "d MMM"
        let last = weekly ? Self.arabWeek(dates.first ?? engine.now)[6] : dates.last ?? engine.now
        return "\(f.string(from: dates.first ?? engine.now)) – \(f.string(from: last))"
    }
}
