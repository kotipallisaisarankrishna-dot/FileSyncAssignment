#include <windows.h>
#include <winnt.h>
#include <cfapi.h>
#include <pathcch.h>
#include <strsafe.h>

#pragma comment(lib, "CldApi.lib")
#pragma comment(lib, "Pathcch.lib")

namespace
{
    wchar_t g_stagingRoot[MAX_PATH]{};
    wchar_t g_syncRoot[MAX_PATH]{};
    CF_CONNECTION_KEY g_connectionKey{};
    bool g_connected = false;
    bool g_registered = false;

    // {E0A3C2F1-4B5D-4C6E-9A8B-1F2E3D4C5B6A}
    const GUID kProviderId = { 0xe0a3c2f1, 0x4b5d, 0x4c6e, { 0x9a, 0x8b, 0x1f, 0x2e, 0x3d, 0x4c, 0x5b, 0x6a } };

    static const BYTE kSyncRootIdentity[] = "FileSyncAssignmentRoot";

    void CALLBACK FetchDataCallback(
        _In_ CONST CF_CALLBACK_INFO* callbackInfo,
        _In_ CONST CF_CALLBACK_PARAMETERS* callbackParameters)
    {
        if (!callbackInfo || !callbackParameters)
            return;

        if (g_stagingRoot[0] == L'\0')
            return;

        WCHAR sourcePath[MAX_PATH]{};
        HRESULT hr = E_FAIL;

        // Prefer per-file staging: <staging>\<fileIdentity>.bin (matches API stage-hydration naming).
        if (callbackInfo->FileIdentity && callbackInfo->FileIdentityLength > 0 &&
            callbackInfo->FileIdentityLength < (sizeof(WCHAR) * 120))
        {
            WCHAR idBuf[128]{};
            const DWORD charBytes = callbackInfo->FileIdentityLength & ~1u;
            memcpy(idBuf, callbackInfo->FileIdentity, charBytes);
            idBuf[charBytes / sizeof(WCHAR)] = L'\0';

            WCHAR fileName[160]{};
            hr = StringCchPrintfW(fileName, ARRAYSIZE(fileName), L"%s.bin", idBuf);
            if (FAILED(hr))
                return;

            hr = PathCchCombine(sourcePath, ARRAYSIZE(sourcePath), g_stagingRoot, fileName);
            if (FAILED(hr))
                return;
        }
        else
        {
            hr = PathCchCombine(sourcePath, ARRAYSIZE(sourcePath), g_stagingRoot, L"hydrate.bin");
            if (FAILED(hr))
                return;
        }

        HANDLE file = CreateFileW(
            sourcePath,
            GENERIC_READ,
            FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
            nullptr,
            OPEN_EXISTING,
            FILE_ATTRIBUTE_NORMAL,
            nullptr);
        if (file == INVALID_HANDLE_VALUE)
            return;

        LARGE_INTEGER fileSize{};
        if (!GetFileSizeEx(file, &fileSize))
        {
            CloseHandle(file);
            return;
        }

        const auto requiredOffset = callbackParameters->FetchData.RequiredFileOffset.QuadPart;
        const auto requiredLength = callbackParameters->FetchData.RequiredLength.QuadPart;
        if (requiredLength <= 0 || requiredOffset < 0 || requiredOffset > fileSize.QuadPart)
        {
            CloseHandle(file);
            return;
        }

        LARGE_INTEGER li{};
        li.QuadPart = requiredOffset;
        if (!SetFilePointerEx(file, li, nullptr, FILE_BEGIN))
        {
            CloseHandle(file);
            return;
        }

        const ULONGLONG capped = static_cast<ULONGLONG>(requiredLength) > static_cast<ULONGLONG>(0x7fffffff)
            ? static_cast<ULONGLONG>(0x7fffffff)
            : static_cast<ULONGLONG>(requiredLength);
        const DWORD length = static_cast<DWORD>(capped);
        if (length == 0)
        {
            CloseHandle(file);
            return;
        }

        auto* buffer = static_cast<BYTE*>(HeapAlloc(GetProcessHeap(), HEAP_ZERO_MEMORY, length));
        if (!buffer)
        {
            CloseHandle(file);
            return;
        }

        DWORD read = 0;
        if (!ReadFile(file, buffer, length, &read, nullptr) || read != length)
        {
            HeapFree(GetProcessHeap(), 0, buffer);
            CloseHandle(file);
            return;
        }

        CloseHandle(file);

        CF_OPERATION_INFO opInfo{};
        opInfo.StructSize = sizeof(opInfo);
        opInfo.Type = CF_OPERATION_TYPE_TRANSFER_DATA;
        opInfo.ConnectionKey = callbackInfo->ConnectionKey;
        opInfo.TransferKey = callbackInfo->TransferKey;
        opInfo.CorrelationVector = callbackInfo->CorrelationVector;
        opInfo.SyncStatus = nullptr;
        opInfo.RequestKey = callbackInfo->RequestKey;

        CF_OPERATION_PARAMETERS opParams{};
        opParams.ParamSize = sizeof(opParams);
        opParams.TransferData.Flags = CF_OPERATION_TRANSFER_DATA_FLAG_NONE;
        opParams.TransferData.CompletionStatus = static_cast<NTSTATUS>(0);
        opParams.TransferData.Buffer = buffer;
        opParams.TransferData.Offset.QuadPart = requiredOffset;
        opParams.TransferData.Length.QuadPart = length;

        hr = CfExecute(&opInfo, &opParams);
        HeapFree(GetProcessHeap(), 0, buffer);
        (void)hr;
    }

