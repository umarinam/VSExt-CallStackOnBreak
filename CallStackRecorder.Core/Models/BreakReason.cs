namespace CallStackRecorder.Models
{
    /// <summary>Why the debugger entered break mode.</summary>
    /// <remarks>Serialised by name, so renaming a member changes the output format.</remarks>
    public enum BreakReason
    {
        /// <summary>Any reason not listed below.</summary>
        Other = 0,

        /// <summary>A breakpoint (including conditional, hit-count and data breakpoints) was hit.</summary>
        Breakpoint,

        /// <summary>A Step Into, Step Over or Step Out completed.</summary>
        Step,

        /// <summary>A first-chance exception was thrown.</summary>
        ExceptionThrown,

        /// <summary>An exception was not handled by the debuggee.</summary>
        ExceptionNotHandled,

        /// <summary>The user chose Break All.</summary>
        UserBreak,
    }
}
