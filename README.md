# VT10

Standalone IC10 serial terminal boards for Stationeers using port-mapped `put`/`get`/`clr` I/O and variable-length `STR("...")` literals. Requires only BepInEx and StationeersLaunchPad.

## Hardware

Tier 1 Electronics Printer:

- **Motherboard (VT10)** (`MotherboardVT10`): Desktop Computers. 40x14 monochrome terminal, six soft-keys (`F1`-`F6`), command prompt, `CLR`.
- **Circuitboard (VT08)** (`CircuitboardVT08`): Standard, Large, and Modular Consoles. 32x10 monochrome terminal, six soft-keys (`F1`-`F6`), `CLR`.

Stationpedia reference is registered under `Recatek VT Terminals`.

## Variable-Length `STR("...")`

- `<= 6` chars: vanilla `ProgrammableChip.PackAscii6` unchanged; `\n`, `\t`, and `\\` unescape on terminal resolution.
- `7..256` ASCII chars: unescapes `\n`, `\t`, and `\\`, interns in `Vt10StringTable` with a collision-checked 32-bit FNV-1a handle, and encodes into an IEEE-754 integer tag (`0x0001_5000_0000_0000 | id`, disjoint from 48-bit vanilla packing and `< 10^15` for Mono `G15` round-tripping).
- `#` still begins an IC10 comment and cannot appear inside `STR("...")`.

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

### Logic Shorthand (`l` / `s` on host Computer or Console)

- Read: `Setting` (port 20), `Mode` (port 21), `Activate` (port 22).
- Write: `Setting` (`PRINTLN`), `ClearMemory` (non-zero clears), `Activate` (`0` = ACK).

## Building & Testing

```bash
./build.sh --no-deploy
dotnet test tests/Vt10.Tests.csproj -c Release
```
