using System.Collections.Generic;

namespace CallStackRecorder.Capture
{
    // These interfaces are the boundary between the debugger and the recorder. The extension implements them
    // over EnvDTE; tests implement them with fakes. Every member may throw (EnvDTE raises COMException when the
    // debugger cannot supply a value); CallStackRecordBuilder turns each failure into a capture warning.
    //
    // Implementations over EnvDTE must only be called on the Visual Studio UI thread, while the debugger is
    // in break mode.

    /// <summary>The debugger state at the moment it entered break mode.</summary>
    public interface IBreakContext
    {
        /// <summary>Operating-system ID of the debugged process.</summary>
        int GetProcessId();

        /// <summary>Process name or path as reported by the debugger.</summary>
        string GetProcessName();

        /// <summary>Operating-system ID of the thread that broke.</summary>
        int GetThreadId();

        /// <summary>Thread name as reported by the debugger; may be empty.</summary>
        string GetThreadName();

        /// <summary>
        /// The frames of the thread that broke, from the current function towards its callers.
        /// Enumeration may throw part-way through.
        /// </summary>
        IEnumerable<IStackFrameSource> GetFrames();

        /// <summary>The breakpoint the debugger reports as last hit, or null.</summary>
        IBreakpointSource GetBreakpointLastHit();
    }

    /// <summary>One stack frame as exposed by the debugger.</summary>
    public interface IStackFrameSource
    {
        /// <summary>
        /// False when the debugger only exposes the basic frame (EnvDTE.StackFrame without StackFrame2),
        /// in which case source file, line and user-code flag are not available.
        /// </summary>
        bool SupportsSourceLocation { get; }

        /// <summary>Function name.</summary>
        string GetFunctionName();

        /// <summary>Module name.</summary>
        string GetModule();

        /// <summary>Language name.</summary>
        string GetLanguage();

        /// <summary>Source file path; empty when unknown.</summary>
        string GetFileName();

        /// <summary>1-based source line; 0 when unknown.</summary>
        uint GetLineNumber();

        /// <summary>Whether the frame is user code.</summary>
        bool GetIsUserCode();
    }

    /// <summary>A breakpoint as exposed by the debugger.</summary>
    public interface IBreakpointSource
    {
        /// <summary>Function name; often empty for file/line breakpoints.</summary>
        string GetFunctionName();

        /// <summary>Source file; empty for function breakpoints.</summary>
        string GetFile();

        /// <summary>Source line; 0 when not applicable.</summary>
        int GetFileLine();

        /// <summary>Number of times the breakpoint has been hit.</summary>
        int GetCurrentHits();
    }
}
