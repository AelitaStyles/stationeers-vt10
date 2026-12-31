// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Motherboards;
using Assets.Scripts.Objects.Pipes;
using HarmonyLib;
using ConsoleDevice = Assets.Scripts.Objects.Electrical.Console;

namespace Vt10;

/// <summary>
/// Routes IC10 <c>put</c>/<c>putd</c>/<c>get</c>/<c>getd</c>/<c>clr</c>/<c>clrd</c> operations
/// and <see cref="Computer"/> logic reads/writes into active <see cref="IVt10TerminalHost"/> instances.
/// </summary>
internal static class ComputerStackPatches {
	[HarmonyPatch(typeof(ProgrammableChip._PUT_Operation), nameof(ProgrammableChip._PUT_Operation.Execute))]
	private static class PutOperationPatch {
		[HarmonyPrefix]
		private static bool Prefix(ProgrammableChip._PUT_Operation __instance, int index, ref int __result) {
			ILogicable device = __instance._DeviceRef.GetDevice(__instance._Chip.CircuitHousing);
			if (device == null || !Vt10HostRegistry.TryResolveHost(device, out IVt10TerminalHost host)) {
				return true;
			}
			double value = __instance._Argument1.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			int port = __instance._StackIndex.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			Vt10Protocol.WritePort(host.Terminal, port, value);
			__instance._Chip.CircuitHousing.HasPut();
			__result = index + 1;
			return false;
		}
	}

	[HarmonyPatch(typeof(ProgrammableChip._PUTD_Operation), nameof(ProgrammableChip._PUTD_Operation.Execute))]
	private static class PutdOperationPatch {
		[HarmonyPrefix]
		private static bool Prefix(ProgrammableChip._PUTD_Operation __instance, int index, ref int __result) {
			int deviceId = __instance._DeviceId.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			ILogicable device = __instance._Chip.CircuitHousing.GetLogicableFromId(deviceId);
			if (device == null || !Vt10HostRegistry.TryResolveHost(device, out IVt10TerminalHost host)) {
				return true;
			}
			double value = __instance._Argument1.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			int port = __instance._StackIndex.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			Vt10Protocol.WritePort(host.Terminal, port, value);
			__instance._Chip.CircuitHousing.HasPut();
			__result = index + 1;
			return false;
		}
	}

	[HarmonyPatch(typeof(ProgrammableChip._GET_Operation), nameof(ProgrammableChip._GET_Operation.Execute))]
	private static class GetOperationPatch {
		[HarmonyPrefix]
		private static bool Prefix(ProgrammableChip._GET_Operation __instance, int index, ref int __result) {
			ILogicable device = __instance._DeviceRef.GetDevice(__instance._Chip.CircuitHousing);
			if (device == null || !Vt10HostRegistry.TryResolveHost(device, out IVt10TerminalHost host)) {
				return true;
			}
			int registerIndex = __instance._Store.GetVariableIndex(ProgrammableChip._AliasTarget.Register);
			int port = __instance._StackIndex.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			__instance._Chip._Registers[registerIndex] = Vt10Protocol.ReadPort(host.Terminal, port);
			__result = index + 1;
			return false;
		}
	}

	[HarmonyPatch(typeof(ProgrammableChip._GETD_Operation), nameof(ProgrammableChip._GETD_Operation.Execute))]
	private static class GetdOperationPatch {
		[HarmonyPrefix]
		private static bool Prefix(ProgrammableChip._GETD_Operation __instance, int index, ref int __result) {
			int deviceId = __instance._DeviceId.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			ILogicable device = __instance._Chip.CircuitHousing.GetLogicableFromId(deviceId);
			if (device == null || !Vt10HostRegistry.TryResolveHost(device, out IVt10TerminalHost host)) {
				return true;
			}
			int registerIndex = __instance._Store.GetVariableIndex(ProgrammableChip._AliasTarget.Register);
			int port = __instance._StackIndex.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			__instance._Chip._Registers[registerIndex] = Vt10Protocol.ReadPort(host.Terminal, port);
			__result = index + 1;
			return false;
		}
	}

