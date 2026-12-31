// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Text;

namespace Vt10;

/// <summary>
/// Validation error classification for variable-length <c>STR("...")</c> literals.
/// </summary>
public enum Vt10StringError {
	None = 0,
	NullOrEmpty = 1,
	TooLong = 2,
	NonAscii = 3
}

/// <summary>
/// Thread-safe interning table for variable-length IC10 <c>STR("...")</c> literals (&gt; 6 chars),
/// plus vanilla 1..6 byte big-endian <c>PackAscii6</c> unpacking and command chunk packing.
/// </summary>
public static class Vt10StringTable {
	/// <summary>Maximum raw length accepted for an interned <c>STR("...")</c> literal.</summary>
	public const int MaxStringLength = 256;

	/// <summary>
	/// Upper 32-bit mask identifying a VT10 interned handle encoded inside an IEEE-754 <see cref="double"/>.
	/// </summary>
	public const ulong HandleTagMask = 0xFFFF_FFFF_0000_0000UL;

	/// <summary>
	/// Disjoint tag value (<c>369,435,906,932,736</c>) placed above all 48-bit vanilla <c>PackAscii6</c> values
	/// (<c>&lt;= 0x0000_7F7F_7F7F_7F7F</c>) while keeping every <c>HandleTagValue | uint32</c> strictly below
	/// <c>10^15</c> so Mono's <c>double.ToString("G15")</c> formats exact plain digits with no exponent.
	/// </summary>
	public const ulong HandleTagValue = 0x0001_5000_0000_0000UL;

	private const ulong MaxSafeDoubleInteger = 0x001F_FFFF_FFFF_FFFFUL;
	private const ulong MaxVanillaAscii6 = 0x0000_7F7F_7F7F_7F7FUL;
	private const uint FnvOffsetBasis = 2166136261u;
	private const uint FnvPrime = 16777619u;

	private static readonly object Gate = new();
	private static readonly Dictionary<uint, string> TextByHandle = new();
	private static readonly Dictionary<string, uint> HandleByText = new(StringComparer.Ordinal);

	/// <summary>Validates raw IC10 <c>STR("...")</c> text against ASCII and maximum length limits.</summary>
	public static Vt10StringError ValidateRaw(string rawText) {
		if (string.IsNullOrEmpty(rawText)) {
			return Vt10StringError.NullOrEmpty;
		}
		if (rawText.Length > MaxStringLength) {
			return Vt10StringError.TooLong;
		}
		for (int i = 0; i < rawText.Length; i++) {
			if (rawText[i] > '\u007f') {
				return Vt10StringError.NonAscii;
			}
		}
		return Vt10StringError.None;
	}

	/// <summary>Unescapes <c>\n</c>, <c>\t</c>, and <c>\\</c> sequences inside a raw IC10 string literal.</summary>
	public static string Unescape(string rawText) {
		if (string.IsNullOrEmpty(rawText) || rawText.IndexOf('\\') < 0) {
			return rawText ?? string.Empty;
		}

		StringBuilder sb = new(rawText.Length);
		int i = 0;
		while (i < rawText.Length) {
			char c = rawText[i];
			if (c == '\\' && i + 1 < rawText.Length) {
				char next = rawText[i + 1];
				if (next == 'n') {
					sb.Append('\n');
					i += 2;
					continue;
				}
				if (next == 't') {
					sb.Append('\t');
					i += 2;
					continue;
				}
				if (next == '\\') {
					sb.Append('\\');
					i += 2;
					continue;
				}
			}
			sb.Append(c);
			i++;
		}
		return sb.ToString();
	}

	/// <summary>
	/// Unescapes and deterministically interns <paramref name="rawText"/> under a collision-checked
	/// 32-bit FNV-1a handle encoded as an exact IEEE-754 <see cref="double"/>.
	/// </summary>
	public static double Intern(string rawText) {
		Vt10StringError err = ValidateRaw(rawText);
		if (err != Vt10StringError.None) {
			throw new ArgumentException($"Invalid VT10 string literal: {err}", nameof(rawText));
		}

		string unescaped = Unescape(rawText);
		uint handle = InternUnescaped(unescaped);
		return EncodeHandle(handle);
	}

	/// <summary>
	/// Resolves either a VT10 interned string handle or a vanilla 1..6 byte big-endian
	/// <c>PackAscii6</c> integer back into its string value.
	/// </summary>
	public static bool TryResolve(double value, out string text) {
		text = string.Empty;
		if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0 || value > MaxSafeDoubleInteger) {
			return false;
		}

		ulong bits = (ulong)value;
		if (BitConverter.DoubleToInt64Bits(value) != BitConverter.DoubleToInt64Bits(bits)) {
			return false;
		}

