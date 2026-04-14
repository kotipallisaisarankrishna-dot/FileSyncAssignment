# FileSync assignment: testing (Swagger + WPF UI)

This solution has two runnable entry points:

- `FileSync.Api` — ASP.NET Core Web API (Swagger UI + REST endpoints + LocalStack S3 + SQLite + native interop hooks).
- `FileSync.App.Wpf` — WPF client that calls the API over HTTP.

The native CFAPI engine is `native/FileSync.Native` (build in Visual Studio as **x64**). The API preloads `FileSync.Native.dll` from the API output folder if present (see post-build copy in `FileSync.Api.csproj`).

---

## Prerequisites

1. **LocalStack** running on `http://localhost:4566` (recommended image tag: `localstack/localstack:4.4.0`).
2. **S3 bucket** `filesync-demo` created in LocalStack (or match `FileSync:S3:BucketName` in `src/FileSync.Api/appsettings.json`).
3. **AWS CLI profile** `localstack` (optional; only needed if you create buckets via CLI).

---

## 1) Run the API

From the repo root:

```powershell
cd c:\FileSyncAssignment\src\FileSync.Api
dotnet run --launch-profile http
```

Defaults:

- HTTP base URL: `http://localhost:5012`
- Swagger UI: `http://localhost:5012/swagger`

Keep this terminal open while testing.

---

## 2) Swagger: endpoint checks (recommended order)

Open Swagger UI at `http://localhost:5012/swagger`.

### `GET /api/Health`

Expect `200` and JSON like:

```json
{ "status": "ok", "utc": "..." }
```

### `GET /api/Health/native`

Expect `200` and JSON:

- If `FileSync.Native.dll` is present next to the API binary: `hResult` should be `0` and `message` should mention a native version.
- If the DLL is missing: `hResult` is typically `0x8007007E` (`ERROR_MOD_NOT_FOUND`).

### `POST /api/Sync/staging`

Request body (JSON):

```json
{ "path": "C:\\FileSyncDemo\\HydrationStaging" }
```

Expect `200` and an `hResult` field in the returned object.

### `POST /api/Sync/register-root`

Request body:

```json
{ "path": "C:\\FileSyncDemo\\SyncRoot" }
```

Notes:

- The shipped native stub returns `E_NOTIMPL` until you replace it with a real `CfRegisterSyncRoot` implementation (see `native/FileSync.Native/fsn_cfapi.cpp`).
- Real CFAPI registration commonly requires **Administrator** privileges.

### `POST /api/Files/upload`

Use Swagger’s **Try it out**.

- Choose a small test file.
- Field name must be **`file`** (matches `IFormFile file` parameter name).

Expect `200` and JSON containing `id`, `name`, `sizeBytes`, `status` (`Synced`).

### `GET /api/Files`

Expect `200` and an array of uploaded files.

### `POST /api/Files/{id}/stage-hydration`

Copy a file `id` from `GET /api/Files`, click **Try it out**, paste the GUID into `{id}`.

Expect `204`. This writes a staging payload under `FileSync:HydrationStagingPath` for hydration demos.

### `GET /api/Files/{id}/download`

Expect a file download response; the API updates metadata status toward `Downloaded`.

### `POST /api/Sync/placeholder`

Request body:

```json
{
  "fileId": "PASTE-GUID-HERE",
  "relativePath": "sample.txt"
}
```

With the current native stub, expect `hResult` not equal to `0` until CFAPI is fully implemented.

---

## 3) WPF UI tests

1. Ensure the API is running (`dotnet run` for `FileSync.Api`).
2. Run the WPF app:

```powershell
cd c:\FileSyncAssignment\src\FileSync.App.Wpf
dotnet run
```

3. Confirm **API base URL** matches the API (`http://localhost:5012` by default via `appsettings.json`).
4. Click **Refresh list** — you should see the same rows as `GET /api/Files`.
5. **Drag and drop** a file onto the window — it should upload (same as Swagger upload).
6. Select a row, then:
   - **Stage hydration (selected)** — calls `POST /api/files/{id}/stage-hydration`
   - **Download (selected)** — saves under `Documents\FileSyncDownloads\`
7. Optional CFAPI buttons:
   - **Register sync root** / **Set staging** / **Create placeholder** call the corresponding Swagger endpoints.

Enable **Auto-refresh every 5s** to mimic the assignment’s “auto-refresh listing” requirement while the API is running.

---

## 4) Build the native DLL (Visual Studio)

The `.sln` in this repo builds the **.NET** projects. The native CFAPI DLL is a separate **VC++** project:

1. Open `c:\FileSyncAssignment\native\FileSync.Native\FileSync.Native.vcxproj` in Visual Studio.
2. Select **Release | x64** (or **Debug | x64**).
3. Build `FileSync.Native`.
4. Rebuild `FileSync.Api` — the post-build step copies `FileSync.Native.dll` into the API output folder when the DLL exists at:

`native\FileSync.Native\x64\<Configuration>\FileSync.Native.dll`

---

## 5) Common failures

- **`Could not find filesync.db` / SQLite errors**: run the API once; it creates the DB on startup.
- **S3 errors**: LocalStack not running, wrong port, or bucket name mismatch.
- **`hResult` = `0x8007007E` on `/api/Health/native`**: native DLL missing; build/copy per section 4.
- **HTTPS certificate errors in WPF**: keep the API profile on **HTTP** for local testing, or trust the dev certificate and switch the WPF base URL to HTTPS.
