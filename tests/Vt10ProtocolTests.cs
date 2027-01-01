// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Stationeers.ModKit;
using Xunit;

namespace Vt10.Tests;

[Collection("Vt10StringTable")]
public sealed class Vt10ProtocolTests : IDisposable {
	public Vt10ProtocolTests() {
		Vt10StringTable.Clear();
	}

	public void Dispose() {
		Vt10StringTable.Clear();
	}

	[Fact]
	public void WriteAndReadPorts_ExerciseFullTxRxContract() {
		Vt10TerminalState term = new(Vt10TerminalState.Vt10Cols, Vt10TerminalState.Vt10Rows);

		Assert.Equal(52.0, Vt10Protocol.ReadPort(term, Vt10Protocol.PortCols));
		Assert.Equal(14.0, Vt10Protocol.ReadPort(term, Vt10Protocol.PortRows));

		double titleHandle = Vt10StringTable.Intern("PENUMBRA AIRLOCK");
		Vt10Protocol.WritePort(term, Vt10Protocol.PortPrintLn, titleHandle);
		Vt10Protocol.WritePort(term, Vt10Protocol.PortSetPrec, 2);
		Vt10Protocol.WritePort(term, Vt10Protocol.PortPrint, Vt10StringTable.PackAscii6("P:"));
		Vt10Protocol.WritePort(term, Vt10Protocol.PortPrintNum, 101.325);
		Vt10Protocol.WritePort(term, Vt10Protocol.PortSoftKeyFirst, Vt10StringTable.PackAscii6("CYCLE"));

		Assert.StartsWith("PENUMBRA AIRLOCK", term.GetRowText(0));
		Assert.StartsWith("P:101.33", term.GetRowText(1));
		Assert.Equal("CYCLE", term.GetSoftKeyLabel(1));

		// Hide soft-key with 0.
		Vt10Protocol.WritePort(term, Vt10Protocol.PortSoftKeyFirst, 0.0);
		Assert.Equal(string.Empty, term.GetSoftKeyLabel(1));

		// Command RX ports.
		term.EnqueueCommand("press 101.3");
		Assert.Equal(Vt10TerminalState.EventTypeCommand, Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxType));
		Assert.Equal(StationeersHash.Compute("press"), Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxHash));
		Assert.Equal(101.3, Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxArg), precision: 3);
		Assert.Equal(2.0, Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxChunkCount));
		Assert.True(Vt10StringTable.TryResolve(Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxChunkFirst), out string chunk0));
		Assert.Equal("press ", chunk0);

		Vt10Protocol.WritePort(term, Vt10Protocol.PortAck, 1);
		Assert.Equal(Vt10TerminalState.EventTypeIdle, Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxType));

		// Clear port.
		Vt10Protocol.WritePort(term, Vt10Protocol.PortClear, 1);
		Assert.Equal(new string(' ', 52), term.GetRowText(0));
	}

	[Fact]
	public void LogicShorthandHelpers_MatchProtocolContract() {
		Vt10TerminalState term = new(32, 10);
		Vt10Protocol.WriteLogicSetting(term, Vt10StringTable.Intern("HELLO WORLD"));
		Assert.StartsWith("HELLO WORLD", term.GetRowText(0));

		term.EnqueueSoftKey(2);
		Vt10Protocol.WriteLogicActivate(term, 1.0);
		Assert.Equal(2.0, Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxValue));

		Vt10Protocol.WriteLogicActivate(term, 0.0);
		Assert.Equal(0.0, Vt10Protocol.ReadPort(term, Vt10Protocol.PortRxValue));

		Vt10Protocol.WriteLogicClearMemory(term, 1.0);
		Assert.Equal(new string(' ', 32), term.GetRowText(0));
	}
}