	[HarmonyPatch(typeof(ProgrammableChip._CLR_Operation), nameof(ProgrammableChip._CLR_Operation.Execute))]
	private static class ClrOperationPatch {
		[HarmonyPrefix]
		private static bool Prefix(ProgrammableChip._CLR_Operation __instance, int index, ref int __result) {
			int deviceIndex = __instance._DeviceIndex.GetVariableIndex(ProgrammableChip._AliasTarget.Device);
			ILogicable device = __instance._Chip.CircuitHousing.GetLogicableFromIndex(deviceIndex);
			if (device == null || !Vt10HostRegistry.TryResolveHost(device, out IVt10TerminalHost host)) {
				return true;
			}
			host.Terminal.Clear();
			__result = index + 1;
			return false;
		}
	}

	[HarmonyPatch(typeof(ProgrammableChip._CLRD_Operation), nameof(ProgrammableChip._CLRD_Operation.Execute))]
	private static class ClrdOperationPatch {
		[HarmonyPrefix]
		private static bool Prefix(ProgrammableChip._CLRD_Operation __instance, int index, ref int __result) {
			int deviceId = __instance._DeviceId.GetVariableValue(ProgrammableChip._AliasTarget.Register);
			ILogicable device = __instance._Chip.CircuitHousing.GetLogicableFromId(deviceId);
			if (device == null || !Vt10HostRegistry.TryResolveHost(device, out IVt10TerminalHost host)) {
				return true;
			}
			host.Terminal.Clear();
			__result = index + 1;
			return false;
		}
	}

	[HarmonyPatch(typeof(Device), nameof(Device.CanLogicRead), typeof(LogicType))]
	private static class DeviceCanLogicReadPatch {
		[HarmonyPrefix]
		private static bool Prefix(Device __instance, LogicType logicType, ref bool __result) {
			if (!TryGetNonConsoleComputerHost(__instance, out _)) {
				return true;
			}
			if (logicType is LogicType.Setting or LogicType.Mode or LogicType.Activate) {
				__result = true;
				return false;
			}
			return true;
		}
	}

	[HarmonyPatch(typeof(Device), nameof(Device.CanLogicWrite), typeof(LogicType))]
	private static class DeviceCanLogicWritePatch {
		[HarmonyPrefix]
		private static bool Prefix(Device __instance, LogicType logicType, ref bool __result) {
			if (!TryGetNonConsoleComputerHost(__instance, out _)) {
				return true;
			}
			if (logicType is LogicType.Setting or LogicType.ClearMemory or LogicType.Activate) {
				__result = true;
				return false;
			}
			return true;
		}
	}

	[HarmonyPatch(typeof(Device), nameof(Device.GetLogicValue), typeof(LogicType))]
	private static class DeviceGetLogicValuePatch {
		[HarmonyPrefix]
		private static bool Prefix(Device __instance, LogicType logicType, ref double __result) {
			if (!TryGetNonConsoleComputerHost(__instance, out IVt10TerminalHost host)) {
				return true;
			}
			switch (logicType) {
				case LogicType.Setting:
					__result = Vt10Protocol.ReadPort(host.Terminal, Vt10Protocol.PortRxValue);
					return false;
				case LogicType.Mode:
					__result = Vt10Protocol.ReadPort(host.Terminal, Vt10Protocol.PortRxType);
					return false;
				case LogicType.Activate:
					__result = Vt10Protocol.ReadPort(host.Terminal, Vt10Protocol.PortRxSeq);
					return false;
				default:
					return true;
			}
		}
	}

	[HarmonyPatch(typeof(Device), nameof(Device.SetLogicValue), typeof(LogicType), typeof(double))]
	private static class DeviceSetLogicValuePatch {
		[HarmonyPrefix]
		private static bool Prefix(Device __instance, LogicType logicType, double value) {
			if (!TryGetNonConsoleComputerHost(__instance, out IVt10TerminalHost host)) {
				return true;
			}
			switch (logicType) {
				case LogicType.Setting:
					Vt10Protocol.WriteLogicSetting(host.Terminal, value);
					return false;
				case LogicType.ClearMemory:
					Vt10Protocol.WriteLogicClearMemory(host.Terminal, value);
					return false;
				case LogicType.Activate:
					Vt10Protocol.WriteLogicActivate(host.Terminal, value);
					return false;
				default:
					return true;
			}
		}
	}

	// Consoles already dispatch Vt08Circuitboard logic via ManagedCircuitboardHost.
	private static bool TryGetNonConsoleComputerHost(Device device, out IVt10TerminalHost host) {
		if (device is Computer computer && device is not ConsoleDevice) {
			return Vt10HostRegistry.TryResolveHost(computer, out host);
		}
		host = null;
		return false;
	}
}
