using System;
using System.Linq;
using CallStackRecorder.Capture;
using CallStackRecorder.Models;
using NUnit.Framework;

namespace CallStackRecorder.Tests
{
    [TestFixture]
    public class CallStackRecordBuilderTests
    {
        private static readonly DateTime Timestamp = new DateTime(2026, 12, 6, 5, 55, 35, 240, DateTimeKind.Utc);

        [Test]
        public void Build_CapturesBreakMetadata()
        {
            var context = MixedModeContext();

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.SchemaVersion, Is.EqualTo(1));
            Assert.That(record.TimestampUtc, Is.EqualTo(Timestamp));
            Assert.That(record.TimestampUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(record.ProcessId, Is.EqualTo(18240));
            Assert.That(record.ProcessName, Is.EqualTo("PlantDesigner.exe"), "the path is reduced to the file name");
            Assert.That(record.ThreadId, Is.EqualTo(18244));
            Assert.That(record.ThreadName, Is.EqualTo("Main Thread"));
            Assert.That(record.BreakReason, Is.EqualTo(BreakReason.Breakpoint));
            Assert.That(record.CaptureDurationMs, Is.GreaterThanOrEqualTo(0));
            Assert.That(record.CaptureWarnings, Is.Empty);
        }

        [Test]
        public void Build_KeepsFramesInDebuggerOrderWithAllFields()
        {
            var record = CallStackRecordBuilder.Build(MixedModeContext(), BreakReason.Breakpoint, Timestamp);

            Assert.That(record.FrameCount, Is.EqualTo(4));
            Assert.That(record.Frames.Select(f => f.Index), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(record.Frames.Select(f => f.Function), Is.EqualTo(new[]
            {
                "Contoso.Platform.Document.ProcessChanges",
                "Contoso.Data.PersistenceProvider.CommitChangeSet",
                "Contoso::Plant::Api::PersistenceManager::CommitChangeSet",
                "Contoso::Plant::Api::ModelApi::ConnectPorts",
            }));

            var cpp = record.Frames[2];
            Assert.That(cpp.Module, Is.EqualTo("Contoso.Plant.Api.dll"));
            Assert.That(cpp.File, Is.EqualTo(@"C:\src\PersistenceManager.cpp"));
            Assert.That(cpp.Line, Is.EqualTo(321));
            Assert.That(cpp.Language, Is.EqualTo("C++"));
            Assert.That(cpp.UserCode, Is.True);
        }

        [Test]
        public void Build_FrameWithoutSymbols_HasNullSourceAndASummaryWarning()
        {
            var context = MixedModeContext();
            context.Frames.Add(new FakeFrame("ntdll.dll!00007ffb2c5baa48()", "ntdll.dll", file: "", line: 0, language: "") { UserCode = false });

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            var frame = record.Frames.Last();
            Assert.That(frame.Function, Is.EqualTo("ntdll.dll!00007ffb2c5baa48()"), "the function name is kept");
            Assert.That(frame.Module, Is.EqualTo("ntdll.dll"), "the module name is kept");
            Assert.That(frame.File, Is.Null);
            Assert.That(frame.Line, Is.Null);
            Assert.That(frame.Language, Is.Null);
            Assert.That(frame.UserCode, Is.False);
            Assert.That(record.CaptureWarnings, Has.One.Contains("1 of 5 frame(s) have no source location"));
        }

        [Test]
        public void Build_FrameWithoutStackFrame2_HasNullSourceFields()
        {
            var context = MixedModeContext();
            context.Frames[1] = new FakeFrame("Legacy.Frame", file: @"C:\x.cs", line: 7) { SupportsSourceLocation = false };

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Frames[1].Function, Is.EqualTo("Legacy.Frame"));
            Assert.That(record.Frames[1].File, Is.Null);
            Assert.That(record.Frames[1].Line, Is.Null);
            Assert.That(record.Frames[1].UserCode, Is.Null);
        }

        [Test]
        public void Build_PropertyFailure_OnlyLosesThatProperty()
        {
            var context = MixedModeContext();
            var broken = (FakeFrame)context.Frames[1];
            broken.Throws.Add(nameof(FakeFrame.GetLineNumber));
            broken.Throws.Add(nameof(FakeFrame.GetModule));

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.FrameCount, Is.EqualTo(4), "later frames are still captured");
            var frame = record.Frames[1];
            Assert.That(frame.Line, Is.Null);
            Assert.That(frame.Module, Is.Null);
            Assert.That(frame.Function, Is.EqualTo("Contoso.Data.PersistenceProvider.CommitChangeSet"));
            Assert.That(frame.File, Is.EqualTo(@"C:\src\PersistenceProvider.cs"));
            Assert.That(record.CaptureWarnings, Has.One.StartsWith("Frame 1 module unavailable: COMException 0x80004005"));
            Assert.That(record.CaptureWarnings, Has.One.EqualTo("1 of 4 frame(s) have no source location (symbols not loaded, or system or external code)."));
            Assert.That(record.Frames[3].Line, Is.EqualTo(1572));
        }

