# VT10: Agent Notes

## Overview
Standalone Stationeers mod providing two Tier 1 phosphor CRT serial terminal boards (`MotherboardVT10` and `CircuitboardVT08`), variable-length IC10 `STR("...")` interning, port-mapped `put`/`get`/`clr` I/O, and a public reflection-friendly soft-compat API (`Vt10Api`) for embedding VT10 inside third-party workstation mods such as Bureaucracy.

## Dependencies & Boundaries
- **Imported kits only:** `stationeers-modkit`, `stationeers-prefabkit`, `stationeers-uikit`, plus `LaunchPadBooster`.
- **Zero dependency** on `delightful-diegetics` or `bureaucracy`.

## Architecture
- `src/Core/` (pure C#, zero Unity dependencies, unit-tested in `tests/Vt10.Tests.csproj`):
  - `Vt10ThemePalette.cs`: theme enum and hex palette/attribute encoder.
  - `Vt10StringTable.cs`: thread-safe FNV-1a string interner (`7..256` ASCII chars, `\n`/`\t`/`\\` unescape, collision probing) and vanilla 1..6 byte `PackAscii6` decoder.
  - `Vt10TerminalState.cs` / `Vt10TerminalState.Serialization.cs`: lock-protected CRT grid, cursor, formatting, progress bars, soft-keys, RX queue, XML save payload, and RLE binary cells.
  - `Vt10Protocol.cs`: TX (`0..16`), RX/capability (`20..37`), and logic shorthand dispatcher.
  - `Vt10RichTextRenderer.cs`: run-length TMP rich-text renderer with `<mspace>` and `<noparse>` escaping.
- `src/Boards/`:
  - `IVt10TerminalHost.cs`, `Vt10HostRegistry.cs` (lock-free `ConcurrentDictionary` resolution for off-thread IC10 hooks), `ExternalVt10Host.cs`.
  - `Vt10Motherboard.cs` / `Vt10MotherboardSaveData.cs` (cloned from `MotherboardLogic`, Computers only, 40x14 + CMD prompt + header `CLR`; vanilla Laptops have no `DataCableNetwork` and cannot be addressed by IC10).
  - `Vt08Circuitboard.cs` / `Vt08CircuitboardSaveData.cs` (`ManagedCircuitboardHost` cloned from `CircuitboardGasDisplay`, 32x10 + header `CLR`, `blockConfigMode: true`).
- `src/Patches/`:
  - `PackAscii6Patches.cs`: Harmony prefix on `ProgrammableChip.PackAscii6` (leaves `<= 6` chars untouched on vanilla path).
  - `ComputerStackPatches.cs`: Harmony prefixes on `_PUT_Operation`, `_PUTD_Operation`, `_GET_Operation`, `_GETD_Operation`, `_CLR_Operation`, `_CLRD_Operation`, plus non-Console `Device` logic hooks (Consoles route `Vt08Circuitboard` via `ManagedCircuitboardHost` to avoid double-handling).
- `src/Networking/`: `Vt10Messages.cs`, `Vt10Network.cs` (`LaunchPadBooster` `Required`, `SameMinor`, `IJoinPrefixSerializer`, ~5 Hz throttled server->client snapshots, client->server input messages).
- `src/UI/`: `Vt10UiPalette.cs`, `Vt10ScreenView.cs`.
- `src/Prefabs/`: `Vt10PrefabRegistrar.cs`, `Vt10StationpediaRegistrar.cs`.
- `src/Api/`: `Vt10Api.cs` (`ApiVersion = 1`).

## Key Invariants
- **Mono `G15` String Handle Constraint:** Stationeers' Mono `double.ToString(CultureInfo.InvariantCulture)` uses 15 significant digits (`G15`), and `ProgrammableChip.DoubleValueVariable` parses with `NumberStyles.Number` (forbidding exponents). `Vt10StringTable.HandleTagValue` (`0x0001_5000_0000_0000UL`) keeps every `HandleTagValue | uint32` strictly below `10^15` (15 plain digits) while remaining completely disjoint from all 48-bit vanilla `PackAscii6` values (`<= 0x0000_7F7F_7F7F_7F7F`). Never bump the tag above `0x0003_8D7E_0000_0000UL`.
- **SaveData Registration:** Both `Vt10MotherboardSaveData` and `Vt08CircuitboardSaveData` must stay registered via `BoosterMod.AddSaveDataType<T>()` in `Awake()`.
- **Off-Thread Safety:** IC10 `put`/`get`/`clr` and logic callbacks run off-thread; `Vt10HostRegistry` must never invoke Unity `GetComponent`, and `Vt10TerminalState` must never touch Unity objects.
