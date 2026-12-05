using Newtonsoft.Json;

namespace CallStackRecorder.Models
{
    /// <summary>One frame of a captured call stack, copied out of the debugger into plain data.</summary>
    /// <remarks>
    /// Values are recorded exactly as the debugger reports them. A value the debugger does not expose
    /// (for example the source line of a module without symbols) is <c>null</c>, never a guess.
    /// </remarks>
    public sealed class StackFrameRecord
    {
        /// <summary>Position in the stack: 0 is the function that broke, higher numbers are its callers.</summary>
        [JsonProperty("index", Order = 1)]
        public int Index { get; set; }

        /// <summary>Module (DLL or EXE) that contains the function.</summary>
        [JsonProperty("module", Order = 2)]
        public string Module { get; set; }

        /// <summary>Function name as shown by the debugger.</summary>
        [JsonProperty("function", Order = 3)]
        public string Function { get; set; }

        /// <summary>Full path of the source file, or null when the debugger has no source information.</summary>
        [JsonProperty("file", Order = 4)]
        public string File { get; set; }

        /// <summary>1-based source line, or null when the debugger has no source information.</summary>
        [JsonProperty("line", Order = 5)]
        public int? Line { get; set; }

        /// <summary>Language reported by the debugger, for example "C#" or "C++".</summary>
        [JsonProperty("language", Order = 6)]
        public string Language { get; set; }

        /// <summary>Whether the debugger classifies the frame as user code (Just My Code), when known.</summary>
        [JsonProperty("userCode", Order = 7)]
        public bool? UserCode { get; set; }
    }
}
