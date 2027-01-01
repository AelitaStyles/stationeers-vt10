// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Assets.Scripts.Objects;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vt10;

/// <summary>
/// Widget handle bundle returned by <see cref="Vt10ScreenViewBuilder"/> for <see cref="Vt10ScreenView"/>.
/// </summary>
internal sealed class Vt10ScreenWidgets {
	public GameObject Root;
	public TextMeshProUGUI TitleLabel;
	public TextMeshProUGUI RxBadgeLabel;
	public TextMeshProUGUI CrtText;
	public GameObject SoftKeyRow;
	public Button[] SoftKeyButtons;
	public TextMeshProUGUI[] SoftKeyLabels;
	public Button CmdButton;
}

/// <summary>
/// Live monochrome serial terminal view mounted into a WorldSpace <see cref="RectTransform"/>.
/// Shared by <see cref="Vt10Motherboard"/>, <see cref="Vt08Circuitboard"/>, and <see cref="Vt10Api"/>.
/// </summary>
internal sealed class Vt10ScreenView : IDisposable {
	private readonly IVt10TerminalHost _host;
	private readonly Vt10ScreenWidgets _w;
	private readonly bool _usesCustomPrompt;

	private long _lastRenderedVersion = -1;
	private string _lastRawCustomName;
	private bool _disposed;

	public Vt10ScreenView(
		RectTransform parent,
		IVt10TerminalHost host,
		Action<string, string, Action<string>> customPromptCallback = null,
		Action onClearClicked = null
	) {
		_host = host ?? throw new ArgumentNullException(nameof(host));
		_usesCustomPrompt = customPromptCallback != null;
		_w = Vt10ScreenViewBuilder.Build(parent, _host, onClearClicked, customPromptCallback, SubmitCommand);
		Refresh(force: true);
	}

	public void Refresh(bool force = false) {
		if (_disposed || _w.Root == null || _host == null) {
			return;
		}
		long currentVersion = _host.Terminal.Version;
		if (!force && currentVersion == _lastRenderedVersion) {
			RefreshHeaderIfRenamed();
			return;
		}

		Vt10RenderSnapshot snap = _host.Terminal.CreateSnapshot();
		_lastRenderedVersion = snap.Version;

		UpdateHeader(snap);
		_w.CrtText.text = Vt10RichTextRenderer.Render(snap);
		UpdateSoftKeys(snap);
	}

	public void Dispose() {
		if (_disposed) {
			return;
		}
		_disposed = true;
		if (_w.Root != null) {
			UnityEngine.Object.Destroy(_w.Root);
		}
	}

	private void SubmitCommand(string text) {
		if (!string.IsNullOrWhiteSpace(text)) {
			_host.HandleUserCommand(text);
		}
		if (!_usesCustomPrompt && _w.CmdButton != null) {
			ScreenInputBuilder.SetPromptValue(_w.CmdButton, string.Empty);
		}
	}

	public bool RefreshHeaderIfRenamed() {
		if (_disposed || _w.Root == null || _host == null) {
			return false;
		}
		Thing hostThing = _host.ResolveHostThing();
		string rawName = hostThing != null ? hostThing.CustomName : null;
		if (string.Equals(rawName, _lastRawCustomName, StringComparison.Ordinal)) {
			return false;
		}
		_lastRawCustomName = rawName;
		string title = ResolveHeaderTitle(hostThing);
		UiPrimitives.SetTextIfChanged(_w.TitleLabel, $"{title}  [{_host.Terminal.Cols}x{_host.Terminal.Rows}]");
		return true;
	}

