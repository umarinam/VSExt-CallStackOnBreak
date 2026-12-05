# Call Stack Recorder - integration test results

Run 2026-12-06 01:57; Visual Studio 17.14.37906.3 Experimental Instance (/rootsuffix Exp); Windows build 26200.

| Scenario | Acceptance criteria | Result | Checks |
|---|---|---|---|
| Menu and command names | FR-01, FR-07, FR-08 | PASS | 6/6 |
| Managed C# launched from Visual Studio | AC-01, AC-05, AC-07, AC-09, AC-17, AC-18 | PASS | 22/22 |
| Same breakpoint 20 times plus a second breakpoint | AC-02, AC-03 | PASS | 9/9 |
| Start during a session, stop, restart | AC-10, AC-11, AC-16 | PASS | 34/34 |
| Multi-threaded breakpoints | AC-13 | PASS | 5/5 |
| Native C++ with a module without PDB | AC-04, AC-07, AC-08, AC-18 | PASS | 13/13 |
| Mixed C++/CLI, native C++ and C# | AC-06, AC-18 | PASS | 11/11 |
| Attach to a running process | AC-15 | PASS | 4/4 |
| Debugged application crashes | AC-12 | PASS | 5/5 |
| Invalid output directory | AC-14 | PASS | 6/6 |
| Option: record non-breakpoint breaks | FR-02 option | PASS | 5/5 |
| Open recording file and output folder | FR-08 | PASS | 3/3 |
| Visual Studio closes while recording | Shutdown handling | PASS | 5/5 |
| Visual Studio crashes while recording | AC-12 | PASS | 3/3 |

## Menu and command names

- PASS Tools menu contains a 'Call Stack Recorder' submenu
- PASS submenu items: Start Recording, Stop Recording, Open Current Recording File, Open Output Folder
- PASS command 'CallStackRecorder.StartRecording' is available to the Command Window and DTE.ExecuteCommand
- PASS command 'CallStackRecorder.StopRecording' is available to the Command Window and DTE.ExecuteCommand
- PASS command 'CallStackRecorder.OpenCurrentRecordingFile' is available to the Command Window and DTE.ExecuteCommand
- PASS command 'CallStackRecorder.OpenOutputFolder' is available to the Command Window and DTE.ExecuteCommand

Observations:

```
Tools > Call Stack Recorder: Start Recording | Stop Recording | Open Current Recording File | Open Output Folder
```

## Managed C# launched from Visual Studio

- PASS Start Recording created CallStacks_20261206_015538.jsonl
- PASS debugger stopped at the breakpoint in Level3
- PASS AC-17: Visual Studio is still stopped 2 s after the capture (the extension did not resume)
- PASS AC-09: Step Over, Step Into and Step Out added no records
- PASS program ran to completion
- PASS AC-01: one breakpoint hit produced one record (got 1)
- PASS hit number 1, break reason Breakpoint
- PASS process metadata (ManagedNested.exe, 32720)
- PASS thread id 48116, name ''
- PASS session id is a GUID
- PASS timestamp is recent UTC
- PASS frames in order: Level3 <- Level2 <- Level1 <- Main
- PASS AC-05: managed frames have language C#
- PASS AC-07: frame 0 is Program.cs line 34 (got D:\Personal\Projects\VSExt-CallStackOnBreak\Samples\ManagedNested\Program.cs:34)
- PASS AC-07: every user frame has a source file and line
- PASS breakpoint location recorded (D:\Personal\Projects\VSExt-CallStackOnBreak\Samples\ManagedNested\Program.cs:34, function 'ManagedNested.Program.Level3(int)')
- PASS AC-18: recorded 4 frames, the debugger's call stack has 4
- PASS AC-18: every function, module, file and line matches the debugger's call stack
- PASS FR-09: pane shows timestamped 'Recording started.'
- PASS FR-09: pane shows 'Breakpoint #1 captured - N frames.'
- PASS FR-07/FR-09: pane shows stop summary with total and output path
- PASS FR-09: frames are not printed to the pane by default

Observations:

```
#0 [C#] ManagedNested.exe ! ManagedNested.Program.Level3 | Program.cs:34 | userCode=True
#1 [C#] ManagedNested.exe ! ManagedNested.Program.Level2 | Program.cs:27 | userCode=True
#2 [C#] ManagedNested.exe ! ManagedNested.Program.Level1 | Program.cs:20 | userCode=True
#3 [C#] ManagedNested.exe ! ManagedNested.Program.Main | Program.cs:12 | userCode=True
captureDurationMs=9.716
```

## Same breakpoint 20 times plus a second breakpoint

- PASS Start Recording created CallStacks_20261206_015547.jsonl
- PASS debugger broke 40 times (20 iterations x 2 breakpoints), got 40
- PASS AC-02/AC-03: 40 independent records (got 40)
- PASS hit numbers are 1..N in file order
- PASS AC-03: timestamps are chronological
- PASS AC-03: records alternate Main (loop) / Persist exactly in hit order
- PASS AC-02: the Persist breakpoint has 20 records although its stacks are identical (got 20)
- PASS AC-02: the 20 Persist stacks are identical and none was deduplicated
- PASS breakpoint.hitCount counts 1..20 for the Persist breakpoint

