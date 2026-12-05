using System;

namespace CallStackRecorder.Models
{
    /// <summary>State of one recording: from Start Recording to Stop Recording, written to one file.</summary>
    public sealed class RecordingSession
    {
        internal RecordingSession(Guid id, DateTime startedUtc, string outputFilePath)
        {
            Id = id;
            StartedUtc = startedUtc;
            OutputFilePath = outputFilePath;
        }

        /// <summary>Unique ID written to every record of the session.</summary>
        public Guid Id { get; }

        /// <summary>When recording started, in UTC.</summary>
        public DateTime StartedUtc { get; }

        /// <summary>When recording stopped, in UTC; null while recording.</summary>
        public DateTime? StoppedUtc { get; internal set; }

        /// <summary>Full path of the JSON Lines file.</summary>
        public string OutputFilePath { get; }

        /// <summary>Breaks captured so far. Hit numbers are assigned from this counter.</summary>
        public long HitCount { get; internal set; }

        /// <summary>Records successfully written to the file.</summary>
        public long RecordsWritten { get; internal set; }

        /// <summary>Records that could not be written; their hit numbers are missing from the file.</summary>
        public long WriteFailures { get; internal set; }

        /// <summary>True until the session is stopped.</summary>
        public bool IsActive => StoppedUtc == null;
    }
}
