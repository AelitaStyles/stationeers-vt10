// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Stationeers.ModKit;

namespace Vt10;

/// <summary>
/// Immutable lock-free snapshot of a <see cref="Vt10TerminalState"/> for UI rendering and network sync.
/// </summary>
public sealed class Vt10RenderSnapshot {
	public int Cols { get; }
	public int Rows { get; }
	public Vt10PhosphorTheme Theme { get; }
	public long Version { get; }
	public char[] Chars { get; }
	public byte[] Attrs { get; }
	public string[] SoftKeys { get; }
	public int CursorRow { get; }
	public int CursorCol { get; }
	public bool HasPendingRx { get; }

	public Vt10RenderSnapshot(
		int cols,
		int rows,
		Vt10PhosphorTheme theme,
		long version,
		char[] chars,
		byte[] attrs,
		string[] softKeys,
		int cursorRow,
		int cursorCol,
		bool hasPendingRx
	) {
		Cols = cols;
		Rows = rows;
		Theme = theme;
		Version = version;
		Chars = chars;
		Attrs = attrs;
		SoftKeys = softKeys;
		CursorRow = cursorRow;
		CursorCol = cursorCol;
		HasPendingRx = hasPendingRx;
	}
}

/// <summary>
/// Thread-safe phosphor CRT terminal grid, attribute state, soft-key labels, and RX input queue.
/// Safe to read and write from off-thread IC10 execution callbacks.
/// </summary>
public sealed partial class Vt10TerminalState {
	public const int Vt10Cols = 40;
	public const int Vt10Rows = 14;
	public const int Vt08Cols = 32;
	public const int Vt08Rows = 10;
	public const int SoftKeyCount = 6;
	public const int MaxSoftKeyLabelLength = 10;
	public const int MaxRxQueueSize = 16;
	public const int MaxCommandLength = 60;
	public const int MaxCommandChunks = 10;
	public const int EventTypeIdle = 0;
	public const int EventTypeSoftKey = 1;
	public const int EventTypeCommand = 2;

	private struct RxEvent {
		public int EventType;
		public double EventValue;
		public int CommandHash;
		public double NumericArg;
		public int ChunkCount;
		public double[] Chunks;
	}

	private readonly object _gate = new();
	private readonly char[] _chars;
	private readonly byte[] _attrs;
	private readonly string[] _softKeys = new string[SoftKeyCount];
	private readonly Queue<RxEvent> _rxQueue = new();

	private int _cursorRow;
	private int _cursorCol;
	private bool _pendingWrap;
	private int _precision = 1;
	private int _barWidth = 12;
	private byte _currentAttr;
	private Vt10PhosphorTheme _theme = Vt10PhosphorTheme.White;
	private long _version = 1;

	private bool _hasLatchedRx;
	private RxEvent _latchedRx;
	private long _eventSequence;

	public int Cols { get; }
	public int Rows { get; }

	public long Version {
		get {
			lock (_gate) {
				return _version;
			}
		}
	}

	public Vt10PhosphorTheme Theme {
		get {
			lock (_gate) {
				return _theme;
			}
		}
	}

	public int CursorRow {
		get {
			lock (_gate) {
				return _cursorRow;
			}
		}
	}

	public int CursorCol {
		get {
			lock (_gate) {
				return _cursorCol;
			}
		}
	}

	public Vt10TerminalState(int cols, int rows) {
		Cols = Math.Max(8, Math.Min(cols, 80));
		Rows = Math.Max(4, Math.Min(rows, 40));
		_chars = new char[Cols * Rows];
		_attrs = new byte[Cols * Rows];
		for (int i = 0; i < _chars.Length; i++) {
			_chars[i] = ' ';
		}
		for (int i = 0; i < SoftKeyCount; i++) {
			_softKeys[i] = string.Empty;
		}
	}

	public void Clear() {
		lock (_gate) {
			ClearLocked();
			_version++;
		}
	}

	public void ClearRow(int row) {
		lock (_gate) {
			int clamped = Clamp(row, 0, Rows - 1);
			int start = clamped * Cols;
			for (int c = 0; c < Cols; c++) {
				_chars[start + c] = ' ';
				_attrs[start + c] = 0;
			}
			_cursorRow = clamped;
			_cursorCol = 0;
			_pendingWrap = false;
			_version++;
		}
	}

