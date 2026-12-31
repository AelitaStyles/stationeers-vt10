// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Assets.Scripts;
using Assets.Scripts.GridSystem;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Items;
using Stationeers.ModKit;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using UnityEngine;

namespace Vt10;

/// <summary>
/// Computer motherboard driving <c>MotherboardVT10</c>: 40x14 phosphor CRT terminal,
/// six clickable soft-keys (<c>F1</c>-<c>F6</c>), and command prompt bar.
/// </summary>
public sealed class Vt10Motherboard : Motherboard, IVt10TerminalHost {
	private readonly Vt10TerminalState _terminal = new(Vt10TerminalState.Vt10Cols, Vt10TerminalState.Vt10Rows);

	private Vt10MotherboardScreen _screen;
	private long _registeredRefId;
	private long _lastRenderedVersion = -1;
	private long _lastBroadcastVersion = -1;
	private float _nextBroadcastTime;

	/// <inheritdoc />
	public override bool IsOperable => true;

	/// <inheritdoc />
	public override bool IsError => false;

	/// <inheritdoc />
	public long NetworkTargetId => ReferenceId;

	/// <inheritdoc />
	public bool IsExternalHost => false;

	/// <inheritdoc />
	public bool SupportsCommandInput => true;

	/// <inheritdoc />
	public string DefaultTitle => "VT10";

	/// <inheritdoc />
	public Vt10TerminalState Terminal => _terminal;

	/// <inheritdoc />
	public Thing ResolveHostThing() => ParentComputer?.AsThing();

	/// <inheritdoc />
	public override void Awake() {
		base.Awake();
		if (GameManager.GameState == GameState.None) {
			return;
		}
		_registeredRefId = ReferenceId;
		Vt10HostRegistry.RegisterBoard(this, this);
		EnsureScreensBuilt();
		Vt10Network.TryConsumePendingSnapshot(this);
	}

	/// <inheritdoc />
	public override void OnInsertedToComputer(IComputer computer) {
		base.OnInsertedToComputer(computer);
		RefreshRegistration();
		Vt10MotherboardHelper.ClearStaleHostError(ParentComputer);
		SetMode(isNormal: true);
	}

	/// <inheritdoc />
	public override void SetMode(bool isNormal) {
		_screen?.ShowAndRefresh();
		Vt10MotherboardHelper.NotifyHostScreenDirty(ResolveHostThing());
	}

	/// <inheritdoc />
	public override void OnDestroy() {
		_screen?.Dispose();
		_screen = null;
		Vt10HostRegistry.UnregisterBoard(this, _registeredRefId);
		base.OnDestroy();
	}

	/// <inheritdoc />
	public void HandleUserSoftKey(int keyNumber) =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.SoftKey, intArg: keyNumber);

	/// <inheritdoc />
	public void HandleUserCommand(string command) =>
		Vt10Network.DispatchUserInput(this, Vt10InputAction.Command, textArg: command);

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
	public override ThingSaveData SerializeSave() {
		ThingSaveData data = new Vt10MotherboardSaveData();
		InitialiseSaveData(ref data);
		return data;
	}

	/// <inheritdoc />
	public override void InitialiseSaveData(ref ThingSaveData savedData) {
		base.InitialiseSaveData(ref savedData);
		if (savedData is Vt10MotherboardSaveData vt10Data) {
			vt10Data.TerminalPayload = _terminal.ExportSavePayload() ?? string.Empty;
		}
	}

	/// <inheritdoc />
	public override void DeserializeSave(ThingSaveData savedData) {
		base.DeserializeSave(savedData);
		if (savedData is Vt10MotherboardSaveData vt10Data && !string.IsNullOrEmpty(vt10Data.TerminalPayload)) {
			_terminal.ImportSavePayload(vt10Data.TerminalPayload);
		}
	}

	private void Update() {
		if (GameManager.GameState == GameState.None) {
			return;
		}
		if (ReferenceId != 0L && _registeredRefId != ReferenceId) {
			RefreshRegistration();
		}

		Vt10Network.TickServerSync(this, Time.unscaledTime, ref _lastBroadcastVersion, ref _nextBroadcastTime);
		TickLocalVisuals();
	}

	private void TickLocalVisuals() {
		if (GameManager.IsBatchMode) {
			return;
		}
		EnsureScreensBuilt();
		if (_screen == null) {
			return;
		}
		if (!Vt10MotherboardHelper.IsHostVisibleToPlayer(ParentComputer, _screen.IsVisible)) {
			return;
		}

		long version = _terminal.Version;
		if (version != _lastRenderedVersion) {
			_lastRenderedVersion = version;
			_screen.Refresh();
			Vt10MotherboardHelper.NotifyHostScreenDirty(ResolveHostThing());
			return;
		}
		if (_screen.RefreshHeaderIfRenamed()) {
			Vt10MotherboardHelper.NotifyHostScreenDirty(ResolveHostThing());
		}
	}

	private void EnsureScreensBuilt() {
		if (_screen != null || GameManager.IsBatchMode) {
			return;
		}
		_screen = Vt10MotherboardHelper.MountScreen(this);
	}

	private void RefreshRegistration() {
		_registeredRefId = ReferenceId;
		Vt10HostRegistry.RefreshBoardReferenceId(this, this);
		Vt10Network.TryConsumePendingSnapshot(this);
	}
}

internal sealed class Vt10MotherboardScreen : IDisposable {
	private readonly GameObject _liveRoot;
	private readonly Vt10ScreenView _liveView;

	public Vt10MotherboardScreen(GameObject liveRoot, Vt10ScreenView liveView) {
		_liveRoot = liveRoot;
		_liveView = liveView;
	}

	public bool IsVisible => _liveRoot != null && _liveRoot.activeInHierarchy;

	public void ShowAndRefresh() {
		if (_liveRoot != null) {
			_liveRoot.SetActive(true);
		}
		Refresh();
	}

	public void Refresh() => _liveView?.Refresh(force: true);

	public bool RefreshHeaderIfRenamed() =>
		_liveView != null && _liveView.RefreshHeaderIfRenamed();

	public void Dispose() => _liveView?.Dispose();
}

internal static class Vt10MotherboardHelper {
	public static Vt10MotherboardScreen MountScreen(Vt10Motherboard board) {
		ScreenFormHelpers.StripClonedVanillaScreens(board);

		var (liveRoot, liveViewport) = ScreenBuilder.Mount(
			board,
			"Vt10Motherboard_Live",
			ScreenStyle.Terminal,
			referenceSize: 480f,
			scaleMode: ScreenScaleMode.FitReference
		);
		Vt10ScreenView liveView = new(
			liveViewport,
			board,
			onClearClicked: board.HandleUserClear
		);

		Vt10MotherboardScreen screen = new(liveRoot, liveView);
		screen.ShowAndRefresh();
		return screen;
	}

	public static bool IsHostVisibleToPlayer(IComputer parentComputer, bool activeRootVisible, float maxDistance = 48f) =>
		activeRootVisible
		&& !GameManager.IsBatchMode
		&& parentComputer is Computer computer
		&& computer.ShowComputerScreen
		&& !computer.BeingDestroyed
		&& !computer.IsOccluded
		&& computer.IsVisibleToCamera(maxDistance);

	public static void ClearStaleHostError(IComputer parentComputer) {
		if (parentComputer is Computer computer && ThingLifetime.IsAlive(computer) && computer.Error != 0) {
			computer.CheckStatus();
		}
	}

	public static void NotifyHostScreenDirty(Thing host) {
		if (host != null) {
			ScreenLodBridge.NotifyDirty(host);
		}
	}
}
