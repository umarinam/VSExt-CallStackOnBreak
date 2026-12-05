using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;

namespace RepeatedBreakpoint
{
    // Calls Persist 20 times in a loop, so a breakpoint in Persist is hit 20 times with identical call stacks.
    //
    // Options (used by the integration tests when attaching to an already running process):
    //   --wait-for-file <path>   wait until a debugger is attached and the file exists before starting the loop
    //   --iterations <n>         loop count (default 20)
    internal static class Program
    {
        private static int Main(string[] args)
        {
            int iterations = 20;
            string goFile = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--wait-for-file")
                {
                    goFile = args[i + 1];
                }
                else if (args[i] == "--iterations")
                {
                    iterations = int.Parse(args[i + 1]);
                }
            }

            if (goFile != null)
            {
                Console.WriteLine("Process " + Process.GetCurrentProcess().Id + " waiting for a debugger and " + goFile);
                while (!Debugger.IsAttached || !File.Exists(goFile))
                {
                    Thread.Sleep(100);
                }
            }

            long sum = 0;
            for (int iteration = 1; iteration <= iterations; iteration++)
            {
                sum += Persist(iteration); // BREAKPOINT: repeated-caller
            }

            Console.WriteLine("Sum: " + sum);
            return 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Persist(int iteration)
        {
            int stored = iteration * 3; // BREAKPOINT: repeated-persist
            return stored;
        }
    }
}