	public void SetCursor(int encodedRowCol) {
		lock (_gate) {
			if (encodedRowCol <= 0) {
				_cursorRow = 0;
				_cursorCol = 0;
			} else {
				_cursorRow = Clamp(encodedRowCol / 100, 0, Rows - 1);
				_cursorCol = Clamp(encodedRowCol % 100, 0, Cols - 1);
			}
			_pendingWrap = false;
		}
	}

	public void SetPrecision(int precision) {
		lock (_gate) {
			_precision = Clamp(precision, -1, 4);
		}
	}

	public void SetBarWidth(int width) {
		lock (_gate) {
			_barWidth = Clamp(width, 4, 36);
		}
	}

	public void SetColour(int rawCode) {
		lock (_gate) {
			_currentAttr = Vt10ThemePalette.EncodeAttribute(rawCode);
		}
	}

	public void SetTheme(Vt10PhosphorTheme theme) {
		Vt10PhosphorTheme clamped = Vt10ThemePalette.Clamp((int)theme);
		lock (_gate) {
			if (_theme != clamped) {
				_theme = clamped;
				_version++;
			}
		}
	}

	public void SetSoftKey(int oneBasedIndex, string label) {
		if (oneBasedIndex < 1 || oneBasedIndex > SoftKeyCount) {
			return;
		}
		string sanitised = SanitiseSoftKeyLabel(label);
		lock (_gate) {
			int idx = oneBasedIndex - 1;
			if (!string.Equals(_softKeys[idx], sanitised, StringComparison.Ordinal)) {
				_softKeys[idx] = sanitised;
				_version++;
			}
		}
	}

	public void WriteText(string text, bool appendNewline) {
		lock (_gate) {
			WriteTextLocked(text, appendNewline);
			_version++;
		}
	}

	public void WriteNumber(double value) {
		int precision;
		lock (_gate) {
			precision = _precision;
		}
		WriteText(FormatNumber(value, precision), appendNewline: false);
	}

	public void WriteBar(double ratio) {
		int width;
		lock (_gate) {
			width = _barWidth;
		}
		WriteText(FormatBar(ratio, width), appendNewline: false);
	}

	public void EnqueueSoftKey(int oneBasedKey) {
		if (oneBasedKey < 1 || oneBasedKey > SoftKeyCount) {
			return;
		}
		RxEvent ev = new() {
			EventType = EventTypeSoftKey,
			EventValue = oneBasedKey,
			CommandHash = 0,
			NumericArg = 0.0,
			ChunkCount = 0,
			Chunks = null
		};
		PushRxEvent(ev);
	}

	public void EnqueueCommand(string rawCommand) {
		if (string.IsNullOrWhiteSpace(rawCommand)) {
			return;
		}
		string trimmed = rawCommand.Trim();
		if (trimmed.Length > MaxCommandLength) {
			trimmed = trimmed.Substring(0, MaxCommandLength);
		}

		ParseCommandTokens(trimmed, out string firstWord, out double numericArg);
		int hash = StationeersHash.Compute(firstWord);
		double[] chunks = new double[MaxCommandChunks];
		int chunkCount = Vt10StringTable.PackCommandChunks(trimmed, chunks, MaxCommandChunks);

		RxEvent ev = new() {
			EventType = EventTypeCommand,
			EventValue = hash,
			CommandHash = hash,
			NumericArg = numericArg,
			ChunkCount = chunkCount,
			Chunks = chunks
		};
		PushRxEvent(ev);
	}

	public void AcknowledgeEvent() {
		lock (_gate) {
			if (_rxQueue.Count > 0) {
				_latchedRx = _rxQueue.Dequeue();
				_hasLatchedRx = true;
				_eventSequence++;
				_version++;
			} else if (_hasLatchedRx) {
				_latchedRx = default;
				_hasLatchedRx = false;
				_version++;
			}
		}
	}

	public double ReadRxValue() {
		lock (_gate) {
			return _hasLatchedRx ? _latchedRx.EventValue : 0.0;
		}
	}

	public double ReadRxType() {
		lock (_gate) {
			return _hasLatchedRx ? _latchedRx.EventType : EventTypeIdle;
		}
	}

