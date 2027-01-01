// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Stationeers.ModKit;
using Xunit;

namespace Vt10.Tests;

public sealed class Vt10TerminalStateTests {
	[Fact]
	public void WriteText_WrapsAndScrollsCorrectly() {
		Vt10TerminalState term = new(8, 4);
		term.WriteText("12345678", appendNewline: true);
		term.WriteText("ROW2", appendNewline: true);
		term.WriteText("ROW3", appendNewline: true);
		term.WriteText("ROW4", appendNewline: true);
		term.WriteText("ROW5", appendNewline: false);

		Assert.Equal("ROW2    ", term.GetRowText(0));
		Assert.Equal("ROW3    ", term.GetRowText(1));
		Assert.Equal("ROW4    ", term.GetRowText(2));
		Assert.Equal("ROW5    ", term.GetRowText(3));
	}

	[Fact]
	public void CursorAndClearRow_PositionAndClearAsExpected() {
		Vt10TerminalState term = new(16, 6);
		term.SetCursor(204);
		term.WriteText("TEST", appendNewline: false);
		Assert.Equal("    TEST        ", term.GetRowText(2));

		term.ClearRow(2);
		Assert.Equal(2, term.CursorRow);
		Assert.Equal(0, term.CursorCol);
		Assert.Equal(new string(' ', 16), term.GetRowText(2));
	}

	[Fact]
	public void WriteNumber_RespectsPrecisionAndAvoidsScientificNoise() {
		Vt10TerminalState term = new(32, 4);
		term.SetPrecision(2);
		term.WriteNumber(293.156);
		Assert.StartsWith("293.16", term.GetRowText(0));

		term.Clear();
		term.SetPrecision(-1);
		term.WriteNumber(42.5000);
		Assert.StartsWith("42.5", term.GetRowText(0));

		term.Clear();
		term.SetPrecision(0);
		term.WriteNumber(-0.0);
		Assert.StartsWith("0 ", term.GetRowText(0));
	}

	[Fact]
	public void WriteBar_UsesBarWidthAndClampsRatio() {
		Vt10TerminalState term = new(32, 4);
		term.SetBarWidth(12);
		term.WriteBar(0.5);
		Assert.StartsWith("[#####.....]", term.GetRowText(0));

		term.Clear();
		term.SetBarWidth(6);
		term.WriteBar(1.8);
		Assert.StartsWith("[####]", term.GetRowText(0));
	}

	[Fact]
	public void ColourAndInverseAttributes_ApplyToWrittenCells() {
		Vt10TerminalState term = new(16, 4);
		term.SetColour(15); // Red + inverse
		term.WriteText("ALERT", appendNewline: false);

		byte attr = term.GetCellAttr(0, 0);
		Assert.True(Vt10ThemePalette.IsInverse(attr));
		Assert.Equal(5, attr & Vt10ThemePalette.AttrColourMask);

		string rich = Vt10RichTextRenderer.Render(term.CreateSnapshot());
		Assert.Contains("<mark=#FF5C5C44>", rich);
	}

	[Fact]
	public void RichTextRenderer_EscapesOpenAngleBracketSafely() {
		Vt10TerminalState term = new(16, 4);
		term.WriteText("<color=red>", appendNewline: false);
		string rich = Vt10RichTextRenderer.Render(term.CreateSnapshot());
		Assert.Contains("<noparse><</noparse>color=red>", rich);
	}

	[Fact]
	public void SoftKeys_TruncateAndClearProperly() {
		Vt10TerminalState term = new(32, 10);
		term.SetSoftKey(1, "DEPRESSURISE_NOW");
		Assert.Equal("DEPRESSURI", term.GetSoftKeyLabel(1));

		term.SetSoftKey(1, string.Empty);
		Assert.Equal(string.Empty, term.GetSoftKeyLabel(1));
	}

	[Fact]
	public void RxQueue_HandlesSoftKeysCommandsAndAckSequencing() {
		Vt10TerminalState term = new(Vt10TerminalState.Vt10Cols, Vt10TerminalState.Vt10Rows);
		term.EnqueueSoftKey(3);
		term.EnqueueCommand("temp 293.15");
		term.EnqueueCommand("42");

		Assert.Equal(Vt10TerminalState.EventTypeSoftKey, term.ReadRxType());
		Assert.Equal(3.0, term.ReadRxValue());
		Assert.Equal(1.0, term.ReadRxSequence());

		term.AcknowledgeEvent();
		int expectedHash = StationeersHash.Compute("temp");
		Assert.Equal(Vt10TerminalState.EventTypeCommand, term.ReadRxType());
		Assert.Equal(expectedHash, term.ReadRxValue());
		Assert.Equal(expectedHash, term.ReadRxCommandHash());
		Assert.Equal(293.15, term.ReadRxNumericArg(), precision: 4);
		Assert.Equal(2.0, term.ReadRxChunkCount());
		Assert.Equal(2.0, term.ReadRxSequence());

		term.AcknowledgeEvent();
		Assert.Equal(Vt10TerminalState.EventTypeCommand, term.ReadRxType());
		Assert.Equal(42.0, term.ReadRxNumericArg(), precision: 4);
		Assert.Equal(3.0, term.ReadRxSequence());

		term.AcknowledgeEvent();
		Assert.Equal(Vt10TerminalState.EventTypeIdle, term.ReadRxType());
		Assert.Equal(0.0, term.ReadRxValue());
		Assert.Equal(3.0, term.ReadRxSequence());
	}