		if ((bits & HandleTagMask) == HandleTagValue) {
			uint handle = (uint)(bits & 0xFFFF_FFFFUL);
			lock (Gate) {
				if (TextByHandle.TryGetValue(handle, out string resolved)) {
					text = resolved;
					return true;
				}
			}
			return false;
		}

		if (TryUnpackVanillaAscii6(bits, out string unpacked)) {
			text = Unescape(unpacked);
			return true;
		}
		return false;
	}

	/// <summary>Returns <c>true</c> if <paramref name="value"/> carries the VT10 interned handle tag.</summary>
	public static bool IsInternedHandle(double value) {
		if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0 || value > MaxSafeDoubleInteger) {
			return false;
		}
		ulong bits = (ulong)value;
		return BitConverter.DoubleToInt64Bits(value) == BitConverter.DoubleToInt64Bits(bits)
			&& (bits & HandleTagMask) == HandleTagValue;
	}

	/// <summary>Packs 1..6 ASCII characters into a vanilla big-endian <c>PackAscii6</c> <see cref="double"/>.</summary>
	public static double PackAscii6(string text) {
		if (string.IsNullOrEmpty(text)) {
			return 0.0;
		}
		int len = Math.Min(text.Length, 6);
		ulong packed = 0UL;
		for (int i = 0; i < len; i++) {
			char c = text[i];
			byte b = c <= '\u007f' ? (byte)c : (byte)'?';
			packed = (packed << 8) | b;
		}
		return packed;
	}

	/// <summary>
	/// Packs <paramref name="command"/> into up to <paramref name="maxChunks"/> big-endian 6-byte ASCII chunks.
	/// Returns the number of populated chunks.
	/// </summary>
	public static int PackCommandChunks(string command, double[] destination, int maxChunks) {
		if (destination == null || maxChunks <= 0) {
			return 0;
		}
		int limit = Math.Min(destination.Length, maxChunks);
		for (int i = 0; i < limit; i++) {
			destination[i] = 0.0;
		}
		if (string.IsNullOrEmpty(command)) {
			return 0;
		}

		int chunkCount = 0;
		int offset = 0;
		while (offset < command.Length && chunkCount < limit) {
			int take = Math.Min(6, command.Length - offset);
			ulong packed = 0UL;
			for (int j = 0; j < take; j++) {
				char c = command[offset + j];
				byte b = c >= ' ' && c <= '\u007e' ? (byte)c : (byte)'?';
				packed = (packed << 8) | b;
			}
			destination[chunkCount++] = packed;
			offset += take;
		}
		return chunkCount;
	}

	/// <summary>Clears all interned strings (called on <c>WorldManager.ClearWorld</c>).</summary>
	public static void Clear() {
		lock (Gate) {
			TextByHandle.Clear();
			HandleByText.Clear();
		}
	}

	internal static double EncodeHandle(uint handle) => (double)(HandleTagValue | handle);

	internal static uint ComputeFnv1a(string text) {
		uint hash = FnvOffsetBasis;
		for (int i = 0; i < text.Length; i++) {
			hash ^= (byte)text[i];
			hash *= FnvPrime;
		}
		return hash;
	}

	internal static uint InternWithExplicitSeed(string unescaped, uint seedHash) {
		lock (Gate) {
			if (HandleByText.TryGetValue(unescaped, out uint existing)) {
				return existing;
			}

			uint candidate = seedHash;
			while (TextByHandle.TryGetValue(candidate, out string occupant) && !string.Equals(occupant, unescaped, StringComparison.Ordinal)) {
				candidate = unchecked(candidate + 1u);
			}

			TextByHandle[candidate] = unescaped;
			HandleByText[unescaped] = candidate;
			return candidate;
		}
	}

	private static uint InternUnescaped(string unescaped) =>
		InternWithExplicitSeed(unescaped, ComputeFnv1a(unescaped));

	private static bool TryUnpackVanillaAscii6(ulong bits, out string text) {
		text = string.Empty;
		if (bits == 0UL || bits > MaxVanillaAscii6) {
			return false;
		}

		char[] buffer = new char[6];
		int count = 0;
		bool started = false;
		for (int shift = 40; shift >= 0; shift -= 8) {
			byte b = (byte)((bits >> shift) & 0xFFUL);
			if (!started && b == 0) {
				continue;
			}
			started = true;
			if (b > 0x7F) {
				return false;
			}
			buffer[count++] = (char)b;
		}
		if (count == 0) {
			return false;
		}
		text = new string(buffer, 0, count);
		return true;
	}
}