	public double ReadRxSequence() {
		lock (_gate) {
			return _eventSequence;
		}
	}

	public double ReadRxNumericArg() {
		lock (_gate) {
			return _hasLatchedRx ? _latchedRx.NumericArg : 0.0;
		}
	}

	public double ReadRxCommandHash() {
		lock (_gate) {
			return _hasLatchedRx ? _latchedRx.CommandHash : 0.0;
		}
	}

	public double ReadRxChunkCount() {
		lock (_gate) {
			return _hasLatchedRx ? _latchedRx.ChunkCount : 0.0;
		}
	}

	public double ReadRxChunk(int chunkIndex) {
		if (chunkIndex < 0 || chunkIndex >= MaxCommandChunks) {
			return 0.0;
		}
		lock (_gate) {
			if (!_hasLatchedRx || _latchedRx.Chunks == null || chunkIndex >= _latchedRx.ChunkCount) {
				return 0.0;
			}
			return _latchedRx.Chunks[chunkIndex];
		}
	}

	public string GetRowText(int row) {
		lock (_gate) {
			if (row < 0 || row >= Rows) {
				return string.Empty;
			}
			return new string(_chars, row * Cols, Cols);
		}
	}

	public byte GetCellAttr(int row, int col) {
		lock (_gate) {
			if (row < 0 || row >= Rows || col < 0 || col >= Cols) {
				return 0;
			}
			return _attrs[(row * Cols) + col];
		}
	}

	public string GetSoftKeyLabel(int oneBasedIndex) {
		if (oneBasedIndex < 1 || oneBasedIndex > SoftKeyCount) {
			return string.Empty;
		}
		lock (_gate) {
			return _softKeys[oneBasedIndex - 1];
		}
	}

	public Vt10RenderSnapshot CreateSnapshot() {
		lock (_gate) {
			char[] charsCopy = new char[_chars.Length];
			byte[] attrsCopy = new byte[_attrs.Length];
			string[] keysCopy = new string[SoftKeyCount];
			Array.Copy(_chars, charsCopy, _chars.Length);
			Array.Copy(_attrs, attrsCopy, _attrs.Length);
			Array.Copy(_softKeys, keysCopy, SoftKeyCount);
			return new Vt10RenderSnapshot(
				Cols,
				Rows,
				_theme,
				_version,
				charsCopy,
				attrsCopy,
				keysCopy,
				_cursorRow,
				_cursorCol,
				_hasLatchedRx
			);
		}
	}

	public static string FormatNumber(double value, int precision) {
		if (double.IsNaN(value)) return "NaN";
		if (double.IsPositiveInfinity(value)) return "Inf";
		if (double.IsNegativeInfinity(value)) return "-Inf";
		if (value == 0.0) value = 0.0;

		double abs = Math.Abs(value);
		if (precision < 0) {
			if (abs == 0.0 || (abs >= 1e-4 && abs < 1e9)) {
				return value.ToString("0.####", CultureInfo.InvariantCulture);
			}
			return value.ToString("G6", CultureInfo.InvariantCulture);
		}

		if (abs >= 1e12) {
			return value.ToString("G6", CultureInfo.InvariantCulture);
		}
		string fmt = precision switch {
			0 => "F0",
			1 => "F1",
			2 => "F2",
			3 => "F3",
			_ => "F4"
		};
		return value.ToString(fmt, CultureInfo.InvariantCulture);
	}

	public static string FormatBar(double ratio, int width) {
		int clampedWidth = Clamp(width, 4, 36);
		double clampedRatio = double.IsNaN(ratio) || double.IsInfinity(ratio)
			? 0.0
			: Math.Max(0.0, Math.Min(1.0, ratio));

		int inner = clampedWidth - 2;
		int filled = (int)Math.Round(clampedRatio * inner, MidpointRounding.AwayFromZero);
		if (filled < 0) filled = 0;
		if (filled > inner) filled = inner;

		StringBuilder sb = new(clampedWidth);
		sb.Append('[');
		sb.Append('#', filled);
		sb.Append('.', inner - filled);
		sb.Append(']');
		return sb.ToString();
	}

