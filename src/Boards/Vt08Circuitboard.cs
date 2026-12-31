// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts;
using Assets.Scripts.GridSystem;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Motherboards;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using UnityEngine;

namespace Vt10;

/// <summary>
/// Managed Console circuitboard host for <c>CircuitboardVT08</c>: compact 32x10 phosphor CRT,
/// six clickable soft-keys (<c>F1</c>-<c>F6</c>), and IC10 logic hooks.
/// </summary>
public sealed class Vt08Circuitboard : ManagedCircuitboardHost, IVt10TerminalHost {
	private readonly Vt10TerminalState _terminal = new(Vt10TerminalState.Vt08Cols, Vt10TerminalState.Vt08Rows);

	private Vt10ScreenView _liveView;
	private bool _registered;
	private long _registeredRefId;
	private long _lastRenderedVersion = -1;
	private long _lastBroadcastVersion = -1;
	private float _nextBroadcastTime;

	/// <inheritdoc />
	public long NetworkTargetId => Board != null ? Board.ReferenceId : 0L;

	/// <inheritdoc />
	public bool IsExternalHost => false;

	/// <inheritdoc />
	public bool SupportsCommandInput => false;

	/// <inheritdoc />
	public string DefaultTitle => "VT08";

	/// <inheritdoc />
	public Vt10TerminalState Terminal => _terminal;

	/// <inheritdoc />
	protected override ScreenStyle MainScreenStyle => ScreenStyle.Terminal;

	/// <inheritdoc />
	protected override float MainReferenceSize => 400f;

	/// <inheritdoc />
	public Thing ResolveHostThing() => HostConsole;

	/// <inheritdoc />
	public override ThingSaveData CreateSaveData() => new Vt08CircuitboardSaveData();

	/// <inheritdoc />
	public override void WriteSavePayload(ThingSaveData savedData) {
		if (savedData is Vt08CircuitboardSaveData data) {
			data.TerminalPayload = _terminal.ExportSavePayload() ?? string.Empty;
		}
	}

	/// <inheritdoc />
	public override void ReadSavePayload(ThingSaveData saveData) {
		if (saveData is Vt08CircuitboardSaveData data && !string.IsNullOrEmpty(data.TerminalPayload)) {
			_terminal.ImportSavePayload(data.TerminalPayload);
		}
	}

	/// <inheritdoc />
	public override bool CanReadLogic(LogicType logicType) =>
		logicType is LogicType.Setting or LogicType.Mode or LogicType.Activate;

	/// <inheritdoc />
	public override bool CanWriteLogic(LogicType logicType) =>
		logicType is LogicType.Setting or LogicType.ClearMemory or LogicType.Activate;

	/// <inheritdoc />
	public override double GetLogicValue(LogicType logicType) => logicType switch {
		LogicType.Setting => Vt10Protocol.ReadPort(_terminal, Vt10Protocol.PortRxValue),
		LogicType.Mode => Vt10Protocol.ReadPort(_terminal, Vt10Protocol.PortRxType),
		LogicType.Activate => Vt10Protocol.ReadPort(_terminal, Vt10Protocol.PortRxSeq),
		_ => 0.0
	};

	/// <inheritdoc />
	public override bool SetLogicValue(LogicType logicType, double value) {
		switch (logicType) {
			case LogicType.Setting:
				Vt10Protocol.WriteLogicSetting(_terminal, value);
				return true;
			case LogicType.ClearMemory:
				Vt10Protocol.WriteLogicClearMemory(_terminal, value);
				return true;
			case LogicType.Activate:
				Vt10Protocol.WriteLogicActivate(_terminal, value);
				return true;
			default:
				return false;
		}
	}

	/// <inheritdoc />
	public void HandleUserSoftKey(int keyNumber) =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.SoftKey, intArg: keyNumber);

	/// <inheritdoc />
	public void HandleUserCommand(string command) { }

	/// <inheritdoc />
	public void HandleUserThemeChange(Vt10PhosphorTheme theme) =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.SetTheme, intArg: (int)theme);

	/// <inheritdoc />
	public void HandleUserClear() =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.Clear);

	/// <inheritdoc />
	public void ApplyNetworkSnapshot(
		Vt10PhosphorTheme theme,
		int cursorRow,
		int cursorCol,
		bool hasPendingRx,
		string[] softKeys,
		byte[] encodedCells
	) {
		_terminal.ApplyNetworkSnapshot(theme, cursorRow, cursorCol, hasPendingRx, softKeys, encodedCells);
	}

	/// <inheritdoc />
	protected override void BuildMainScreen(RectTransform viewport) {
		_liveView = new Vt10ScreenView(viewport, this, onClearClicked: HandleUserClear);
	}

	/// <inheritdoc />
	protected override void BuildConfigScreen(RectTransform viewport) { }

	/// <inheritdoc />
	protected override void OnBoardReady() {
		RegisterWithHostTable();
		_liveView?.Refresh(force: true);
	}

	/// <inheritdoc />
	protected override void Start() {
		base.Start();
		RegisterWithHostTable();
	}

	/// <inheritdoc />
	protected override void OnModeChanged(bool isNormal) {
		_liveView?.Refresh(force: true);
		NotifyHostDirty();
	}

	/// <inheritdoc />
	protected override void OnDestroy() {
		_liveView?.Dispose();
		_liveView = null;
		Vt10HostRegistry.UnregisterBoard(Board, _registeredRefId);
		base.OnDestroy();
	}

	private void Update() {
		if (Board == null || GameManager.GameState == GameState.None) {
			return;
		}
		if (!_registered || (Board.ReferenceId != 0L && _registeredRefId != Board.ReferenceId)) {
			RegisterWithHostTable();
		}

		Vt10Network.TickServerSync(this, Time.unscaledTime, ref _lastBroadcastVersion, ref _nextBroadcastTime);
		TickLocalVisuals();
	}

	private void RegisterWithHostTable() {
		if (Board == null) {
			return;
		}
		_registered = true;
		_registeredRefId = Board.ReferenceId;
		Vt10HostRegistry.RegisterBoard(Board, this);
		Vt10Network.TryConsumePendingSnapshot(this);
	}

	private void TickLocalVisuals() {
		if (GameManager.IsBatchMode || !ScreensBuilt || !IsScreenVisibleToPlayer()) {
			return;
		}

		long version = _terminal.Version;
		if (version != _lastRenderedVersion) {
			_lastRenderedVersion = version;
			_liveView?.Refresh(force: true);
			NotifyHostDirty();
			return;
		}
		if (_liveView != null && _liveView.RefreshHeaderIfRenamed()) {
			NotifyHostDirty();
		}
	}

	private void NotifyHostDirty() {
		if (HostConsole != null) {
			ScreenLodBridge.NotifyDirty(HostConsole);
		}
	}
}
