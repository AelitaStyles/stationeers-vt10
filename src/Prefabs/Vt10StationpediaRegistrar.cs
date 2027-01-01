// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Text;
using Assets.Scripts.Objects;
using Stationeers.PrefabKit;

namespace Vt10;

/// <summary>
/// Registers the Stationpedia reference guide for <c>MotherboardVT10</c>, <c>CircuitboardVT08</c>,
/// port-mapped IC10 serial I/O, and variable-length <c>STR("...")</c> strings.
/// </summary>
internal static class Vt10StationpediaRegistrar {
	public const string GuideKey = "Vt10SerialTerminalsGuide";
	private const string GuideTitle = "Recatek VT Terminals";
	private const string PcMotherboardPrefabName = "MotherboardPC";
	private const string RosGuidePageKey = "BureaucracyGuidePage";

	public static void Register() {
		PrefabStationpedia.RegisterGuide(
			GuideKey,
			GuideTitle,
			BuildBody,
			importantPage: true,
			sortPriority: 12
		);
	}

	private static string BuildBody() {
		StringBuilder sb = new();
		sb.Append("Recatek built the ")
			.Append(PrefabStationpedia.ThingLink(Vt10PrefabRegistrar.Vt10PrefabName, Vt10PrefabRegistrar.Vt10DisplayName))
			.Append(" and ")
			.Append(PrefabStationpedia.ThingLink(Vt10PrefabRegistrar.Vt08PrefabName, Vt10PrefabRegistrar.Vt08DisplayName))
			.Append(" as low-cost, multipurpose terminal boards for two-way communication with their microprocessor series, competing against unofficial boards from rival manufacturers. Both share the same port-mapped serial protocol over standard data cabling for any ")
			.Append(PrefabStationpedia.ThingLink("ItemIntegratedCircuit10", "Integrated Circuit (IC10)"))
			.AppendLine("-compatible chip.");
		sb.AppendLine();
		AppendHardwareSection(sb);
		sb.AppendLine();
		AppendStringsAndProtocolSection(sb);
		sb.AppendLine();
		AppendExampleSection(sb);
		return sb.ToString().TrimEnd();
	}

	private static void AppendHardwareSection(StringBuilder sb) {
		sb.AppendLine("<b>Hardware</b>");
		sb.Append("- ").Append(PrefabStationpedia.ThingLink(Vt10PrefabRegistrar.Vt10PrefabName, Vt10PrefabRegistrar.Vt10DisplayName))
			.AppendLine(": 52x14 serial terminal for desktop Computers with six soft-keys (F1-F6) and a command prompt. Laptops have no data network and cannot be addressed by IC10.");
		sb.Append("- ").Append(PrefabStationpedia.ThingLink(Vt10PrefabRegistrar.Vt08PrefabName, Vt10PrefabRegistrar.Vt08DisplayName))
			.AppendLine(": 32x10 serial terminal for Consoles with six soft-keys (F1-F6).");
		if (Prefab.Find<Thing>(PcMotherboardPrefabName) != null) {
			sb.Append("- ").Append(PrefabStationpedia.ThingLink(PcMotherboardPrefabName, "PC Motherboard"))
				.Append(": Desktop Computers running rOS also host a 52x14 VT10 terminal ({LINK:")
				.Append(RosGuidePageKey)
				.AppendLine(";Recatek Workstations}).");
		}
	}

