import SwiftUI
import AppKit

/// «شارك الأداة»: sends the download link to anyone, chosen right inside the island.
enum ShareApp {
    static let link = "https://github.com/abdostudio/az-itqan/releases/latest"
    static let email = "abdstudio.me@gmail.com"

    /// A new mail to the maker, with the version already in the subject.
    static func suggest() {
        var c = URLComponents()
        c.scheme = "mailto"
        c.path = email
        c.queryItems = [URLQueryItem(name: "subject", value: tr("اقتراح لأداة إتقان") + " (v\(UpdateChecker.shared.current))")]
        if let u = c.url { NSWorkspace.shared.open(u) }
    }

    static var message: String { tr("جرّب أداة «إتقان» للماك: بتقعد على النوتش، تفكّرك بالصلاة، وبتقفل الشاشة وقت الأذان لحد ما تصلّي.") }
    static var full: String { message + "\n" + link }

    private static func url(_ base: String, _ items: [String: String]) -> URL? {
        var c = URLComponents(string: base)
        c?.queryItems = items.map { URLQueryItem(name: $0.key, value: $0.value) }
        return c?.url
    }

    static func whatsApp() {
        // The desktop app when it's installed, the web page otherwise.
        if let app = url("whatsapp://send", ["text": full]), NSWorkspace.shared.urlForApplication(toOpen: app) != nil {
            NSWorkspace.shared.open(app)
        } else if let web = url("https://wa.me/", ["text": full]) {
            NSWorkspace.shared.open(web)
        }
    }

    static func telegram() {
        if let u = url("https://t.me/share/url", ["url": link, "text": message]) { NSWorkspace.shared.open(u) }
    }

    static func copy() {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(full, forType: .string)
    }
}

final class ShareAppState: ObservableObject {
    @Published var open = false
    @Published var copied = false
}

struct ShareAppBar: View {
    @StateObject private var state = ShareAppState()

    var body: some View {
        if state.open {
            HStack(spacing: 5) {
                chip(tr("واتساب"), "message.fill") { ShareApp.whatsApp() }
                chip(tr("تليجرام"), "paperplane.fill") { ShareApp.telegram() }
                chip(state.copied ? tr("اتنسخ ✓") : tr("انسخ الرابط"), "link") {
                    ShareApp.copy()
                    state.copied = true
                    DispatchQueue.main.asyncAfter(deadline: .now() + 2) { [weak state] in state?.copied = false }
                }
                Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.85)) { state.open = false } } label: {
                    Image(systemName: "xmark").font(.system(size: 9, weight: .bold)).foregroundColor(Ink.muted)
                        .frame(width: 22, height: 22).background(Circle().fill(Ink.wash(0.07))).contentShape(Circle())
                }.buttonStyle(.plain)
            }
        } else {
            HStack(spacing: 5) {
            Button { ShareApp.suggest() } label: {
                HStack(spacing: 5) {
                    Image(systemName: "envelope.fill").font(.system(size: 10, weight: .bold))
                    Text(tr("اقتراح")).font(AZFont.ui(10.5, .semibold))
                }
                .foregroundColor(Ink.muted)
                .padding(.horizontal, 10).padding(.vertical, 4)
                .background(Capsule().fill(Ink.wash(0.07)))
                .contentShape(Capsule())
            }
            .buttonStyle(.plain).fixedSize().help(tr("ابعت اقتراحك على الإيميل"))
            Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.85)) { state.open = true } } label: {
                HStack(spacing: 5) {
                    Image(systemName: "person.badge.plus").font(.system(size: 10, weight: .bold))
                    Text(tr("شارك الأداة")).font(AZFont.ui(10.5, .semibold))
                }
                .foregroundColor(Ink.accent)
                .padding(.horizontal, 10).padding(.vertical, 4)
                .background(Capsule().fill(Ink.accent.opacity(0.13)))
                .overlay(Capsule().strokeBorder(Ink.accent.opacity(0.4), lineWidth: 0.6))
                .contentShape(Capsule())
            }
            .buttonStyle(.plain).fixedSize()
            }
        }
    }

    private func chip(_ title: String, _ icon: String, _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Label(title, systemImage: icon).font(AZFont.ui(10.5, .semibold)).foregroundColor(Ink.onAccent)
                .padding(.horizontal, 9).padding(.vertical, 4)
                .background(Capsule().fill(Ink.accentGradient)).contentShape(Capsule())
        }
        .buttonStyle(.plain).fixedSize()
    }
}
