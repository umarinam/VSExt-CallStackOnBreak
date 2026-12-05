using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace MultiThreaded
{
    // Three named worker threads each hit the same breakpoint in DoWork.
    // Each worker writes "<thread name>=<OS thread id>" to %TEMP%\CallStackRecorderSamples\MultiThreaded.threads.txt
    // so the integration tests can check the thread metadata in the recording.
    internal static class Program
    {
        private static readonly object Gate = new object();
        private static string _threadLog;

        private static int Main()
        {
            var folder = Path.Combine(Path.GetTempPath(), "CallStackRecorderSamples");
            Directory.CreateDirectory(folder);
            _threadLog = Path.Combine(folder, "MultiThreaded.threads.txt");
            File.WriteAllText(_threadLog, string.Empty);

            var threads = new List<Thread>();
            for (int i = 1; i <= 3; i++)
            {
                int number = i;
                threads.Add(new Thread(() => Worker(number)) { Name = "Worker-" + number });
            }

            foreach (var thread in threads)
            {
                thread.Start();
            }

            foreach (var thread in threads)
            {
                thread.Join();
            }

            Console.WriteLine("All workers finished.");
            return 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Worker(int number)
        {
            lock (Gate)
            {
                File.AppendAllText(_threadLog, Thread.CurrentThread.Name + "=" + GetCurrentThreadId() + Environment.NewLine);
            }

            DoWork(number);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int DoWork(int number)
        {
            int value = number * 7; // BREAKPOINT: threads
            return value;
        }

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
    }
}