	private static void AppendStringsAndProtocolSection(StringBuilder sb) {
		sb.AppendLine("<b>Variable-Length STR(\"...\")</b>");
		sb.AppendLine("Strings up to 6 characters use standard 48-bit ASCII packing unchanged. Longer ASCII literals up to 256 characters work automatically on VT terminals. \\n, \\t, and \\\\ escapes work in both. # still starts an IC10 comment and cannot appear inside STR(\"...\").");
		sb.AppendLine();
		sb.AppendLine("<b>TX Ports (put d0 port value / putd id port value)</b>");
		sb.AppendLine("0  PRINT      Write text at cursor (wraps and scrolls).");
		sb.AppendLine("1  PRINTLN    Write text plus newline (0 writes a blank line).");
		sb.AppendLine("2  PRINT_NUM  Write formatted number using current precision.");
		sb.AppendLine("3  SET_PREC   Decimal precision: 0..4, or -1 for auto (default 1).");
		sb.AppendLine("4  CURSOR     Move cursor to row*100 + col (0 = home).");
		sb.AppendLine("5  COLOUR     0 default, 1 bright, 2 muted, 3 green, 4 amber, 5 red, 6 cyan, 7 white (+10 inverse).");
		sb.AppendLine("6  BAR        Write horizontal bar [######......] for ratio 0..1.");
		sb.AppendLine("7  BAR_WIDTH  Set progress bar width 4..36 (default 12).");
		sb.AppendLine("8  CLEAR      Clear screen and home cursor (clr d0 also works).");
		sb.AppendLine("9  CLR_ROW    Clear row 0..Rows-1 and place cursor at col 0.");
		sb.AppendLine("10..15        Set soft-key F1..F6 label (max 10 chars; 0 hides key).");
		sb.AppendLine("16 ACK        Acknowledge current RX event and pop next queued event.");
		sb.AppendLine();
		sb.AppendLine("<b>RX & Capability Ports (get r0 d0 port / getd r0 id port)</b>");
		sb.AppendLine("20 VALUE      1..6 for soft-key, HASH(first word) for command, 0 idle.");
		sb.AppendLine("21 TYPE       0 idle, 1 soft-key, 2 command.");
		sb.AppendLine("22 SEQ        Monotonic event sequence counter.");
		sb.AppendLine("23 ARG        Parsed numeric argument from command (e.g. temp 293.15 -> 293.15).");
		sb.AppendLine("24 HASH       HASH(\"first_word\") of last command.");
		sb.AppendLine("25 CHUNKS     Count of raw 6-byte ASCII chunks in last command (0..10).");
		sb.AppendLine("26..35        Raw packed 6-byte big-endian ASCII chunks of last command.");
		sb.AppendLine("36 COLS       Screen columns (52 on VT10, 32 on VT08).");
		sb.AppendLine("37 ROWS       Screen rows (14 on VT10, 10 on VT08).");
		sb.AppendLine();
		sb.AppendLine("<b>Logic Shorthand (l / s on Computer or Console)</b>");
		sb.AppendLine("Read:  Setting (port 20), Mode (port 21), Activate (port 22).");
		sb.AppendLine("Write: Setting (PRINTLN), ClearMemory (non-zero clears), Activate (0 = ACK).");
	}

	private static void AppendExampleSection(StringBuilder sb) {
		sb.AppendLine("<b>Example IC10 Airlock Monitor</b>");
		sb.AppendLine("alias term d0");
		sb.AppendLine("alias sens d1");
		sb.AppendLine("clr term");
		sb.AppendLine("put term 10 STR(\"CYCLE\")");
		sb.AppendLine("loop:");
		sb.AppendLine("put term 4 0");
		sb.AppendLine("put term 1 STR(\"AIRLOCK STATUS\")");
		sb.AppendLine("put term 0 STR(\"Press: \")");
		sb.AppendLine("l r0 sens Pressure");
		sb.AppendLine("put term 2 r0");
		sb.AppendLine("put term 1 STR(\" kPa   \")");
		sb.AppendLine("div r1 r0 101.325");
		sb.AppendLine("put term 6 r1");
		sb.AppendLine("l r2 term Setting");
		sb.AppendLine("beq r2 1 cycle");
		sb.AppendLine("yield");
		sb.AppendLine("j loop");
		sb.AppendLine("cycle:");
		sb.AppendLine("put term 16 1");
		sb.AppendLine("put term 4 300");
		sb.AppendLine("put term 1 STR(\"CYCLING AIRLOCK...\")");
		sb.AppendLine("yield");
		sb.AppendLine("j loop");
	}
}
