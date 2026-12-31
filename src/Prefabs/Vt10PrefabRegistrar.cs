// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Objects.Motherboards;
using Reagents;
using Stationeers.PrefabKit;
using UnityEngine;

namespace Vt10;

/// <summary>
/// Registers <c>MotherboardVT10</c> and <c>CircuitboardVT08</c> prefabs, localisation strings,
/// generated thumbnails, and Tier 1 Electronics Printer recipes.
/// </summary>
internal static class Vt10PrefabRegistrar {
	public const string Vt10PrefabName = "MotherboardVT10";
	public const string Vt10DisplayName = "Motherboard (VT10)";
	public const string Vt08PrefabName = "CircuitboardVT08";
	public const string Vt08DisplayName = "Circuitboard (VT08)";

	private const string Vt10SourceName = "MotherboardLogic";

	public static readonly int Vt10PrefabHash = Animator.StringToHash(Vt10PrefabName);
	public static readonly int Vt08PrefabHash = Animator.StringToHash(Vt08PrefabName);

	private static readonly SwapPrefabRegistrar<LogicMotherboard, Vt10Motherboard> Vt10Registrar = new(
		sourceName: Vt10SourceName,
		prefabName: Vt10PrefabName,
		displayName: Vt10DisplayName,
		description: "Low-cost Recatek 40x14 serial terminal for desktop Computers with six soft-keys, a command prompt, and two-way IC10 port I/O.\n"
			+ $"{{LINK:{Vt10StationpediaRegistrar.GuideKey};Recatek VT Terminals}}",
		accentHue: null,
		thumbnailName: "MotherboardVT10_Thumb",
		tier: MachineTier.TierOne,
		recipeFactory: CreateVt10Recipe,
		logInfo: msg => Vt10Plugin.Log?.LogInfo(msg),
		logError: msg => Vt10Plugin.Log?.LogError(msg)
	);

	private static readonly CircuitboardPrefabRegistrar<Vt08Circuitboard> Vt08Registrar = new(
		prefabName: Vt08PrefabName,
		displayName: Vt08DisplayName,
		description: "Compact Recatek 32x10 serial terminal for Consoles with six soft-keys and two-way IC10 port I/O.\n"
			+ $"{{LINK:{Vt10StationpediaRegistrar.GuideKey};Recatek VT Terminals}}",
		pcbAccentHue: null,
		thumbnailName: "CircuitboardVT08_Thumb",
		tier: MachineTier.TierOne,
		recipeFactory: CreateVt08Recipe,
		blockConfigMode: true,
		logInfo: msg => Vt10Plugin.Log?.LogInfo(msg),
		logError: msg => Vt10Plugin.Log?.LogError(msg)
	);

	public static void EnsureRegistered() {
		Vt10Registrar.Register();
		Vt08Registrar.Register();
	}

	public static void SyncThumbnailsAndRecipes() {
		EnsureRegistered();
		Vt10Registrar.EnsureRecipesRegistered();
		Vt08Registrar.EnsureRecipesRegistered();
	}

	public static void Reset() {
		Vt10Registrar.Reset();
		Vt08Registrar.Reset();
	}

	private static Recipe CreateVt10Recipe() => new() {
		Time = 8f,
		Energy = 600f,
		Iron = 4f,
		Copper = 4f,
		Gold = 2f,
		Silicon = 2f
	};

	private static Recipe CreateVt08Recipe() => new() {
		Time = 6f,
		Energy = 500f,
		Iron = 2f,
		Copper = 4f,
		Gold = 2f,
		Silicon = 2f
	};
}