	private void UpdateHeader(Vt10RenderSnapshot snap) {
		Thing hostThing = _host.ResolveHostThing();
		_lastRawCustomName = hostThing != null ? hostThing.CustomName : null;
		string title = ResolveHeaderTitle(hostThing);
		UiPrimitives.SetTextIfChanged(_w.TitleLabel, $"{title}  [{snap.Cols}x{snap.Rows}]");
		UiPrimitives.SetTextIfChanged(_w.RxBadgeLabel, snap.HasPendingRx ? "RX *" : "IDLE");
		_w.RxBadgeLabel.color = snap.HasPendingRx ? Vt10UiPalette.Bright : Vt10UiPalette.Muted;
	}

	private string ResolveHeaderTitle(Thing hostThing) {
		string customTitle = hostThing != null ? ScreenBuilder.GetCustomThingTitle(hostThing) : null;
		return string.IsNullOrEmpty(customTitle) ? _host.DefaultTitle : customTitle;
	}

	private void UpdateSoftKeys(Vt10RenderSnapshot snap) {
		bool anyVisible = false;
		string keyHex = ColorUtility.ToHtmlStringRGB(Vt10UiPalette.Muted);
		for (int i = 0; i < Vt10TerminalState.SoftKeyCount; i++) {
			string label = snap.SoftKeys[i];
			bool visible = !string.IsNullOrEmpty(label);
			_w.SoftKeyButtons[i].gameObject.SetActive(visible);
			if (visible) {
				string safeLabel = UiTextFormatter.EscapeRichText(label);
				UiPrimitives.SetTextIfChanged(_w.SoftKeyLabels[i], $"<color=#{keyHex}>[F{i + 1}]</color> {safeLabel}");
				anyVisible = true;
			}
		}
		_w.SoftKeyRow.SetActive(anyVisible);
	}
}

internal static class Vt10ScreenViewBuilder {
	public static Vt10ScreenWidgets Build(
		RectTransform parent,
		IVt10TerminalHost host,
		Action onClearClicked,
		Action<string, string, Action<string>> customPromptCallback,
		Action<string> onSubmitCommand
	) {
		Vt10ScreenWidgets w = new() {
			SoftKeyButtons = new Button[Vt10TerminalState.SoftKeyCount],
			SoftKeyLabels = new TextMeshProUGUI[Vt10TerminalState.SoftKeyCount]
		};

		w.Root = ScreenLayoutBuilder.CreateVerticalView(
			parent,
			"Vt10ScreenView",
			new RectOffset(4, 4, 4, 4),
			spacing: 4f
		);
		ScreenLayoutBuilder.SetFlexibleLayout(w.Root.AddComponent<LayoutElement>(), flexibleWidth: 1f, flexibleHeight: 1f);

		Vt10HeaderBarBuilder.Build(w, host.DefaultTitle, onClearClicked);
		Vt10CrtWellBuilder.Build(w, host.Terminal.Cols, host.Terminal.Rows);
		Vt10ScreenControlBuilder.BuildSoftKeyRow(w, host);

		if (host.SupportsCommandInput) {
			Vt10CommandBarBuilder.Build(w, customPromptCallback, onSubmitCommand);
		}
		return w;
	}
}

