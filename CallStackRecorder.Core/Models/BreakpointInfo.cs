using Newtonsoft.Json;

namespace CallStackRecorder.Models
{
    /// <summary>The breakpoint the debugger reports as the one that was hit.</summary>
    public sealed class BreakpointInfo
    {
        /// <summary>
        /// Function containing the breakpoint. When the debugger does not name it (typical for
        /// file/line breakpoints) this is the function of frame 0, where execution stopped.
        /// </summary>
        [JsonProperty("function", Order = 1)]
        public string Function { get; set; }

        /// <summary>Source file the breakpoint was set in, or null when the debugger does not report one.</summary>
        [JsonProperty("file", Order = 2)]
        public string File { get; set; }

        /// <summary>Source line the breakpoint was set on, or null when the debugger does not report one.</summary>
        [JsonProperty("line", Order = 3)]
        public int? Line { get; set; }

        /// <summary>How many times the debugger says this breakpoint has been hit, including this hit.</summary>
        [JsonProperty("hitCount", Order = 4)]
        public int? HitCount { get; set; }
    }
}
