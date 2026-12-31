// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Networking;
using Assets.Scripts.Objects;
using LaunchPadBooster;
using LaunchPadBooster.Networking;
using Stationeers.ModKit.Networking;

namespace Vt10;

/// <summary>
/// Coordinates LaunchPadBooster multiplayer networking, throttled server-to-client snapshots,
/// client-to-server input dispatch, and late-join state hydration for VT10/VT08 terminals.
/// </summary>
internal static class Vt10Network {
	public const float ServerSyncIntervalSeconds = 0.2f;
	private const int MaxJoinSnapshots = 256;

	private readonly struct SnapshotKey : IEquatable<SnapshotKey> {
		public readonly long TargetId;
		public readonly bool IsExternal;

		public SnapshotKey(long targetId, bool isExternal) {
			TargetId = targetId;
			IsExternal = isExternal;
		}

		public bool Equals(SnapshotKey other) => TargetId == other.TargetId && IsExternal == other.IsExternal;
		public override bool Equals(object obj) => obj is SnapshotKey other && Equals(other);
		public override int GetHashCode() => unchecked((TargetId.GetHashCode() * 397) ^ (IsExternal ? 1 : 0));
	}

	private static readonly Dictionary<SnapshotKey, Vt10SnapshotMessage> PendingSnapshots = new();

	public static void Configure(Mod mod) {
		mod.Networking.Required = true;
		mod.Networking.VersionValidator = VersionValidators.SameMinor(mod);
		mod.Networking.JoinSuffixSerializer = new Vt10JoinSuffixSerializer();
		mod.Networking.RegisterMessage<Vt10SnapshotMessage>();
		mod.Networking.RegisterMessage<Vt10InputMessage>();
	}

	public static void TickServerSync(
		IVt10TerminalHost host,
		float now,
		ref long lastBroadcastVersion,
		ref float nextBroadcastTime
	) {
		if (!NetworkManager.IsServer || host == null || host.NetworkTargetId == 0L) {
			return;
		}
		long version = host.Terminal.Version;
		if (version == lastBroadcastVersion || now < nextBroadcastTime) {
			return;
		}
		lastBroadcastVersion = version;
		nextBroadcastTime = now + ServerSyncIntervalSeconds;
		BroadcastSnapshot(host);
	}

	public static void BroadcastSnapshot(IVt10TerminalHost host) {
		if (host == null || host.NetworkTargetId == 0L) {
			return;
		}
		new Vt10SnapshotMessage(host).BroadcastToClients();
	}

	public static void DispatchUserInput(
		IVt10TerminalHost host,
		Vt10InputAction action,
		int intArg = 0,
		string textArg = ""
	) {
		if (host == null) {
			return;
		}

		if (NetworkManager.IsClient && !NetworkManager.IsServer) {
			if (host.NetworkTargetId != 0L) {
				new Vt10InputMessage(host.NetworkTargetId, host.IsExternalHost, action, intArg, textArg).SendToPeers();
			}
			return;
		}

		bool broadcastImmediately = ApplyAuthoritativeAction(host, action, intArg, textArg);
		if (broadcastImmediately && NetworkManager.IsServer) {
			BroadcastSnapshot(host);
		}
	}

	public static void HandleServerInput(Vt10InputMessage msg, long senderClientId) {
		if (msg == null || msg.TargetId == 0L) {
			return;
		}
		if (!Vt10HostRegistry.TryFindNetworkTarget(msg.TargetId, msg.IsExternalHost, out IVt10TerminalHost host)) {
			return;
		}
		Thing hostThing = host.ResolveHostThing();
		if (hostThing == null || !HeldItemValidation.TryValidateSenderInRange(senderClientId, hostThing.Position, 10f, out _)) {
			return;
		}
		Vt10InputAction action = (Vt10InputAction)msg.Action;
		bool broadcastImmediately = ApplyAuthoritativeAction(host, action, msg.IntArg, msg.TextArg);
		if (broadcastImmediately) {
			BroadcastSnapshot(host);
		}
	}

	public static void ApplyIncomingSnapshot(Vt10SnapshotMessage msg) {
		if (msg == null || msg.TargetId == 0L) {
			return;
		}
		if (Vt10HostRegistry.TryFindNetworkTarget(msg.TargetId, msg.IsExternalHost, out IVt10TerminalHost host)) {
			host.ApplyNetworkSnapshot(
				Vt10ThemePalette.Clamp(msg.Theme),
				msg.CursorRow,
				msg.CursorCol,
				msg.HasPendingRx,
				msg.SoftKeys,
				msg.CellBytes
			);
			return;
		}

		if (PendingSnapshots.Count < MaxJoinSnapshots) {
			PendingSnapshots[new SnapshotKey(msg.TargetId, msg.IsExternalHost)] = msg;
		}
	}

	public static void TryConsumePendingSnapshot(IVt10TerminalHost host) {
		if (host == null || host.NetworkTargetId == 0L || PendingSnapshots.Count == 0) {
			return;
		}
		SnapshotKey key = new(host.NetworkTargetId, host.IsExternalHost);
		if (PendingSnapshots.TryGetValue(key, out Vt10SnapshotMessage msg)) {
			PendingSnapshots.Remove(key);
			host.ApplyNetworkSnapshot(
				Vt10ThemePalette.Clamp(msg.Theme),
				msg.CursorRow,
				msg.CursorCol,
				msg.HasPendingRx,
				msg.SoftKeys,
				msg.CellBytes
			);
		}
	}

	public static void ClearSessionState() {
		PendingSnapshots.Clear();
	}

	private static bool ApplyAuthoritativeAction(
		IVt10TerminalHost host,
		Vt10InputAction action,
		int intArg,
		string textArg
	) {
		switch (action) {
			case Vt10InputAction.SoftKey:
				host.Terminal.EnqueueSoftKey(intArg);
				return true;
			case Vt10InputAction.Command:
				if (host.SupportsCommandInput) {
					host.Terminal.EnqueueCommand(textArg);
					return true;
				}
				return false;
			case Vt10InputAction.SetTheme:
				host.Terminal.SetTheme(Vt10ThemePalette.Clamp(intArg));
				return true;
			case Vt10InputAction.Clear:
				host.Terminal.Clear();
				return true;
			default:
				return false;
		}
	}

	private sealed class Vt10JoinSuffixSerializer : IJoinSuffixSerializer {
		public void SerializeJoinSuffix(RocketBinaryWriter writer) {
			List<IVt10TerminalHost> hosts = Vt10HostRegistry.SnapshotAllHosts();
			int count = Math.Min(hosts.Count, MaxJoinSnapshots);
			writer.WriteInt32(count);
			for (int i = 0; i < count; i++) {
				new Vt10SnapshotMessage(hosts[i]).Serialize(writer);
			}
		}

		public void DeserializeJoinSuffix(RocketBinaryReader reader) {
			int rawCount = reader.ReadInt32();
			if (rawCount <= 0 || rawCount > MaxJoinSnapshots) {
				return;
			}
			for (int i = 0; i < rawCount; i++) {
				Vt10SnapshotMessage msg = new();
				msg.Deserialize(reader);
				ApplyIncomingSnapshot(msg);
			}
		}
	}
}
