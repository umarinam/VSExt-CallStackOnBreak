// Native C++ application with nested calls:
//   main -> Level1 -> Level2 -> NoSymbolsLib.dll!InvokeWithoutSymbols -> Level3
// Lines tagged "BREAKPOINT:" are where the integration tests set breakpoints.
#include <cstdio>

extern "C" __declspec(dllimport) int __cdecl InvokeWithoutSymbols(int (*callback)(int), int value);

__declspec(noinline) int Level3(int value)
{
    int result = value * 10; // BREAKPOINT: native-level3
    result += 1;
    return result;
}

__declspec(noinline) int Level2(int value)
{
    // Goes through a DLL that has no PDB, so the stack has a frame without source information.
    int result = InvokeWithoutSymbols(&Level3, value * 2);
    return result + 2;
}

__declspec(noinline) int Level1(int value)
{
    int result = Level2(value + 1);
    return result + 1;
}

int main()
{
    int total = Level1(3);
    std::printf("Total: %d\n", total);
    return 0;
}
