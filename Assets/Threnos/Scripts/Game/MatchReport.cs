using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Threnos.Combat;
using Threnos.Online;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Only for us: how an online match ran on this device, to judge the connection and the speed by. It counts without using
    /// memory, and is put into words when the match is over.
    /// </summary>
    internal sealed class MatchReport
    {
        public const string FileName = "online-matches.txt";

        /// <summary>One and a half ticks. A longer frame was seen as a stutter.</summary>
        private const float SlowFrameSeconds = 1.5f / CombatClock.TicksPerSecond;

        private int _frames;
        private int _slowFrames;
        private float _seconds;
        private float _longestFrame;
        private double _drawing;
        private double _thinking;
        private long _passes;
        private long _longestPass;
        private long _allPasses;
        private long _roundTrips;
        private int _longestRoundTrip;

        public void Begin()
        {
            (_frames, _slowFrames, _seconds, _longestFrame) = (0, 0, 0f, 0f);
            (_drawing, _thinking) = (0, 0);
            (_passes, _longestPass, _allPasses, _roundTrips, _longestRoundTrip) = (0, 0, 0, 0, 0);
        }

        /// <summary>Call once per rendered frame of the match.</summary>
        public void CountFrame(float seconds, FrameCost cost)
        {
            _drawing += cost.DrawingSeconds;
            _thinking += cost.ThinkingSeconds;
            _frames++;
            _seconds += seconds;
            _longestFrame = Mathf.Max(_longestFrame, seconds);
            if (seconds > SlowFrameSeconds) _slowFrames++;
        }

        /// <param name="start">What <see cref="Stopwatch.GetTimestamp"/> said before the tick, going back included.</param>
        public void CountPass(long start, int roundTrip)
        {
            var time = Stopwatch.GetTimestamp() - start;
            _passes++;
            _allPasses += time;
            _longestPass = Math.Max(_longestPass, time);
            _roundTrips += roundTrip;
            _longestRoundTrip = Math.Max(_longestRoundTrip, roundTrip);
        }

        public string InWords(Room room)
        {
            var side = room.Side;
            var seconds = Math.Max(1f, side.Tick / (float)CombatClock.TicksPerSecond);
            var agreement = side.Agreement.IsBroken
                ? $"DIFFERENT at tick {side.Agreement.BrokenAtTick}: {Differences(side.Agreement)}"
                : $"equal to the last check at tick {side.Agreement.LastEqualTick} of {side.Tick}";
            return FormattableString.Invariant(
                $@"Match {room.MatchNumber}, {seconds:F0} s, {agreement}
There and back {Milliseconds(_roundTrips / (double)Math.Max(1, _passes)):F0} ms, longest {Milliseconds(_longestRoundTrip):F0} ms, a press waits {Milliseconds(room.MatchInputDelay):F0} ms
Jumps {room.Jumps / seconds:F1} a second, {room.TicksPlayedAgain / (double)Math.Max(1, room.Jumps):F1} ticks each, deepest {room.DeepestJump}
Stood still {room.Stops} times, longest {Milliseconds(room.LongestStop):F0} ms, all together {Milliseconds(room.TicksStoodStill):F0} ms, {side.TicksHeldBack} ticks of it to stay level
{_frames / Math.Max(0.001f, _seconds):F1} FPS, {_slowFrames} slow frames of {_frames}, longest {_longestFrame * 1000f:F0} ms
Game {_thinking * 1000 / Math.Max(1, _frames):F1} ms and drawing {_drawing * 1000 / Math.Max(1, _frames):F1} ms a frame, {RenderSharpness.Lines} lines, screen {FrameRate.ScreenRate:F0} Hz
{SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {Network()}
Combat {PassMilliseconds(_allPasses / (double)Math.Max(1, _passes)):F2} ms a tick, longest {PassMilliseconds(_longestPass):F2} ms
Sent {room.BytesSent / seconds:F0} bytes in {room.PacketsSent / seconds:F0} packets a second, received {room.BytesReceived / seconds:F0} bytes in {room.PacketsReceived / seconds:F0} packets");
        }

        /// <summary>Into the log, and on a phone into a file that is still there after the app was closed.</summary>
        public static void Keep(string words)
        {
            UnityEngine.Debug.Log(words);
            if (!Application.isEditor) Write(words);
        }

        public static void Write(string words)
        {
            var time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            File.AppendAllText(Path.Combine(Application.persistentDataPath, FileName), $"{time}\n{words}\n\n");
        }

        private static string Network() => Application.internetReachability switch
        {
            NetworkReachability.ReachableViaCarrierDataNetwork => "mobile data",
            NetworkReachability.ReachableViaLocalAreaNetwork => "WiFi",
            _ => "no network",
        };

        private static string Differences(Agreement agreement) =>
            agreement.Differences == null ? "not known yet" : string.Join("; ", agreement.Differences);

        private static double Milliseconds(double ticks) => ticks * 1000 / CombatClock.TicksPerSecond;

        private static double PassMilliseconds(double time) => time * 1000 / Stopwatch.Frequency;
    }
}
