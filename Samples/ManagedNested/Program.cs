using System;
using System.Runtime.CompilerServices;

namespace ManagedNested
{
    // C# application with nested calls: Main -> Level1 -> Level2 -> Level3.
    // Lines tagged "BREAKPOINT:" are where the integration tests set breakpoints.
    internal static class Program
    {
        private static int Main()
        {
            int total = Level1(3);
            Console.WriteLine("Total: " + total);
            return 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Level1(int value)
        {
            int result = Level2(value + 1); // BREAKPOINT: managed-level1
            return result + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Level2(int value)
        {
            int result = Level3(value * 2);
            return result + 2;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Level3(int value)
        {
            int result = value * 10; // BREAKPOINT: managed-level3
            result += 1;
            return result;
        }
    }
}
