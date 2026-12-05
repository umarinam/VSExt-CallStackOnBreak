using System;
using System.Globalization;
using System.IO;
using System.Text;
using CallStackRecorder.Models;
using CallStackRecorder.Serialization;

namespace CallStackRecorder.Recording
{
    /// <summary>
    /// Appends records to a JSON Lines file: UTF-8 without a byte order mark, one record per line, "\n" line endings.
    /// </summary>
    /// <remarks>
    /// Every record is flushed to the operating system as soon as it is written, so the file stays complete
    /// up to the last record if Visual Studio or the debugged application crashes. Other programs may read
    /// the file while it is being written.
    /// </remarks>
    public sealed class JsonLineWriter : IDisposable
    {
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        private readonly FileStream _stream;
        private readonly StreamWriter _writer;
        private bool _disposed;

        private JsonLineWriter(FileStream stream)
        {
            _stream = stream;
            _writer = new StreamWriter(stream, Utf8NoBom) { NewLine = "\n", AutoFlush = false };
            FilePath = stream.Name;
        }

        /// <summary>Full path of the file being written.</summary>
        public string FilePath { get; }

        /// <summary>Number of records written.</summary>
        public long RecordsWritten { get; private set; }

        /// <summary>
        /// Creates a new file named <paramref name="baseFileName"/>.jsonl in <paramref name="directory"/>,
        /// creating the folder if needed. If that name is taken, "_2", "_3", ... is appended; an existing file
        /// is never overwritten or appended to.
        /// </summary>
        /// <exception cref="RecorderException">The folder or file cannot be created.</exception>
        public static JsonLineWriter CreateNew(string directory, string baseFileName)
        {
            try
            {
                Directory.CreateDirectory(directory);
            }
            catch (Exception ex) when (IsFileSystemError(ex))
            {
                throw new RecorderException($"Cannot create the output directory \"{directory}\": {ex.Message}", ex);
            }

            const int maxAttempts = 1000;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                var name = attempt == 1
                    ? baseFileName + OutputLocation.FileExtension
                    : baseFileName + "_" + attempt.ToString(CultureInfo.InvariantCulture) + OutputLocation.FileExtension;
                var path = Path.Combine(directory, name);

                try
                {
                    // CreateNew fails if the file exists, which makes picking a unique name race-free.
                    var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, bufferSize: 4096, FileOptions.None);
                    return new JsonLineWriter(stream);
                }
                catch (IOException) when (File.Exists(path))
                {
                    // Name already used by an earlier recording; try the next suffix.
                }
                catch (Exception ex) when (IsFileSystemError(ex))
                {
                    throw new RecorderException($"Cannot create the output file \"{path}\": {ex.Message}", ex);
                }
            }

            throw new RecorderException($"Cannot create an output file in \"{directory}\": {maxAttempts} files named {baseFileName}*{OutputLocation.FileExtension} already exist.");
        }

        /// <summary>Writes one record as one line and flushes it to the operating system.</summary>
        /// <exception cref="RecorderException">The record could not be written.</exception>
        public void Write(CallStackRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(JsonLineWriter));
            }

            // Serialise first so a serialisation problem cannot leave half a line in the file.
            var line = RecordSerializer.Serialize(record);

            try
            {
                _writer.Write(line);
                _writer.Write('\n');
                _writer.Flush();
            }
            catch (Exception ex) when (IsFileSystemError(ex))
            {
                throw new RecorderException($"Cannot write to \"{FilePath}\": {ex.Message}", ex);
            }

            RecordsWritten++;
        }

        /// <summary>Flushes and closes the file.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                _writer.Flush();
            }
            catch (Exception ex) when (IsFileSystemError(ex))
            {
                // Every record was already flushed when it was written; nothing more can be saved.
            }
            finally
            {
                try
                {
                    _writer.Dispose();
                }
                catch (Exception ex) when (IsFileSystemError(ex))
                {
                    // Closing a handle on a failed drive can throw; the handle is released regardless.
                }

                _stream.Dispose();
            }
        }

        internal static bool IsFileSystemError(Exception ex)
        {
            return ex is IOException
                || ex is UnauthorizedAccessException
                || ex is System.Security.SecurityException
                || ex is ArgumentException
                || ex is NotSupportedException;
        }
    }
}
