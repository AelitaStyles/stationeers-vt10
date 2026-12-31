// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Xml.Serialization;
using Assets.Scripts.Objects.Items;

namespace Vt10;

/// <summary>
/// Persists phosphor theme, soft-key labels, and screen buffer for <c>MotherboardVT10</c>.
/// Registered via <c>BoosterMod.AddSaveDataType&lt;Vt10MotherboardSaveData&gt;()</c>.
/// </summary>
[XmlInclude(typeof(Vt10MotherboardSaveData))]
public class Vt10MotherboardSaveData : MotherboardSaveData {
	[XmlElement]
	public string TerminalPayload { get; set; } = string.Empty;
}
