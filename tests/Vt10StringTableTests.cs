// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;
using Xunit;

namespace Vt10.Tests;

[CollectionDefinition("Vt10StringTable", DisableParallelization = true)]
public sealed class Vt10StringTableCollection { }

[Collection("Vt10StringTable")]
public sealed class Vt10StringTableTests : IDisposable {
	public Vt10StringTableTests() {
		Vt10StringTable.Clear();
	}

	public void Dispose() {
		Vt10StringTable.Clear();
	}

	[Theory]
	[InlineData("A")]
	[InlineData("HI")]
	[InlineData("OK!")]
	[InlineData("ABCDEF")]
	public void TryResolve_UnpacksVanillaPackAscii6Strings(string expected) {
		double packed = Vt10StringTable.PackAscii6(expected);
		Assert.False(Vt10StringTable.IsInternedHandle(packed));
		Assert.True(Vt10StringTable.TryResolve(packed, out string resolved));
		Assert.Equal(expected, resolved);
	}

	[Fact]
	public void TryResolve_RejectsInvalidNumbers() {
		Assert.False(Vt10StringTable.TryResolve(0.0, out _));
		Assert.False(Vt10StringTable.TryResolve(-42.0, out _));
		Assert.False(Vt10StringTable.TryResolve(12.5, out _));
		Assert.False(Vt10StringTable.TryResolve(double.NaN, out _));
		Assert.False(Vt10StringTable.TryResolve(double.PositiveInfinity, out _));
	}

	[Fact]
	public void Intern_LongString_IsDeterministicAndRoundTripsThroughMonoG15() {
		const string raw = "AIRLOCK TELEMETRY ONLINE";
		double first = Vt10StringTable.Intern(raw);
		double second = Vt10StringTable.Intern(raw);

		Assert.Equal(first, second);
		Assert.True(Vt10StringTable.IsInternedHandle(first));

		// Stationeers' Mono runtime formats STR() replacements with G15 and parses with NumberStyles.Number.
		string formatted = first.ToString("G15", CultureInfo.InvariantCulture);
		Assert.DoesNotContain("E", formatted, StringComparison.OrdinalIgnoreCase);
		Assert.True(double.TryParse(formatted, NumberStyles.Number, CultureInfo.InvariantCulture, out double parsed));
		Assert.Equal(first, parsed);

		Assert.True(Vt10StringTable.TryResolve(parsed, out string resolved));
		Assert.Equal(raw, resolved);
	}

	[Fact]
	public void Intern_UnescapesNewlineTabAndBackslash() {
		double handle = Vt10StringTable.Intern("Line1\\n\\tPath\\\\Data\\q");
		Assert.True(Vt10StringTable.TryResolve(handle, out string resolved));
		Assert.Equal("Line1\n\tPath\\Data\\q", resolved);
	}

	[Theory]
	[InlineData("OK\\n", "OK\n")]
	[InlineData("\\n", "\n")]
	[InlineData("A\\tB", "A\tB")]
	[InlineData("A\\\\B", "A\\B")]
	public void TryResolve_ShortPackAscii6UnescapesConsistentlyWithInternedStrings(string raw, string expected) {
		double packed = Vt10StringTable.PackAscii6(raw);
		Assert.False(Vt10StringTable.IsInternedHandle(packed));
		Assert.True(Vt10StringTable.TryResolve(packed, out string shortResolved));
		Assert.Equal(expected, shortResolved);

		double longHandle = Vt10StringTable.Intern("STATUS\\n");
		Assert.True(Vt10StringTable.IsInternedHandle(longHandle));
		Assert.True(Vt10StringTable.TryResolve(longHandle, out string longResolved));
		Assert.Equal("STATUS\n", longResolved);
	}

	[Fact]
	public void ValidateRaw_EnforcesLengthAndAsciiBounds() {
		Assert.Equal(Vt10StringError.NullOrEmpty, Vt10StringTable.ValidateRaw(string.Empty));
		Assert.Equal(Vt10StringError.None, Vt10StringTable.ValidateRaw(new string('X', Vt10StringTable.MaxStringLength)));
		Assert.Equal(Vt10StringError.TooLong, Vt10StringTable.ValidateRaw(new string('X', Vt10StringTable.MaxStringLength + 1)));
		Assert.Equal(Vt10StringError.NonAscii, Vt10StringTable.ValidateRaw("Temp: 20\u00B0C"));
	}

	[Fact]
	public void Intern_HandlesHashCollisionWithLinearProbing() {
		const uint forcedSeed = 0xDEADBEEFu;
		uint h1 = Vt10StringTable.InternWithExplicitSeed("FIRST COLLIDING STRING", forcedSeed);
		uint h2 = Vt10StringTable.InternWithExplicitSeed("SECOND COLLIDING STRING", forcedSeed);

		Assert.NotEqual(h1, h2);
		Assert.True(Vt10StringTable.TryResolve(Vt10StringTable.EncodeHandle(h1), out string s1));
		Assert.True(Vt10StringTable.TryResolve(Vt10StringTable.EncodeHandle(h2), out string s2));
		Assert.Equal("FIRST COLLIDING STRING", s1);
		Assert.Equal("SECOND COLLIDING STRING", s2);
	}

	[Fact]
	public void PackCommandChunks_PacksAndResolvesMultiChunkCommand() {
		double[] chunks = new double[10];
		int count = Vt10StringTable.PackCommandChunks("temp 293.15", chunks, 10);

		Assert.Equal(2, count);
		Assert.True(Vt10StringTable.TryResolve(chunks[0], out string c0));
		Assert.True(Vt10StringTable.TryResolve(chunks[1], out string c1));
		Assert.Equal("temp 2", c0);
		Assert.Equal("93.15", c1);
		Assert.Equal(0.0, chunks[2]);
	}
}
