using System;
using CallStackRecorder.Models;

namespace CallStackRecorder.Recording
{
    /// <summary>
    /// Owns the life cycle of a recording: creates the session and its file, numbers and writes each record,
    /// and closes the file when recording stops.
    /// </summary>
    /// <remarks>
    /// Records are written in the order <see cref="Append"/> is called and are never merged, deduplicated or
    /// overwritten. The class is thread-safe, although the extension only calls it from the UI thread.
    /// </remarks>
    public sealed class RecordingSessionService : IDisposable
    {
        private readonly Func<DateTime> _utcNow;
        private readonly object _gate = new object();
        private JsonLineWriter _writer;
        private RecordingSession _current;
        private RecordingSession _last;

        /// <summary>Creates the service.</summary>
        /// <param name="utcNow">Clock used to time-stamp sessions; tests pass a fixed clock.</param>
        public RecordingSessionService(Func<DateTime> utcNow = null)
        {
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        /// <summary>True between <see cref="Start"/> and <see cref="Stop"/>.</summary>
        public bool IsRecording
        {
            get
            {
                lock (_gate)
                {
                    return _current != null;
                }
            }
        }

        /// <summary>The active session, or null when not recording.</summary>
        public RecordingSession CurrentSession
        {
            get
            {
                lock (_gate)
                {
                    return _current;
                }
            }
        }

        /// <summary>The active session or, after it stops, the most recent one; null if none was started.</summary>
        public RecordingSession LastSession
        {
            get
            {
                lock (_gate)
                {
                    return _current ?? _last;
                }
            }
        }

        /// <summary>Starts a new session that writes to a new file in <paramref name="outputDirectory"/>.</summary>
        /// <exception cref="InvalidOperationException">A session is already active.</exception>
        /// <exception cref="RecorderException">The folder or file cannot be created.</exception>
        public RecordingSession Start(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException("An output directory is required.", nameof(outputDirectory));
            }

            lock (_gate)
            {
                if (_current != null)
                {
                    throw new InvalidOperationException("A recording is already in progress.");
                }

                var startedUtc = DateTime.SpecifyKind(_utcNow(), DateTimeKind.Utc);
                var baseName = OutputLocation.BaseFileName(startedUtc.ToLocalTime());
                var writer = JsonLineWriter.CreateNew(outputDirectory, baseName);

                _writer = writer;
                _current = new RecordingSession(Guid.NewGuid(), startedUtc, writer.FilePath);
                return _current;
            }
        }

        /// <summary>
        /// Gives <paramref name="record"/> the session ID and the next hit number, then writes it.
        /// </summary>
        /// <returns>The hit number assigned to the record.</returns>
        /// <exception cref="InvalidOperationException">No session is active.</exception>
        /// <exception cref="RecorderException">
        /// The record could not be written. Its hit number stays used, so the gap in the file shows the loss.
        /// </exception>
        public long Append(CallStackRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            lock (_gate)
            {
                if (_current == null)
                {
                    throw new InvalidOperationException("No recording is in progress.");
                }

                var hitNumber = ++_current.HitCount;
                record.SessionId = _current.Id.ToString("D");
                record.HitNumber = hitNumber;

                try
                {
                    _writer.Write(record);
                }
                catch (RecorderException ex)
                {
                    _current.WriteFailures++;
                    throw new RecorderException($"Hit #{hitNumber} could not be saved. {ex.Message}", ex);
                }

                _current.RecordsWritten++;
                return hitNumber;
            }
        }

        /// <summary>Stops the active session and closes its file.</summary>
        /// <returns>The stopped session, or null if none was active.</returns>
        public RecordingSession Stop()
        {
            lock (_gate)
            {
                if (_current == null)
                {
                    return null;
                }

                var session = _current;
                try
                {
                    _writer.Dispose();
                }
                finally
                {
                    _writer = null;
                    session.StoppedUtc = DateTime.SpecifyKind(_utcNow(), DateTimeKind.Utc);
                    _current = null;
                    _last = session;
                }

                return session;
            }
        }

        /// <summary>Stops any active session.</summary>
        public void Dispose()
        {
            Stop();
        }
    }
}
