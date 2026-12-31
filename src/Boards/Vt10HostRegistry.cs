// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Collections.Generic;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Objects.Pipes;

namespace Vt10;

/// <summary>
/// Thread-safe registry mapping active VT10/VT08 hardware boards and external <see cref="Vt10Api"/>
/// hosts so off-thread IC10 callbacks and multiplayer handlers never invoke Unity <c>GetComponent</c>.
/// </summary>
internal static class Vt10HostRegistry {
	private static readonly ConcurrentDictionary<Motherboard, IVt10TerminalHost> ByMotherboard = new();
	private static readonly ConcurrentDictionary<long, IVt10TerminalHost> BoardsByRefId = new();
	private static readonly ConcurrentDictionary<long, ExternalVt10Host> ExternalByHostId = new();

	public static void RegisterBoard(Motherboard board, IVt10TerminalHost host) {
		if (ReferenceEquals(board, null) || host == null) {
			return;
		}
		ByMotherboard[board] = host;
		if (board.ReferenceId != 0L) {
			BoardsByRefId[board.ReferenceId] = host;
		}
	}

	public static void RefreshBoardReferenceId(Motherboard board, IVt10TerminalHost host) {
		if (ReferenceEquals(board, null) || host == null) {
			return;
		}
		if (board.ReferenceId != 0L) {
			BoardsByRefId[board.ReferenceId] = host;
		}
	}

	public static void UnregisterBoard(Motherboard board, long lastRefId) {
		if (!ReferenceEquals(board, null)) {
			ByMotherboard.TryRemove(board, out _);
			if (board.ReferenceId != 0L) {
				BoardsByRefId.TryRemove(board.ReferenceId, out _);
			}
		}
		if (lastRefId != 0L) {
			BoardsByRefId.TryRemove(lastRefId, out _);
		}
	}

	public static ExternalVt10Host RegisterExternal(long hostReferenceId, int cols, int rows) {
		if (hostReferenceId == 0L) {
			return null;
		}
		return ExternalByHostId.AddOrUpdate(
			hostReferenceId,
			id => new ExternalVt10Host(id, cols, rows),
			(id, existing) => existing.Terminal.Cols == cols && existing.Terminal.Rows == rows
				? existing
				: new ExternalVt10Host(id, cols, rows)
		);
	}

	public static void UnregisterExternal(long hostReferenceId) {
		if (hostReferenceId != 0L) {
			ExternalByHostId.TryRemove(hostReferenceId, out _);
		}
	}

	public static bool TryGetExternal(long hostReferenceId, out ExternalVt10Host host) =>
		ExternalByHostId.TryGetValue(hostReferenceId, out host);

	/// <summary>
	/// Thread-safe resolution from any <see cref="ILogicable"/> target (Computer or Console)
	/// to its active <see cref="IVt10TerminalHost"/> without touching Unity APIs.
	/// </summary>
	public static bool TryResolveHost(ILogicable device, out IVt10TerminalHost host) {
		host = null;
		if (ReferenceEquals(device, null)) {
			return false;
		}
		if (device is IComputer computer) {
			Motherboard mb = computer.CurrentMotherboard;
			if (!ReferenceEquals(mb, null) && ByMotherboard.TryGetValue(mb, out host)) {
				return true;
			}
		}
		if (ExternalByHostId.TryGetValue(device.ReferenceId, out ExternalVt10Host ext)) {
			host = ext;
			return true;
		}
		return false;
	}

	public static bool TryFindNetworkTarget(long targetId, bool isExternal, out IVt10TerminalHost host) {
		if (isExternal) {
			if (ExternalByHostId.TryGetValue(targetId, out ExternalVt10Host ext)) {
				host = ext;
				return true;
			}
			host = null;
			return false;
		}
		if (BoardsByRefId.TryGetValue(targetId, out host)) {
			return true;
		}
		foreach (KeyValuePair<Motherboard, IVt10TerminalHost> kvp in ByMotherboard) {
			if (!ReferenceEquals(kvp.Key, null) && kvp.Key.ReferenceId == targetId) {
				BoardsByRefId[targetId] = kvp.Value;
				host = kvp.Value;
				return true;
			}
		}
		host = null;
		return false;
	}

	public static List<IVt10TerminalHost> SnapshotAllHosts() {
		List<IVt10TerminalHost> list = new();
		foreach (IVt10TerminalHost board in ByMotherboard.Values) {
			if (board != null && board.NetworkTargetId != 0L) {
				list.Add(board);
			}
		}
		foreach (ExternalVt10Host ext in ExternalByHostId.Values) {
			if (ext != null && ext.NetworkTargetId != 0L) {
				list.Add(ext);
			}
		}
		return list;
	}

	public static void TickExternalHosts(float now) {
		if (ExternalByHostId.IsEmpty) {
			return;
		}
		foreach (ExternalVt10Host ext in ExternalByHostId.Values) {
			ext?.TickServerSync(now);
		}
	}

	public static void ClearSessionState() {
		ByMotherboard.Clear();
		BoardsByRefId.Clear();
		ExternalByHostId.Clear();
	}
}
