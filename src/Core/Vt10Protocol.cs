// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;

namespace Vt10;

/// <summary>
/// Port-mapped IC10 serial protocol (<c>put</c>/<c>putd</c>/<c>get</c>/<c>getd</c>) and
/// <c>l</c>/<c>s</c> logic register bridge for <see cref="Vt10TerminalState"/>.
/// </summary>
public static class Vt10Protocol {
	public const int PortPrint = 0;
	public const int PortPrintLn = 1;
	public const int PortPrintNum = 2;
	public const int PortSetPrec = 3;
	public const int PortCursor = 4;
	public const int PortColour = 5;
	public const int PortBar = 6;
	public const int PortBarWidth = 7;
	public const int PortClear = 8;
	public const int PortClrRow = 9;
	public const int PortSoftKeyFirst = 10;
	public const int PortSoftKeyLast = 15;
	public const int PortAck = 16;

	public const int PortRxValue = 20;
	public const int PortRxType = 21;
	public const int PortRxSeq = 22;
	public const int PortRxArg = 23;
	public const int PortRxHash = 24;
	public const int PortRxChunkCount = 25;
	public const int PortRxChunkFirst = 26;
	public const int PortRxChunkLast = 35;
	public const int PortCols = 36;
	public const int PortRows = 37;

	/// <summary>Executes an IC10 <c>put</c>/<c>putd</c> write to a VT10 TX port (<c>0..16</c>).</summary>
	public static void WritePort(Vt10TerminalState state, int port, double value) {
		if (state == null) {
			return;
		}

		if (port >= PortSoftKeyFirst && port <= PortSoftKeyLast) {
			WriteSoftKeyPort(state, port - PortSoftKeyFirst + 1, value);
			return;
		}

		if (port <= PortColour) {
			WriteTextOrStylePort(state, port, value);
			return;
		}

		WriteControlPort(state, port, value);
	}

	private static void WriteTextOrStylePort(Vt10TerminalState state, int port, double value) {
		switch (port) {
			case PortPrint:
				if (Vt10StringTable.TryResolve(value, out string printText)) {
					state.WriteText(printText, appendNewline: false);
				}
				break;
			case PortPrintLn:
				WritePrintLine(state, value);
				break;
			case PortPrintNum:
				state.WriteNumber(value);
				break;
			case PortSetPrec:
				state.SetPrecision(SafeInt(value));
				break;
			case PortCursor:
				state.SetCursor(SafeInt(value));
				break;
			case PortColour:
				state.SetColour(SafeInt(value));
				break;
		}
	}

	private static void WriteControlPort(Vt10TerminalState state, int port, double value) {
		switch (port) {
			case PortBar:
				state.WriteBar(value);
				break;
			case PortBarWidth:
				state.SetBarWidth(SafeInt(value));
				break;
			case PortClear:
				state.Clear();
				break;
			case PortClrRow:
				state.ClearRow(SafeInt(value));
				break;
			case PortAck:
				state.AcknowledgeEvent();
				break;
		}
	}

	/// <summary>Executes an IC10 <c>get</c>/<c>getd</c> read from a VT10 RX/capability port (<c>20..37</c>).</summary>
	public static double ReadPort(Vt10TerminalState state, int port) {
		if (state == null) {
			return 0.0;
		}

		if (port >= PortRxChunkFirst && port <= PortRxChunkLast) {
			return state.ReadRxChunk(port - PortRxChunkFirst);
		}

		return port switch {
			PortRxValue => state.ReadRxValue(),
			PortRxType => state.ReadRxType(),
			PortRxSeq => state.ReadRxSequence(),
			PortRxArg => state.ReadRxNumericArg(),
			PortRxHash => state.ReadRxCommandHash(),
			PortRxChunkCount => state.ReadRxChunkCount(),
			PortCols => state.Cols,
			PortRows => state.Rows,
			_ => 0.0
		};
	}

	/// <summary>Handles a shorthand logic-write to <c>Setting</c> (<c>PRINTLN</c>), <c>ClearMemory</c>, or <c>Activate</c>.</summary>
	public static void WriteLogicSetting(Vt10TerminalState state, double value) =>
		WritePort(state, PortPrintLn, value);

	/// <summary>Clears the terminal when a non-zero value is written to <c>ClearMemory</c>.</summary>
	public static void WriteLogicClearMemory(Vt10TerminalState state, double value) {
		if (state != null && !double.IsNaN(value) && value != 0.0) {
			state.Clear();
		}
	}

	/// <summary>Acknowledges the current RX event when <c>0</c> is written to <c>Activate</c>.</summary>
	public static void WriteLogicActivate(Vt10TerminalState state, double value) {
		if (state != null && !double.IsNaN(value) && value == 0.0) {
			state.AcknowledgeEvent();
		}
	}

	private static void WritePrintLine(Vt10TerminalState state, double value) {
		if (Vt10StringTable.TryResolve(value, out string text)) {
			state.WriteText(text, appendNewline: true);
		} else if (!double.IsNaN(value) && value == 0.0) {
			state.WriteText(string.Empty, appendNewline: true);
		}
	}

	private static void WriteSoftKeyPort(Vt10TerminalState state, int keyNumber, double value) {
		if (double.IsNaN(value) || value == 0.0 || !Vt10StringTable.TryResolve(value, out string label)) {
			state.SetSoftKey(keyNumber, string.Empty);
		} else {
			state.SetSoftKey(keyNumber, label);
		}
	}

	private static int SafeInt(double value) {
		if (double.IsNaN(value) || double.IsInfinity(value)) {
			return 0;
		}
		if (value > int.MaxValue) return int.MaxValue;
		if (value < int.MinValue) return int.MinValue;
		return (int)Math.Truncate(value);
	}
}