Observations:

```
Persist breakpoint hitCount values reported by the debugger: 1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20
```

## Start during a session, stop, restart

- PASS not recording before the scenario
- PASS hit 1 reached before recording starts
- PASS Start Recording created CallStacks_20261206_015552.jsonl
- PASS AC-16: starting while stopped explains that the current break is not recorded
- PASS hit 2 (recording)
- PASS hit 3 (recording)
- PASS hit 4 (recording)
- PASS hit 5 (recording)
- PASS hit 6 (recording)
- PASS hit 7 (recording)
- PASS hit 8 (recording)
- PASS hit 9 (recording)
- PASS hit 10 (recording)
- PASS AC-10: Stop Recording left the debugger stopped at the breakpoint
- PASS command states: Start enabled, Stop disabled
- PASS hit 11 (not recording)
- PASS hit 12 (not recording)
- PASS hit 13 (not recording)
- PASS hit 14 (not recording)
- PASS hit 15 (not recording)
- PASS AC-10: no records were added after Stop Recording
- PASS Start Recording created CallStacks_20261206_015556.jsonl
- PASS AC-11: restarting created a new file (CallStacks_20261206_015556.jsonl)
- PASS hit 16 (recording again)
- PASS hit 17 (recording again)
- PASS hit 18 (recording again)
- PASS hit 19 (recording again)
- PASS hit 20 (recording again)
- PASS program ran to completion
- PASS first file has 9 records, second has 5 (got 9, 5)
- PASS hit numbers restart at 1 in the new session
- PASS AC-11: each file has its own session id
- PASS AC-16: the first session recorded debugger hits 2..10 (hit 1 happened before Start Recording)
- PASS AC-10/AC-11: hits 11..15 were skipped; the second session recorded hits 16..20

Observations:

```
first session breakpoint hitCounts: 2,3,4,5,6,7,8,9,10
second session breakpoint hitCounts: 16,17,18,19,20
```

## Multi-threaded breakpoints

- PASS Start Recording created CallStacks_20261206_015558.jsonl
- PASS three threads hit the breakpoint: 3 breaks and 3 records (got 3, 3)
- PASS AC-13: thread names are Worker-1, Worker-2 and Worker-3
- PASS AC-13: each record's thread id is the OS thread id that thread reported for itself
- PASS each stack starts DoWork <- Worker on its own thread

Observations:

```
hit 1: thread 27184 'Worker-1', frames MultiThreaded.Program.DoWork <- MultiThreaded.Program.Worker <- MultiThreaded.Program.Main.AnonymousMethod__0
hit 2: thread 44196 'Worker-3', frames MultiThreaded.Program.DoWork <- MultiThreaded.Program.Worker <- MultiThreaded.Program.Main.AnonymousMethod__0
hit 3: thread 48476 'Worker-2', frames MultiThreaded.Program.DoWork <- MultiThreaded.Program.Worker <- MultiThreaded.Program.Main.AnonymousMethod__0
```

## Native C++ with a module without PDB

- PASS Start Recording created CallStacks_20261206_015601.jsonl
- PASS debugger stopped at the native breakpoint
- PASS program ran to completion
- PASS one record (got 1)
- PASS AC-04: frame 0 is the native Level3, language C++
- PASS AC-07: frame 0 is main.cpp line 10 (got D:\Personal\Projects\VSExt-CallStackOnBreak\Samples\NativeNested\main.cpp:10)
- PASS AC-08: the frame in NoSymbolsLib.dll (no PDB) is recorded, not dropped
- PASS AC-08: the frame without symbols has null file and line (nothing inferred)
- PASS AC-08: its module name is kept (NoSymbolsLib.dll)
- PASS AC-08: Level2, Level1 and main below the symbol-less frame still have source lines
- PASS AC-08: a warning summarises frames without source location
- PASS AC-18: recorded 11 frames, the debugger's call stack has 11
- PASS AC-18: every function, module, file and line matches the debugger's call stack

Observations:

```
#0 [C++] NativeNested.exe ! Level3 | main.cpp:10 | userCode=True
#1 [Unknown] NoSymbolsLib.dll ! 00007ffff5b21450 | no source | userCode=False
#2 [C++] NativeNested.exe ! Level2 | main.cpp:18 | userCode=True
#3 [C++] NativeNested.exe ! Level1 | main.cpp:24 | userCode=True
#4 [C++] NativeNested.exe ! main | main.cpp:30 | userCode=True
#5 [C++] NativeNested.exe ! invoke_main | exe_common.inl:79 | userCode=False
#6 [C++] NativeNested.exe ! __scrt_common_main_seh | exe_common.inl:288 | userCode=False
#7 [C++] NativeNested.exe ! __scrt_common_main | exe_common.inl:331 | userCode=False
#8 [C++] NativeNested.exe ! mainCRTStartup | exe_main.cpp:17 | userCode=False
#9 [Unknown] kernel32.dll ! 00007ff82386dda7 | no source | userCode=False
#10 [Unknown] ntdll.dll ! 00007ff825b3ee4c | no source | userCode=False
warning: 3 of 11 frame(s) have no source location (symbols not loaded, or system or external code).
captureDurationMs=14.534
```

