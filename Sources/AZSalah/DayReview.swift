import SwiftUI

/// Prayers whose adhan this Mac didn't show (it was off, asleep or locked). The person says what happened;
/// nothing is assumed missed and nothing locks. Unanswered ones simply stay unrecorded.
final class DayReview: ObservableObject {
    struct Item: Equatable { let prayer: Prayer; let adhan: Date; let open: Bool }   // open = still in its time
    static let shared = DayReview()

    @Published var items: [Item] = []
    @Published var picks: [Prayer: PrayerLog.Status] = [:]
    var tz: TimeZone = .current
    var friday = false

    func load(_ list: [Item], tz: TimeZone, friday: Bool) {
        self.tz = tz
        self.friday = friday
        picks = [:]
        for i in list { picks[i.prayer] = PrayerLog.status(i.prayer, on: i.adhan, tz: tz) }
        items = list
    }

    /// Tap on a prayer: on time → late → cleared. A prayer still in its time can't be late yet.
    func cycle(_ i: Item) {
        let next: PrayerLog.Status?
        switch picks[i.prayer] {
        case .prayed: next = i.open ? nil : .late
        case .late: next = nil
        default: next = .prayed
        }
        picks[i.prayer] = next
        PrayerLog.set(i.prayer, on: i.adhan, tz: tz, next)
    }

    func markAll() {
        for i in items where picks[i.prayer] == nil {
            picks[i.prayer] = .prayed
            PrayerLog.set(i.prayer, on: i.adhan, tz: tz, .prayed)
        }
    }
}

struct ReviewNotch: View {
    @ObservedObject var model: NotchModel
    @ObservedObject var review: DayReview

    var body: some View {
        VStack(spacing: 8) {
            Color.clear.frame(height: model.notchHeight)
            HStack {
                Text(tr("صلّيت إيه النهارده؟")).font(AZFont.ui(13, .bold))
                Spacer()
                Text(tr("دوس: في وقتها ← متأخر")).font(AZFont.ui(9.5)).foregroundColor(Ink.muted)
            }
            HStack(spacing: 6) {
                ForEach(review.items, id: \.prayer) { chip($0) }
            }
            HStack(spacing: 8) {
                Button { review.markAll() } label: {
                    pill(tr("كلهم في وقتهم"), fill: Ink.wash(0.10), text: Ink.text)
                }.buttonStyle(.plain)
                if let now = review.items.first(where: { $0.open && review.picks[$0.prayer] == nil }) {
                    Button { model.onAnswerAsk?(now.prayer, now.adhan, false) } label: {
                        pill(trf("هقوم أصلّي %@", now.prayer.arabic(friday: review.friday)), fill: Ink.wash(0.10), text: Ink.text)
                    }.buttonStyle(.plain)
                }
                Spacer(minLength: 0)
                Button { model.onReviewDone?() } label: {
                    Text(tr("تمام")).font(AZFont.ui(11, .bold)).foregroundColor(Ink.onAccent)
                        .padding(.horizontal, 18).padding(.vertical, 5)
                        .background(Capsule().fill(Ink.accentGradient))
                }.buttonStyle(.plain)
            }
        }
        .padding(.horizontal, 20)
        .padding(.bottom, 10)
        .environment(\.layoutDirection, Lang.dir)
    }

    private func pill(_ t: String, fill: Color, text: Color) -> some View {
        Text(t).font(AZFont.ui(11, .semibold)).foregroundColor(text)
            .padding(.horizontal, 12).padding(.vertical, 5)
            .background(Capsule().fill(fill))
    }

    private func chip(_ i: DayReview.Item) -> some View {
        let s = review.picks[i.prayer]
        let done = s == .prayed || s == .late
        let tint: Color = s == .prayed ? Ink.accent : (s == .late ? Ink.gold : Ink.wash(0.08))
        return Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.65)) { review.cycle(i) } } label: {
            VStack(spacing: 2) {
                Image(systemName: done ? "checkmark.circle.fill" : "circle").font(.system(size: 13, weight: .semibold))
                Text(i.prayer.arabic(friday: review.friday)).font(AZFont.ui(11.5, .bold))
                Text(s == .prayed ? tr("في وقتها") : (s == .late ? tr("متأخر") : (i.open ? tr("وقتها لسه") : " ")))
                    .font(AZFont.ui(8.5))
            }
            .foregroundColor(done ? Ink.onAccent : Ink.text)
            .frame(maxWidth: .infinity).padding(.vertical, 6)
            .background(RoundedRectangle(cornerRadius: 11, style: .continuous).fill(tint))
        }.buttonStyle(.plain)
    }
}
