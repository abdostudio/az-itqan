import SwiftUI
import AppKit

/// «إزاي أصلّي» — short cards, one tip per movement, each with its evidence.
/// Hadith numbers are pending a final check on dorar.net (see PRAYER_GUIDE_DRAFT.md) before release.
enum PrayerGuide {
    struct Tip: Identifiable { let id = UUID(); let title: String; let tip: String; let source: String; let icon: String }

    static var tips: [Tip] { [
        Tip(title: tr("تكبيرة الإحرام"), tip: tr("ابدأ بـ«الله أكبر» رافعًا يديك حذو كتفيك أو أذنيك"), source: tr("البخاري ٧٣٥ · مسلم ٣٩٠"), icon: "hand.raised"),
        Tip(title: tr("موضع النظر"), tip: tr("اخفض بصرك ولا ترفعه للسماء"), source: tr("البخاري ٧٥٠"), icon: "eye"),
        Tip(title: tr("في القيام"), tip: tr("ضع يدك اليمنى على اليسرى"), source: tr("البخاري ٧٤٠"), icon: "figure.stand"),
        Tip(title: tr("القراءة"), tip: tr("اقرأ الفاتحة بتمهّل، آية آية"), source: tr("مسلم ٣٩٥ · «ورتّل القرآن ترتيلًا»"), icon: "book"),
        Tip(title: tr("في الركوع"), tip: tr("اجعل ظهرك مستقيمًا ويديك على ركبتيك"), source: tr("البخاري ٨٢٨ · مسلم ٤٩٨"), icon: "figure.flexibility"),
        Tip(title: tr("بعد الركوع"), tip: tr("قف معتدلًا تمامًا حتى يستقر كل عضو"), source: tr("البخاري ٧٩٣"), icon: "arrow.up"),
        Tip(title: tr("في السجود"), tip: tr("اسجد على أعضائك السبعة، وارفع مرفقيك عن الأرض"), source: tr("البخاري ٨١٢ · مسلم ٤٩٤"), icon: "figure.mind.and.body"),
        Tip(title: tr("بين السجدتين"), tip: tr("اجلس مطمئنًا قبل السجدة التانية"), source: tr("البخاري ٧٩٣ · مسلم ٤٩٨"), icon: "figure.seated.side"),
        Tip(title: tr("الطمأنينة"), tip: tr("اطمئن في كل ركن ولا تستعجل"), source: tr("البخاري ٧٩٣"), icon: "pause.circle"),
        Tip(title: tr("خلف الإمام"), tip: tr("تابع الإمام ولا تسبقه في أي حركة"), source: tr("البخاري ٧٢٢ · مسلم ٤١٤"), icon: "person.2"),
        Tip(title: tr("التشهد"), tip: tr("اجلس مطمئنًا واقرأ التشهد بتدبّر"), source: tr("البخاري ٨٣١ · مسلم ٤٠٢"), icon: "hands.sparkles"),
        Tip(title: tr("التسليم"), tip: tr("سلّم يمينًا ثم يسارًا"), source: tr("مسلم ٥٨٢"), icon: "arrow.left.arrow.right"),
    ] }
}

struct PrayerGuideView: View {
    var scrollable = true
    var body: some View {
        ZStack {
            Ink.window.ignoresSafeArea()
            if scrollable { ScrollView { content } } else { content }
        }
        .foregroundColor(Ink.text)
        .modifier(Themed())
        .frame(width: 600, height: scrollable ? 640 : nil)
    }

    private var content: some View {
        VStack(spacing: 16) {
            VStack(spacing: 6) {
                Text(tr("إزاي أصلّي صح؟")).font(AZFont.ui(22, .bold)).foregroundColor(Ink.gold)
                Text(tr("«صلّوا كما رأيتموني أصلّي» — رواه البخاري")).font(AZFont.ui(12)).foregroundColor(Ink.muted)
            }
            LazyVGrid(columns: [GridItem(.flexible(), spacing: 12), GridItem(.flexible(), spacing: 12)], spacing: 18) {
                ForEach(PrayerGuide.tips) { t in card(t) }
            }
            Text(tr("في تفاصيل بتختلف فيها المذاهب (زي مكان اليدين في القيام)… اسأل أهل العلم في بلدك."))
                .font(AZFont.ui(10.5)).foregroundColor(Ink.muted).multilineTextAlignment(.center)
        }
        .padding(.horizontal, 24).padding(.top, 34).padding(.bottom, 22)
    }

    /// Card like the reference: the title sits on the border, the tip inside.
    private func card(_ t: PrayerGuide.Tip) -> some View {
        VStack(spacing: 6) {
            HStack(spacing: 8) {
                if let i = PrayerGuide.tips.firstIndex(where: { $0.title == t.title }) {
                    PrayerFigure(motion: PrayerGuide.motions[i]).frame(width: 46, height: 44)
                }
                Text(t.tip).font(AZFont.ui(13, .semibold)).multilineTextAlignment(.center)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Text(t.source).font(AZFont.ui(9.5)).foregroundColor(Ink.muted)
        }
        .frame(maxWidth: .infinity, minHeight: 62)
        .padding(.horizontal, 12).padding(.top, 12).padding(.bottom, 8)
        .background(RoundedRectangle(cornerRadius: 22).fill(Ink.wash(0.04)))
        .overlay(RoundedRectangle(cornerRadius: 22).strokeBorder(Ink.tint(0x3BC79A).opacity(0.45), lineWidth: 1))
        .overlay(alignment: .top) {
            Text(t.title).font(AZFont.ui(11, .bold)).foregroundColor(Ink.gold)
                .padding(.horizontal, 8)
                .background(Ink.light ? .white : (IslandTheme.current.id == "az" ? Color(hex: 0x0A1436) : IslandTheme.current.mid))
                .offset(y: -8)
        }
    }
}

final class PrayerGuideWindowController {
    private var window: NSWindow?
    func show() {
        if window == nil {
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 600, height: 640),
                             styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
            w.titlebarAppearsTransparent = true; w.titleVisibility = .hidden
            w.isMovableByWindowBackground = true; w.appearance = Ink.appearance
            w.animationBehavior = .none; w.isReleasedWhenClosed = false
            w.contentView = NSHostingView(rootView: PrayerGuideView().environment(\.layoutDirection, Lang.dir))
            w.center(); window = w
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.appearance = Ink.appearance
        window?.makeKeyAndOrderFront(nil)
    }
}
