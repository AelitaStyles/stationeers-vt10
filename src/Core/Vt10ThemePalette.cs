// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

namespace Vt10;

/// <summary>
/// Legacy terminal theme enum retained for save-file, network, and <c>Vt10Api</c> compatibility.
/// All terminals render in a monochrome black-and-white UIKit palette.
/// </summary>
public enum Vt10PhosphorTheme {
	Green = 0,
	Amber = 1,
	Cyan = 2,
	White = 3
}

/// <summary>
/// Hex colour palette helpers for monochrome terminal output and IC10 text colour attributes.
/// </summary>
public static class Vt10ThemePalette {
	public const byte AttrInverseFlag = 0x80;
	public const byte AttrColourMask = 0x07;

	public const string DefaultPrimaryHex = "#ECEFF2";
	public const string DefaultBrightHex = "#FFFFFF";
	public const string DefaultMutedHex = "#8B949E";

	public static Vt10PhosphorTheme Clamp(int value) {
		if (value < (int)Vt10PhosphorTheme.Green || value > (int)Vt10PhosphorTheme.White) {
			return Vt10PhosphorTheme.White;
		}
		return (Vt10PhosphorTheme)value;
	}

	public static string GetDisplayName(Vt10PhosphorTheme _) => "Monochrome";

	public static string GetPrimaryHex(Vt10PhosphorTheme _) => DefaultPrimaryHex;

	public static string GetBrightHex(Vt10PhosphorTheme _) => DefaultBrightHex;

	public static string GetMutedHex(Vt10PhosphorTheme _) => DefaultMutedHex;

	public static string ResolveForegroundHex(Vt10PhosphorTheme theme, byte attr) {
		int colour = attr & AttrColourMask;
		return colour switch {
			1 => GetBrightHex(theme),
			2 => GetMutedHex(theme),
			3 => "#5DF276",
			4 => "#FFB642",
			5 => "#FF5C5C",
			6 => "#5CE8F0",
			7 => "#EEF4F8",
			_ => GetPrimaryHex(theme)
		};
	}

	public static bool IsInverse(byte attr) => (attr & AttrInverseFlag) != 0;

	public static byte EncodeAttribute(int rawCode) {
		bool inverse = rawCode >= 10;
		int colour = inverse ? rawCode - 10 : rawCode;
		if (colour < 0) colour = 0;
		if (colour > 7) colour = 7;
		return (byte)(colour | (inverse ? AttrInverseFlag : 0));
	}
}
