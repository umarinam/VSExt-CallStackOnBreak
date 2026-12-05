using System;
using System.IO;

namespace CallStackRecorder.Tests
{
    /// <summary>A unique folder under %TEMP% that is deleted when disposed.</summary>
    internal sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CallStackRecorderTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // A file may still be open in a failed test; leave it for the OS temp cleanup.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
