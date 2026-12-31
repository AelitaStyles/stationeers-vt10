# VT10

Standalone serial terminal boards for Stationeers, driven directly from IC10 via port-mapped `put`/`get`/`clr` instructions and variable-length `STR("...")` literals.

Works completely standalone on vanilla Computers and Consoles (1x1, 1x2, 2x1, Large Console, Modular Console) with no external mod dependencies beyond BepInEx and StationeersLaunchPad.

## Hardware

Craft both boards at a Tier 1 Electronics Printer:

- **Motherboard (VT10)** (`MotherboardVT10`): Slots into vanilla Computers. Provides a 40x14 monochrome serial terminal, 6 clickable soft-keys (`F1`-`F6`), a `CMD` input prompt, and a header `CLR` button.
- **Circuitboard (VT08)** (`CircuitboardVT08`): Slots into vanilla, Large, and Modular Consoles. Provides a compact 32x10 monochrome serial terminal, 6 clickable soft-keys (`F1`-`F6`), and a header `CLR` button.

## Variable-Length `STR("...")`

- Strings of 6 characters or fewer run vanilla `ProgrammableChip.PackAscii6` untouched so vanilla LEDs, chips, and saves remain unaffected; `\n`, `\t`, and `\\` are unescaped consistently when resolved by VT10/VT08 terminals.
- Strings of 7 to 256 ASCII characters unescape `\n`, `\t`, and `\\`, intern deterministically into `Vt10StringTable` with a collision-checked 32-bit FNV-1a handle, and encode into an exact IEEE-754 integer tag disjoint from 48-bit vanilla packing. Note: `#` starts an IC10 comment even inside `STR("...")` and cannot appear inside string literals.

## IC10 Port Map

### TX Ports (`put d0 port value` / `putd id port value`)

- `0` (`PRINT`): Write text at cursor (wraps and scrolls).
- `1` (`PRINTLN`): Write text plus newline (`0` writes a blank line).
- `2` (`PRINT_NUM`): Format number using current precision.
- `3` (`SET_PREC`): Decimal precision (`0..4`, or `-1` auto; default `1`).
- `4` (`CURSOR`): Move cursor to `row * 100 + col` (`0` = home).
- `5` (`COLOUR`): `0` default, `1` bright, `2` muted, `3` green, `4` amber, `5` red, `6` cyan, `7` white (`+10` inverse).
- `6` (`BAR`): Horizontal ASCII progress bar `[######......]` for `0..1`.
- `7` (`BAR_WIDTH`): Bar width `4..36` (default `12`).
- `8` (`CLEAR`): Clear screen and home cursor (`clr d0` / `clrd id` also clears).
- `9` (`CLR_ROW`): Clear row `0..Rows-1` and move cursor to `(row, 0)`.
- `10..15` (`SOFTKEY_1..6`): Set soft-key `F1..F6` label (max 10 chars; `0` hides button).
- `16` (`ACK`): Acknowledge current RX event and pop next queued event.

### RX & Capability Ports (`get r0 d0 port` / `getd r0 id port`)

- `20`: Last event value (`1..6` soft-key, `HASH("first_word")` for command, `0` idle).
- `21`: Event type (`0` idle, `1` soft-key, `2` command).
- `22`: Monotonic event sequence counter.
- `23`: Parsed numeric argument from command line (e.g. `temp 293.15` -> `293.15`).
- `24`: `HASH("first_word")` of last submitted command.
- `25`: Count of raw packed 6-byte ASCII chunks (`0..10`).
- `26..35`: Packed 6-byte big-endian ASCII chunks of last command.
- `36`: Screen column count (`40` on VT10, `32` on VT08).
- `37`: Screen row count (`14` on VT10, `10` on VT08).

### Logic Shorthand (`l` / `s` on hosting Computer or Console)

- Read: `Setting` (port 20), `Mode` (port 21), `Activate` (port 22).
- Write: `Setting` (`PRINTLN`), `ClearMemory` (non-zero clears), `Activate` (`0` acknowledges RX event).

## Building & Testing

```bash
./build.sh --no-deploy
dotnet test tests/Vt10.Tests.csproj -c Release
```