## Mixed C++/CLI, native C++ and C#

- PASS Start Recording created CallStacks_20261206_015607.jsonl
- PASS debugger stopped in the C# library called from C++/CLI
- PASS program ran to completion
- PASS one record (got 1)
- PASS AC-06: frame 0 is C# Transform at the breakpoint line
- PASS AC-06: C# Process frame follows
- PASS AC-06: managed C++/CLI CallManagedLibrary frame with source line
- PASS AC-06: native C++ NativeLayer frame with source line
- PASS AC-06: main is below NativeLayer
- PASS AC-18: recorded 13 frames, the debugger's call stack has 13
- PASS AC-18: every function, module, file and line matches the debugger's call stack

Observations:

```
#0 [C#] MixedMode.ManagedLib.dll ! ManagedLib.Processor.Transform | Processor.cs:18 | userCode=True
#1 [C#] MixedMode.ManagedLib.dll ! ManagedLib.Processor.Process | Processor.cs:11 | userCode=True
#2 [C++] MixedMode.exe ! CallManagedLibrary | MixedMode.cpp:10 | userCode=True
#3 [-] - ! [Native to Managed Transition] | no source | userCode=False
#4 [C++] MixedMode.exe ! NativeLayer | MixedMode.cpp:18 | userCode=True
#5 [-] - ! [Managed to Native Transition] | no source | userCode=False
#6 [C++] MixedMode.exe ! main | MixedMode.cpp:25 | userCode=True
#7 [-] - ! [Native to Managed Transition] | no source | userCode=False
#8 [C++] MixedMode.exe ! invoke_main | exe_common.inl:79 | userCode=False
#9 [C++] MixedMode.exe ! __scrt_common_main_seh | exe_common.inl:288 | userCode=False
#10 [C++] MixedMode.exe ! __scrt_common_main | exe_common.inl:331 | userCode=False
#11 [C++] MixedMode.exe ! mainCRTStartup | exe_main.cpp:17 | userCode=False
#12 [-] - ! [Managed to Native Transition] | no source | userCode=False
captureDurationMs=71.327
```

## Attach to a running process

- PASS Start Recording created CallStacks_20261206_015616.jsonl
- PASS AC-15: 5 hits after attaching, 5 records (got 5, 5)
- PASS AC-15: records name the attached process (pid 16600)
- PASS AC-15: frames captured with source lines

## Debugged application crashes

- PASS Start Recording created CallStacks_20261206_015626.jsonl
- PASS AC-12: every line of the file is complete, valid JSON after the crash
- PASS AC-12: the 3 records written before the crash are in the file (got 3)
- PASS pane reports the end of debugging while still recording
- PASS stop summary counts 3 hits

## Invalid output directory

- PASS AC-14: 'Z:\CallStackRecorder\Sessions' reported in the pane and nothing is recording
- PASS AC-14: 'C:\bad|folder' reported in the pane and nothing is recording
- PASS AC-14: 'relative\folder' reported in the pane and nothing is recording
- PASS AC-14: Visual Studio still responds to automation
- PASS Start Recording created CallStacks_20261206_015634.jsonl
- PASS recording works again once the setting is fixed

Observations:

```
[01:56:34.020] Recording not started. Cannot create the output directory "Z:\CallStackRecorder\Sessions": Could not find a part of the path 'Z:\CallStackRecorder\Sessions'.
[01:56:34.311] Recording not started. The output directory "C:\bad|folder" contains characters that are not allowed in a path.
[01:56:34.604] Recording not started. The output directory "relative\folder" must be an absolute path such as C:\Recordings.
```

## Option: record non-breakpoint breaks

- PASS Start Recording created CallStacks_20261206_015638.jsonl
- PASS breakpoint hit and step both recorded when the option is on (got 2)
- PASS first record: Breakpoint with breakpoint info
- PASS second record: Step without breakpoint info
- PASS step record is on the next line (35)

## Open recording file and output folder

- PASS Open Current Recording File is enabled after a recording
- PASS FR-08: Open Current Recording File opened CallStacks_20261206_015638.jsonl in the editor
- PASS FR-08: Open Output Folder opened File Explorer on the output folder (window closed again by the test)

## Visual Studio closes while recording

- PASS Start Recording created CallStacks_20261206_015650.jsonl
- PASS Visual Studio closed normally while recording (no hang)
- PASS devenv exit code 0 (got 0)
- PASS both records are in the file (got 2)
- PASS the recording file was closed (no handle left open)

## Visual Studio crashes while recording

- PASS Start Recording created CallStacks_20261206_015704.jsonl
- PASS AC-12: the file is intact after devenv.exe was killed
- PASS AC-12: all 3 records written before the crash survive (got 3)