internal static class Vt10HeaderBarBuilder {
	public static void Build(
		Vt10ScreenWidgets w,
		string title,
		Action onClearClicked
	) {
		GameObject row = UiPrimitives.CreateChild(
			w.Root.transform,
			"HeaderBar",
			typeof(RectTransform),
			typeof(Image),
			typeof(HorizontalLayoutGroup),
			typeof(LayoutElement)
		);
		UiPrimitives.ConfigureSlicedImage(row.GetComponent<Image>(), ScreenAssets.FlatFill, Vt10UiPalette.HeaderFill, raycastTarget: false);
		UiPrimitives.ConfigureHorizontalLayout(row.GetComponent<HorizontalLayoutGroup>(), spacing: 6f, padding: new RectOffset(8, 6, 2, 2));
		UiPrimitives.SetFixedHeight(row.GetComponent<LayoutElement>(), 22f, flexibleWidth: 1f);

		w.TitleLabel = UiPrimitives.CreateLabel(row.transform, title, 13f, Vt10UiPalette.Primary, FontStyles.Bold);
		UiAssets.ApplyCleanFont(w.TitleLabel);
		w.TitleLabel.enableWordWrapping = false;
		w.TitleLabel.overflowMode = TextOverflowModes.Ellipsis;
		w.TitleLabel.alignment = TextAlignmentOptions.MidlineLeft;
		w.TitleLabel.raycastTarget = false;
		LayoutElement titleLe = w.TitleLabel.gameObject.AddComponent<LayoutElement>();
		titleLe.flexibleWidth = 1f;
		titleLe.preferredHeight = 18f;

		w.RxBadgeLabel = UiPrimitives.CreateLabel(row.transform, string.Empty, 11f, Color.white, FontStyles.Bold);
		UiAssets.ApplyCleanFont(w.RxBadgeLabel);
		w.RxBadgeLabel.enableWordWrapping = false;
		w.RxBadgeLabel.alignment = TextAlignmentOptions.MidlineRight;
		w.RxBadgeLabel.raycastTarget = false;
		UiPrimitives.SetFixedWidth(w.RxBadgeLabel.gameObject, 52f);

		if (onClearClicked != null) {
			Button clrBtn = ScreenButtonBuilder.CreateCompactButton(
				row.transform,
				"CLR",
				onClearClicked,
				width: 42f,
				height: 18f,
				fontSize: 10f,
				variant: ScreenVariant.Neutral
			);
			clrBtn.name = "Btn_Clear";
		}
	}
}

internal static class Vt10CrtWellBuilder {
	public static void Build(Vt10ScreenWidgets w, int cols, int rows) {
		GameObject bezel = UiPrimitives.CreateChild(
			w.Root.transform,
			"CrtBezel",
			typeof(RectTransform),
			typeof(Image),
			typeof(LayoutElement)
		);
		UiPrimitives.ConfigureSlicedImage(bezel.GetComponent<Image>(), ScreenAssets.FlatFill, Vt10UiPalette.Border, raycastTarget: false);
		LayoutElement bezelLe = bezel.GetComponent<LayoutElement>();
		bezelLe.flexibleWidth = 1f;
		bezelLe.flexibleHeight = 1f;
		bezelLe.minHeight = 96f;

		GameObject glass = UiPrimitives.CreateChild(bezel.transform, "CrtGlass", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
		UiPrimitives.StretchFull(glass.GetComponent<RectTransform>(), 2f, 2f);
		UiPrimitives.ConfigureSlicedImage(glass.GetComponent<Image>(), ScreenAssets.FlatFill, Vt10UiPalette.Background, raycastTarget: false);

		GameObject textGo = UiPrimitives.CreateChild(glass.transform, "CrtText", typeof(RectTransform), typeof(TextMeshProUGUI));
		UiPrimitives.StretchFull(textGo.GetComponent<RectTransform>(), 6f, 5f);
		w.CrtText = textGo.GetComponent<TextMeshProUGUI>();
		UiAssets.ApplyCleanFont(w.CrtText);
		w.CrtText.richText = true;
		w.CrtText.enableWordWrapping = false;
		w.CrtText.overflowMode = TextOverflowModes.Truncate;
		w.CrtText.alignment = TextAlignmentOptions.TopLeft;
		w.CrtText.enableAutoSizing = false;
		w.CrtText.fontSize = cols >= Vt10TerminalState.Vt10Cols ? 12.5f : 13.5f;
		w.CrtText.lineSpacing = 0f;
		w.CrtText.raycastTarget = false;

		Vt10GridFontFitter fitter = textGo.AddComponent<Vt10GridFontFitter>();
		fitter.Configure(w.CrtText, cols, rows);
	}
}

internal sealed class Vt10GridFontFitter : MonoBehaviour {
	private const float MinFontSize = 7f;
	private const float MaxFontSize = 48f;

