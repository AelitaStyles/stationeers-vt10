// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects.Electrical;
using HarmonyLib;

namespace Vt10;

/// <summary>
/// Extends <see cref="ProgrammableChip.PackAscii6"/> to intern variable-length ASCII strings
/// (7 to 256 characters, with <c>\n</c>, <c>\t</c>, and <c>\\</c> escapes) into
/// <see cref="Vt10StringTable"/> while leaving strings of 6 characters or fewer on vanilla packing.
/// </summary>
[HarmonyPatch(typeof(ProgrammableChip), nameof(ProgrammableChip.PackAscii6))]
internal static class PackAscii6Patches {
	[HarmonyPrefix]
	private static bool Prefix(string text, int lineNumber, ref double __result) {
		if (text == null || text.Length <= 6) {
			return true;
		}

		Vt10StringError error = Vt10StringTable.ValidateRaw(text);
		if (error == Vt10StringError.TooLong) {
			throw new ProgrammableChipException(ProgrammableChipException.ICExceptionType.InvalidStringLength, lineNumber);
		}
		if (error == Vt10StringError.NonAscii) {
			throw new ProgrammableChipException(ProgrammableChipException.ICExceptionType.InvalidStringNonAscii, lineNumber);
		}

		__result = Vt10StringTable.Intern(text);
		return false;
	}
}
