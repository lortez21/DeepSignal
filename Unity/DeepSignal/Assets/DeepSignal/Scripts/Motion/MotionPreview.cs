using System;
using System.Collections.Generic;
using FutuRIFT;
using UnityEngine;

namespace DeepSignal.Motion
{
    public readonly struct MotionCommand
    {
        public readonly float Pitch;
        public readonly float Roll;
        public MotionCommand(float pitch, float roll) { Pitch = pitch; Roll = roll; }
        public bool IsFinite => !float.IsNaN(Pitch) && !float.IsInfinity(Pitch)
            && !float.IsNaN(Roll) && !float.IsInfinity(Roll);
    }

    // Artistic command envelope, not a manufacturer rating or installation calibration.
    // Shared by the local visual preview and the standard-plugin transport.
    public static class MotionCueLimits
    {
        // Bounded game cues, below the SDK angular clamps. These values still require
        // an installation/operator check before a person uses the physical chair.
        // The faster response is an authored candidate checked in the isolated emulator;
        // neither the SDK clamps nor another game's settings establish physical limits.
        public const float Pitch=14,Roll=16,DegreesPerSecond=24;
    }

    public sealed class PreviewLimiter
    {
        public MotionCommand Current { get; private set; }
        public bool TryStep(MotionCommand requested, float deltaTime, out MotionCommand result)
        {
            result = Current;
            if (!requested.IsFinite || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)
                || deltaTime < 0f) return false;
            float step = MotionCueLimits.DegreesPerSecond * Mathf.Min(deltaTime, 0.1f);
            Current = new MotionCommand(
                Mathf.MoveTowards(Current.Pitch, Mathf.Clamp(requested.Pitch, -MotionCueLimits.Pitch, MotionCueLimits.Pitch), step),
                Mathf.MoveTowards(Current.Roll, Mathf.Clamp(requested.Roll, -MotionCueLimits.Roll, MotionCueLimits.Roll), step));
            result = Current;
            return true;
        }
    }

    public interface IMotionOutput
    {
        bool IsRunning { get; }
        void Begin();
        void Submit(MotionCommand command);
        void End();
    }

    public readonly struct PreviewPacket
    {
        public readonly long Count;
        public readonly MotionCommand Command;
        public readonly string Error;
        public PreviewPacket(long count, MotionCommand command, string error)
        { Count = count; Command = command; Error = error; }
    }

    // No socket or serial port exists in this sender. The real vendor encoder runs unchanged.
    public sealed class MemoryPacketSink : ISender
    {
        private readonly object gate = new object();
        private bool connected;
        private PreviewPacket latest;
        public bool IsConnected { get { lock (gate) return connected; } }
        public PreviewPacket Latest { get { lock (gate) return latest; } }
        public void Connect() { lock (gate) connected = true; }
        public void Disconnect() { lock (gate) connected = false; }
        public void Send(byte[] data)
        {
            lock (gate)
            {
                // Discard timer callbacks already queued when End was called.
                if (!connected) return;
                if (TryDecode(data, out MotionCommand command, out string error))
                    latest = new PreviewPacket(latest.Count + 1, command, null);
                else
                    latest = new PreviewPacket(latest.Count, latest.Command, error);
            }
        }

        public static bool TryDecode(byte[] bytes, out MotionCommand command, out string error)
        {
            command = default;
            error = "Invalid FutuRIFT frame";
            if (bytes == null || bytes.Length != 33 || bytes[0] != 255) return false;
            var body = new List<byte>(17);
            bool ended = false;
            for (int i = 1; i < bytes.Length; i++)
            {
                byte value = bytes[i];
                if (value == 254) { ended = true; break; }
                if (value == 253)
                {
                    if (++i >= bytes.Length || bytes[i] > 2) return false;
                    value = (byte)(253 + bytes[i]);
                }
                else if (value == 255) return false;
                body.Add(value);
            }
            if (!ended || body.Count != 17 || body[0] != 33 || body[1] != 12 || body[2] != 3)
                return false;
            ushort crc = 58005;
            for (int i = 0; i < 15; i++)
            {
                ushort n1 = (ushort)(255 & (crc >> 8 ^ body[i]));
                ushort n2 = (ushort)(n1 ^ (uint)n1 >> 4);
                crc = (ushort)((crc ^ n2 << 4 ^ n2 >> 3) << 8 ^ (n2 ^ n2 << 5) & 255);
            }
            if (crc != (ushort)(body[15] | body[16] << 8))
            { error = "FutuRIFT checksum mismatch"; return false; }
            byte[] payload = body.ToArray();
            if (!BitConverter.IsLittleEndian)
            { Array.Reverse(payload, 3, 4); Array.Reverse(payload, 7, 4); }
            command = new MotionCommand(BitConverter.ToSingle(payload, 3), BitConverter.ToSingle(payload, 7));
            if (!command.IsFinite) { error = "Non-finite motion value"; return false; }
            error = null;
            return true;
        }
    }

    public sealed class FutuRiftMemoryOutput : IMotionOutput
    {
        private readonly MemoryPacketSink sink = new MemoryPacketSink();
        private readonly FutuRIFTController controller;
        public bool IsRunning { get; private set; }
        public PreviewPacket Latest => sink.Latest;
        public FutuRiftMemoryOutput() { controller = new FutuRIFTController(sink); }
        public void Begin()
        {
            if (IsRunning) return;
            sink.Connect();
            controller.Start();
            IsRunning = true;
        }
        public void Submit(MotionCommand command)
        {
            if (!command.IsFinite) throw new ArgumentException("Motion values must be finite");
            controller.Pitch = command.Pitch;
            controller.Roll = command.Roll;
        }
        public void End()
        {
            // Stop accepting callbacks first. Stop() alone is NOT a physical safety stop.
            sink.Disconnect();
            controller.Stop();
            IsRunning = false;
        }
    }
}
