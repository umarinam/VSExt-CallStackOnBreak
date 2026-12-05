using System;
using CallStackRecorder.Models;

namespace CallStackRecorder.Tests
{
    internal static class TestRecords
    {
        /// <summary>Shaped like the record in section 5 of the specification, with generic names.</summary>
        public static CallStackRecord SpecExample()
        {
            var record = new CallStackRecord
            {
                SessionId = "a812e14c-4301-4a26-a321-41aa96bc3701",
                HitNumber = 1,
                TimestampUtc = new DateTime(2026, 12, 6, 5, 55, 35, 240, DateTimeKind.Utc),
                ProcessId = 18240,
                ProcessName = "PlantDesigner.exe",
                ThreadId = 18244,
                ThreadName = "Main Thread",
                BreakReason = BreakReason.Breakpoint,
                Breakpoint = new BreakpointInfo
                {
                    Function = "Contoso.Platform.Document.ProcessChanges",
                    File = "Document.cs",
                    Line = 245,
                    HitCount = 1,
                },
                CaptureDurationMs = 1.25,
            };

            record.Frames.Add(new StackFrameRecord { Index = 0, Module = "Contoso.Platform.dll", Function = "Contoso.Platform.Document.ProcessChanges", File = "Document.cs", Line = 245, Language = "C#", UserCode = true });
            record.Frames.Add(new StackFrameRecord { Index = 1, Module = "CONTOSO.DATA.dll", Function = "Contoso.Data.PersistenceProvider.CommitChangeSet", File = "PersistenceProvider.cs", Line = 583, Language = "C#", UserCode = true });
            record.Frames.Add(new StackFrameRecord { Index = 2, Module = "Contoso.Plant.Api.dll", Function = "Contoso::Plant::Api::PersistenceManager::CommitChangeSet", File = "PersistenceManager.cpp", Line = 321, Language = "C++", UserCode = true });
            record.Frames.Add(new StackFrameRecord { Index = 3, Module = "Contoso.Plant.Api.dll", Function = "Contoso::Plant::Api::ModelApi::ConnectPorts", File = "ModelApi.cpp", Line = 1572, Language = "C++", UserCode = true });
            return record;
        }

        /// <summary>A small record without session fields; RecordingSessionService fills those in.</summary>
        public static CallStackRecord Unnumbered(string function = "App.Program.Work", int line = 42)
        {
            var record = new CallStackRecord
            {
                TimestampUtc = DateTime.UtcNow,
                ProcessId = 100,
                ProcessName = "App.exe",
                ThreadId = 200,
                BreakReason = BreakReason.Breakpoint,
                Breakpoint = new BreakpointInfo { Function = function, File = @"C:\src\Program.cs", Line = line },
            };
            record.Frames.Add(new StackFrameRecord { Index = 0, Module = "App.exe", Function = function, File = @"C:\src\Program.cs", Line = line, Language = "C#" });
            return record;
        }
    }
}
