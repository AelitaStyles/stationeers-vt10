// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;

namespace Vt10;

/// <summary>
/// External terminal host created via <see cref="Vt10Api.RegisterExternalHost"/> for third-party
/// soft-compatibility integrations such as Bureaucracy's <c>MotherboardPC</c>.
/// </summary>
internal sealed class ExternalVt10Host : IVt10TerminalHost {
	private long _lastBroadcastVersion = -1;
	private float _nextBroadcastTime;

	public long NetworkTargetId { get; }
	public bool IsExternalHost => true;
	public bool SupportsCommandInput => true;
	public string DefaultTitle => "VT10";
	public Vt10TerminalState Terminal { get; }

	public ExternalVt10Host(long hostReferenceId, int cols, int rows) {
		NetworkTargetId = hostReferenceId;
		Terminal = new Vt10TerminalState(cols, rows);
		Vt10Network.TryConsumePendingSnapshot(this);
	}

	public Thing ResolveHostThing() =>
		NetworkTargetId != 0L ? Thing.Find<Thing>(NetworkTargetId) : null;

	public void HandleUserSoftKey(int keyNumber) =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.SoftKey, intArg: keyNumber);

	public void HandleUserCommand(string command) =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.Command, textArg: command);

	public void HandleUserThemeChange(Vt10PhosphorTheme theme) =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.SetTheme, intArg: (int)theme);

	public void HandleUserClear() =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.Clear);

	public void ApplyNetworkSnapshot(
		Vt10PhosphorTheme theme,
		int cursorRow,
		int cursorCol,
		bool hasPendingRx,
		string[] softKeys,
		byte[] encodedCells
	) {
		Terminal.ApplyNetworkSnapshot(theme, cursorRow, cursorCol, hasPendingRx, softKeys, encodedCells);
	}

	public void TickServerSync(float now) =>
		Vt10Network.TickServerSync(this, now, ref _lastBroadcastVersion, ref _nextBroadcastTime);
}
