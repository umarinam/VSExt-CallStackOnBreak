using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using CallStackRecorder.Capture;

namespace CallStackRecorder.Tests
{
    /// <summary>Stands in for DTE.Debugger. Members listed in <see cref="Throws"/> throw a COMException, as EnvDTE does.</summary>
    internal sealed class FakeBreakContext : IBreakContext
    {
        public int ProcessId { get; set; } = 18240;

        public string ProcessName { get; set; } = @"C:\Apps\PlantDesigner.exe";

        public int ThreadId { get; set; } = 18244;

        public string ThreadName { get; set; } = "Main Thread";

        public List<IStackFrameSource> Frames { get; } = new List<IStackFrameSource>();

        /// <summary>When set, enumeration throws after yielding this many frames.</summary>
        public int? FailEnumerationAfter { get; set; }

        public IBreakpointSource Breakpoint { get; set; }

        public bool BreakpointWasRead { get; private set; }

        public ISet<string> Throws { get; } = new HashSet<string>(StringComparer.Ordinal);

        public int GetProcessId() => Get(nameof(GetProcessId), ProcessId);

        public string GetProcessName() => Get(nameof(GetProcessName), ProcessName);

        public int GetThreadId() => Get(nameof(GetThreadId), ThreadId);

        public string GetThreadName() => Get(nameof(GetThreadName), ThreadName);

        public IEnumerable<IStackFrameSource> GetFrames()
        {
            Get(nameof(GetFrames), 0);
            return Enumerate();
        }

        public IBreakpointSource GetBreakpointLastHit()
        {
            BreakpointWasRead = true;
            return Get(nameof(GetBreakpointLastHit), Breakpoint);
        }

        private IEnumerable<IStackFrameSource> Enumerate()
        {
            for (var i = 0; i < Frames.Count; i++)
            {
                if (FailEnumerationAfter == i)
                {
                    throw new COMException("The debugger lost the stack.", unchecked((int)0x80004005));
                }

                yield return Frames[i];
            }
        }

        private T Get<T>(string member, T value)
        {
            if (Throws.Contains(member))
            {
                throw new COMException(member + " failed.", unchecked((int)0x8001010A));
            }

            return value;
        }
    }

    /// <summary>Stands in for EnvDTE90a.StackFrame2 (or plain StackFrame when <see cref="SupportsSourceLocation"/> is false).</summary>
    internal sealed class FakeFrame : IStackFrameSource
    {
        public FakeFrame(string function, string module = "App.dll", string file = null, uint line = 0, string language = "C#")
        {
            Function = function;
            Module = module;
            File = file ?? string.Empty;
            Line = line;
            Language = language;
        }

        public string Function { get; set; }

        public string Module { get; set; }

        public string File { get; set; }

        public uint Line { get; set; }

        public string Language { get; set; }

        public bool UserCode { get; set; } = true;

        public bool SupportsSourceLocation { get; set; } = true;

        public ISet<string> Throws { get; } = new HashSet<string>(StringComparer.Ordinal);

        public string GetFunctionName() => Get(nameof(GetFunctionName), Function);

        public string GetModule() => Get(nameof(GetModule), Module);

        public string GetLanguage() => Get(nameof(GetLanguage), Language);

        public string GetFileName() => Get(nameof(GetFileName), File);

        public uint GetLineNumber() => Get(nameof(GetLineNumber), Line);

        public bool GetIsUserCode() => Get(nameof(GetIsUserCode), UserCode);

        private T Get<T>(string member, T value)
        {
            if (Throws.Contains(member))
            {
                throw new COMException(member + " failed.", unchecked((int)0x80004005));
            }

            return value;
        }
    }

    internal sealed class FakeBreakpoint : IBreakpointSource
    {
        public string Function { get; set; } = string.Empty;

        public string File { get; set; } = string.Empty;

        public int Line { get; set; }

        public int Hits { get; set; } = 1;

        public string GetFunctionName() => Function;

        public string GetFile() => File;

        public int GetFileLine() => Line;

        public int GetCurrentHits() => Hits;
    }
}