	private void PushRxEvent(RxEvent ev) {
		lock (_gate) {
			if (!_hasLatchedRx) {
				_latchedRx = ev;
				_hasLatchedRx = true;
				_eventSequence++;
				_version++;
				return;
			}
			if (_rxQueue.Count >= MaxRxQueueSize) {
				_rxQueue.Dequeue();
			}
			_rxQueue.Enqueue(ev);
		}
	}

	private void ClearLocked() {
		for (int i = 0; i < _chars.Length; i++) {
			_chars[i] = ' ';
			_attrs[i] = 0;
		}
		_cursorRow = 0;
		_cursorCol = 0;
		_pendingWrap = false;
	}

	private void WriteTextLocked(string text, bool appendNewline) {
		if (!string.IsNullOrEmpty(text)) {
			for (int i = 0; i < text.Length; i++) {
				WriteCharLocked(text[i]);
			}
		}
		if (appendNewline) {
			AdvanceNewlineLocked();
		}
	}

	private void WriteCharLocked(char c) {
		if (c == '\n') {
			AdvanceNewlineLocked();
			return;
		}
		if (c == '\r') {
			_cursorCol = 0;
			_pendingWrap = false;
			return;
		}
		if (c == '\t') {
			if (_pendingWrap) {
				AdvanceNewlineLocked();
			}
			int nextStop = ((_cursorCol / 4) + 1) * 4;
			int spaces = Math.Max(1, nextStop - _cursorCol);
			for (int i = 0; i < spaces; i++) {
				WritePrintableLocked(' ');
			}
			return;
		}
		char glyph = c >= ' ' && c <= '\u007e' ? c : '?';
		WritePrintableLocked(glyph);
	}

	private void WritePrintableLocked(char glyph) {
		if (_pendingWrap) {
			AdvanceNewlineLocked();
		}
		int idx = (_cursorRow * Cols) + _cursorCol;
		_chars[idx] = glyph;
		_attrs[idx] = _currentAttr;
		if (_cursorCol + 1 >= Cols) {
			_pendingWrap = true;
		} else {
			_cursorCol++;
		}
	}

	private void AdvanceNewlineLocked() {
		_pendingWrap = false;
		_cursorCol = 0;
		if (_cursorRow + 1 >= Rows) {
			ScrollUpOneRowLocked();
			_cursorRow = Rows - 1;
		} else {
			_cursorRow++;
		}
	}

	private void ScrollUpOneRowLocked() {
		int moveCount = (Rows - 1) * Cols;
		Array.Copy(_chars, Cols, _chars, 0, moveCount);
		Array.Copy(_attrs, Cols, _attrs, 0, moveCount);
		int lastStart = (Rows - 1) * Cols;
		for (int c = 0; c < Cols; c++) {
			_chars[lastStart + c] = ' ';
			_attrs[lastStart + c] = 0;
		}
	}

	private static string SanitiseSoftKeyLabel(string label) {
		if (string.IsNullOrWhiteSpace(label)) {
			return string.Empty;
		}
		string trimmed = label.Trim();
		StringBuilder sb = new(Math.Min(trimmed.Length, MaxSoftKeyLabelLength));
		for (int i = 0; i < trimmed.Length && sb.Length < MaxSoftKeyLabelLength; i++) {
			char c = trimmed[i];
			if (c >= ' ' && c <= '\u007e') {
				sb.Append(c);
			}
		}
		return sb.ToString();
	}

	private static void ParseCommandTokens(string trimmed, out string firstWord, out double numericArg) {
		string[] tokens = trimmed.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
		firstWord = tokens.Length > 0 ? tokens[0] : string.Empty;
		numericArg = 0.0;

		for (int i = 1; i < tokens.Length; i++) {
			if (TryParseFiniteNumber(tokens[i], out double parsed)) {
				numericArg = parsed;
				return;
			}
		}
		if (tokens.Length > 0 && TryParseFiniteNumber(tokens[0], out double firstParsed)) {
			numericArg = firstParsed;
		}
	}

	private static bool TryParseFiniteNumber(string token, out double value) {
		if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
			&& !double.IsNaN(value)
			&& !double.IsInfinity(value)) {
			return true;
		}
		value = 0.0;
		return false;
	}

	private static int Clamp(int value, int min, int max) {
		if (value < min) return min;
		if (value > max) return max;
		return value;
	}
}
