using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace CallStackRecorder.IntegrationTests
{
    /// <summary>Finds the DTE object of a specific devenv.exe process in the Running Object Table.</summary>
    internal static class RunningObjectTable
    {
        public static object FindDte(int processId)
        {
            var monikerName = "!VisualStudio.DTE.17.0:" + processId;
            Marshal.ThrowExceptionForHR(GetRunningObjectTable(0, out var rot));
            rot.EnumRunning(out var enumerator);
            var monikers = new IMoniker[1];
            while (enumerator.Next(1, monikers, IntPtr.Zero) == 0)
            {
                Marshal.ThrowExceptionForHR(CreateBindCtx(0, out var context));
                monikers[0].GetDisplayName(context, null, out var name);
                if (string.Equals(name, monikerName, StringComparison.OrdinalIgnoreCase))
                {
                    rot.GetObject(monikers[0], out var dte);
                    return dte;
                }
            }

            return null;
        }

        [DllImport("ole32.dll")]
        private static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable rot);

        [DllImport("ole32.dll")]
        private static extern int CreateBindCtx(int reserved, out IBindCtx context);
    }

    /// <summary>
    /// Retries COM calls that Visual Studio rejects because it is busy (RPC_E_CALL_REJECTED), which is normal
    /// for out-of-process automation.
    /// </summary>
    internal sealed class MessageFilter : IOleMessageFilter
    {
        public static void Register()
        {
            CoRegisterMessageFilter(new MessageFilter(), out _);
        }

        public static void Revoke()
        {
            CoRegisterMessageFilter(null, out _);
        }

        int IOleMessageFilter.HandleInComingCall(int callType, IntPtr caller, int tickCount, IntPtr interfaceInfo) => 0; // SERVERCALL_ISHANDLED

        int IOleMessageFilter.RetryRejectedCall(IntPtr callee, int tickCount, int rejectType)
        {
            const int serverCallRetryLater = 2;
            return rejectType == serverCallRetryLater && tickCount < 120000 ? 100 : -1;
        }

        int IOleMessageFilter.MessagePending(IntPtr callee, int tickCount, int pendingType) => 2; // PENDINGMSG_WAITDEFPROCESS

        [DllImport("ole32.dll")]
        private static extern int CoRegisterMessageFilter(IOleMessageFilter newFilter, out IOleMessageFilter oldFilter);
    }

    [ComImport]
    [Guid("00000016-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IOleMessageFilter
    {
        [PreserveSig]
        int HandleInComingCall(int callType, IntPtr caller, int tickCount, IntPtr interfaceInfo);

        [PreserveSig]
        int RetryRejectedCall(IntPtr callee, int tickCount, int rejectType);

        [PreserveSig]
        int MessagePending(IntPtr callee, int tickCount, int pendingType);
    }
}
