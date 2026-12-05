using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace CallStackRecorder.IntegrationTests
{
    /// <summary>
    /// Runs the end-to-end scenarios against a Visual Studio 2022 Experimental Instance that has the extension
    /// deployed (build CallStackRecorder with /p:DeployExtension=true first; run-integration-tests.ps1 does this).
    /// </summary>
    /// <remarks>
    /// Usage: CallStackRecorder.IntegrationTests.exe [--devenv path] [--rootsuffix Exp] [--out folder] [--only name,name] [--keep-open]
    /// Exit code 0 when every scenario passes.
    /// </remarks>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            var options = Options.Parse(args);
            Directory.CreateDirectory(options.OutputFolder);
            Log.OpenFile(Path.Combine(options.OutputFolder, "integration.log"));
            Log.Info("Output folder: " + options.OutputFolder);

            MessageFilter.Register();
            VsSession vs = null;
            var results = new List<ScenarioResult>();
            try
            {
                var recordings = Path.Combine(options.OutputFolder, "Sessions");
                vs = StartInstance(options, recordings);
                Log.Info("Recordings go to " + recordings);

                var failedProjects = vs.Build();
                Log.Info($"Solution build: {failedProjects} project(s) failed.");
                if (failedProjects != 0)
                {
                    throw new InvalidOperationException("The sample solution did not build inside the Experimental Instance.");
                }

                var scenarios = new Scenarios(vs, Path.GetDirectoryName(options.SamplesSolution));
                var plan = new (string Name, string[] Criteria, Action<ScenarioResult> Run)[]
                {
                    ("Menu and command names", new[] { "FR-01", "FR-07", "FR-08" }, scenarios.MenuAndCommands),
                    ("Managed C# launched from Visual Studio", new[] { "AC-01", "AC-05", "AC-07", "AC-09", "AC-17", "AC-18" }, scenarios.ManagedLaunched),
                    ("Same breakpoint 20 times plus a second breakpoint", new[] { "AC-02", "AC-03" }, scenarios.RepeatedAndMultipleBreakpoints),
                    ("Start during a session, stop, restart", new[] { "AC-10", "AC-11", "AC-16" }, scenarios.StartStopRestartDuringSession),
                    ("Multi-threaded breakpoints", new[] { "AC-13" }, scenarios.MultiThreaded),
                    ("Native C++ with a module without PDB", new[] { "AC-04", "AC-07", "AC-08", "AC-18" }, scenarios.NativeWithModuleWithoutSymbols),
                    ("Mixed C++/CLI, native C++ and C#", new[] { "AC-06", "AC-18" }, scenarios.MixedMode),
                    ("Attach to a running process", new[] { "AC-15" }, scenarios.AttachToRunningProcess),
                    ("Debugged application crashes", new[] { "AC-12" }, scenarios.DebuggeeCrash),
                    ("Invalid output directory", new[] { "AC-14" }, scenarios.InvalidOutputDirectory),
                    ("Option: record non-breakpoint breaks", new[] { "FR-02 option" }, scenarios.NonBreakpointBreaksOption),
                    ("Open recording file and output folder", new[] { "FR-08" }, scenarios.OpenCommands),
                    ("Visual Studio closes while recording", new[] { "Shutdown handling" }, scenarios.VisualStudioClosesWhileRecording),
                    ("Visual Studio crashes while recording", new[] { "AC-12" }, scenarios.VisualStudioCrash),
                };

                foreach (var (name, criteria, run) in plan)
                {
                    if (options.Only.Count > 0 && !options.Only.Any(o => name.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        continue;
                    }

                    if (options.KeepOpen && (run == scenarios.VisualStudioCrash || run == scenarios.VisualStudioClosesWhileRecording))
                    {
                        continue;
                    }

                    var result = new ScenarioResult(name, criteria);
                    results.Add(result);
                    if (vs.Process.HasExited)
                    {
                        // A previous scenario closed (or the watchdog killed) the instance: start a fresh one.
                        Log.Info("Visual Studio is not running; relaunching.");
                        vs = StartInstance(options, recordings);
                        scenarios.Use(vs);
                    }

                    Log.Info("=== " + name);
                    try
                    {
                        run(result);
                    }
                    catch (Exception ex)
                    {
                        result.Error = ex.GetType().Name + ": " + ex.Message;
                        Log.Info("  ERROR " + ex);
                    }
                    finally
                    {
                        scenarios.EnsureIdle();
                    }

                    Log.Info(result.Passed ? "=== PASSED" : "=== FAILED");
                }
            }
            catch (Exception ex)
            {
                Log.Info("Run aborted: " + ex);
                results.Add(new ScenarioResult("Setup") { Error = ex.GetType().Name + ": " + ex.Message });
            }
            finally
            {
                if (vs != null && !vs.Process.HasExited && !options.KeepOpen)
                {
                    vs.Quit(TimeSpan.FromSeconds(60));
                }

                MessageFilter.Revoke();
            }

            // Environment.OSVersion reports 6.2 to applications without a Windows 10 manifest; the registry has the real build.
            var windowsBuild = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "?");
            var environment = $"Run {DateTime.Now:yyyy-MM-dd HH:mm}; Visual Studio {FileVersionInfo.GetVersionInfo(options.DevEnv).ProductVersion} Experimental Instance (/rootsuffix {options.RootSuffix}); Windows build {windowsBuild}.";
            Report.Write(Path.Combine(options.OutputFolder, "IntegrationReport.md"), results, environment);
            var passed = results.Count(r => r.Passed);
            Log.Info($"{passed}/{results.Count} scenarios passed. Report: {Path.Combine(options.OutputFolder, "IntegrationReport.md")}");
            return passed == results.Count && results.Count > 0 ? 0 : 1;
        }

        private static VsSession StartInstance(Options options, string recordings)
        {
            var vs = VsSession.Launch(options.DevEnv, options.RootSuffix, options.SamplesSolution, TimeSpan.FromMinutes(3));
            StartWatchdog(vs.Process);
            vs.WaitForSolution(7, TimeSpan.FromMinutes(3));
            Log.Info("Solution loaded.");
            vs.SetOption("OutputDirectory", recordings);
            vs.SetOption("RecordNonBreakpointBreaks", false);
            vs.SetOption("MaxFrames", 0);
            return vs;
        }

        // A modal dialog in Visual Studio would block a DTE call forever. If nothing has been logged for
        // 5 minutes, kill the instance so the blocked call fails and the run reports the hang.
        private static void StartWatchdog(Process devenv)
        {
            var thread = new Thread(() =>
            {
                while (!devenv.HasExited)
                {
                    Thread.Sleep(5000);
                    if (DateTime.UtcNow - Log.LastActivityUtc > TimeSpan.FromMinutes(5))
                    {
                        Log.Info("WATCHDOG: no progress for 5 minutes (modal dialog?); killing devenv " + devenv.Id);
                        try
                        {
                            devenv.Kill();
                        }
                        catch (Exception)
                        {
                        }

                        return;
                    }
                }
            })
            { IsBackground = true, Name = "Watchdog" };
            thread.Start();
        }

        private sealed class Options
        {
            public string DevEnv { get; private set; }

            public string RootSuffix { get; private set; } = "Exp";

            public string SamplesSolution { get; private set; }

            public string OutputFolder { get; private set; }

            public List<string> Only { get; } = new List<string>();

            public bool KeepOpen { get; private set; }

            public static Options Parse(string[] args)
            {
                var repo = FindRepositoryRoot();
                var options = new Options
                {
                    SamplesSolution = Path.Combine(repo, "Samples", "Samples.sln"),
                    OutputFolder = Path.Combine(repo, "artifacts", "integration", DateTime.Now.ToString("yyyyMMdd_HHmmss")),
                };

                for (var i = 0; i < args.Length; i++)
                {
                    switch (args[i])
                    {
                        case "--devenv": options.DevEnv = args[++i]; break;
                        case "--rootsuffix": options.RootSuffix = args[++i]; break;
                        case "--samples": options.SamplesSolution = Path.GetFullPath(args[++i]); break;
                        case "--out": options.OutputFolder = Path.GetFullPath(args[++i]); break;
                        case "--only": options.Only.AddRange(args[++i].Split(',')); break;
                        case "--keep-open": options.KeepOpen = true; break;
                        default: throw new ArgumentException("Unknown argument " + args[i]);
                    }
                }

                options.DevEnv = options.DevEnv ?? FindDevEnv();
                return options;
            }

            private static string FindRepositoryRoot()
            {
                var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CallStackRecorder.sln")))
                {
                    directory = directory.Parent;
                }

                return directory?.FullName ?? throw new InvalidOperationException("CallStackRecorder.sln not found above " + AppDomain.CurrentDomain.BaseDirectory);
            }

            private static string FindDevEnv()
            {
                var vswhere = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe");
                var start = new ProcessStartInfo(vswhere, "-version [17.0,18.0) -latest -property productPath")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                };
                using (var process = Process.Start(start))
                {
                    var path = process.StandardOutput.ReadToEnd().Trim();
                    process.WaitForExit();
                    return File.Exists(path) ? path : throw new InvalidOperationException("Visual Studio 2022 (devenv.exe) not found by vswhere.");
                }
            }
        }
    }
}