	[Fact]
	public void SavePayloadAndNetworkCells_RoundTripState() {
		Vt10TerminalState src = new(32, 10);
		src.SetTheme(Vt10PhosphorTheme.Amber);
		src.SetColour(14);
		src.WriteText("WARNING", appendNewline: true);
		src.SetSoftKey(2, "VENT");
		string saved = src.ExportSavePayload();

		Vt10TerminalState dst = new(32, 10);
		Assert.True(dst.ImportSavePayload(saved));
		Assert.Equal(Vt10PhosphorTheme.Amber, dst.Theme);
		Assert.StartsWith("WARNING", dst.GetRowText(0));
		Assert.True(Vt10ThemePalette.IsInverse(dst.GetCellAttr(0, 0)));
		Assert.Equal("VENT", dst.GetSoftKeyLabel(2));
	}

	[Fact]
	public void SavePayload_PreservesPrecisionBarWidthAttributeAndPendingWrap() {
		Vt10TerminalState src = new(8, 4);
		src.SetPrecision(3);
		src.SetBarWidth(6);
		src.SetColour(15); // Red + inverse
		src.WriteText("12345678", appendNewline: false); // Ends at col 7 with pending wrap

		string saved = src.ExportSavePayload();

		Vt10TerminalState dst = new(8, 4);
		Assert.True(dst.ImportSavePayload(saved));

		// Pending wrap preserved: next character wraps to row 1 col 0 and inherits red+inverse attr.
		dst.WriteText("Z", appendNewline: false);
		Assert.Equal("12345678", dst.GetRowText(0));
		Assert.StartsWith("Z", dst.GetRowText(1));
		byte attr = dst.GetCellAttr(1, 0);
		Assert.True(Vt10ThemePalette.IsInverse(attr));
		Assert.Equal(5, attr & Vt10ThemePalette.AttrColourMask);

		// Precision 3 preserved.
		dst.SetCursor(200);
		dst.WriteNumber(1.2346);
		Assert.StartsWith("1.235", dst.GetRowText(2));

		// Bar width 6 preserved.
		dst.SetCursor(300);
		dst.WriteBar(0.5);
		Assert.StartsWith("[##..]", dst.GetRowText(3));
	}

	[Fact]
	public void NetworkSnapshot_RoundTripsHasPendingRxAndGridAtomically() {
		Vt10TerminalState src = new(32, 10);
		src.SetTheme(Vt10PhosphorTheme.Cyan);
		src.SetSoftKey(1, "CYCLE");
		src.WriteText("PRESSURE OK", appendNewline: false);
		src.EnqueueSoftKey(1);

		Vt10NetworkSnapshot netSnap = src.ExportNetworkSnapshot();
		Assert.True(netSnap.HasPendingRx);

		Vt10TerminalState dst = new(32, 10);
		dst.ApplyNetworkSnapshot(
			netSnap.Theme,
			netSnap.CursorRow,
			netSnap.CursorCol,
			netSnap.HasPendingRx,
			netSnap.SoftKeys,
			netSnap.CellBytes
		);

		Vt10RenderSnapshot render = dst.CreateSnapshot();
		Assert.True(render.HasPendingRx);
		Assert.Equal(Vt10PhosphorTheme.Cyan, render.Theme);
		Assert.Equal("CYCLE", dst.GetSoftKeyLabel(1));
		Assert.StartsWith("PRESSURE OK", dst.GetRowText(0));

		src.AcknowledgeEvent();
		Vt10NetworkSnapshot idleSnap = src.ExportNetworkSnapshot();
		Assert.False(idleSnap.HasPendingRx);
		dst.ApplyNetworkSnapshot(
			idleSnap.Theme,
			idleSnap.CursorRow,
			idleSnap.CursorCol,
			idleSnap.HasPendingRx,
			idleSnap.SoftKeys,
			idleSnap.CellBytes
		);
		Assert.False(dst.CreateSnapshot().HasPendingRx);
	}

	[Fact]
	public void TabAtEndOfLine_ResolvesPendingWrapBeforeAdvancingToColumnFour() {
		Vt10TerminalState term = new(8, 4);
		term.WriteText("12345678", appendNewline: false);
		term.WriteText("\tX", appendNewline: false);

		Assert.Equal("12345678", term.GetRowText(0));
		Assert.Equal("    X   ", term.GetRowText(1));
		Assert.Equal(1, term.CursorRow);
		Assert.Equal(5, term.CursorCol);
	}

	[Fact]
	public void SavePayload_MigratesLegacy40x14GridInto52x14RowByRow() {
		Vt10TerminalState legacy = new(40, 14);
		legacy.WriteText("ROW ZERO TEXT", appendNewline: true);
		legacy.WriteText("ROW ONE TEXT", appendNewline: false);
		string exportedWithDims = legacy.ExportSavePayload();

		// Strip the appended ",40,14" from the format header to simulate a pre-52x14 v2 payload.
		string[] parts = exportedWithDims.Split('|');
		string[] fmt = parts[3].Split(',');
		parts[3] = $"{fmt[0]},{fmt[1]},{fmt[2]},{fmt[3]}";
		string legacyPayload = string.Join("|", parts);

		Vt10TerminalState migrated = new(Vt10TerminalState.Vt10Cols, Vt10TerminalState.Vt10Rows);
		Assert.True(migrated.ImportSavePayload(legacyPayload));
		Assert.Equal(52, migrated.Cols);
		Assert.StartsWith("ROW ZERO TEXT", migrated.GetRowText(0));
		Assert.StartsWith("ROW ONE TEXT", migrated.GetRowText(1));
		Assert.Equal(new string(' ', 52), migrated.GetRowText(2));
	}
}
