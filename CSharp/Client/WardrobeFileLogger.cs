using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Barotrauma;
using Barotrauma.Items.Components;
using Barotrauma.LuaCs;
using Barotrauma.LuaCs.Data;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using LuaCsLogger = BaroWardrobeSwitcher.WardrobeFileLogger;

namespace BaroWardrobeSwitcher
{
    /// <summary>
    /// Keeps routine wardrobe diagnostics out of the in-game console while retaining
    /// them in a dedicated UTF-8 log beside the saved wardrobe data.
    /// </summary>
    public static class WardrobeFileLogger
    {
        private const string LogFileName = "WardrobeClient.log";
        private static readonly object SyncRoot = new object();

        public static string GetPath()
        {
            return Path.Combine(WardrobePersistence.GetStorageDirectory(), LogFileName);
        }

        public static bool Write(string level, string message)
        {
            try
            {
                string path = GetPath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string line =
                    "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz") + "] " +
                    "[" + (string.IsNullOrWhiteSpace(level) ? "INFO" : level) + "] " +
                    (message ?? string.Empty) + Environment.NewLine;
                lock (SyncRoot)
                {
                    File.AppendAllText(path, line, Encoding.UTF8);
                }
                return true;
            }
            catch
            {
                // Logging must never interrupt rendering, persistence or shutdown.
                return false;
            }
        }

        public static void Log(string message) => Write("INFO", message);

        [ThreadStatic]
        internal static long FashionCaptureId;
        private static long generationSequence;
        private static int activeWearableConstructors;
        private static string lastGenerationState;

        internal static long NextGenerationId() =>
            System.Threading.Interlocked.Increment(ref generationSequence);

        public static void TraceGeneration(string stage, string details)
        {
            try
            {
                Write("TRACE", "[Wardrobe generation] " + stage + " " + details + " " + GenerationContext());
            }
            catch
            {
                // Diagnostics must not interrupt a constructor, Lua callback or cleanup.
            }
        }

        private static string GenerationContext()
        {
            var session = GameMain.GameSession;
            int thread = Environment.CurrentManagedThreadId;
            int randThread = Rand.ThreadId;
            return "thread=" + thread +
                " mainThread=" + (GameMain.MainThread?.ManagedThreadId.ToString() ?? "none") +
                " randThread=" + randThread +
                " randConflict=" + (randThread != 0 && randThread != thread) +
                " loading=" + (GameMain.Instance?.LoadingScreenOpen.ToString() ?? "unknown") +
                " session=" + (session == null ? "none" : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(session).ToString()) +
                " running=" + (session?.IsRunning.ToString() ?? "unknown") +
                " ending=" + (session?.RoundEnding.ToString() ?? "unknown") +
                " capture=" + FashionCaptureId +
                " activeWearables=" + System.Threading.Volatile.Read(ref activeWearableConstructors);
        }

        public static void ObserveGenerationState()
        {
            try
            {
                string state = GenerationContext();
                if (state == lastGenerationState) { return; }
                lastGenerationState = state;
                Write("TRACE", "[Wardrobe generation] state.changed " + state);
            }
            catch { }
        }

        internal struct WearableTrace
        {
            internal long Id;
            internal long Started;
            internal string Details;
        }

        internal static WearableTrace BeginWearable(Item item)
        {
            var state = new WearableTrace();
            try
            {
                long id = NextGenerationId();
                state.Details = "id=" + id +
                    " source=" + (FashionCaptureId == 0 ? "non-wardrobe" : "wardrobe") +
                    " prefab=" + (item?.Prefab?.Identifier.ToString() ?? "unknown") +
                    " item=" + (item?.ID.ToString() ?? "unknown") +
                    " capture=" + FashionCaptureId;
                state.Started = System.Diagnostics.Stopwatch.GetTimestamp();
                System.Threading.Interlocked.Increment(ref activeWearableConstructors);
                state.Id = id;
                TraceGeneration("wearable.begin", state.Details);
            }
            catch { }
            return state;
        }

        internal static Exception EndWearable(WearableTrace state, Exception exception)
        {
            if (state.Id == 0) { return exception; }
            System.Threading.Interlocked.Decrement(ref activeWearableConstructors);
            try
            {
                double elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - state.Started) *
                    1000.0 / System.Diagnostics.Stopwatch.Frequency;
                TraceGeneration("wearable.end", state.Details +
                    " elapsedMs=" + elapsed.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) +
                    " result=" + (exception == null ? "ok" : exception.GetType().Name + ": " + exception.Message));
            }
            catch { }
            return exception;
        }

    }

}
