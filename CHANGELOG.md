# Changelog

## 3.5.38 - unreleased

- **Fixed: `FileSystemHandle.Move(directory)` failed in Safari** ("Not enough arguments"), which knows only the form with a directory and a name. The entry's name is handed over now. `Move(name)`
  still needs Chrome or Firefox: use `Move(directory, name)`. Parallel of SpawnDev.SpawnJS 3.0.23.

## 3.5.37 - 2026-12-24

- **Fixed: in Safari every file written with `Write`, `WriteJSON`, `Append` or `FileSystemHandleWritableStream` left a second file as big as itself on the disk,** also when only a few bytes were appended (measured by Lore with 200 MB in
  Safari 27.2: one more copy for each `close()`). Neither the page nor the user finds these files, and they stay after the file was removed and Safari was ended ([WebKit bug 337393](https://bugs.webkit.org/show_bug.cgi?id=337393), [test page and measurements](https://github.com/LostBeard/safari-opfs-leftover-files), found by Lore). They write in a small worker there now,
  with the same promise as before: the file has its old bytes until the new ones are whole. Chrome and Firefox clean up after themselves and are used as before. Files that were left already stay. While a file is written, and after a page that
  was ended in the middle, a directory in Safari can show `name.<32 hex digits>.writing`: skip names that end with `OPFSFileWriter.Ending`; the next writer of the name removes it, or `OPFSFileWriter.RemoveUnfinished(directory)`.
  `FileSystemFileHandle.CreateWritable()` is the browser's own function and leaves its files as before. Parallel of SpawnDev.SpawnJS 3.0.22.
- **New: `OPFSFileWriter` writes a file whose name has the bytes only once they are all there,** in pieces, at any position, from JS arrays or .NET's memory: `Create(directory, name, goOn)`, `Write`, `SetLength`, `CloseAsync`, `AbortAsync`.
  Parallel of SpawnDev.SpawnJS 3.0.21.
- **New: `OPFSFile`, a file that is read and written in place,** at any position, in every browser: `Open(directory, name, length)`, `Write`, `Read`, `SetLength`, `Flush`, `CloseAsync`. It uses a sync access handle in a small worker and never
  `createWritable()`, which copies the whole file for each change. Parallel of SpawnDev.SpawnJS 3.0.22.
- **Fixed: `FileSystemHandleWritableStream.CloseAsync` did not wait when `Close()` had started to write the file,** as a `StreamWriter` does at its end: it returned before the file was there. An error of the commit reaches
  `CloseAsync` or `await using` now, and after a write that failed, `await using` leaves the error of the write alone. Parallel of SpawnDev.SpawnJS 3.0.22.
- `Tools/browser_tests.mjs` runs the Demo's test page in the real Safari, on a Mac (and in Firefox and Chrome): Playwright's WebKit is not Safari.

## 3.5.36 - 2026-12-24

- **Fix: `TypedArray.Write` / `Read` with a range outside the array** (a negative offset, or more elements than the .NET array has from `srcOffset` on)
  throw `IndexOutOfRangeException`, as documented by the code. The exception was created but not thrown; such a call failed later with another exception
  (`ArgumentOutOfRangeException` or a JS `RangeError`). Parallel of SpawnDev.SpawnJS 3.0.17. Test `TypedArrayRangesOutsideThrowTest`.
- **Fix: calling a callable object whose prototype was replaced threw `apply is not a function`** (functions made with
  `Object.setPrototypeOf(fn, SomeClass.prototype)`, as Transformers.js does for its pipelines and tokenizers). Parallel of SpawnDev.SpawnJS 3.0.18.
  Test `CallableObjectWithReplacedPrototypeTest`.
- **`GPUAdapterInfo.IsFallbackAdapter`, and `GPUAdapter.IsFallbackAdapter` works in current browsers.** The specification moved the property from the adapter
  to its info; the adapter's property reads both places. Test `GPUAdapterIsFallbackAdapterTest`.
- **New: `FileSystemHandle.Move(directory, name)`, `Move(directory)` and `Move(name)`.** Parallel of SpawnDev.SpawnJS. Test `MovingAFileTest`.
- **Fix: in Safari a view of a part of a buffer stored the whole buffer** ([WebKit bug 302733](https://bugs.webkit.org/show_bug.cgi?id=302733), [test page](https://github.com/LostBeard/safari-opfs-view-write)). Safari's `FileSystemWritableFileStream.write` writes all bytes under a typed array or `DataView`.
  `FileSystemWritableFileStream.Write` and `FileSystemHandleWritableStream` hand such a view over as a copy of its own bytes now. The latter wrote .NET bytes as a view of the
  program's memory, so all of that memory went into the file. Whoever calls `GetWriter()` on such a stream has to do that themselves. Parallel of SpawnDev.SpawnJS 3.0.20
  (found by Lore). Test `WritingAPartOfABufferWritesThatPartOnlyTest`. Files that were written wrong stay wrong: delete them, or write them again. `ReadableStream.PipeTo` into a file does not go
  through `Write`: a stream whose chunks are parts of a buffer still stores whole buffers there (documented).

## 3.5.35 - 2026-12-18

Parallel of SpawnDev.SpawnJS 3.0.16. The demo's unit test table green in Chromium and Firefox (7 new BluetoothOverloadTests rows; the BluetoothUUID one skips in Firefox).

- **Web Bluetooth discovery overloads (the Web Bluetooth draft makes the UUID optional; MDN shows one form only).** New:
  `BluetoothRemoteGATTServer.GetPrimaryServices()`, `BluetoothRemoteGATTService.GetCharacteristics()` (no UUID: every accessible entry,
  called with ZERO JS arguments) and `BluetoothRemoteGATTCharacteristic.GetDescriptors(string)` (all matches for a UUID). Reported by the
  TagLink app, which had to call the JS methods directly.
- **Numeric UUID aliases:** `uint` overloads (passed to JS as a number, e.g. `0x180Fu`) of `GetPrimaryService(s)`, `GetCharacteristic(s)`,
  `GetDescriptor(s)` and `BluetoothUUID.GetService` / `GetCharacteristic` / `GetDescriptor`.
- **Included services:** `BluetoothRemoteGATTService.GetIncludedService(uuid)` and `GetIncludedServices()` / `(uuid)` (browser support varies).
- **Advertisements:** `BluetoothDevice.WatchingAdvertisements`; `BluetoothAdvertisingEvent.Name`, `Appearance`, and `RSSIOrNull` /
  `TxPowerOrNull` (null when the advertisement has no reading; `RSSI` / `TxPower` read that as 0, unchanged).
- **Service data filters:** `BluetoothDeviceFilter.ServiceData` (`BluetoothServiceDataFilter`: service, `dataPrefix`, `mask`). The docs of
  `BluetoothDeviceFilter.Services` and `BluetoothDeviceOptions.OptionalServices` say a numeric alias goes in as its full UUID string,
  `BluetoothUUID.GetService(0x180Fu)` (the lists stay string lists, so existing code is unchanged).
- **`Bluetooth.OnAvailabilityChanged`**, and the docs of the parameterless `Bluetooth.RequestDevice()` now say browsers reject it with a
  TypeError (filters, or acceptAllDevices: true, are required).
- Tests: BluetoothOverloadTests (a JS stub records each call's method, argument count and first argument: zero arguments for the
  enumerating forms, one unchanged string or number for the filtered ones; typed arrays of results; a rejected promise reaches the caller;
  `RequestDevice` options reach JS with `dataPrefix` / `mask` as Uint8Arrays, for manufacturer and service data filters; the numeric
  `BluetoothUUID` lookups, skipped where the browser has no Web Bluetooth, e.g. Firefox).
  Red check: passing null in `GetPrimaryServices()` fails it (`n: 1`, expected 0).

## 3.5.34 - 2026-12-13

Security release, no code change. Final run on the released code: the demo's unit test table green in Chromium and Firefox.

- **net10.0: Microsoft.AspNetCore.Components.WebAssembly 10.0.0 -> 10.0.16.** It brings Microsoft.Extensions.Validation
  (via Components.Forms), vulnerable below 10.0.16 (CVE-2026-136568 / GHSA-rqwp-67g9-2w53, ASP.NET Core denial of service;
  NU1903). net8.0 / net9.0 are not affected (Extensions.Validation is new in 10) and keep 8.0.19 / 9.0.8.

## 3.5.33 - 2026-12-02

Parallel of SpawnDev.SpawnJS 3.0.13. Final run on the released code: the demo's unit test table green in Chromium and Firefox
(3 new ArrayGenericTests rows; red-checked by removing the negative-start guard).

- **`Array<T>` enumerates in ONE interop call.** `GetEnumerator` reads a snapshot via `ToArray()` when enumeration starts;
  it used to make one `GetItem(i)` interop call per element (plus a `Length` read per step). The indexer, `GetItem` and `At`
  still read live.
- **Ranged `ToArray(start, count)` / `ToList(start, count)` on `Array<T>` and `Array.ToArray<T>(start, count)` are one JS
  `slice()` call** instead of one `at(i)` call per element (SpawnJS measured 70x for 2,000 ints; here every per-element call
  also paid a JSON round trip). Behaviour change at the edges: a negative `start` or `count` now throws
  `ArgumentOutOfRangeException` (it used to read from the end via `at()`), and a range past the end returns only the
  elements that exist (it used to pad with `default`).

## 3.5.32 - 2026-11-16

Released to nuget.org: 3.5.32-local.1 below. Final run on the released code: the demo's unit test table (88 rows) green in
Chromium (with the CDP virtual authenticator, so the WebAuthn create / get ceremonies run) and Firefox.

### 3.5.32-local.1: WebAuthn JSON converters (parallel of SpawnDev.SpawnJS 3.0.9)

`PublicKeyCredential.ParseCreationOptionsFromJSON(string json)` / `ParseRequestOptionsFromJSON(string json)` (and overloads
taking a parsed `JSObject`) return `ParsedPublicKeyCredentialCreationOptions` / `...RequestOptions`, JS-held objects whose
ArrayBuffers never cross into .NET; `CredentialsContainer.Create(parsed, signal)` and `Get(parsed, mediation, signal)` take
them; `PublicKeyCredential.ToJSON()` / `ToJSONString()` give the RegistrationResponseJSON / AuthenticationResponseJSON to
POST; `PublicKeyCredential.IsJSONSupported`. `PublicKeyCredential<TResponse>` now derives from a new non-generic
`PublicKeyCredential` (RawId, AuthenticatorAttachment, the statics); existing callers are unchanged. Docs: 4 new API pages,
wrapper count 1,056 -> 1,060.

Tests: `WebAuthnTests` (4), including a real registration + authentication through these calls on a CDP virtual
authenticator the PlaywrightTestRunner now adds on Chromium (Firefox: the ceremony test reports unsupported). Red-checked
(Create dropping publicKey fails the ceremony). Full table passes in Chromium and Firefox. The runner now logs one line per row.

## 3.5.31 - 2026-11-05

Full test table passes in Chromium and Firefox.

### `EncodedAudioChunkType`, `EncodedVideoChunkType` and `GPUStencilOperation` reach Javascript as their strings

They carried `[JsonConverter(typeof(JsonStringEnumConverter))]`, which ignores `[JsonPropertyName]` on enum members, so
they were written as their C# names: `new EncodedAudioChunk(new EncodedAudioChunkInit { Type = EncodedAudioChunkType.Key })`
threw ("The provided value 'Key' is not a valid enum value of type EncodedAudioChunkType"), and a bare stencil op went out
as `"IncrementClamp"` instead of `"increment-clamp"`. They use `EnumStringConverterFactory` now, which reads
`[JsonPropertyName]`. These were the last enums on `JsonStringEnumConverter`. Parallel of SpawnDev.SpawnJS 3.0.7.
Tests: `EnumStringTests` (both chunk types both ways, stencil ops bare and inside `GPUStencilFaceState`); red-checked:
with the old attribute the chunk test fails on `'Key'` and the stencil test on `'Keep'`.

### `DisplayMediaStreamOptions.WindowAudio` (exclude / system / window)

`getDisplayMedia`'s `windowAudio` option (Chromium, about Chrome 141) chooses which audio a WINDOW capture offers;
`"window"` keeps other applications' sound out. Parallel of SpawnDev.SpawnJS 3.0.8. Test:
`EnumStringTests.DisplayMediaStreamOptionsWindowAudioStrings` (each value crosses as its string; unset stays absent).


### `MediaDevices.GetUserMedia(bool video, bool audio)` sends `MediaStreamConstraints`

It passed an anonymous `new { video, audio }`. Parallel of SpawnDev.SpawnJS 3.0.7, where a trimmed app sent that
object as `{}` and `getUserMedia` rejected it ("At least one of audio and video must be requested"). BlazorJS apps
publish untrimmed, so it worked here, but the wrappers stay parallel and typed.

### Tests: the media tests run again

`PlaywrightTestRunner` set its fake camera flags as a `PLAYWRIGHT_ARGS` environment variable, which
Microsoft.Playwright.NUnit never reads, so the browser had no camera and `MediaTests` was commented out as unreliable
(it also no longer compiled: no `using SpawnDev.Blazor.UnitTesting`). The flags (Chromium) and the fake-media prefs
(Firefox) are in `PlaywrightTestRunner/playwright.runsettings` now, the context grants camera and microphone on
Chromium, and `EnumerateDevicesTest` / `GetUserMediaTest` run again (the latter through `GetUserMedia(true, false)`).
A row that never finishes is reported by test name. Full table green in Chromium and Firefox; without the Chromium
flags `GetUserMediaTest` fails ("NotSupportedError"), and without the Firefox prefs it never finishes.

## 3.5.30 - 2026-10-06

Released together: the four entries below, and double `Start` / `Stop` overloads on `AudioScheduledSourceNode` (10333c5). Full test table passes in Chromium and Firefox.

### `PointerEvent.Width` / `Height` are `double`; `DataTransfer.Types`, `new DataTransfer()`

`PointerEvent.Width` / `Height` were `int`, but the DOM values are doubles in CSS px and a touch contact is fractional:
reading a 23.5 px contact THREW `JsonException` (FormatInt32) - measured in the new test. Now `double`
(source-breaking for a caller that kept them in an `int`). Added `DataTransfer.Types` and the parameterless
`DataTransfer()` constructor SpawnJS already had. Parallel of SpawnDev.SpawnJS 3.0.2. Tests:
`BlazorJSUnitTest.PointerEventFractionalSizeTest` (red: the JsonException above) and `DataTransferTypesTest`; full
table passes in Chromium and Firefox.

### `ReadableStream.PipeThrough` for CompressionStream and friends, `TextEncoderStream`

`pipeThrough()` takes any `{ writable, readable }` pair, but `PipeThrough` only had `TransformStream` overloads, so
`blob.Stream().PipeThrough(new CompressionStream("gzip"))` did not compile. Added overloads (with and without
`PipeThroughOptions`) for `CompressionStream`, `DecompressionStream`, `TextDecoderStream` and the new `TextEncoderStream`
wrapper. Parallel of SpawnDev.SpawnJS 3.0.1 (16cab4f). Tests: `StreamPipeThroughTests` (gzip, deflate-raw with options,
UTF-8 text round trips, byte-checked; mutation-checked in the Chromium lane).

### WebGPU optional members (`colorSpace`, sampler `type`)

`GPUExternalTextureDescriptor.ColorSpace` was a public FIELD, which System.Text.Json never serializes, so a requested
color space never reached `importExternalTexture`; it is now an omitted-when-unset `PredefinedColorSpace?` property.
`GPUSamplerBindingLayout.Type` serialized as `null` when unset (an invalid enum value; spec default "filtering"); now
omitted when unset. Parallel of SpawnDev.SpawnJS ac3a6ae. Test: `BlazorJSUnitTest.WebGPUOptionalMembersTest`
(red-checked with the old wrappers).

### `GPUCopyExternalImageSourceInfo.FlipY`

`GPUCopyExternalImageSourceInfo.Flip` serialized as `flip`, which is not a WebGPU member, so
`copyExternalImageToTexture` silently ignored it and never flipped. Added `FlipY` (spec name `flipY`); `Flip` is now an
`[Obsolete]` alias that forwards to `FlipY` and is not serialized. Same fix in SpawnDev.SpawnJS.
Test: `BlazorJSUnitTest.GPUCopyExternalImageSourceInfoFlipYTest` (red-checked with the old `flip` wire name).

## 3.5.28 — Add Trusted Types wrappers + DOMParser(TrustedHTML) overload

`DOMParser.parseFromString` is a Trusted Types injection sink: on a page whose CSP enforces
`require-trusted-types-for 'script'` (e.g. YouTube, Gmail) it throws `This document requires 'TrustedHTML'`
for a plain string, breaking any wrapper-based DOM rendering that parses markup. Adds the Trusted Types
wrappers - `TrustedTypePolicyFactory` (`window.trustedTypes`), `TrustedTypePolicy`, `TrustedHTML`,
`TrustedScript`, `TrustedScriptURL`, `TrustedTypePolicyOptions` - and a
`DOMParser.ParseFromString(TrustedHTML, mimeType)` overload so callers can produce and pass a policy-approved
value. `CreatePolicy` takes `Callback`s (not `new Function`, which such a page's `unsafe-eval` block also
refuses). Kept in sync with the same addition in SpawnDev.SpawnJS 1.1.9.

## 3.5.27 — Fix DOMParser.ParseFromString method-name bug

`DOMParser.ParseFromString` passed the input HTML string *as the method name*
(`JSRef.Call<Document>(input, mimeType)` instead of `JSRef.Call<Document>("parseFromString", input, mimeType)`),
so every call threw `TypeError: target[name] is not a function` at runtime while compiling clean. This is the
parallel of the same fix in SpawnDev.SpawnJS 1.1.2 (the two JSObject wrappers are kept in sync). Regression
guard: `BlazorJSUnitTest.DOMParserParseFromStringTest`.

## 3.5.24 — Fix HeapView.As&lt;TView&gt;() cross-type view sizing (regression from 3.5.23)

3.5.23 moved the `HeapView.As<TView>()` view build from a C#-side `new TView(heapBuffer, addr, elementCount)` (constructor takes an **element count**) to a JS-reviver build driven by a `HeapViewInit` descriptor that carries a **byteLength** (the reviver does `length = byteLength / targetView.BYTES_PER_ELEMENT`). The descriptor byteLength was computed as `elementCount * ElementSize`, where `ElementSize` is the **source** `HeapView`'s element size — but `elementCount` is already in **target-view** elements. When the two element sizes differ (a cross-type view), the descriptor was over-sized.

The most common cross-type view is `TypedArray.Write<T>`, which pins the source as `HeapView<T>` (e.g. `HeapView<double>`, element size 8) and views it `As<Uint8Array>` (element size 1). For a single `double`, `elementCount = 8` but the buggy byteLength was `8 * 8 = 64` for 8 real bytes → the reviver built `new Uint8Array(heap, addr, 64)`, reading 56 bytes past the pinned data and throwing `RangeError: offset is out of bounds` when the pinned region sat near the heap end. Surfaced through `(Number)someDouble` boxing (`Float64Array.Write([value])`).

**Fix:** size the descriptor byteLength by the **target** view's element size — `elementCount * TypedArray.GetTypedArrayElementSize<TView>()` (generic) / `GetTypedArrayElementSize(typedArrayType)` (non-generic). `AsDataView` was already correct (it passes a real byteLength; DataView element size is 1). Same-type views were unaffected (source == target size), which is why the 3.5.23 benchmark and byte→byte tests passed. Regression guard: `HeapViewTests.HeapViewCrossTypeAsTest` (Chromium + Firefox) — `HeapView<double>.As<Uint8Array>()` byte content vs `BitConverter`, plus the `(Number)double` round-trip.

## 3.5.23 — HeapView re-attach hardening

Hardens the 3.5.22 re-attach path: the reviver reuses a still-valid replacement view (`_overrideView`) instead of rebuilding on every revive, and validates a candidate view (matching byteLength + non-detached buffer) before deciding to recreate — so repeated heap growth keeps re-attaching correctly and a still-attached view is returned as-is. `HeapView.ForceHeapGrowth()` added (grows the WASM heap in steps until the backing `ArrayBuffer` swaps) to deterministically exercise the detach/re-attach path in tests.

## 3.5.22 — HeapView detach handled by tag + re-attach on revive (priming no longer needed)

Removes the need for heap **priming** to protect against detached heap views. Instead, a JS TypedArray/DataView that views the .NET heap `ArrayBuffer` (and the heap `ArrayBuffer` itself) is **tagged** with its view info (`viewType` / `address` / `byteLength`) on JS→.NET serialization; on .NET→JS revive (and on the return path) a **detached** tagged view is transparently replaced with a fresh view built against the current live `HEAPU8.buffer` at the same address. Because `memory.grow` preserves existing byte offsets and pinned arrays don't move, re-creating the view at the same address on the new buffer is always valid. A `memory.grow` (heap resize) is therefore no longer a hazard — the view re-attaches on next use rather than being pre-protected by a forced-GC prime. `HeapView.UsePrimer` now defaults to **false**.

## 3.5.21 — HeapView priming throttle (once per grow-epoch)

`HeapViewPtr`/`HeapView` prime the WASM heap (pre-allocate ~16 MB + a forced compacting GC) so a `memory.grow` can't detach a heap view mid-use. Priming ran whenever no view was outstanding — which for **sequential** views (the zero-copy `CopyFrom` upload path) meant a forced compacting GC on **every** call. A hot loop (e.g. 100 uploads) then paid 100 forced GCs and could time out.

Because `memory.grow` is one-way (the heap never shrinks), a single prime's headroom **persists** until something grows the heap. `HeapView` now records the heap byteLength right after each prime (`_lastPrimedHeapSize`) and **skips priming while the heap hasn't grown since** — re-priming only when a grow has consumed the reserved headroom. Net: priming happens ~once per grow-epoch instead of per view, hot `CopyFrom` loops no longer stall, and the detach protection is unchanged. `UsePrimer` (default true) and `DefaultHeapPrimeSize` (16 MB) still apply.

## 3.5.15 — OPFS writable abort-on-throw (swap-file leak fix)

**OPFS write hazard fixed at the source.** `FileSystemFileHandle.createWritable()` allocates a temporary swap file; a stream that is neither `Close()`d (commit) nor `Abort()`ed (discard) leaks that swap until JS garbage collection. Every `FileSystemFileHandle` / `FileSystemDirectoryHandle` `Write`/`Append`/`WriteJSON` overload used the `CreateWritable → Write → Close` pattern, so a mid-write throw — most importantly the browser's `QuotaExceededError` when the origin is out of space — skipped `Close()` and abandoned the writable, leaking its swap. Under a retry loop (a torrent re-saving a piece whose write keeps failing) that compounds one leaked swap per attempt into a runaway that exhausts origin storage, which then makes every subsequent write fail so it never recovers.

- New `FileSystemWritableFileStream.WriteAndCommit(this stream, Func<Task> writeAction)` (namespace `SpawnDev.BlazorJS.Toolbox`): runs the write, `Close()`s on success, and on any throw `Abort()`s the stream (releasing the swap) then rethrows the original exception. Every `Write`/`Append`/`WriteJSON` overload on `FileSystemFileHandle` now routes through it; the `FileSystemDirectoryHandle` overloads delegate to the fixed file-handle primitives (duplication removed).
- New `FileSystemHandleWritableStream.AbortAsync()`; the `Write(Stream)` / `Append(Stream)` copy paths now `CloseAsync()` (awaiting the commit) on success and `AbortAsync()` (releasing the swap, discarding the partial) on failure.

Fixes a storage-exhaustion runaway observed on browser model downloads (the WebTorrent OPFS piece store). Applies to every OPFS consumer, not just WebTorrent. Regression guards (Chromium + Firefox): `JSWriteStreamTests.WriteAndCommit_ThrowingWrite_AbortsWithoutCommitting_AndRethrows`, `FileSystemFileHandle_Write_RoundTrips_ViaWriteAndCommit`, `FileSystemHandleWritableStream_AbortAsync_DiscardsUncommittedWrite`.

## 3.5.14 — HeapView disposal fixes + IJSWriteStream

**HeapView disposal.** `TypedArray.Set(T[])`, `TextDecoder.Decode(byte[])`/`DecodeToPrimitive(byte[])`, and `CanvasRenderingContext2D.PutImageBytes` now dispose the pinned `HeapView` / intermediate TypedArray views deterministically instead of leaking them to the finalizer (reduces GC pressure under heavy workloads). Fixed a `HeapViewConverter.Write` use-after-free where the intermediate view was disposed before the interop revive stage resolved it (serialized `Uint8Array` came back null); regression guard `HeapViewTests.HeapViewSerializationTest`.

**`IJSWriteStream`** (namespace `SpawnDev.BlazorJS.Toolbox`) — the write-side sibling of `IJSReadStream`: `WriteUint8ArrayAsync(Uint8Array, CancellationToken)` (and sync `WriteUint8Array`) write a `Uint8Array` **while it stays in JS**, advancing Position, instead of copying bytes through the .NET/WASM managed heap, plus a `CanWriteSync` flag. Implemented on `FileSystemHandleWritableStream` (`CanWriteSync` = false, async OPFS/disk) and `ArrayBufferStream` (`CanWriteSync` = true, in-memory JS buffer — now a full duplex `IJSReadStream` + `IJSWriteStream`). `BlobStream` stays read-only. `IJSReadStream` gains a sync `ReadUint8Array(int)` counterpart.

**JS-side `Stream.CopyTo`/`CopyToAsync` fast path.** `BlobStream` and `ArrayBufferStream` override the standard `Stream.CopyTo(Stream, int)` / `CopyToAsync(Stream, int, CancellationToken)`: when the destination is an `IJSWriteStream`, the copy pumps `Uint8Array` chunks JS-side (never through the .NET heap); otherwise it defers to the base managed copy. Standard `source.CopyToAsync(dest)` transparently gets the zero-copy path — no new API to learn.

**`FileSystemHandleWritableStream` async commit.** The OPFS/disk `close()` — which flushes the buffered bytes to disk — is async, but `Stream.Dispose` is synchronous and fire-and-forgot it, so a plain `using` could return before the file was actually written (a read-back saw an empty/short file, browser-timing dependent; a hard failure on Firefox, masked by faster timing on Chromium). Added `DisposeAsync()` (override) + `CloseAsync()` that **await** the commit; `await using` / `await CloseAsync()` now guarantees the bytes are on disk. The synchronous `Dispose` remains a best-effort fallback (documented). **Consumers that save to OPFS/disk and read back (e.g. via `ArrayView<T>.CopyToStreamAsync`) must `await using` the writable stream or call `CloseAsync()`.**

Why: the mirror of `IJSReadStream` — lets a consumer holding data JS-side (a GPU readback, a fetched buffer) write it straight to OPFS/disk/an in-memory buffer with zero JS↔.NET copy. Consumed by **SpawnDev.ILGPU** (`ArrayView<T>.CopyToStreamAsync`, the chunked accelerator save — mirror of `CopyFromStreamAsync`).

## 3.5.12 (2026-06-08) — IJSReadStream

`IJSReadStream` (namespace `SpawnDev.BlazorJS.Toolbox`) — a `Stream` whose data can be read **while it stays in JS**: `ReadUint8ArrayAsync(int count, CancellationToken)` returns a `Uint8Array` (advancing Position) instead of copying bytes into the .NET/WASM managed heap, plus a `CanReadSync` flag (false on async-only JS-backed streams like Blob in Blazor WASM, true on sync-capable ones).

Implemented on `BlobStream` (`CanReadSync` = false) and `ArrayBufferStream` (`CanReadSync` = true).

Why: lets a consumer that ultimately hands data back to JS — e.g. uploading model weights to a GPU buffer via `IBrowserMemoryBuffer.CopyFromJS` — keep the bytes JS-side end to end (zero JS→.NET→GPU copy). Consumed by **SpawnDev.WebTorrent** (`TorrentReadStream`, stream torrent pieces straight to the GPU) and **SpawnDev.ILGPU** (`ArrayView<T>.CopyFromStreamAsync`, the chunked accelerator upload).

## 3.5.11 — HeapView ReadOnlyMemory / ArraySegment support

`HeapView<T>` accepts `ReadOnlyMemory<T>` and `ArraySegment<T>` sources (one async-safe pinned memcpy instead of `ToArray()` + a `byte[]`→JS interop serialize).
