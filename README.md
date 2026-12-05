# Call Stack Recorder

A Visual Studio 2022 extension that writes the complete call stack to a file every time a breakpoint is hit.
It is meant for investigating long or repetitive execution paths (who calls this persistence method, and how
often?) without copying stacks out of the Call Stack window by hand.

- Every breakpoint hit becomes one line of a [JSON Lines](https://jsonlines.org/) file, appended and flushed
  immediately, so nothing already captured is lost if Visual Studio or the debugged application crashes.
- Works with native C++, C#, C++/CLI and mixed-mode debugging, for programs launched from Visual Studio or
  attached to, single- or multi-threaded.
- Read-only: it never resumes, steps, evaluates expressions, reads variables or touches breakpoints. Debugging
  behaves exactly as it does without the extension.
- Everything stays on your machine. No network access, no telemetry, no administrator rights.

## Contents

- [Install](#install) · [Use](#use) · [Options](#options) · [Output format](#output-format) ·
  [Analysing recordings](#analysing-recordings) · [Known limitations](#known-limitations) ·
  [Build from source](#build-from-source) · [Tests](#tests) · [Design notes](#design-notes)

## Install

Requires Visual Studio 2022 (17.0 or later, any edition, 64-bit) and .NET Framework 4.8.

1. Close Visual Studio.
2. Double-click `CallStackRecorder.vsix` (from `artifacts\` after a build) and follow the VSIX Installer.

Or from a command prompt:

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Professional\Common7\IDE\VSIXInstaller.exe" /quiet "artifacts\CallStackRecorder.vsix"
```

### Uninstall

**Extensions > Manage Extensions > Installed > Call Stack Recorder > Uninstall**, then restart Visual Studio. Or:

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Professional\Common7\IDE\VSIXInstaller.exe" /quiet /uninstall:CallStackRecorder.c3794dc3-9058-4a3b-a022-a771a2a4ffcb
```

(Adjust the Visual Studio path to your installation; `vswhere -latest -property installationPath` prints it.)

## Use

Everything is under **Tools > Call Stack Recorder**:

| Command | What it does |
|---|---|
| Start Recording | Creates a new recording file and starts listening for breakpoint hits. Works before or during a debugging session. |
| Stop Recording | Stops listening, closes the file and prints the number of hits and the file path. The debugging session is not affected. |
| Open Current Recording File | Opens the active (or most recent) recording in the editor. |
| Open Output Folder | Opens File Explorer on the output folder, with the recording selected. |

Typical session:

1. Set breakpoints as usual (conditions, hit counts and filters all work as normal).
2. **Tools > Call Stack Recorder > Start Recording**.
3. Debug. Each time a breakpoint is hit the debugger stops as usual, and one record is written.
   Continue (F5) to the next hit as you normally would.
4. **Stop Recording** when done. Recording stays on across several debugging sessions until you stop it.

Progress is shown in the **Call Stack Recorder** pane of the Output window, for example:

```
[01:47:25.979] Recording started.
Session: 7f5265b3-7a61-4a01-b6aa-681c5ee7d8fd
Output: C:\Users\you\AppData\Local\CallStackRecorder\Sessions\CallStacks_20261206_014725.jsonl
[01:47:28.642] Breakpoint #1 captured - 4 frames.
[01:47:29.106] Breakpoint #2 captured - 11 frames. 1 capture warning (see captureWarnings in the file).
[01:47:33.010] Recording stopped.
Total breakpoint hits: 2
Output: C:\Users\you\AppData\Local\CallStackRecorder\Sessions\CallStacks_20261206_014725.jsonl
```

If you start recording while the debugger is already stopped at a breakpoint, that break is not recorded (it
happened before recording began); every hit after you continue is.

Only breakpoint hits are recorded. Step Into/Over/Out, exceptions and Break All are ignored unless you turn on
**Record non-breakpoint breaks**.

## Options

**Tools > Options > Call Stack Recorder > General**. Options are read when recording starts.

| Option | Default | Meaning |
|---|---|---|
| Output directory | `%LOCALAPPDATA%\CallStackRecorder\Sessions` | Absolute folder for recordings; environment variables are expanded. Created if missing. |
| Write frames to the Output window | Off | Also print each captured frame to the pane. The file always has them. |
| Record non-breakpoint breaks | Off | Also record steps, exceptions and Break All (`breakReason` tells them apart; `breakpoint` is null). |
| Maximum frames per record | 0 (all) | Keep only the first N frames, from the breaking function. A warning notes the truncation. |

The page is also available to automation as `DTE.Properties("Call Stack Recorder", "General")`.

## Output format

One file per recording, named `CallStacks_yyyyMMdd_HHmmss.jsonl` after the local start time (`_2`, `_3`, ...
is added if that name exists). UTF-8 without BOM, one JSON object per line, `\n` line endings. Records are
never merged or deduplicated: a breakpoint hit 15 times gives 15 lines, in the order they happened.

A record, formatted here (on disk it is one line). It is real output from the native C++ integration test:
`main` calls `Level1` > `Level2` > a function in `NoSymbolsLib.dll`, a DLL built without a PDB, which calls
back into `Level3`. Only the repository path is shortened to `<repo>`, and CRT frames 6-8 are omitted:

```json
{
  "schemaVersion": 1,
  "sessionId": "4395ca39-8881-45e3-be13-af8e1b578634",
  "hitNumber": 1,
  "timestampUtc": "2026-12-05T20:51:09.426Z",
  "processId": 39404,
  "processName": "NativeNested.exe",
  "threadId": 10812,
  "threadName": null,
  "breakReason": "Breakpoint",
  "breakpoint": { "function": "Level3(int)", "file": "<repo>\\Samples\\NativeNested\\main.cpp", "line": 10, "hitCount": 1 },
  "frameCount": 11,
  "frames": [
    { "index": 0, "module": "NativeNested.exe", "function": "Level3", "file": "<repo>\\Samples\\NativeNested\\main.cpp", "line": 10, "language": "C++", "userCode": true },
    { "index": 1, "module": "NoSymbolsLib.dll", "function": "00007fffd53e1450", "file": null, "line": null, "language": "Unknown", "userCode": false },
    { "index": 2, "module": "NativeNested.exe", "function": "Level2", "file": "<repo>\\Samples\\NativeNested\\main.cpp", "line": 18, "language": "C++", "userCode": true },
    { "index": 3, "module": "NativeNested.exe", "function": "Level1", "file": "<repo>\\Samples\\NativeNested\\main.cpp", "line": 24, "language": "C++", "userCode": true },
    { "index": 4, "module": "NativeNested.exe", "function": "main", "file": "<repo>\\Samples\\NativeNested\\main.cpp", "line": 30, "language": "C++", "userCode": true },
    { "index": 5, "module": "NativeNested.exe", "function": "invoke_main", "file": "D:\\a\\_work\\1\\s\\src\\vctools\\crt\\vcstartup\\src\\startup\\exe_common.inl", "line": 79, "language": "C++", "userCode": false },
    { "index": 9, "module": "kernel32.dll", "function": "00007ff82386dda7", "file": null, "line": null, "language": "Unknown", "userCode": false },
    { "index": 10, "module": "ntdll.dll", "function": "00007ff825b3ee4c", "file": null, "line": null, "language": "Unknown", "userCode": false }
  ],
  "captureDurationMs": 11.028,
  "captureWarnings": [ "3 of 11 frame(s) have no source location (symbols not loaded, or system or external code)." ]
}
```

[`docs/example-output.jsonl`](docs/example-output.jsonl) has complete, unedited records from the integration
tests (C#, native C++ and mixed mode).

| Field | Meaning |
|---|---|
| `schemaVersion` | Layout version, currently 1. |
| `sessionId` | GUID shared by every record of one recording. |
| `hitNumber` | 1, 2, 3, ... within the recording. A gap means a record could not be written (reported in the Output pane). |
| `timestampUtc` | When the debugger stopped, ISO 8601 UTC with milliseconds. |
| `processId`, `processName` | The debugged process (file name only). |
| `threadId`, `threadName` | OS thread ID and name of the thread that hit the breakpoint. `threadName` is null for unnamed threads (the debugger reports no name for the main thread). |
| `breakReason` | `Breakpoint`, or with the option on `Step`, `ExceptionThrown`, `ExceptionNotHandled`, `UserBreak`, `Other`. |
| `breakpoint` | From `Debugger.BreakpointLastHit`: `function` (with parameter types; if the debugger gives none, the function of frame 0), `file`, `line`, `hitCount` (the debugger's own hit counter for that breakpoint). Null for non-breakpoint breaks. |
| `frameCount`, `frames` | The stack of the breaking thread, frame 0 first, in the debugger's order. |
| `frames[].module` | Module file name. |
| `frames[].function` | Function name as the debugger reports it (no parameters). Frames without symbols show an address; mixed-mode stacks include pseudo-frames such as `[Native to Managed Transition]`. |
| `frames[].file`, `frames[].line` | Source location, or null when the debugger has none (no PDB, system code, pseudo-frames). Never guessed. |
| `frames[].language` | As reported by the debugger: `C#`, `C++`, `Unknown`, or null. |
| `frames[].userCode` | The debugger's Just My Code classification. |
| `captureDurationMs` | Time spent reading the stack. |
| `captureWarnings` | Anything that could not be captured; the rest of the record is still valid. |

## Analysing recordings

Each line is independent, so any JSON Lines tool works. A few PowerShell one-liners:

```powershell
$hits = Get-Content .\CallStacks_20261206_014725.jsonl | ConvertFrom-Json

# How often was each distinct call path taken?
$hits | Group-Object { ($_.frames | ForEach-Object function) -join ' <- ' } | Sort-Object Count -Descending | Select-Object Count, Name

# Which callers (frame 1) reached the breakpoint, and how often?
$hits | Group-Object { $_.frames[1].function } | Sort-Object Count -Descending | Select-Object Count, Name
```

With [jq](https://jqlang.github.io/jq/): `jq -r '[.frames[].function] | join(" <- ")' file.jsonl | sort | uniq -c | sort -rn`

## Known limitations

- **Tracepoints are not recorded.** A breakpoint set to "Continue code execution" (or a tracepoint) never puts
  the debugger in break mode, so there is nothing to capture. Use a normal breakpoint and press F5 after each hit.
- **Only the thread that broke** is captured; other threads' stacks are not read.
- **Records are captured synchronously on the Visual Studio UI thread** while the debugger is stopped. Cost
  measured in the integration tests: about 10 ms for 4 managed frames, 11-18 ms for 11 native frames, 68-89 ms for
  13 mixed-mode frames, and about 1 ms for repeated hits of the same breakpoint. Very deep stacks take
  proportionally longer; use **Maximum frames per record** if that matters.
- **Function names follow the debugger's automation model**, which is slightly different from the Call Stack
  window: no module prefix, no parameter list, and addresses for frames without symbols. `breakpoint.function`
  does include parameter types (`Level3(int)`).
- **The record can contain more than the Call Stack window shows.** With Just My Code on, the window collapses
  framework frames into `[External Code]`; the automation model exposes them individually (for example
  `mscorlib.dll!System.Threading.ExecutionContext.RunInternal`, `userCode: false`), and they are recorded.
  If a debug engine does return an `[External Code]` placeholder, it is recorded as is and a warning suggests
  turning off Just My Code.
- **Hard-coded breaks** (`__debugbreak()`, `Debugger.Break()`) are reported by Visual Studio as breakpoints, but
  `Debugger.BreakpointLastHit` then still refers to the previous real breakpoint. The record says so in
  `captureWarnings` when the files do not match.
- **Source location for frames without symbols** is null. Visual Studio reports these with `E_FAIL`; the
  extension treats that as "unknown" and counts such frames in one summary warning.
- **Thread names**: the debugger reports no name for the main thread (the Threads window labels it "Main Thread"),
  so `threadName` is null there.
- **Visual Studio 2022 only.** The manifest targets `[17.0,18.0)`. Later versions were not tested.
- Async logical stacks (the Parallel Stacks "async" view) are not captured; only the physical stack is.
- Remote debugging was not tested.

## Build from source

Requirements: Visual Studio 2022 with the **.NET desktop development** workload (and **Desktop development with
C++**, including C++/CLI support, for the sample applications). The **Visual Studio extension development**
workload is not needed: the VS SDK comes from NuGet.

```powershell
.\build.ps1
```

This restores packages, builds Debug and Release, runs the unit tests and copies the Release VSIX to
`artifacts\CallStackRecorder.vsix`. To debug the extension, open `CallStackRecorder.sln` in Visual Studio, set
**CallStackRecorder** as the startup project and press F5: it starts the Experimental Instance with the extension
deployed.

### Solution layout

```
CallStackRecorder.sln
├── CallStackRecorder/                 VSIX: package, commands, EnvDTE adapters, Output pane, options
│   ├── CallStackRecorderPackage.cs    AsyncPackage; wires services together, nothing else
│   ├── CallStackRecorderPackage.vsct  Tools > Call Stack Recorder menu
│   ├── Commands/                      Start, Stop, Open file, Open folder
│   ├── Services/                      DebuggerEventService, CallStackCaptureService, DteDebuggerSources,
│   │                                  OutputWindowService, RecorderController
│   └── Options/RecorderOptions.cs     Tools > Options page
├── CallStackRecorder.Core/            No Visual Studio dependency
│   ├── Models/                        CallStackRecord, StackFrameRecord, BreakpointInfo, RecordingSession
│   ├── Capture/                       CallStackRecordBuilder (debugger data -> record), SafeRead, BreakReasons
│   ├── Recording/                     RecordingSessionService, JsonLineWriter, OutputLocation
│   └── Serialization/                 RecordSerializer, UtcTimestampConverter
├── CallStackRecorder.Tests/           Unit tests (NUnit)
├── CallStackRecorder.IntegrationTests/ End-to-end driver for the Experimental Instance
└── Samples/                           Native, C#, C++/CLI, repeated-hit and multi-threaded test programs
```

The proposed layout put everything in the VSIX project. The VS-independent part lives in
`CallStackRecorder.Core` instead, so the capture rules, file format and session life cycle are unit-tested
without loading Visual Studio, including COM failures part-way through a stack.

## Tests

### Unit tests

`.\build.ps1` runs them; or `vstest.console.exe CallStackRecorder.Tests\bin\Release\net48\CallStackRecorder.Tests.dll`.
82 tests cover JSON serialisation and field order, JSONL file creation and flushing, unique file naming, sequential
hit numbering, repeated-hit preservation, session start/stop/restart, invalid output paths, break-reason mapping
and filtering, and stack capture with missing source information, failing COM properties, failing enumeration,
truncation and stale breakpoint detection.

### Integration tests

```powershell
.\run-integration-tests.ps1
```

This builds everything, deploys the extension to the Experimental Instance, builds `Samples\Samples.sln` and runs
`CallStackRecorder.IntegrationTests.exe`. The driver starts `devenv /rootsuffix Exp`, opens the samples and uses
DTE automation to set breakpoints, start and stop recording, continue and step, attach to a process, and kill
processes; then it checks the JSONL files the extension wrote and compares every frame with the debugger's own
stack-frame list. Visual Studio windows appear while it runs, and the last scenario kills the Experimental
Instance on purpose. Results go to `artifacts\integration\<timestamp>\IntegrationReport.md`.

### Results for this version

Visual Studio 2022 Professional 17.14.37906.3, Experimental Instance, Windows 11 build 26200, 2026-12-06.
Full report with every check and the recorded stacks: [`docs/integration-test-report.md`](docs/integration-test-report.md).

| Scenario | Criteria | Result |
|---|---|---|
| Tools > Call Stack Recorder menu and command names | FR-01, FR-07, FR-08 | Pass (6/6) |
| C# program launched from Visual Studio: 1 hit, steps, Output pane format | AC-01, AC-05, AC-07, AC-09, AC-17, AC-18, FR-09 | Pass (22/22) |
| Same breakpoint hit 20 times plus a second breakpoint (40 records, in order) | AC-02, AC-03 | Pass (9/9) |
| Start while stopped at a breakpoint, stop mid-session, restart | AC-10, AC-11, AC-16 | Pass (34/34) |
| Three named threads hitting one breakpoint | AC-13 | Pass (5/5) |
| Native C++ with a DLL built without a PDB in the middle of the stack | AC-04, AC-07, AC-08, AC-18 | Pass (13/13) |
| C++/CLI + native C++ + C#, mixed-mode debugging | AC-06, AC-18 | Pass (11/11) |
| Attach to a running process | AC-15 | Pass (4/4) |
| Debugged process killed while stopped at a breakpoint | AC-12 | Pass (5/5) |
| Missing drive, invalid characters, relative path as output folder | AC-14 | Pass (6/6) |
| Option "Record non-breakpoint breaks" | FR-02 | Pass (5/5) |
| Open Current Recording File, Open Output Folder | FR-08 | Pass (3/3) |
| Visual Studio closed normally while recording and stopped at a breakpoint | Shutdown handling | Pass (5/5) |
| devenv.exe killed while recording | AC-12 | Pass (3/3) |

14 of 14 scenarios, 131 of 131 checks passed. Earlier runs on the same day found two real issues that are now
fixed: `StackFrame2.LineNumber` throws `E_FAIL` for frames without symbols (it now counts as "no source location"
instead of producing a warning per frame), and the managed engine reports module paths where the native engine
reports file names (now always the file name).

What these tests do **not** show:

- **AC-18** compares every recorded frame with `Debugger.CurrentThread.StackFrames`, read separately by the test
  driver at the same break. That is the data the Call Stack window displays, but not the window's rendered text,
  which collapses non-user frames when Just My Code is on (see [Known limitations](#known-limitations)).
- Commands were run through DTE automation, not by clicking the menu; the menu's structure was checked through the
  command-bar model. The Options page was set through `DTE.Properties`, not opened.
- Only Visual Studio 2022 17.14, x64 programs, .NET Framework and native code, local debugging. .NET (Core),
  remote debugging and other Visual Studio versions were not tested.

## Design notes

- **Event subscription.** `DebuggerEventService` subscribes to `DTE.Events.DebuggerEvents.OnEnterBreakMode` when
  recording starts and unsubscribes when it stops. The `DebuggerEvents` COM wrapper is held in a field for the
  whole recording; otherwise the garbage collector can release it and events silently stop. The handler never
  changes `executionAction`.
- **Threading.** DTE raises debugger events on the UI thread. The stack is read synchronously in the handler,
  while the debuggee is stopped, copied into plain objects, and the COM objects are dropped. Every EnvDTE access
  calls `ThreadHelper.ThrowIfNotOnUIThread()`, and the VS threading analyzers run with no suppressions except two
  documented ones (`OutputStringThreadSafe`, and an access guarded by `ThreadHelper.CheckAccess()`).
- **Failure isolation.** Each debugger value is read separately (`SafeRead`); a failure becomes a null plus a
  warning, never a lost record. Exceptions never propagate into Visual Studio: commands and event handlers catch
  everything except fatal runtime errors and report in the Output pane.
- **Persistence.** `JsonLineWriter` opens the file with `FileMode.CreateNew` (never overwrites), serialises each
  record before touching the file (no half lines), writes it and flushes it to the operating system. A crash of
  Visual Studio or of the debuggee therefore loses nothing already written; only an operating-system crash or
  power loss could. Other programs can read the file while it is being written.
- **API validation.** The EnvDTE signatures were checked against Visual Studio 17.14's `Microsoft.VisualStudio.Interop`:
  `OnEnterBreakMode(dbgEventReason, ref dbgExecutionAction)`, `dbgEventReasonBreakpoint = 9`, and
  `StackFrame2.LineNumber` is `uint` (not `int`). EnvDTE delivered complete native, managed and mixed-mode
  stacks in testing, so the lower-level debugger interfaces were not needed.
