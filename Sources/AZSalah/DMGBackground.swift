import SwiftUI

/// `--dmg-bg <file.png>`: the install window picture inside the DMG (600×400 pt, drawn at 2×).
/// Light on purpose: Finder draws the icon names in dark text over a window picture.
enum DMGBackground {
    @MainActor static func render(to url: URL, scale: CGFloat) {
        let view = ZStack {
            LinearGradient(colors: [Color(hex: 0xF7F9FF), Color(hex: 0xDFE7FF)], startPoint: .top, endPoint: .bottom)
            VStack(spacing: 5) {
                Text(verbatim: "اسحب «إتقان» على فولدر Applications").font(.system(size: 20, weight: .bold, design: .rounded)).foregroundColor(AZ.navy)
                Text(verbatim: "Drag AZ Itqan onto Applications").font(.system(size: 13, weight: .medium, design: .rounded)).foregroundColor(AZ.royal)
            }
            .position(x: 300, y: 62)
            // arrow from the app (right) to Applications (left)
            Image(systemName: "arrow.left").font(.system(size: 46, weight: .bold)).foregroundColor(AZ.royal.opacity(0.75))
                .position(x: 300, y: 190)
            VStack(spacing: 3) {
                Text(verbatim: "أول مرة لو الماك منعها · First time, if macOS blocks it")
                Text(verbatim: "System Settings → Privacy & Security → Open Anyway").fontWeight(.bold)
            }
            .font(.system(size: 11, weight: .medium, design: .rounded)).foregroundColor(AZ.navy.opacity(0.7))
            .position(x: 300, y: 335)
        }
        .frame(width: 600, height: 400)
        let r = ImageRenderer(content: view); r.scale = scale
        if let img = r.nsImage, let d = StoryExport.png(img) { try? d.write(to: url) }
    }
}
