using System;

namespace CallStackRecorder.Recording
{
    /// <summary>An expected failure (bad output folder, disk full, ...) whose message can be shown to the user as is.</summary>
    [Serializable]
    public sealed class RecorderException : Exception
    {
        /// <summary>Creates the exception.</summary>
        public RecorderException(string message, Exception innerException = null)
            : base(message, innerException)
        {
        }

        private RecorderException(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
        }
    }
}