    CF_CALLBACK_REGISTRATION g_callbacks[] = {
        { CF_CALLBACK_TYPE_FETCH_DATA, FetchDataCallback },
        CF_CALLBACK_REGISTRATION_END
    };

    HRESULT DisconnectIfNeeded()
    {
        if (!g_connected)
            return S_OK;
        const HRESULT hr = CfDisconnectSyncRoot(g_connectionKey);
        g_connected = false;
        ZeroMemory(&g_connectionKey, sizeof(g_connectionKey));
        return hr;
    }

}

extern "C" __declspec(dllexport) HRESULT __cdecl FSN_GetVersion(int* major)
{
    if (!major)
        return E_POINTER;
    *major = 2;
    return S_OK;
}

extern "C" __declspec(dllexport) HRESULT __cdecl FSN_SetStagingRoot(const wchar_t* path)
{
    if (!path)
        return E_POINTER;
    return StringCchCopyW(g_stagingRoot, ARRAYSIZE(g_stagingRoot), path);
}

extern "C" __declspec(dllexport) HRESULT __cdecl FSN_RegisterSyncRoot(const wchar_t* syncRootPath)
{
    if (!syncRootPath)
        return E_POINTER;

    if (!CreateDirectoryW(syncRootPath, nullptr))
    {
        const DWORD err = GetLastError();
        if (err != ERROR_ALREADY_EXISTS)
            return HRESULT_FROM_WIN32(err);
    }

    wchar_t previousRoot[MAX_PATH]{};
    if (g_registered)
    {
        HRESULT hrCopy = StringCchCopyW(previousRoot, ARRAYSIZE(previousRoot), g_syncRoot);
        if (FAILED(hrCopy))
            return hrCopy;
    }

    HRESULT hr = StringCchCopyW(g_syncRoot, ARRAYSIZE(g_syncRoot), syncRootPath);
    if (FAILED(hr))
        return hr;

    // Re-register cleanly for iterative development.
    if (g_registered)
    {
        DisconnectIfNeeded();
        CfUnregisterSyncRoot(previousRoot);
        g_registered = false;
    }

    CF_SYNC_REGISTRATION reg{};
    reg.StructSize = sizeof(reg);
    reg.ProviderName = L"FileSyncAssignment";
    reg.ProviderVersion = L"1.0";
    reg.SyncRootIdentity = kSyncRootIdentity;
    reg.SyncRootIdentityLength = static_cast<DWORD>(sizeof(kSyncRootIdentity) - 1);
    reg.FileIdentity = nullptr;
    reg.FileIdentityLength = 0;
    reg.ProviderId = kProviderId;

    CF_SYNC_POLICIES policies{};
    policies.StructSize = sizeof(policies);
    policies.Hydration.Primary = CF_HYDRATION_POLICY_FULL;
    policies.Hydration.Modifier = CF_HYDRATION_POLICY_MODIFIER_NONE;
    policies.Population.Primary = CF_POPULATION_POLICY_FULL;
    policies.Population.Modifier = CF_POPULATION_POLICY_MODIFIER_NONE;
    policies.InSync = CF_INSYNC_POLICY_NONE;
    policies.HardLink = CF_HARDLINK_POLICY_NONE;
    policies.PlaceholderManagement = CF_PLACEHOLDER_MANAGEMENT_POLICY_DEFAULT;

    hr = CfRegisterSyncRoot(syncRootPath, &reg, &policies, CF_REGISTER_FLAG_NONE);
    if (FAILED(hr))
        return hr;

    g_registered = true;

    hr = CfConnectSyncRoot(syncRootPath, g_callbacks, nullptr, CF_CONNECT_FLAG_NONE, &g_connectionKey);
    if (FAILED(hr))
    {
        CfUnregisterSyncRoot(syncRootPath);
        g_registered = false;
        return hr;
    }

    g_connected = true;
    return S_OK;
}