	private TextMeshProUGUI _target;
	private int _cols;
	private int _rows;

	public void Configure(TextMeshProUGUI target, int cols, int rows) {
		_target = target;
		_cols = cols;
		_rows = rows;
		Fit();
	}

	private void OnEnable() => Fit();

	private void OnRectTransformDimensionsChange() => Fit();

	private void Fit() {
		if (_target == null || _cols <= 0 || _rows <= 0) {
			return;
		}
		Rect rect = ((RectTransform)transform).rect;
		if (rect.width <= 1f || rect.height <= 1f) {
			return;
		}
		float byWidth = rect.width / (_cols * 0.62f);
		float byHeight = rect.height / (_rows * 1.15f);
		float fitted = Mathf.Floor(Mathf.Clamp(Mathf.Min(byWidth, byHeight), MinFontSize, MaxFontSize) * 2f) * 0.5f;
		if (Mathf.Abs(_target.fontSize - fitted) > 0.01f) {
			_target.fontSize = fitted;
		}
	}
}

internal static class Vt10ScreenControlBuilder {
	public static void BuildSoftKeyRow(Vt10ScreenWidgets w, IVt10TerminalHost host) {
		GameObject row = ScreenBuilder.CreateRow(w.Root.transform, "SoftKeyRow", height: 26f, spacing: 4f);
		for (int i = 0; i < Vt10TerminalState.SoftKeyCount; i++) {
			int keyNumber = i + 1;
			Button btn = ScreenButtonBuilder.CreateCompactButton(
				row.transform,
				$"F{keyNumber}",
				() => host.HandleUserSoftKey(keyNumber),
				width: -1f,
				height: 26f,
				fontSize: 11f,
				variant: ScreenVariant.Neutral
			);
			btn.name = $"SoftKey_F{keyNumber}";
			btn.colors = Vt10UiPalette.SoftKeyColors;

			LayoutElement le = btn.GetComponent<LayoutElement>();
			le.minWidth = 28f;

			TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>(true);
			if (label != null) {
				UiAssets.ApplyCleanFont(label);
				label.richText = true;
				label.color = Vt10UiPalette.Primary;
			}

			w.SoftKeyButtons[i] = btn;
			w.SoftKeyLabels[i] = label;
			btn.gameObject.SetActive(false);
		}
		row.SetActive(false);
		w.SoftKeyRow = row;
	}
}

internal static class Vt10CommandBarBuilder {
	public static void Build(
		Vt10ScreenWidgets w,
		Action<string, string, Action<string>> customPromptCallback,
		Action<string> onSubmitCommand
	) {
		GameObject row = ScreenBuilder.CreateRow(w.Root.transform, "CommandBar", height: 28f, spacing: 4f);
		if (customPromptCallback != null) {
			w.CmdButton = ScreenButtonBuilder.CreateCompactButton(
				row.transform,
				"> Command",
				() => customPromptCallback("VT10", "Command", onSubmitCommand),
				width: -1f,
				height: 28f,
				fontSize: 12f,
				variant: ScreenVariant.Neutral
			);
			TextMeshProUGUI cmdLabel = w.CmdButton.GetComponentInChildren<TextMeshProUGUI>(true);
			if (cmdLabel != null) {
				cmdLabel.alignment = TextAlignmentOptions.MidlineLeft;
			}
			return;
		}

		var (promptBtn, _) = ScreenInputBuilder.CreatePrompt(
			row.transform,
			promptTitle: "VT10",
			placeholder: "> Command",
			initialValue: string.Empty,
			onSubmitted: onSubmitCommand,
			height: 28f
		);
		if (promptBtn != null && promptBtn.TryGetComponent(out ScreenInlineInput inlineInput)) {
			inlineInput.SubmitOnBlur = false;
			inlineInput.MaxLength = Vt10TerminalState.MaxCommandLength;
		}
		w.CmdButton = promptBtn;
	}
}
