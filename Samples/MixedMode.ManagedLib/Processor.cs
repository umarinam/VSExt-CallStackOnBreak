using System.Runtime.CompilerServices;

namespace ManagedLib
{
    /// <summary>C# code called from the C++/CLI MixedMode application.</summary>
    public static class Processor
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Process(int value)
        {
            int transformed = Transform(value);
            return transformed;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Transform(int value)
        {
            int result = value + 100; // BREAKPOINT: mixed-csharp
            return result;
        }
    }
}
