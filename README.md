# Crimson Reliquary

> **Play directly in your browser**: https://51193.github.io/crimson-reliquary/

A **3D Gothic Match-3 Horde Roguelike** built with **Godot 4.8 (.NET 10)** and powered by the [Origo](https://github.com/51193/origo) deterministic runtime kernel.

Unseal the velvet-draped reliquary in a moonlit Gothic study, trigger sequential cascade chains on the 3D gem board, drive your hunter & cathedral mercenaries across a 360° horde plaza, interrupt Boss Blood Rituals, evolve Vampire-Survivors-style super weapons in the Black Market, and climb **Blood-Moon Ascension A0–A15** or compete in the **Daily Blood-Moon Challenge**.

---

## Core Features

- **3D Tactile Match-3 + Sequential Cascade Engine**: Physical drag-swap, 0.36s input buffering, golden idle hints, Line/Bomb/Color-Bomb chain reactions, and full mouse + touch browser support.
- **Bidirectional Board ↔ Boss Counterplay**: Chapter Bosses channel **Blood Rituals** on highlighted board rows — match inside the glowing row before the timer expires to **shatter the ritual, stun the Boss for 3.2s, and deal massive burst damage**.
- **Deep Roguelike Builds**:
  - **3 Starter Hunter Classes**: *Silver Hunter* (Crit Crossbow), *Crimson Reaper* (Blood Scythe + Sanctum HP + Knockback), *Arcane Alchemist* (Holy Water + Special Gem Boost + Opening Line Gem).
  - **47 Hextech-Style Augments** across Silver / Gold / Prismatic tiers with prerequisite trees and active skills.
  - **8 Weapons + Super-Weapon Evolutions** (pair matching Weapons & Relics in the 3D Black Market chest — highlighted with `EVOLVES!` badges and inspectable anytime via `Tab`).
  - **4 Cathedral Mercenaries** with color-coded Gem Synergy energy tethers + Amethyst full-squad bursts.
- **Daily Blood-Moon Challenge & 12 Persistent Feats**: Deterministic UTC daily seed & curated rule modifiers with one-click shareable build reports (`Copy Build`) for itch.io community leaderboards.
- **Procedural 3-Layer Adaptive Audio**: Zero external audio files — stereo physical-modeling SFX + 3 seamless 24-second Baroque Gothic BGM tracks (Study/Shop, Combat, Boss/Crisis) with smooth crossfading and Master/SFX/Music sliders.
- **Instant Save/Load Anywhere**: Powered by Origo's deterministic SND state persistence (IndexedDB on WebAssembly, local user dir on Desktop).

---

## Controls

| Action | Control |
|---|---|
| Swap Gems | Click-then-click or Drag (Mouse / Touch) |
| Build & Evolution Codex | `Tab` or top-bar `Build` button |
| Cast Active Skills | `Q` / `W` / `E` or Right-Click on board |
| Pause & Volume Sliders | `Esc` / `P` |
| Fullscreen | `F11` or top-bar `Fullscreen` button |

---

## Building from Source

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.405` per `global.json`)
- For WebAssembly export: `dotnet workload install wasm-tools`

### Quick Start
```bash
# 1. Fetch pinned Origo 0.2.0-preview.1 NuGet packages from GitHub Releases
bash scripts/fetch-origo-packages.sh

# 2. Run deterministic logic & balance test suite
dotnet test tests/CrimsonReliquary.Logic.Tests/CrimsonReliquary.Logic.Tests.csproj

# 3. Launch Desktop 3D build (auto-downloads Godot 4.8.0)
bash scripts/run-desktop.sh

# 4. Build itch.io HTML5 WebAssembly zip (dist/crimson-reliquary-web.zip)
bash scripts/build-web.sh
```

---

## Architecture

- `src/CrimsonReliquary.Logic/` — Engine-agnostic deterministic game rules, SND strategies, `[SndDataModel]` records, balance invariants, classes, daily runs, and feats (consumes `Origo.Core` NuGet).
- `src/CrimsonReliquary/` — Godot 4.8.0 3D presentation, shaders, procedural audio, diegetic study menu, HUD, and 3D shop (consumes `Origo.GodotAdapter` NuGet).
- `src/CrimsonReliquary/CrimsonReliquary.Web/` — Single-threaded `2dog` WebAssembly host for itch.io HTML5 deployment.
- `tests/CrimsonReliquary.Logic.Tests/` — xUnit v3 unit, balance regression, and full `OrigoHost` save/load integration tests (consumes `Origo.Testing` NuGet).

Built with [Origo](https://github.com/51193/origo). Licensed under [MIT](LICENSE).
