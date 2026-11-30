import Foundation

/// `--export <dir>`: writes the shared content as JSON for the Windows version (and later mobile),
/// so adhkar, du'as, cities and translations are written once, here.
enum ContentExport {
    static func msg(_ m: Msg) -> [String: Any] { ["text": m.text, "source": m.source ?? ""] }
    static func line(_ l: DhikrDrop.Line) -> [String: Any] { ["phrases": l.phrases, "times": l.times, "counts": l.counts ?? [], "badge": l.badge ?? ""] }

    static func run(to dir: URL) {
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        var prayers: [String: [[String: Any]]] = [:]
        for (p, list) in Motivation.byPrayer { prayers[p.rawValue] = list.map(msg) }
        var heads: [String: [String]] = [:]
        for (p, list) in Motivation.headlines { heads[p.rawValue] = list }
        var morning: [[String: Any]] = [], evening: [[String: Any]] = []
        for (k, out) in [(MorningEvening.Kind.morning, 0), (.evening, 1)] {
            let l = MorningEvening.list(k).map { ["id": $0.id, "text": $0.text, "count": $0.count, "note": $0.note ?? ""] as [String: Any] }
            if out == 0 { morning = l } else { evening = l }
        }
        let content: [String: Any] = [
            "motivation": ["general": Motivation.general.map(msg), "byPrayer": prayers, "friday": Motivation.friday.map(msg),
                           "headlines": heads, "fridayHeadlines": Motivation.fridayHeadlines],
            "adhkar": ["reminders": Adhkar.reminders.map(msg), "dhikr": Adhkar.dhikr.map(msg), "duas": Adhkar.duas.map(msg), "tasbih": Adhkar.tasbih],
            "palestine": ["duas": Palestine.duas.map(msg), "items": Palestine.items.map(msg)],
            "ummah": ["duas": Ummah.duas.map(msg)],
            "postPrayer": ["core": PostPrayer.core.map(line), "extras": PostPrayer.extras.map(line),
                           "tahlil10": line(PostPrayer.tahlil10), "fajrDua": line(PostPrayer.fajrDua)],
            "morningEvening": ["morning": morning, "evening": evening],
            "rahim": ["hadith": RahimStore.hadith.map(msg), "ideas": RahimStore.ideas],
            "prayerGuide": PrayerGuide.tips.map { ["title": $0.title, "tip": $0.tip, "source": $0.source, "icon": $0.icon] },
            "buddy": ["messages": Buddy.messages, "motivation": Buddy.motivation],
            "shortSurahs": ShortSurahs.all.map { ["name": $0.name, "ayat": $0.ayat] },
            "hijriMonths": Hijri.monthNames,
        ]
        let cities = Cities.all.map { c -> [String: Any] in
            ["id": c.id, "name": c.name, "nameEn": CitiesEN.names[c.id] ?? c.name, "country": c.country,
             "countryEn": CitiesEN.countries[c.country] ?? c.country, "lat": c.lat, "lng": c.lng, "tz": c.tz, "method": c.method]
        }
        func write(_ obj: Any, _ name: String) {
            if let d = try? JSONSerialization.data(withJSONObject: obj, options: [.prettyPrinted, .sortedKeys]) {
                try? d.write(to: dir.appendingPathComponent(name)); print("wrote \(name)")
            }
        }
        write(content, "content.json")
        write(cities, "cities.json")
        write(L10n.en, "strings.en.json")
        write(L10n.sa, "strings.sa.json")
    }
}
