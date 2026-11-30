import SwiftUI
import AppKit

/// Interface language. Arabic is the source text; English comes from `L10n.en`.
/// Switching language relaunches the app, so everything (including static lists) picks it up.
enum Lang {
    static let code: String = UserDefaults.standard.string(forKey: "language") ?? "ar"
    static var en: Bool { code == "en" }
    /// Arabic dialect for the app's own wording ("eg" or "sa"); read once, switching relaunches.
    static let dialect: String = UserDefaults.standard.string(forKey: "dialect") ?? "eg"
    static var saudi: Bool { dialect == "sa" }
    static var dir: LayoutDirection { en ? .leftToRight : .rightToLeft }
    static var locale: Locale { Locale(identifier: en ? "en_US" : "ar_EG") }
}

/// Translate a fixed Arabic phrase (English, or the Saudi wording when that dialect is chosen).
func tr(_ s: String) -> String { Lang.en ? (L10n.en[s] ?? s) : (Lang.saudi ? (L10n.saudi[s] ?? s) : s) }

/// Translate an Arabic phrase with `%@` slots, filled in order.
func trf(_ key: String, _ args: Any...) -> String {
    let fmt = Lang.en ? (L10n.en[key] ?? key) : (Lang.saudi ? (L10n.saudi[key] ?? key) : key)
    var out = ""
    var rest = Substring(fmt)
    var i = 0
    while let r = rest.range(of: "%@") {
        out += rest[..<r.lowerBound]
        if i < args.count { out += "\(args[i])" }
        i += 1
        rest = rest[r.upperBound...]
    }
    return out + rest
}

extension Lang {
    static func switchDialect(_ d: String) {
        guard d != Lang.dialect else { return }
        UserDefaults.standard.set(d, forKey: "dialect")
        relaunch()
    }
    static func relaunch() {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/open")
        p.arguments = ["-n", Bundle.main.bundlePath]
        try? p.run()
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.3) { NSApp.terminate(nil) }
    }

    /// Saves the choice and restarts the app so every screen and list uses it.
    static func switchTo(_ code: String) {
        guard code != Lang.code else { return }
        UserDefaults.standard.set(code, forKey: "language")
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/open")
        p.arguments = ["-n", Bundle.main.bundlePath]
        try? p.run()
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.3) { NSApp.terminate(nil) }
    }
}

extension View {
    /// AppKit text fields ignore SwiftUI's right-to-left layout, so Arabic typing and placeholders
    /// started on the left. Pin the field to LTR and align trailing → text sits on the right in Arabic.
    func rtlField() -> some View {
        multilineTextAlignment(Lang.en ? .leading : .trailing)
            .environment(\.layoutDirection, .leftToRight)
    }
}

extension L10n {
    /// Saudi wording (filled from L10nSA.swift when present).
    static var saudi: [String: String] { sa }
}
