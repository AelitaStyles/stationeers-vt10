// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;
using System.Text;
using Stationeers.ModKit;

namespace Vt10;

/// <summary>
/// Atomic network snapshot of a <see cref="Vt10TerminalState"/> captured under a single lock.
/// </summary>
public sealed class Vt10NetworkSnapshot {
	public Vt10PhosphorTheme Theme { get; }
	public int CursorRow { get; }
	public int CursorCol { get; }
	public bool HasPendingRx { get; }
	public string[] SoftKeys { get; }
	public byte[] CellBytes { get; }

	public Vt10NetworkSnapshot(
		Vt10PhosphorTheme theme,
		int cursorRow,
		int cursorCol,
		bool hasPendingRx,
		string[] softKeys,
		byte[] cellBytes
	) {
		Theme = theme;
		CursorRow = cursorRow;
		CursorCol = cursorCol;
		HasPendingRx = hasPendingRx;
		SoftKeys = softKeys;
		CellBytes = cellBytes;
	}
}

public sealed partial class Vt10TerminalState {
	private const byte ValidAttrMask = Vt10ThemePalette.AttrColourMask | Vt10ThemePalette.AttrInverseFlag;
	private const int LegacyVt10Cols = 40;
	private const int LegacyVt10Rows = 14;

	/// <summary>
	/// Exports the theme, cursor, formatting settings, soft-key labels, and screen buffer
	/// into a compact XML-safe persistence string.
	/// </summary>
	public string ExportSavePayload() {
		lock (_gate) {
			StringBuilder sb = new(Cols * Rows + 160);
			sb.Append("v2|");
			sb.Append((int)_theme);
			sb.Append('|');
			sb.Append(_cursorRow);
			sb.Append(',');
			sb.Append(_cursorCol);
			sb.Append('|');
			sb.Append(_precision);
			sb.Append(',');
			sb.Append(_barWidth);
			sb.Append(',');
			sb.Append(_currentAttr);
			sb.Append(',');
			sb.Append(_pendingWrap ? '1' : '0');
			sb.Append(',');
			sb.Append(Cols);
			sb.Append(',');
			sb.Append(Rows);
			for (int i = 0; i < SoftKeyCount; i++) {
				sb.Append('|');
				sb.Append(PayloadEncoding.Encode(_softKeys[i]));
			}
			sb.Append('|');
			byte[] raw = EncodeCellsLocked();
			sb.Append(Convert.ToBase64String(raw));
			return sb.ToString();
		}
	}

