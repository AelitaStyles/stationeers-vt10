// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Assets.Scripts.Networking;
using LaunchPadBooster.Networking;
using Stationeers.ModKit;

namespace Vt10;

/// <summary>
/// Client-to-server interactive actions triggered from a VT10/VT08 WorldSpace screen.
/// </summary>
public enum Vt10InputAction : byte {
	SoftKey = 1,
	Command = 2,
	SetTheme = 3,
	Clear = 4
}

/// <summary>
/// Server-to-client snapshot synchronising a terminal's phosphor theme, soft-key labels, cursor, RX badge, and RLE cell grid.
/// </summary>
public sealed class Vt10SnapshotMessage : INetworkMessage {
	private const int MaxCellPayloadBytes = 8192;

	public long TargetId { get; set; }
	public bool IsExternalHost { get; set; }
	public byte Theme { get; set; }
	public byte CursorRow { get; set; }
	public byte CursorCol { get; set; }
	public bool HasPendingRx { get; set; }
	public string[] SoftKeys { get; set; } = new string[Vt10TerminalState.SoftKeyCount];
	public byte[] CellBytes { get; set; } = Array.Empty<byte>();

	public Vt10SnapshotMessage() { }

	public Vt10SnapshotMessage(IVt10TerminalHost host) {
		if (host == null) {
			return;
		}
		Vt10NetworkSnapshot snap = host.Terminal.ExportNetworkSnapshot();
		TargetId = host.NetworkTargetId;
		IsExternalHost = host.IsExternalHost;
		Theme = (byte)snap.Theme;
		CursorRow = (byte)Math.Max(0, Math.Min(snap.CursorRow, 255));
		CursorCol = (byte)Math.Max(0, Math.Min(snap.CursorCol, 255));
		HasPendingRx = snap.HasPendingRx;
		SoftKeys = snap.SoftKeys;
		CellBytes = snap.CellBytes;
	}

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt64(TargetId);
		writer.WriteBoolean(IsExternalHost);
		writer.WriteByte(Theme);
		writer.WriteByte(CursorRow);
		writer.WriteByte(CursorCol);
		writer.WriteBoolean(HasPendingRx);
		for (int i = 0; i < Vt10TerminalState.SoftKeyCount; i++) {
			string key = SoftKeys != null && i < SoftKeys.Length ? SoftKeys[i] : string.Empty;
			writer.WriteString(key ?? string.Empty);
		}
		BinaryIoHelper.WriteByteArray(writer, CellBytes);
	}

	public void Deserialize(RocketBinaryReader reader) {
		TargetId = reader.ReadInt64();
		IsExternalHost = reader.ReadBoolean();
		Theme = reader.ReadByte();
		CursorRow = reader.ReadByte();
		CursorCol = reader.ReadByte();
		HasPendingRx = reader.ReadBoolean();
		string[] keys = new string[Vt10TerminalState.SoftKeyCount];
		for (int i = 0; i < Vt10TerminalState.SoftKeyCount; i++) {
			keys[i] = reader.ReadString() ?? string.Empty;
		}
		SoftKeys = keys;
		CellBytes = BinaryIoHelper.ReadByteArray(reader, MaxCellPayloadBytes);
	}

	public void Process(long clientId) {
		if (NetworkManager.IsServer) {
			return;
		}
		Vt10Network.ApplyIncomingSnapshot(this);
	}
}

/// <summary>
/// Client-to-server input message carrying a soft-key click, command submission, theme change, or clear request.
/// </summary>
public sealed class Vt10InputMessage : INetworkMessage {
	public long TargetId { get; set; }
	public bool IsExternalHost { get; set; }
	public byte Action { get; set; }
	public int IntArg { get; set; }
	public string TextArg { get; set; } = string.Empty;

	public Vt10InputMessage() { }

	public Vt10InputMessage(long targetId, bool isExternalHost, Vt10InputAction action, int intArg = 0, string textArg = "") {
		TargetId = targetId;
		IsExternalHost = isExternalHost;
		Action = (byte)action;
		IntArg = intArg;
		TextArg = textArg ?? string.Empty;
	}

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt64(TargetId);
		writer.WriteBoolean(IsExternalHost);
		writer.WriteByte(Action);
		writer.WriteInt32(IntArg);
		writer.WriteString(TextArg ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		TargetId = reader.ReadInt64();
		IsExternalHost = reader.ReadBoolean();
		Action = reader.ReadByte();
		IntArg = reader.ReadInt32();
		string text = reader.ReadString() ?? string.Empty;
		if (text.Length > Vt10TerminalState.MaxCommandLength) {
			text = text.Substring(0, Vt10TerminalState.MaxCommandLength);
		}
		TextArg = text;
	}

	public void Process(long clientId) {
		if (!NetworkManager.IsServer) {
			return;
		}
		Vt10Network.HandleServerInput(this, clientId);
	}
}
