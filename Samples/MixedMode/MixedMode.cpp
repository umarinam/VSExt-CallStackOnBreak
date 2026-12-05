// C++/CLI application (compiled with /clr) mixing managed C++, native C++ and C#:
//   main (managed C++) -> NativeLayer (native C++) -> CallManagedLibrary (managed C++)
//     -> ManagedLib.Processor.Process (C#) -> ManagedLib.Processor.Transform (C#)
// The integration tests set the breakpoint in Transform and debug in mixed mode.
#include <cstdio>

// Managed C++/CLI code that calls into the C# library.
int CallManagedLibrary(int value)
{
    return ManagedLib::Processor::Process(value);
}

#pragma managed(push, off)
// Native machine code. The call back into managed code goes through an IJW thunk.
__declspec(noinline) int NativeLayer(int value)
{
    int doubled = value * 2;
    int result = CallManagedLibrary(doubled);
    return result + 1;
}
#pragma managed(pop)

int main()
{
    int result = NativeLayer(5);
    std::printf("Result: %d\n", result);
    return 0;
}
