using System.Runtime.InteropServices;
using FileSync.Api.Models;

namespace FileSync.Api.Services;

/// <summary>
/// P/Invoke bridge to <c>FileSync.Native.dll</c> (CFAPI sync engine). The host preloads the DLL at startup (see <c>Program.cs</c>).
/// </summary>
public sealed class NativeSyncBridge(ILogger<NativeSyncBridge> logger)
{
    private static class NativeExports
    {
        [DllImport("FileSync.Native", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true, EntryPoint = "FSN_GetVersion")]
        public static extern int GetVersion(out int major);

        [DllImport("FileSync.Native", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true, EntryPoint = "FSN_SetStagingRoot")]
        public static extern int SetStagingRoot(string path);

        [DllImport("FileSync.Native", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true, EntryPoint = "FSN_RegisterSyncRoot")]
        public static extern int RegisterSyncRoot(string syncRootPath);

        [DllImport("FileSync.Native", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true, EntryPoint = "FSN_CreatePlaceholder")]
        public static extern int CreatePlaceholder(string relativePath, long fileSizeBytes, string fileId);
    }

    public NativeInteropResultResponse TryGetVersion()
    {
        try
        {
            var hr = NativeExports.GetVersion(out var major);
            return new NativeInteropResultResponse { HResult = hr, Message = $"Native v{major}" };
        }
        catch (DllNotFoundException ex)
        {
            logger.LogWarning(ex, "Native DLL not loaded");
            return new NativeInteropResultResponse { HResult = unchecked((int)0x8007007E), Message = ex.Message };
        }
    }

    public NativeInteropResultResponse TrySetStagingRoot(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var hr = NativeExports.SetStagingRoot(path);
            return new NativeInteropResultResponse { HResult = hr, Message = hr == 0 ? "Staging root configured for hydration callbacks." : $"HRESULT 0x{hr:X8}" };
        }
        catch (DllNotFoundException ex)
        {
            return new NativeInteropResultResponse { HResult = unchecked((int)0x8007007E), Message = ex.Message };
        }
    }

    public NativeInteropResultResponse TryRegisterSyncRoot(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var hr = NativeExports.RegisterSyncRoot(path);
            return new NativeInteropResultResponse
            {
                HResult = hr,
                Message = hr == 0 ? "Sync root registered (CFAPI)." : $"HRESULT 0x{hr:X8}"
            };
        }
        catch (DllNotFoundException ex)
        {
            return new NativeInteropResultResponse { HResult = unchecked((int)0x8007007E), Message = ex.Message };
        }
    }

    public NativeInteropResultResponse TryCreatePlaceholder(string relativePath, long sizeBytes, Guid fileId)
    {
        try
        {
            var hr = NativeExports.CreatePlaceholder(relativePath, sizeBytes, fileId.ToString("N"));
            return new NativeInteropResultResponse { HResult = hr, Message = hr == 0 ? null : $"HRESULT 0x{hr:X8}" };
        }
        catch (DllNotFoundException ex)
        {
            return new NativeInteropResultResponse { HResult = unchecked((int)0x8007007E), Message = ex.Message };
        }
    }
}
