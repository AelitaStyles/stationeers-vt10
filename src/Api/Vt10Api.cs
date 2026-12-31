// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Vt10;

/// <summary>
/// Controller returned by <see cref="Vt10Api.CreateEmbeddedView"/> for refreshing,
/// styling, and disposing a VT10 CRT view mounted inside another mod's UI.
/// </summary>
public sealed class Vt10EmbeddedViewController : IDisposable {
	private readonly ExternalVt10Host _host;
	private readonly Vt10ScreenView _view;

	internal Vt10EmbeddedViewController(ExternalVt10Host host, Vt10ScreenView view) {
		_host = host;
		_view = view;
	}

	/// <summary>Active phosphor theme index (0=Green, 1=Amber, 2=Cyan, 3=White).</summary>
	public int ThemeIndex => (int)_host.Terminal.Theme;

	/// <summary>Refreshes the mounted CRT text, soft-keys, and theme when the terminal state has changed.</summary>
	public void Refresh() => _view.Refresh(force: false);

	/// <summary>Forces an immediate UI redraw regardless of dirty version.</summary>
	public void ForceRefresh() => _view.Refresh(force: true);

	/// <summary>Changes the phosphor theme (0=Green, 1=Amber, 2=Cyan, 3=White), syncing in multiplayer.</summary>
	public void SetTheme(int themeIndex) => _host.HandleUserThemeChange(Vt10ThemePalette.Clamp(themeIndex));

	/// <summary>Clears the terminal screen, syncing in multiplayer.</summary>
	public void Clear() => _host.HandleUserClear();

	/// <inheritdoc />
	public void Dispose() => _view.Dispose();
}

/// <summary>
/// Stable reflection-friendly public API allowing optional soft-compatibility hosts
/// (such as Bureaucracy's <c>MotherboardPC</c>) to embed a live VT10 terminal bound to a
/// <c>Computer</c> <c>ReferenceId</c>.
/// </summary>
public static class Vt10Api {
	/// <summary>Monotonic API contract version.</summary>
	public const int ApiVersion = 1;

	/// <summary>
	/// Registers an external VT10 terminal bound to <paramref name="referenceId"/> so IC10
	/// <c>put</c>/<c>get</c>/<c>clr</c> and <c>l</c>/<c>s</c> instructions on that device route into it.
	/// Returns an opaque host handle to pass to <see cref="CreateEmbeddedView"/> and state helpers.
	/// </summary>
	public static object RegisterExternalHost(long referenceId, int cols = Vt10TerminalState.Vt10Cols, int rows = Vt10TerminalState.Vt10Rows) =>
		Vt10HostRegistry.RegisterExternal(referenceId, cols, rows);

	/// <summary>Unregisters the external terminal previously bound to <paramref name="referenceId"/>.</summary>
	public static void UnregisterExternalHost(long referenceId) =>
		Vt10HostRegistry.UnregisterExternal(referenceId);

	/// <summary>Looks up an already-registered external terminal handle by <paramref name="referenceId"/>.</summary>
	public static bool TryGetExternalHost(long referenceId, out object hostHandle) {
		if (Vt10HostRegistry.TryGetExternal(referenceId, out ExternalVt10Host host)) {
			hostHandle = host;
			return true;
		}
		hostHandle = null;
		return false;
	}

	/// <summary>
	/// Mounts a live VT10 phosphor CRT view inside <paramref name="parent"/> for <paramref name="hostHandle"/>.
	/// Returns a <see cref="Vt10EmbeddedViewController"/> implementing <see cref="IDisposable"/> with <c>Refresh()</c>.
	/// </summary>
	public static IDisposable CreateEmbeddedView(
		RectTransform parent,
		object hostHandle,
		Action<string, string, Action<string>> promptCallback = null
	) {
		if (parent == null || hostHandle is not ExternalVt10Host host) {
			return null;
		}
		Vt10ScreenView view = new(
			parent,
			host,
			customPromptCallback: promptCallback,
			onClearClicked: host.HandleUserClear
		);
		return new Vt10EmbeddedViewController(host, view);
	}

	/// <summary>Submits a soft-key press (<c>1..6</c>) on <paramref name="hostHandle"/>, routing via VT10 multiplayer sync.</summary>
	public static void SubmitSoftKey(object hostHandle, int keyNumber) {
		if (hostHandle is ExternalVt10Host host) {
			host.HandleUserSoftKey(keyNumber);
		}
	}

	/// <summary>Submits a command line on <paramref name="hostHandle"/>, routing via VT10 multiplayer sync.</summary>
	public static void SubmitCommand(object hostHandle, string command) {
		if (hostHandle is ExternalVt10Host host) {
			host.HandleUserCommand(command);
		}
	}

	/// <summary>Sets the phosphor theme index (<c>0..3</c>) on <paramref name="hostHandle"/>, syncing in multiplayer.</summary>
	public static void SetTheme(object hostHandle, int themeIndex) {
		if (hostHandle is ExternalVt10Host host) {
			host.HandleUserThemeChange(Vt10ThemePalette.Clamp(themeIndex));
		}
	}

	/// <summary>Clears the terminal screen on <paramref name="hostHandle"/>, syncing in multiplayer.</summary>
	public static void ClearScreen(object hostHandle) {
		if (hostHandle is ExternalVt10Host host) {
			host.HandleUserClear();
		}
	}

	/// <summary>Exports an XML-safe persistence snapshot string from <paramref name="hostHandle"/>.</summary>
	public static string ExportSnapshot(object hostHandle) =>
		hostHandle is ExternalVt10Host host ? host.Terminal.ExportSavePayload() : string.Empty;

	/// <summary>Restores terminal state on <paramref name="hostHandle"/> from a string produced by <see cref="ExportSnapshot"/>.</summary>
	public static bool ImportSnapshot(object hostHandle, string payload) =>
		hostHandle is ExternalVt10Host host && host.Terminal.ImportSavePayload(payload);
}