        [Test]
        public void Build_SourceLocationThrowingEFail_IsTreatedAsNoSourceWithoutPerFrameWarnings()
        {
            // EnvDTE's StackFrame2.LineNumber throws E_FAIL for native frames without symbols (observed in VS 17.14).
            var context = MixedModeContext();
            var systemFrame = new FakeFrame("00007ff82386dda7", "kernel32.dll", language: "Unknown") { UserCode = false };
            systemFrame.Throws.Add(nameof(FakeFrame.GetLineNumber));
            systemFrame.Throws.Add(nameof(FakeFrame.GetFileName));
            context.Frames.Add(systemFrame);

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Frames[4].File, Is.Null);
            Assert.That(record.Frames[4].Line, Is.Null);
            Assert.That(record.Frames[4].Module, Is.EqualTo("kernel32.dll"));
            Assert.That(record.CaptureWarnings, Is.EqualTo(new[] { "1 of 5 frame(s) have no source location (symbols not loaded, or system or external code)." }));
        }

        [Test]
        public void Build_ModulePath_IsRecordedAsFileName()
        {
            var context = MixedModeContext();
            ((FakeFrame)context.Frames[0]).Module = @"D:\App\bin\Debug\Contoso.Platform.dll";

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Frames[0].Module, Is.EqualTo("Contoso.Platform.dll"));
        }

        [Test]
        public void Build_EnumerationFailure_KeepsFramesReadSoFar()
        {
            var context = MixedModeContext();
            context.FailEnumerationAfter = 2;

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.FrameCount, Is.EqualTo(2));
            Assert.That(record.CaptureWarnings, Has.One.StartsWith("Call stack enumeration stopped after 2 frame(s): COMException 0x80004005"));
        }

        [Test]
        public void Build_StackUnavailable_RecordsWarningsAndNoFrames()
        {
            var context = MixedModeContext();
            context.Throws.Add(nameof(FakeBreakContext.GetFrames));

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Frames, Is.Empty);
            Assert.That(record.CaptureWarnings, Has.One.StartsWith("Call stack unavailable: COMException 0x8001010A"));
            Assert.That(record.CaptureWarnings, Has.One.EqualTo("No stack frames were captured."));
        }

        [Test]
        public void Build_ThreadAndProcessUnavailable_StillCapturesTheRest()
        {
            var context = MixedModeContext();
            context.Throws.Add(nameof(FakeBreakContext.GetThreadId));
            context.Throws.Add(nameof(FakeBreakContext.GetThreadName));
            context.Throws.Add(nameof(FakeBreakContext.GetProcessName));

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.ThreadId, Is.Null);
            Assert.That(record.ThreadName, Is.Null);
            Assert.That(record.ProcessName, Is.Null);
            Assert.That(record.ProcessId, Is.EqualTo(18240));
            Assert.That(record.FrameCount, Is.EqualTo(4));
            Assert.That(record.CaptureWarnings.Count(w => w.Contains("unavailable")), Is.EqualTo(3));
        }

        [Test]
        public void Build_NothingAvailable_DoesNotThrow()
        {
            var context = new FakeBreakContext();
            foreach (var member in new[] { "GetProcessId", "GetProcessName", "GetThreadId", "GetThreadName", "GetFrames", "GetBreakpointLastHit" })
            {
                context.Throws.Add(member);
            }

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.ProcessId, Is.Null);
            Assert.That(record.Breakpoint, Is.Null);
            Assert.That(record.Frames, Is.Empty);
            Assert.That(record.CaptureWarnings, Is.Not.Empty);
        }

        [Test]
        public void Build_BlankThreadName_IsNull()
        {
            var context = MixedModeContext();
            context.ThreadName = "";

            Assert.That(CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp).ThreadName, Is.Null);
        }

        [Test]
        public void Build_MaxFrames_TruncatesWithWarning()
        {
            var record = CallStackRecordBuilder.Build(MixedModeContext(), BreakReason.Breakpoint, Timestamp, new CaptureSettings { MaxFrames = 3 });

            Assert.That(record.FrameCount, Is.EqualTo(3));
            Assert.That(record.CaptureWarnings, Has.One.Contains("truncated to the first 3 frames"));
        }

        [Test]
        public void Build_MaxFramesEqualToDepth_DoesNotWarn()
        {
            var record = CallStackRecordBuilder.Build(MixedModeContext(), BreakReason.Breakpoint, Timestamp, new CaptureSettings { MaxFrames = 4 });

            Assert.That(record.FrameCount, Is.EqualTo(4));
            Assert.That(record.CaptureWarnings, Is.Empty);
        }

        [Test]
        public void Build_Breakpoint_RecordsReportedLocation()
        {
            var record = CallStackRecordBuilder.Build(MixedModeContext(), BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Breakpoint, Is.Not.Null);
            Assert.That(record.Breakpoint.File, Is.EqualTo(@"C:\src\Document.cs"));
            Assert.That(record.Breakpoint.Line, Is.EqualTo(245));
            Assert.That(record.Breakpoint.HitCount, Is.EqualTo(3));
        }

        [Test]
        public void Build_BreakpointWithoutFunctionName_UsesFunctionOfFrameZero()
        {
            var record = CallStackRecordBuilder.Build(MixedModeContext(), BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Breakpoint.Function, Is.EqualTo("Contoso.Platform.Document.ProcessChanges"));
        }

        [Test]
        public void Build_BreakpointWithFunctionName_KeepsIt()
        {
            var context = MixedModeContext();
            ((FakeBreakpoint)context.Breakpoint).Function = "Document::ProcessChanges";

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Breakpoint.Function, Is.EqualTo("Document::ProcessChanges"));
        }

        [Test]
        public void Build_BreakpointNotReported_Warns()
        {
            var context = MixedModeContext();
            context.Breakpoint = null;

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Breakpoint, Is.Null);
            Assert.That(record.CaptureWarnings, Has.One.EqualTo("The debugger did not report which breakpoint was hit."));
            Assert.That(record.FrameCount, Is.EqualTo(4));
        }

        [Test]
        public void Build_BreakpointInAnotherFile_WarnsThatItMayBeStale()
        {
            var context = MixedModeContext();
            ((FakeBreakpoint)context.Breakpoint).File = @"C:\src\Other.cs";

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.CaptureWarnings, Has.One.Contains("may be stale"));
        }

        [Test]
        public void Build_NonBreakpointBreak_DoesNotReadTheBreakpoint()
        {
            var context = MixedModeContext();

            var record = CallStackRecordBuilder.Build(context, BreakReason.Step, Timestamp);

            Assert.That(record.Breakpoint, Is.Null);
            Assert.That(record.BreakReason, Is.EqualTo(BreakReason.Step));
            Assert.That(context.BreakpointWasRead, Is.False);
            Assert.That(record.CaptureWarnings, Is.Empty);
        }

        [Test]
        public void Build_ExternalCodePlaceholders_ExplainJustMyCode()
        {
            var context = MixedModeContext();
            context.Frames.Add(new FakeFrame(CallStackRecordBuilder.ExternalCodeFrame, module: "", language: "") { UserCode = false });

            var record = CallStackRecordBuilder.Build(context, BreakReason.Breakpoint, Timestamp);

            Assert.That(record.Frames.Last().Function, Is.EqualTo("[External Code]"), "the placeholder is recorded as the debugger shows it");
            Assert.That(record.CaptureWarnings, Has.One.Contains("Just My Code"));
            Assert.That(record.CaptureWarnings, Has.None.Contains("no source location"), "pseudo-frames are not counted as missing symbols");
        }

        private static FakeBreakContext MixedModeContext()
        {
            var context = new FakeBreakContext
            {
                Breakpoint = new FakeBreakpoint { File = @"C:\src\Document.cs", Line = 245, Hits = 3 },
            };
            context.Frames.Add(new FakeFrame("Contoso.Platform.Document.ProcessChanges", "Contoso.Platform.dll", @"C:\src\Document.cs", 245, "C#"));
            context.Frames.Add(new FakeFrame("Contoso.Data.PersistenceProvider.CommitChangeSet", "CONTOSO.DATA.dll", @"C:\src\PersistenceProvider.cs", 583, "C#"));
            context.Frames.Add(new FakeFrame("Contoso::Plant::Api::PersistenceManager::CommitChangeSet", "Contoso.Plant.Api.dll", @"C:\src\PersistenceManager.cpp", 321, "C++"));
            context.Frames.Add(new FakeFrame("Contoso::Plant::Api::ModelApi::ConnectPorts", "Contoso.Plant.Api.dll", @"C:\src\ModelApi.cpp", 1572, "C++"));
            return context;
        }
    }
}
