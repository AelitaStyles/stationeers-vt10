// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Stationeers.PrefabKit;

namespace Vt10;

/// <summary>
/// Registers the Stationpedia reference guide for <c>MotherboardVT10</c>, <c>CircuitboardVT08</c>,
/// port-mapped IC10 serial I/O, and variable-length <c>STR("...")</c> strings.
/// </summary>
internal static class Vt10StationpediaRegistrar {
	private const string GuideKey = "Vt10SerialTerminalsGuide";
	private const string GuideTitle = "VT10 & VT08 Serial Terminals";

	public static void Register() {
		PrefabStationpedia.RegisterGuide(
			GuideKey,
			GuideTitle,
			BuildBody,
			importantPage: true,
			sortPriority: 12
		);
	}

	private static string BuildBody() =>
		"{HEADER:Hardware}\n" +
		"Craft either board at a Tier 1 Electronics Printer:\n" +
		"- {THING:MotherboardVT10} (40x14 serial terminal, 6 soft-keys F1-F6, CMD prompt, fits Computers).\n" +
		"- {THING:CircuitboardVT08} (32x10 serial terminal, 6 soft-keys F1-F6, fits vanilla, Large, and Modular Consoles).\n\n" +
		"{HEADER:Variable-Length STR(\"...\")}\n" +
		"Strings of 6 characters or fewer use vanilla 48-bit ASCII packing unchanged. Longer ASCII literals up to 256 characters are interned automatically for terminal output. Escape sequences \\n (newline), \\t (tab), and \\\\ (backslash) work consistently for both short and long strings. Note: # starts an IC10 comment even inside STR(\"...\") and cannot appear inside string literals.\n\n" +
		"{HEADER:TX Ports (put d0 port value / putd id port value)}\n" +
		"0  PRINT      Write text at cursor (wraps and scrolls).\n" +
		"1  PRINTLN    Write text plus newline (0 writes a blank line).\n" +
		"2  PRINT_NUM  Write formatted number using current precision.\n" +
		"3  SET_PREC   Decimal precision: 0..4, or -1 for auto (default 1).\n" +
		"4  CURSOR     Move cursor to row*100 + col (0 = home).\n" +
		"5  COLOUR     0 default, 1 bright, 2 muted, 3 green, 4 amber, 5 red, 6 cyan, 7 white (+10 inverse).\n" +
		"6  BAR        Write horizontal bar [######......] for ratio 0..1.\n" +
		"7  BAR_WIDTH  Set progress bar width 4..36 (default 12).\n" +
		"8  CLEAR      Clear screen and home cursor (clr d0 also works).\n" +
		"9  CLR_ROW    Clear row 0..Rows-1 and place cursor at col 0.\n" +
		"10..15        Set soft-key F1..F6 label (max 10 chars; 0 hides key).\n" +
		"16 ACK        Acknowledge current RX event and pop next queued event.\n\n" +
		"{HEADER:RX & Capability Ports (get r0 d0 port / getd r0 id port)}\n" +
		"20 VALUE      1..6 for soft-key, HASH(first word) for command, 0 idle.\n" +
		"21 TYPE       0 idle, 1 soft-key, 2 command.\n" +
		"22 SEQ        Monotonic event sequence counter.\n" +
		"23 ARG        Parsed numeric argument from command (e.g. temp 293.15 -> 293.15).\n" +
		"24 HASH       HASH(\"first_word\") of last command.\n" +
		"25 CHUNKS     Count of raw 6-byte ASCII chunks in last command (0..10).\n" +
		"26..35        Raw packed 6-byte big-endian ASCII chunks of last command.\n" +
		"36 COLS       Screen columns (40 on VT10, 32 on VT08).\n" +
		"37 ROWS       Screen rows (14 on VT10, 10 on VT08).\n\n" +
		"{HEADER:Logic Shorthand (l / s on Computer or Console)}\n" +
		"Read:  Setting (port 20), Mode (port 21), Activate (port 22).\n" +
		"Write: Setting (PRINTLN), ClearMemory (non-zero clears), Activate (0 = ACK).\n\n" +
		"{HEADER:Example IC10 Airlock Monitor}\n" +
		"alias term d0\n" +
		"alias sens d1\n" +
		"clr term\n" +
		"put term 10 STR(\"CYCLE\")\n" +
		"loop:\n" +
		"put term 4 0\n" +
		"put term 1 STR(\"AIRLOCK STATUS\")\n" +
		"put term 0 STR(\"Press: \")\n" +
		"l r0 sens Pressure\n" +
		"put term 2 r0\n" +
		"put term 1 STR(\" kPa   \")\n" +
		"div r1 r0 101.325\n" +
		"put term 6 r1\n" +
		"l r2 term Setting\n" +
		"beq r2 1 cycle\n" +
		"yield\n" +
		"j loop\n" +
		"cycle:\n" +
		"put term 16 1\n" +
		"put term 4 300\n" +
		"put term 1 STR(\"CYCLING AIRLOCK...\")\n" +
		"yield\n" +
		"j loop";
}
