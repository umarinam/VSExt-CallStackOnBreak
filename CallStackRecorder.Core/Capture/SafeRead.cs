using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace CallStackRecorder.Capture
{
    /// <summary>Reads one debugger value, turning a failure into a warning instead of aborting the capture.</summary>
    public static class SafeRead
    {
        private const int MaxMessageLength = 200;

        /// <summary>
        /// Returns <paramref name="read"/>() or, if it throws, <paramref name="fallback"/> after adding a warning
        /// that names <paramref name="what"/>.
        /// </summary>
        public static T Get<T>(Func<T> read, string what, ICollection<string> warnings, T fallback = default)
        {
            try
            {
                return read();
            }
            catch (Exception ex) when (!IsCritical(ex))
            {
                warnings.Add($"{what} unavailable: {Describe(ex)}");
                return fallback;
            }
        }

        /// <summary>
        /// Returns <paramref name="read"/>() or, if it throws, <paramref name="fallback"/> without a warning.
        /// For values whose absence is normal, such as the source line of a frame without symbols: EnvDTE reports
        /// those with E_FAIL rather than an empty value.
        /// </summary>
        public static T GetOrDefault<T>(Func<T> read, T fallback = default)
        {
            try
            {
                return read();
            }
            catch (Exception ex) when (!IsCritical(ex))
            {
                return fallback;
            }
        }

        /// <summary>Short description of an exception for a warning, including the HRESULT for COM errors.</summary>
        public static string Describe(Exception ex)
        {
            var message = (ex.Message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (message.Length > MaxMessageLength)
            {
                message = message.Substring(0, MaxMessageLength) + "...";
            }

            return ex is COMException || ex is InvalidComObjectException
                ? $"{ex.GetType().Name} 0x{ex.HResult:X8}: {message}"
                : $"{ex.GetType().Name}: {message}";
        }

        /// <summary>Exceptions that indicate the process itself is in trouble and must not be swallowed.</summary>
        public static bool IsCritical(Exception ex)
        {
            return ex is OutOfMemoryException
                || ex is StackOverflowException
                || ex is AccessViolationException
                || ex is System.Threading.ThreadAbortException;
        }
    }
}
