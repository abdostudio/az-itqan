import AppKit

/// If the app runs from Downloads or any other folder, offer once to move it into /Applications,
/// so deleting that folder never deletes the app (and Spotlight shows a single copy).
enum MoveToApplications {
    private static let dest = URL(fileURLWithPath: "/Applications/AZ Itqan.app")

    @MainActor static func offerIfNeeded() {
        guard let here = originalBundleURL() else { return }
        let path = here.standardizedFileURL.path
        let translocated = Bundle.main.bundleURL.path.contains("/AppTranslocation/")

        // Already in Applications but macOS still runs a hidden read-only copy (updates would fail):
        // remove the download mark and reopen the real app. Tried at most once an hour (no loops).
        if translocated && path.hasPrefix("/Applications/") {
            let last = UserDefaults.standard.double(forKey: "translocation.fixed")
            guard Date().timeIntervalSince1970 - last > 3600 else { return }
            UserDefaults.standard.set(Date().timeIntervalSince1970, forKey: "translocation.fixed")
            releaseFromQuarantine(here)
            relaunch(here)
            return
        }
        // Opened straight from the DMG: ask to drag it to Applications first.
        if (try? here.resourceValues(forKeys: [.volumeIsReadOnlyKey]).volumeIsReadOnly) == true, path.hasPrefix("/Volumes/") {
            NSApp.activate(ignoringOtherApps: true)
            let a = NSAlert()
            a.messageText = tr("اسحب إتقان على Applications الأول")
            a.informativeText = tr("اسحب أيقونة «AZ Itqan» على فولدر Applications في الشباك، وافتحها من هناك… عشان التحديثات تنزل لوحدها.")
            a.addButton(withTitle: tr("تمام"))
            if let icon = NSApp.applicationIconImage { a.icon = icon }
            a.runModal()
            NSWorkspace.shared.open(here.deletingLastPathComponent())
            NSApp.terminate(nil)
            return
        }
        if path.hasPrefix("/Applications/") || path.contains("/.build/") || path.contains("/AZ-Salah/dist/") { return }
        let askedKey = "moveToApps.declined.\(path)"
        if UserDefaults.standard.bool(forKey: askedKey) { return }

        NSApp.activate(ignoringOtherApps: true)
        let a = NSAlert()
        a.messageText = tr("انقل إتقان لفولدر Applications؟")
        a.informativeText = tr("إتقان شغّالة دلوقتي من فولدر تاني. لو نقلناها لـ Applications، مش هتتمسح لو الفولدر ده اتمسح، والتحديثات هتنزل مكانها على طول.")
        a.addButton(withTitle: tr("انقلها"))
        a.addButton(withTitle: tr("مش دلوقتي"))
        if let icon = NSApp.applicationIconImage { a.icon = icon }
        guard a.runModal() == .alertFirstButtonReturn else {
            UserDefaults.standard.set(true, forKey: askedKey)
            return
        }
        move(from: here)
    }

    @MainActor private static func move(from src: URL) {
        let fm = FileManager.default
        do {
            if fm.fileExists(atPath: dest.path) { try fm.trashItem(at: dest, resultingItemURL: nil) }
            try fm.copyItem(at: src, to: dest)
        } catch {
            let a = NSAlert()
            a.messageText = tr("ماقدرتش أنقلها لوحدي")
            a.informativeText = tr("اسحب «AZ Itqan» بإيدك على فولدر Applications، وافتحها من هناك.")
            a.runModal()
            NSWorkspace.shared.activateFileViewerSelecting([src])
            return
        }
        // The old copy goes to the Trash (recoverable), then the app reopens from /Applications.
        try? fm.trashItem(at: src, resultingItemURL: nil)
        releaseFromQuarantine(dest)
        LockLog.write("moved to /Applications from \(src.path)")
        relaunch(dest)
    }

    /// The copied app keeps the "downloaded from the internet" mark, which makes macOS run it from a
    /// hidden read-only place and blocks updates. The user already approved this app, so drop the mark.
    private static func releaseFromQuarantine(_ app: URL) {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/xattr")
        p.arguments = ["-dr", "com.apple.quarantine", app.path]
        try? p.run()
        p.waitUntilExit()
    }

    @MainActor private static func relaunch(_ app: URL) {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/open")
        p.arguments = ["-n", app.path]
        try? p.run()
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.3) { NSApp.terminate(nil) }
    }

    /// Where the bundle really is. Apps opened from Downloads may run from a hidden "translocated" copy;
    /// the Security framework can tell us the original path.
    private static func originalBundleURL() -> URL? {
        let url = Bundle.main.bundleURL
        guard url.path.contains("/AppTranslocation/") else { return url }
        typealias Fn = @convention(c) (CFURL, UnsafeMutablePointer<Unmanaged<CFError>?>?) -> Unmanaged<CFURL>?
        guard let h = dlopen("/System/Library/Frameworks/Security.framework/Security", RTLD_LAZY),
              let sym = dlsym(h, "SecTranslocateCreateOriginalPathForURL") else { return nil }
        let f = unsafeBitCast(sym, to: Fn.self)
        return f(url as CFURL, nil)?.takeRetainedValue() as URL?
    }
}
