using CallStackRecorder.Models;

namespace CallStackRecorder.Capture
{
    /// <summary>Maps debugger break reasons and decides which breaks are recorded.</summary>
    public static class BreakReasons
    {
        // Numeric values of EnvDTE.dbgEventReason, which have not changed since Visual Studio .NET.
        // Kept here so the mapping can be unit tested without loading EnvDTE.
        internal const int DteStep = 8;
        internal const int DteBreakpoint = 9;
        internal const int DteExceptionThrown = 10;
        internal const int DteExceptionNotHandled = 11;
        internal const int DteUserBreak = 12;

        /// <summary>Converts an <c>EnvDTE.dbgEventReason</c> value.</summary>
        public static BreakReason FromDteEventReason(int dbgEventReason)
        {
            switch (dbgEventReason)
            {
                case DteBreakpoint:
                    return BreakReason.Breakpoint;
                case DteStep:
                    return BreakReason.Step;
                case DteExceptionThrown:
                    return BreakReason.ExceptionThrown;
                case DteExceptionNotHandled:
                    return BreakReason.ExceptionNotHandled;
                case DteUserBreak:
                    return BreakReason.UserBreak;
                default:
                    return BreakReason.Other;
            }
        }

        /// <summary>
        /// Breakpoint hits are always recorded. Steps, exceptions, Break All and other breaks are recorded
        /// only when <paramref name="includeNonBreakpointBreaks"/> is set.
        /// </summary>
        public static bool ShouldCapture(BreakReason reason, bool includeNonBreakpointBreaks)
        {
            return reason == BreakReason.Breakpoint || includeNonBreakpointBreaks;
        }
    }
}
