// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Xml.Serialization;
using Assets.Scripts.Objects.Items;

namespace Vt10;

/// <summary>
/// Persists phosphor theme, soft-key labels, and screen buffer for <c>CircuitboardVT08</c>.
/// Registered via <c>BoosterMod.AddSaveDataType&lt;Vt08CircuitboardSaveData&gt;()</c>.
/// </summary>
[XmlInclude(typeof(Vt08CircuitboardSaveData))]
public sealed class Vt08CircuitboardSaveData : CircuitboardSaveData {
	[XmlElement]
	public string TerminalPayload { get; set; } = string.Empty;
}
