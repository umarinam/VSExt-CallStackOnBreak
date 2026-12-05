using System;
using System.Globalization;
using System.IO;

namespace CallStackRecorder.Recording
{
    /// <summary>Resolves the output folder and names recording files.</summary>
    public static class OutputLocation
    {
        /// <summary>Default output folder, before environment variables are expanded.</summary>
        public const string DefaultDirectory = @"%LOCALAPPDATA%\CallStackRecorder\Sessions";

        /// <summary>File extension of recording files.</summary>
        public const string FileExtension = ".jsonl";

        /// <summary>
        /// Expands environment variables in the configured folder and checks that it is a usable absolute path.
        /// A blank setting means <see cref="DefaultDirectory"/>. The folder is not created here.
        /// </summary>
        /// <exception cref="RecorderException">The setting is not a valid absolute path.</exception>
        public static string ResolveDirectory(string configured)
        {
            var raw = string.IsNullOrWhiteSpace(configured) ? DefaultDirectory : configured.Trim();
            var expanded = Environment.ExpandEnvironmentVariables(raw);

            if (expanded.IndexOf('%') >= 0)
            {
                throw new RecorderException($"The output directory \"{raw}\" contains an environment variable that is not defined.");
            }

            if (expanded.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || HasInvalidColon(expanded))
            {
                throw new RecorderException($"The output directory \"{expanded}\" contains characters that are not allowed in a path.");
            }

            if (!IsFullyQualified(expanded))
            {
                throw new RecorderException($"The output directory \"{expanded}\" must be an absolute path such as C:\\Recordings.");
            }

            try
            {
                return Path.GetFullPath(expanded);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException || ex is System.Security.SecurityException)
            {
                throw new RecorderException($"The output directory \"{expanded}\" is not a valid path: {ex.Message}", ex);
            }
        }

        /// <summary>File name (without folder or uniqueness suffix) for a recording started at the given local time.</summary>
        /// <example>CallStacks_20261206_105530</example>
        public static string BaseFileName(DateTime startedLocal)
        {
            return "CallStacks_" + startedLocal.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        }

        // "C:\dir" or "\\server\share". Rejects "dir", "\dir" and "C:dir", which depend on the current directory.
        private static bool IsFullyQualified(string path)
        {
            if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
            {
                return path.Length > 2;
            }

            return path.Length >= 3
                && char.IsLetter(path[0])
                && path[1] == ':'
                && (path[2] == '\\' || path[2] == '/');
        }

        // A colon is only valid as the drive separator ("C:\...").
        private static bool HasInvalidColon(string path)
        {
            var colon = path.IndexOf(':');
            if (colon < 0)
            {
                return false;
            }

            return colon != 1 || path.IndexOf(':', colon + 1) >= 0;
        }
    }
}
