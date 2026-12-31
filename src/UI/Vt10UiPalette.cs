// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Stationeers.ScreenKit;
using Stationeers.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace Vt10;

/// <summary>
/// UIKit-aligned monochrome black-and-white palette for VT10/VT08 terminal screens and controls.
/// </summary>
internal static class Vt10UiPalette {
	public static Color Primary => ScreenTheme.TextPrimary;
	public static Color Bright => Color.white;
	public static Color Muted => ScreenTheme.TextMuted;
	public static Color Background => ScreenTheme.LcdBlack;
	public static Color Border => ScreenTheme.PanelBorder;
	public static Color HeaderFill => ScreenTheme.WellFill;
	public static ColorBlock SoftKeyColors => ScreenTheme.RowColors;
}