	/// <summary>
	/// Restores theme, cursor, formatting settings, soft-key labels, and screen buffer
	/// from a string produced by <see cref="ExportSavePayload"/> (supports both <c>v2</c> and legacy <c>v1</c>).
	/// </summary>
	public bool ImportSavePayload(string payload) {
		if (string.IsNullOrEmpty(payload)) {
			return false;
		}
		string[] parts = payload.Split('|');
		bool isV2 = string.Equals(parts[0], "v2", StringComparison.Ordinal);
		bool isV1 = !isV2 && string.Equals(parts[0], "v1", StringComparison.Ordinal);
		int minParts = isV2 ? 11 : 10;
		if ((!isV2 && !isV1) || parts.Length < minParts) {
			return false;
		}
		if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int themeInt)) {
			return false;
		}

		ParseCursorHeader(parts[2], out int row, out int col);

		int precision = 1;
		int barWidth = 12;
		byte currentAttr = 0;
		bool pendingWrap = false;
		int savedCols = 0;
		int savedRows = 0;
		int keyOffset = 3;

		if (isV2) {
			ParseFormatHeader(parts[3], out precision, out barWidth, out currentAttr, out pendingWrap, out savedCols, out savedRows);
			keyOffset = 4;
		}

		string[] keys = new string[SoftKeyCount];
		for (int i = 0; i < SoftKeyCount; i++) {
			keys[i] = PayloadEncoding.Decode(parts[keyOffset + i]);
		}

		byte[] rawCells;
		try {
			rawCells = Convert.FromBase64String(parts[keyOffset + SoftKeyCount]);
		} catch {
			return false;
		}

		lock (_gate) {
			ApplyGridStateLocked(Vt10ThemePalette.Clamp(themeInt), row, col, pendingWrap, keys, rawCells, savedCols, savedRows);
			_precision = Clamp(precision, -1, 4);
			_barWidth = Clamp(barWidth, 4, 36);
			_currentAttr = (byte)(currentAttr & ValidAttrMask);
			_version++;
		}
		return true;
	}

	/// <summary>
	/// Captures theme, cursor, RX badge status, soft-keys, and RLE cell bytes atomically under one lock
	/// for multiplayer synchronisation.
	/// </summary>
	public Vt10NetworkSnapshot ExportNetworkSnapshot() {
		lock (_gate) {
			string[] keysCopy = new string[SoftKeyCount];
			Array.Copy(_softKeys, keysCopy, SoftKeyCount);
			byte[] cellBytes = EncodeCellsLocked();
			return new Vt10NetworkSnapshot(_theme, _cursorRow, _cursorCol, _hasLatchedRx, keysCopy, cellBytes);
		}
	}

	/// <summary>
	/// Applies a synchronised snapshot received over multiplayer without resetting local grid dimensions.
	/// </summary>
	public void ApplyNetworkSnapshot(
		Vt10PhosphorTheme theme,
		int cursorRow,
		int cursorCol,
		bool hasPendingRx,
		string[] softKeys,
		byte[] encodedCells
	) {
		lock (_gate) {
			ApplyGridStateLocked(Vt10ThemePalette.Clamp((int)theme), cursorRow, cursorCol, pendingWrap: false, softKeys, encodedCells);
			_hasLatchedRx = hasPendingRx;
			if (!hasPendingRx) {
				_latchedRx = default;
			}
			_version++;
		}
	}

	private void ApplyGridStateLocked(
		Vt10PhosphorTheme theme,
		int cursorRow,
		int cursorCol,
		bool pendingWrap,
		string[] softKeys,
		byte[] encodedCells,
		int sourceCols = 0,
		int sourceRows = 0
	) {
		_theme = theme;
		_cursorRow = Clamp(cursorRow, 0, Rows - 1);
		_cursorCol = Clamp(cursorCol, 0, Cols - 1);
		_pendingWrap = pendingWrap;
		for (int i = 0; i < SoftKeyCount; i++) {
			string label = softKeys != null && i < softKeys.Length ? softKeys[i] : string.Empty;
			_softKeys[i] = SanitiseSoftKeyLabel(label);
		}
		DecodeCellsLocked(encodedCells, sourceCols, sourceRows);
	}

	private byte[] EncodeCellsLocked() {
		int total = _chars.Length;
		byte[] buffer = new byte[total * 3];
		int outPos = 0;
		int i = 0;
		while (i < total) {
			byte ch = (byte)(_chars[i] >= ' ' && _chars[i] <= '\u007e' ? _chars[i] : ' ');
			byte attr = _attrs[i];
			int run = 1;
			while (i + run < total && run < 255
				&& _chars[i + run] == (char)ch
				&& _attrs[i + run] == attr) {
				run++;
			}
			buffer[outPos++] = (byte)run;
			buffer[outPos++] = ch;
			buffer[outPos++] = attr;
			i += run;
		}
		byte[] result = new byte[outPos];
		Array.Copy(buffer, result, outPos);
		return result;
	}

	private void DecodeCellsLocked(byte[] encoded, int sourceCols, int sourceRows) {
		for (int i = 0; i < _chars.Length; i++) {
			_chars[i] = ' ';
			_attrs[i] = 0;
		}
		if (encoded == null || encoded.Length < 3) {
			return;
		}

		ResolveSourceGridDimensions(encoded, ref sourceCols, ref sourceRows);

		int srcIdx = 0;
		int srcTotal = sourceCols * sourceRows;
		int pos = 0;
		while (pos + 2 < encoded.Length && srcIdx < srcTotal) {
			int run = encoded[pos++];
			byte chByte = encoded[pos++];
			byte attr = encoded[pos++];
			char ch = chByte >= 0x20 && chByte <= 0x7E ? (char)chByte : ' ';
			srcIdx = WriteDecodedRunLocked(srcIdx, srcTotal, sourceCols, run, ch, attr);
		}
	}

	private void ResolveSourceGridDimensions(byte[] encoded, ref int sourceCols, ref int sourceRows) {
		if (sourceCols > 0 && sourceRows > 0) {
			return;
		}
		if (Cols == Vt10Cols && Rows == LegacyVt10Rows && CountEncodedCells(encoded) == LegacyVt10Cols * LegacyVt10Rows) {
			sourceCols = LegacyVt10Cols;
			sourceRows = LegacyVt10Rows;
			return;
		}
		sourceCols = Cols;
		sourceRows = Rows;
	}

	private int WriteDecodedRunLocked(int srcIdx, int srcTotal, int sourceCols, int run, char ch, byte attr) {
		int end = Math.Min(srcTotal, srcIdx + run);
		for (int idx = srcIdx; idx < end; idx++) {
			int r = idx / sourceCols;
			int c = idx % sourceCols;
			if (r < Rows && c < Cols) {
				int dstIdx = (r * Cols) + c;
				_chars[dstIdx] = ch;
				_attrs[dstIdx] = attr;
			}
		}
		return end;
	}

	private static int CountEncodedCells(byte[] encoded) {
		int total = 0;
		for (int pos = 0; pos + 2 < encoded.Length; pos += 3) {
			total += encoded[pos];
		}
		return total;
	}

	private static void ParseCursorHeader(string field, out int row, out int col) {
		string[] cursorParts = field.Split(',');
		row = ParseIntOrDefault(cursorParts, 0, 0);
		col = ParseIntOrDefault(cursorParts, 1, 0);
	}

	private static void ParseFormatHeader(
		string field,
		out int precision,
		out int barWidth,
		out byte currentAttr,
		out bool pendingWrap,
		out int savedCols,
		out int savedRows
	) {
		string[] fmtParts = field.Split(',');
		precision = ParseIntOrDefault(fmtParts, 0, 1);
		barWidth = ParseIntOrDefault(fmtParts, 1, 12);
		int rawAttr = ParseIntOrDefault(fmtParts, 2, 0);
		currentAttr = (byte)(rawAttr & ValidAttrMask);
		pendingWrap = ParseIntOrDefault(fmtParts, 3, 0) != 0;
		savedCols = ParseIntOrDefault(fmtParts, 4, 0);
		savedRows = ParseIntOrDefault(fmtParts, 5, 0);
	}

	private static int ParseIntOrDefault(string[] parts, int index, int fallback) {
		if (index < parts.Length
			&& int.TryParse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)) {
			return parsed;
		}
		return fallback;
	}
}
