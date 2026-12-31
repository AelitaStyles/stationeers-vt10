// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;

namespace Vt10;

/// <summary>
/// Common contract implemented by <see cref="Vt10Motherboard"/>, <see cref="Vt08Circuitboard"/>,
/// and external hosts registered via <see cref="Vt10Api"/>.
/// </summary>
public interface IVt10TerminalHost {
	/// <summary>Network routing identifier (board ReferenceId for hardware boards, host Computer ReferenceId for external hosts).</summary>
	long NetworkTargetId { get; }

	/// <summary><c>true</c> for external hosts registered via <see cref="Vt10Api"/> rather than physical VT10/VT08 boards.</summary>
	bool IsExternalHost { get; }

	/// <summary><c>true</c> when the terminal exposes the command-line prompt bar (VT10 and external hosts).</summary>
	bool SupportsCommandInput { get; }

	/// <summary>Default title label shown in the terminal header.</summary>
	string DefaultTitle { get; }

	/// <summary>Thread-safe terminal grid, soft-key, and RX input state.</summary>
	Vt10TerminalState Terminal { get; }

	/// <summary>Resolves the hosting Computer or Console <see cref="Thing"/> if available.</summary>
	Thing ResolveHostThing();

	/// <summary>Handles a soft-key button click (1..6), forwarding to the server in multiplayer.</summary>
	void HandleUserSoftKey(int keyNumber);

	/// <summary>Handles a submitted command line, forwarding to the server in multiplayer.</summary>
	void HandleUserCommand(string command);

	/// <summary>Handles a phosphor theme change, forwarding to the server in multiplayer.</summary>
	void HandleUserThemeChange(Vt10PhosphorTheme theme);

	/// <summary>Handles a clear-screen request, forwarding to the server in multiplayer.</summary>
	void HandleUserClear();

	/// <summary>Applies an authoritative snapshot received over the network.</summary>
	void ApplyNetworkSnapshot(Vt10PhosphorTheme theme, int cursorRow, int cursorCol, bool hasPendingRx, string[] softKeys, byte[] encodedCells);
}