extern "C" __declspec(dllexport) HRESULT __cdecl FSN_CreatePlaceholder(
    const wchar_t* relativePath,
    long long fileSizeBytes,
    const wchar_t* fileId)
{
    if (!relativePath || !fileId)
        return E_POINTER;

    if (g_syncRoot[0] == L'\0')
        return HRESULT_FROM_WIN32(ERROR_NOT_READY);

    if (!g_connected)
        return E_ABORT;

    // Demo limitation: single path segment (e.g. "notes.txt"). Nested paths need parent directories created first.
    if (wcschr(relativePath, L'/') || wcschr(relativePath, L'\\'))
        return HRESULT_FROM_WIN32(ERROR_FILE_NOT_SUPPORTED);

    HRESULT hr = S_OK;

    static wchar_t s_relative[MAX_PATH];
    hr = StringCchCopyW(s_relative, ARRAYSIZE(s_relative), relativePath);
    if (FAILED(hr))
        return hr;

    static wchar_t s_identity[128];
    hr = StringCchCopyW(s_identity, ARRAYSIZE(s_identity), fileId);
    if (FAILED(hr))
        return hr;

    CF_FS_METADATA meta{};
    meta.FileSize.QuadPart = fileSizeBytes;
    FILETIME now{};
    GetSystemTimeAsFileTime(&now);
    meta.BasicInfo.CreationTime.LowPart = now.dwLowDateTime;
    meta.BasicInfo.CreationTime.HighPart = static_cast<LONG>(now.dwHighDateTime);
    meta.BasicInfo.LastAccessTime = meta.BasicInfo.CreationTime;
    meta.BasicInfo.LastWriteTime = meta.BasicInfo.CreationTime;
    meta.BasicInfo.ChangeTime = meta.BasicInfo.CreationTime;
    meta.BasicInfo.FileAttributes = FILE_ATTRIBUTE_NORMAL;

    CF_PLACEHOLDER_CREATE_INFO info{};
    info.RelativeFileName = s_relative;
    info.FsMetadata = meta;
    info.FileIdentity = s_identity;
    info.FileIdentityLength = static_cast<DWORD>(wcslen(s_identity) * sizeof(WCHAR));
    info.Flags = CF_PLACEHOLDER_CREATE_FLAG_MARK_IN_SYNC;

    DWORD processed = 0;
    hr = CfCreatePlaceholders(g_syncRoot, &info, 1, CF_CREATE_FLAG_STOP_ON_ERROR, &processed);
    if (FAILED(hr))
        return hr;
    if (processed != 1)
        return E_FAIL;
    if (FAILED(info.Result))
        return info.Result;
    return S_OK;
}
