// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Text;
using Stationeers.UiKit;

namespace Vt10;

/// <summary>
/// Converts a <see cref="Vt10RenderSnapshot"/> into run-length-optimised TextMeshPro rich text
/// with fixed monospace cell width, phosphor colour attributes, inverse video, and safe tag escaping.
/// </summary>
public static class Vt10RichTextRenderer {
	/// <summary>Renders the full CRT grid into a TMP rich-text string.</summary>
	public static string Render(Vt10RenderSnapshot snapshot) {
		if (snapshot == null || snapshot.Cols <= 0 || snapshot.Rows <= 0) {
			return string.Empty;
		}

		int cols = snapshot.Cols;
		int rows = snapshot.Rows;
		Vt10PhosphorTheme theme = snapshot.Theme;

		StringBuilder sb = new((cols * rows) + 128);
		sb.Append("<mspace=0.60em>");

		byte activeAttr = 0xFF;
		bool inverseOpen = false;
		bool colourOpen = false;

		for (int row = 0; row < rows; row++) {
			if (row > 0) {
				sb.Append('\n');
			}
			int rowStart = row * cols;
			for (int col = 0; col < cols; col++) {
				int idx = rowStart + col;
				byte attr = snapshot.Attrs[idx];
				if (attr != activeAttr) {
					SwitchAttribute(sb, theme, attr, ref colourOpen, ref inverseOpen);
					activeAttr = attr;
				}
				AppendEscapedChar(sb, snapshot.Chars[idx]);
			}
		}

		if (inverseOpen) {
			sb.Append("</mark>");
		}
		if (colourOpen) {
			sb.Append("</color>");
		}
		sb.Append("</mspace>");
		return sb.ToString();
	}

	private static void SwitchAttribute(
		StringBuilder sb,
		Vt10PhosphorTheme theme,
		byte nextAttr,
		ref bool colourOpen,
		ref bool inverseOpen
	) {
		if (inverseOpen) {
			sb.Append("</mark>");
			inverseOpen = false;
		}
		if (colourOpen) {
			sb.Append("</color>");
			colourOpen = false;
		}

		string fgHex = Vt10ThemePalette.ResolveForegroundHex(theme, nextAttr);
		if (Vt10ThemePalette.IsInverse(nextAttr)) {
			// TMP renders <mark> over glyph quads, so keep highlight alpha translucent over bright white text.
			sb.Append("<mark=");
			sb.Append(fgHex);
			sb.Append("44><color=");
			sb.Append(Vt10ThemePalette.DefaultBrightHex);
			sb.Append('>');
			inverseOpen = true;
			colourOpen = true;
		} else {
			sb.Append("<color=");
			sb.Append(fgHex);
			sb.Append('>');
			colourOpen = true;
		}
	}

	private static void AppendEscapedChar(StringBuilder sb, char c) =>
		UiTextFormatter.AppendEscapedChar(sb, c >= ' ' && c <= '\u007e' ? c : ' ');
}
