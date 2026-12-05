// Built WITHOUT debug information (no PDB) to stand in for a third-party module whose symbols are missing.
// NativeNested calls its own Level3 through this DLL, so the recorded stack has a frame without source
// information between frames that do have it.

extern "C" __declspec(dllexport) __declspec(noinline) int __cdecl InvokeWithoutSymbols(int (*callback)(int), int value)
{
    int adjusted = value + 1;
    int result = callback(adjusted);
    return result + 1;
}
