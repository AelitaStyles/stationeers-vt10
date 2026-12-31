// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using LaunchPadBooster;
using Stationeers.ModKit;
using Stationeers.PrefabKit;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using StationeersMods.Interface;
using UnityEngine;

namespace Vt10;

/// <summary>
/// Registers LaunchPadBooster SaveData, networking, and <see cref="ModLifecycle"/> teardown hooks.
/// </summary>
internal static class Vt10Bootstrap {
	public static Mod CreateBoosterMod(string guid, string version) {
		Mod mod = new(guid, version);
		mod.AddSaveDataType<Vt10MotherboardSaveData>();
		mod.AddSaveDataType<Vt08CircuitboardSaveData>();
		Vt10Network.Configure(mod);
		return mod;
	}

	public static void ConfigureLifecycle(ModLifecycle lifecycle) {
		lifecycle.Clear();
		lifecycle.OnPrefabsLoaded(Vt10PrefabRegistrar.EnsureRegistered);
		lifecycle.OnBeforePopulateInputPrefabs(Vt10PrefabRegistrar.EnsureRegistered);
		lifecycle.OnInputPrefabsPopulated(Vt10PrefabRegistrar.SyncThumbnailsAndRecipes);
		lifecycle.OnBeforeStationpediaInitialize(Vt10PrefabRegistrar.SyncThumbnailsAndRecipes);
		lifecycle.OnAfterLoadDataFiles(Vt10PrefabRegistrar.SyncThumbnailsAndRecipes);
		lifecycle.OnClearWorld(ClearWorldState);
		lifecycle.OnClearPrefabs(ClearPrefabState);
		lifecycle.OnShutdown(ShutdownModState);
	}

	private static void ClearWorldState() {
		Vt10HostRegistry.ClearSessionState();
		Vt10Network.ClearSessionState();
		Vt10StringTable.Clear();
		CircuitboardScreenHost.ClearSessionState();
	}

	private static void ClearPrefabState() {
		Vt10PrefabRegistrar.Reset();
		PrefabCloneHelper.Reset();
	}

	private static void ShutdownModState() {
		StandaloneCircuitboardHelper.Shutdown();
		ClearWorldState();
		Vt10PrefabRegistrar.Reset();
		PrefabCloneHelper.Reset();
		PrefabLocalization.Reset();
		PrefabStationpedia.Reset();
		ScreenKit.Shutdown();
		UiKit.Shutdown();
	}
}

/// <summary>
/// BepInEx and StationeersLaunchPad entry point for VT10.
/// </summary>
[StationeersMod(PluginGuid, PluginName, PluginVersion)]
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Vt10Plugin : BaseUnityPlugin {
	public const string PluginGuid = ThisAssembly.ModInfo.AssemblyGuid;
	public const string PluginName = ThisAssembly.ModInfo.AssemblyName;
	public const string PluginVersion = ThisAssembly.ModInfo.Version;
	public const string PluginVersionGit = ThisAssembly.ModInfo.VersionGit;

	public static readonly string PluginBuildTime =
		ThingLifetime.FormatLocalBuildTime(ThisAssembly.ModInfo.BuiltTime);

	internal static ManualLogSource Log { get; private set; }
	internal static Mod BoosterMod { get; private set; }
	internal static Harmony HarmonyInstance { get; private set; }
	internal static ModLifecycle Lifecycle { get; } = new();

	private bool _initialized;

	private void Awake() {
		Log = Logger;

		try {
			Log.LogInfo(
				$"Awake (Guid: {PluginGuid}, Version: {PluginVersionGit}, BuildTime: {PluginBuildTime})"
			);

			BoosterMod = Vt10Bootstrap.CreateBoosterMod(PluginGuid, PluginVersion);
			Vt10Bootstrap.ConfigureLifecycle(Lifecycle);
			Vt10StationpediaRegistrar.Register();

			HarmonyInstance = new Harmony(PluginGuid);
			HarmonyInstance.PatchAll();
			Lifecycle.Patch(HarmonyInstance, ex => Log?.LogError($"Error during lifecycle callback: {ex}"));
			_initialized = true;
		} catch (Exception ex) {
			Log.LogError($"Error during Awake: {ex}");
		}
	}

	private void Update() {
		if (_initialized) {
			Vt10HostRegistry.TickExternalHosts(Time.unscaledTime);
		}
	}

	private void OnDestroy() {
		_initialized = false;
		Logger.LogInfo($"OnDestroy (Version: {PluginVersionGit})");
		Lifecycle.RunShutdown(ex => Logger.LogError($"Error during OnDestroy: {ex}"));
		Lifecycle.Clear();
		HarmonyInstance?.UnpatchSelf();
		HarmonyInstance = null;
		BoosterMod = null;
	}
}
