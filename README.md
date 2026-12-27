<div align="center">
  <img src="src/assets/orion/Lest-Katana.png" width="120" alt="Lest — pixel-art katana cutting a RAM module">

  <h1>Lest</h1>
  <p><strong>Less ballast. More room to play.</strong></p>
  <p><a href="https://github.com/AuguX32/Lest/releases/latest">Download for Windows</a> · <a href="TESTS.md">Test report</a></p>
</div>

Lest is a lightweight Windows utility that helps make room for a game by managing background applications. It watches for Steam game launches, applies your chosen rules, and stays discreet in the notification area when you're not using it.

<div align="center">
  <img src="src/assets/orion/Lest-Katana.gif" width="230" alt="Lest's animated pixel-art memory release">
  <p><em>The katana animation celebrates a successful release.</em></p>
</div>

## Features

- **Automatic Steam detection** — an event-driven Win32 watcher, without loading the WPF interface at idle.
- **You're in control** — choose Keep, Ask or Close for applications, and review the memory overview before releasing memory manually.
- **Simulate, then release** — *Simulate* closes nothing and shows three columns side by side: apps that would be closed, asked about and kept, with the memory at stake. *Free up now* really does it, with the same rules.
- **Discreet by design** — optional working-set trimming for retained apps; restores their memory priority after the game ends.
- **Startup management** — view and manage supported Windows startup entries.
- **36 languages** — follows the Windows language, falls back to English, or choose one in Settings. Right-to-left layout for Arabic, Hebrew and Persian. Everything is local; only the language in use is read.
- **Three icon styles** — Katana (default), Lift and Orion. Pixel-art animation plays after a successful release.

## Get started

1. Download `Lest.exe` from [Releases](https://github.com/AuguX32/Lest/releases/latest).
2. Requirements: Windows x64, Steam for automatic game detection, and the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (x64). This build is framework-dependent, not a standalone runtime bundle.
3. Keep the executable in a folder you choose and launch it. Configure your rules before starting a game. Lest can be opened from the system tray; there you can also quit it.

> **Important:** Lest can close applications, including automatic closures according to your rules and forced termination of some background processes. Save your work first; keep sync clients and essential programs running. Memory trimming is not a guarantee of higher FPS or lower memory commit. The provided executable is unsigned; verify its checksum or build from source if you prefer.

## Build from source

Install the .NET 8 SDK on Windows, then run:

```powershell
dotnet publish src/Lest.csproj -c Release -p:PublishSingleFile=true -o dist
```

The compiled `dist/Lest.exe` is the application. No installer is required. Build and runtime configuration are in `src/Lest.csproj`.

## Tests and performance

The [development test report](TESTS.md) covers the 36 languages, five isolated closing scenarios with disposable processes and a simulated Steam launch, icon checks and idle memory. On the development PC the 3.1 watcher used about **1.1 MB private** and **5.8 MB working set**, the same as 3.0.0 within 0.1 MB. These are measurements from one machine. Real Steam gameplay, real-world application closure and high-DPI displays have not been validated.

### Translations

Each language is one file in `src/langues`, one `key = text` line per string. Keep the `{0}` placeholders and the `tray.*` lines first, add new codes to `Lang.cs` and `LangUi.cs`, then run `python tests/langues.py`. Translations other than French and English have not been reviewed by native speakers; [TESTS.md](TESTS.md) lists which need review first.

The `tests/` scripts are developer test fixtures. They require a separate Debug build with test hooks, disposable processes and isolated settings. Do not execute them against the normal release or a real working session.

## En français

Lest libère de la place en mémoire avant de jouer. Il détecte le lancement d'un jeu Steam et applique des règles **Garder / Demander / Fermer** configurables. **Simuler** montre côte à côte ce qui serait fermé, demandé ou gardé, sans rien fermer ; **Libérer maintenant** le fait vraiment, avec les mêmes règles. Au repos, le veilleur reste dans la zone de notification. Pense à enregistrer tes documents avant toute libération et à protéger les applications importantes ; le gain de FPS n'est pas garanti.

## Credits

Created by **AuguX32**, developed with Claude Code, with original icon and sprite designs by Orion.
