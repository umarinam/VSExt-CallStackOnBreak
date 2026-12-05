using System;
using System.Collections.Generic;
using CallStackRecorder.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace CallStackRecorder.Models
{
    /// <summary>One break-mode event (normally a breakpoint hit) and the call stack of the thread that broke.</summary>
    /// <remarks>Written as one line of a JSON Lines file. The <c>Order</c> values fix the field order on disk.</remarks>
    public sealed class CallStackRecord
    {
        /// <summary>Version of the record layout. Increase it when a field is renamed, removed or changes meaning.</summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>Version of the record layout.</summary>
        [JsonProperty("schemaVersion", Order = 1)]
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        /// <summary>Identifies the recording session; every record in one file shares it.</summary>
        [JsonProperty("sessionId", Order = 2)]
        public string SessionId { get; set; }

        /// <summary>1-based sequence number of the hit within the session.</summary>
        [JsonProperty("hitNumber", Order = 3)]
        public long HitNumber { get; set; }

        /// <summary>When the debugger entered break mode, in UTC.</summary>
        [JsonProperty("timestampUtc", Order = 4)]
        [JsonConverter(typeof(UtcTimestampConverter))]
        public DateTime TimestampUtc { get; set; }

        /// <summary>Operating-system ID of the debugged process.</summary>
        [JsonProperty("processId", Order = 5)]
        public int? ProcessId { get; set; }

        /// <summary>File name of the debugged process, for example "MyApp.exe".</summary>
        [JsonProperty("processName", Order = 6)]
        public string ProcessName { get; set; }

        /// <summary>Operating-system ID of the thread that broke.</summary>
        [JsonProperty("threadId", Order = 7)]
        public int? ThreadId { get; set; }

        /// <summary>Thread name as shown in the Threads window, or null when it has none.</summary>
        [JsonProperty("threadName", Order = 8)]
        public string ThreadName { get; set; }

        /// <summary>Why the debugger entered break mode.</summary>
        [JsonProperty("breakReason", Order = 9)]
        [JsonConverter(typeof(StringEnumConverter))]
        public BreakReason BreakReason { get; set; }

        /// <summary>The breakpoint that was hit; null for breaks that are not breakpoint hits.</summary>
        [JsonProperty("breakpoint", Order = 10)]
        public BreakpointInfo Breakpoint { get; set; }

        /// <summary>Number of entries in <see cref="Frames"/>.</summary>
        [JsonProperty("frameCount", Order = 11)]
        public int FrameCount => Frames.Count;

        /// <summary>The call stack, starting with the function that broke and continuing towards its callers.</summary>
        [JsonProperty("frames", Order = 12)]
        public List<StackFrameRecord> Frames { get; } = new List<StackFrameRecord>();

        /// <summary>Time spent reading the stack from the debugger, for diagnosing capture overhead.</summary>
        [JsonProperty("captureDurationMs", Order = 13)]
        public double CaptureDurationMs { get; set; }

        /// <summary>Problems met while capturing; the rest of the record is still valid.</summary>
        [JsonProperty("captureWarnings", Order = 14)]
        public List<string> CaptureWarnings { get; } = new List<string>();
    }
}
