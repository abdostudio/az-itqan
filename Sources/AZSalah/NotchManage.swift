import SwiftUI
import AppKit

/// Which tab of the open island is showing its own setup, if any. The island stays open while it is,
/// so typing a name isn't lost to a drifting pointer; a click anywhere else closes it.
final class NotchManage: ObservableObject {
    static let shared = NotchManage()
    @Published var tab: Int?

    func open(_ t: Int) { withAnimation(.spring(response: 0.36, dampingFraction: 0.84)) { tab = t } }
    func close() { withAnimation(.spring(response: 0.36, dampingFraction: 0.84)) { tab = nil } }
}

/// The labelled way into a tab's setup.
struct ManageButton: View {
    let tab: Int

    var body: some View {
        Button { NotchManage.shared.open(tab) } label: {
            HStack(spacing: 4) {
                Image(systemName: "slider.horizontal.3").font(.system(size: 10, weight: .bold))
                Text(tr("إعداد")).font(AZFont.ui(10.5, .semibold))
            }
            .foregroundColor(IslandTheme.section(tab))
            .padding(.horizontal, 10).padding(.vertical, 4)
            .background(Capsule().fill(IslandTheme.section(tab).opacity(0.14)))
            .overlay(Capsule().strokeBorder(IslandTheme.section(tab).opacity(0.4), lineWidth: 0.6))
            .contentShape(Capsule())
        }
        .buttonStyle(.plain)
    }
}

struct ManageHeader: View {
    let tab: Int
    let title: String

    var body: some View {
        HStack(spacing: 8) {
            Image(systemName: "slider.horizontal.3").font(.system(size: 12, weight: .bold)).foregroundColor(IslandTheme.section(tab))
            Text(title).font(AZFont.ui(13, .semibold))
            Spacer(minLength: 0)
            Button { NotchManage.shared.close() } label: {
                Text(tr("تم ✓")).font(AZFont.ui(11, .bold)).foregroundColor(Ink.onAccent)
                    .padding(.horizontal, 14).padding(.vertical, 4)
                    .background(Capsule().fill(Ink.accentGradient))
            }.buttonStyle(.plain)
        }
        .padding(.horizontal, 4)
    }
}

/// An on/off choice as a chip.
struct ManageChip: View {
    let title: String
    let on: Bool
    let tint: Color
    let action: () -> Void

    var body: some View {
        Button { withAnimation(.spring(response: 0.28, dampingFraction: 0.75)) { action() } } label: {
            HStack(spacing: 5) {
                Image(systemName: on ? "checkmark.circle.fill" : "circle").font(.system(size: 11, weight: .semibold))
                Text(title).font(AZFont.ui(10.5, on ? .bold : .medium)).lineLimit(1).minimumScaleFactor(0.75)
            }
            .foregroundColor(on ? Ink.onAccent : Ink.muted)
            .frame(maxWidth: .infinity).padding(.vertical, 6).padding(.horizontal, 6)
            .background(Capsule().fill(on ? tint : Ink.wash(0.07)))
            .contentShape(Capsule())
        }
        .buttonStyle(.plain)
    }
}

/// Takes back a «done» tapped by mistake.
struct UndoLink: View {
    let action: () -> Void
    var body: some View {
        Button { withAnimation(.spring(response: 0.3, dampingFraction: 0.8)) { action() } } label: {
            Label(tr("تراجع"), systemImage: "arrow.uturn.backward").font(AZFont.ui(10.5, .semibold))
                .foregroundColor(Ink.muted).padding(.horizontal, 9).padding(.vertical, 4)
                .background(Capsule().fill(Ink.wash(0.07))).contentShape(Capsule())
        }
        .buttonStyle(.plain).fixedSize()
    }
}

final class Armed: ObservableObject { @Published var on = false }

/// «ابدأ من الأول»: asks for a second tap, so nothing is wiped by accident.
struct ResetLink: View {
    let action: () -> Void
    @StateObject private var armed = Armed()

    var body: some View {
        Button {
            if armed.on {
                withAnimation(.spring(response: 0.3, dampingFraction: 0.8)) { action() }
                armed.on = false
            } else {
                armed.on = true
                DispatchQueue.main.asyncAfter(deadline: .now() + 3) { [weak armed] in armed?.on = false }
            }
        } label: {
            Label(armed.on ? tr("اضغط تاني للتأكيد") : tr("ابدأ من الأول"), systemImage: "trash")
                .font(AZFont.ui(10, .medium))
                .foregroundColor(armed.on ? Color(hex: 0xE5484D) : Ink.muted)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain).fixedSize()
    }
}
