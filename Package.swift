// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "AZSalah",
    platforms: [.macOS(.v13)],
    dependencies: [
        // In-place auto updates (free, MIT). Updates are EdDSA-signed with a key kept in the owner's Keychain.
        .package(url: "https://github.com/sparkle-project/Sparkle", exact: "2.6.4"),
    ],
    targets: [
        .executableTarget(
            name: "AZSalah",
            dependencies: [.product(name: "Sparkle", package: "Sparkle")],
            path: "Sources/AZSalah",
            linkerSettings: [.unsafeFlags(["-Xlinker", "-rpath", "-Xlinker", "@executable_path/../Frameworks", "-Xlinker", "-rpath", "-Xlinker", "@executable_path"])]
        )
    ]
)
