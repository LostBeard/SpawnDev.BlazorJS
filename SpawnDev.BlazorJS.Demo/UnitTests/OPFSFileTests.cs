using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SpawnDev.BlazorJS.JSObjects;
using SpawnDev.BlazorJS.Toolbox;
using static SpawnDev.BlazorJS.Demo.UnitTests.OPFSFileWriterTests;

namespace SpawnDev.BlazorJS.Demo.UnitTests
{
    /// <summary><see cref="OPFSFile"/>, a file in place; and <c>Write</c>, <c>Append</c> and <see cref="FileSystemHandleWritableStream"/> with the worker, as in Safari, and without it.</summary>
    public static class OPFSFileTests
    {
        static BlazorJSRuntime JS => BlazorJSRuntime.JS;

        class CountingBlobStream(Blob blob) : BlobStream(blob)
        {
            public int Times;
            protected override void Dispose(bool disposing) { if (disposing && !IsDisposed) Times++; base.Dispose(disposing); }
        }
        class CountingArrayBufferStream(ArrayBuffer buffer) : ArrayBufferStream(buffer)
        {
            public int Times;
            protected override void Dispose(bool disposing) { if (disposing && !IsDisposed) Times++; base.Dispose(disposing); }
        }

        // The lock of a worker that ended goes a moment later
        static async Task<OPFSFile> OpenFreed(FileSystemDirectoryHandle folder, string name)
        {
            for (int tries = 0; ; tries++)
            {
                try { return await OPFSFile.Open(folder, name); }
                catch (JSException e) when (e.Name == "NoModificationAllowedError" && tries < 40) { await Task.Delay(50); }
            }
        }
        static async Task<byte[]> Read(OPFSFile file, long position, long length) { using var bytes = await file.Read(position, length); return bytes.ReadBytes(); }

        public static async Task Run(Func<string, Func<Task>, Task> testAsync)
        {
            await testAsync("OPFSFile writes and reads in place, at any position", () => InFolder(async folder =>
            {
                var all = Bytes(300_000, 41);
                using var whole = new Uint8Array(all);
                await using (var file = await OPFSFile.Open(folder, "t", all.Length))
                {
                    if (file.Length != all.Length) throw new Exception($"opened with {file.Length} bytes");
                    Same(await Read(file, 0, all.Length), new byte[all.Length], "before the first write");
                    using (var part = whole.SubArray(100_000, 180_000)) await file.Write(part, 100_000);
                    Same(await Read(file, 99_000, 2000), new byte[1000].Concat(all[100_000..101_000]).ToArray(), "around the start of the first part");
                    await file.Write(all.AsMemory(0, 100_000), 0);
                    await Task.WhenAll(Enumerable.Range(0, 12).Select(async i => { using var p = whole.SubArray(180_000 + i * 10_000, 190_000 + i * 10_000); await file.Write(p, 180_000 + i * 10_000); }));
                    Same(await Read(file, 0, all.Length), all, "all of it");
                    Same(await Read(file, all.Length - 10, 100), all[^10..], "over the end");
                    Same(await Read(file, all.Length + 5, 100), System.Array.Empty<byte>(), "behind the end");
                    if (!whole.ReadBytes().AsSpan().SequenceEqual(all)) throw new Exception("the caller's array is not what it was");
                    await file.SetLength(1000);
                    Same(await Read(file, 0, 5000), all[..1000], "after cutting");
                    await file.SetLength(2000);
                    Same(await Read(file, 0, 5000), all[..1000].Concat(new byte[1000]).ToArray(), "after lengthening");
                    await file.Write(all.AsMemory(0, 10), 2000);
                    if (file.Length != 2010) throw new Exception($"length {file.Length} after writing at the end");
                    await file.CloseAsync();
                    await Throws<ObjectDisposedException>(() => file.Write(all, 0), "a write after the end");
                    await Throws<ObjectDisposedException>(() => file.Flush(), "a flush after the end");
                }
                Same(await OPFSFileWriterTests.Read(folder, "t"), all[..1000].Concat(new byte[1000]).Concat(all[..10]).ToArray(), "the closed file");
                await using (var again = await OPFSFile.Open(folder, "t")) if (again.Length != 2010) throw new Exception($"opened again with {again.Length} bytes");
                await using (var shorter = await OPFSFile.Open(folder, "t", 700)) Same(await Read(shorter, 0, 5000), all[..700], "opened with a shorter length");
                if (await Names(folder) != "t") throw new Exception("left behind: " + await Names(folder));
            }));

            await testAsync("OPFSFile: a file that is open is locked, with the same error name in every browser", () => InFolder(async folder =>
            {
                var first = await OPFSFile.Open(folder, "locked");
                await first.Write(Bytes(100, 42), 0);
                var error = (JSException)await Throws<JSException>(() => OPFSFile.Open(folder, "locked"), "opening it a second time");
                if (error.Name != "NoModificationAllowedError") throw new Exception($"{error.Name}: {error.Message}");
                Same(await Read(first, 0, 100), Bytes(100, 42), "the first one, after that");
                await first.CloseAsync();
                await using var second = await OPFSFile.Open(folder, "locked");
                Same(await Read(second, 0, 100), Bytes(100, 42), "the second one, after the first");
            }));

            await testAsync("OPFSFile: Flush covers the writes that nobody has waited for, also when the page ends right after it", () => InFolder(async folder =>
            {
                var all = Bytes(4_000_000, 43);
                var file = await OPFSFile.Open(folder, "f", all.Length);
                var writes = Enumerable.Range(0, 40).Select(i => file.Write(all.AsMemory(i * 100_000, 100_000), i * 100_000)).ToArray();
                await file.Flush();
                if (writes.Count(w => w.IsCompletedSuccessfully) is var done && done != writes.Length) throw new Exception($"{done} of {writes.Length} writes had ended when Flush had");
                var late = file.Write(all, 0);
                OPFSFileWriter.EndWorker();
                await Throws<IOException>(() => late, "a write whose worker ended");
                await Throws<IOException>(() => file.Flush(), "a flush after that");
                await using var next = await OpenFreed(folder, "f");
                Same(await Read(next, 0, all.Length), all, "after the worker ended");
            }));

            await testAsync("OPFSFile: Flush fails with a write that failed before it, and only once", async () =>
            {
                OPFSFileWriter.EndWorker();        // the next one starts with the fault in it
                JS.CallVoid("eval", "(() => { const B = self.Blob; self.Blob = new Proxy(B, { construct(t, [parts, o]) { if (typeof parts?.[0] === 'string' && parts[0].includes('createSyncAccessHandle')) parts = [`{ const p = FileSystemSyncAccessHandle.prototype, write = p.write; p.write = function (d, o) { if (d.length === 777) throw new DOMException('no room', 'QuotaExceededError'); return write.call(this, d, o); }; }\n`, ...parts]; return new t(parts, o); } }); self.__wholeAgain = () => { self.Blob = B; delete self.__wholeAgain; }; })()");
                try
                {
                    await InFolder(async folder =>
                    {
                        await using var file = await OPFSFile.Open(folder, "full");
                        var good = file.Write(Bytes(500, 44), 0);
                        var bad = file.Write(Bytes(777, 45), 500);
                        var error = (JSException)await Throws<JSException>(() => file.Flush(), "a flush after a write that failed");
                        if (error.Name != "QuotaExceededError") throw new Exception($"{error.Name}: {error.Message}");
                        await good;
                        await Throws<JSException>(() => bad, "the write itself");
                        await file.Write(Bytes(778, 45), 500);
                        await file.Flush();
                        Same(await Read(file, 0, 5000), Bytes(500, 44).Concat(Bytes(778, 45)).ToArray(), "after there was room again");
                    });
                }
                finally { JS.CallVoid("__wholeAgain"); OPFSFileWriter.EndWorker(); }
            });

            // A shared worker in Safari has no Worker, but sync access handles; one in Chrome has neither. Here the page plays both, with a handle that keeps the bytes and writes them when it is closed
            await testAsync("OPFSFile and OPFSFileWriter where no worker can be started: right here if there are sync access handles, else what there is", async () =>
            {
                OPFSFileWriter.EndWorker();
                OPFSFileWriter.InWorker = true;
                JS.CallVoid("eval", """
                    (() => {
                        const worker = Object.getOwnPropertyDescriptor(self, 'Worker'), p = FileSystemFileHandle.prototype, open = new Set();
                        delete self.Worker;
                        p.createSyncAccessHandle = async function () {
                            const file = this, name = this.name;
                            if (open.has(name)) throw new DOMException('there is one already', 'InvalidStateError');
                            open.add(name);
                            let data = new Uint8Array(await (await file.getFile()).arrayBuffer());
                            const resize = n => { const d = new Uint8Array(n); d.set(data.subarray(0, n)); data = d; };
                            return {
                                getSize: () => data.length, truncate: resize, flush: () => { },
                                write: (b, { at }) => { if (at + b.length > data.length) resize(at + b.length); data.set(b, at); return b.length; },
                                read: (b, { at }) => { const part = data.subarray(at, at + b.length); b.set(part); return part.length; },
                                close: async () => { const w = await file.createWritable(); await w.write(data); await w.close(); open.delete(name); },
                            };
                        };
                        self.__noHandles = () => { delete p.createSyncAccessHandle; };
                        self.__workerAgain = () => { Object.defineProperty(self, 'Worker', worker); delete p.createSyncAccessHandle; delete self.__noHandles; delete self.__workerAgain; };
                    })()
                    """);
                try
                {
                    await InFolder(async folder =>
                    {
                        byte[] all = Bytes(40_000, 50), more = Bytes(9000, 51);
                        var file = await OPFSFile.Open(folder, "h", 50_000);
                        await file.Write(all, 5000);
                        Same(await Read(file, 4000, 3000), new byte[1000].Concat(all[..2000]).ToArray(), "read back");
                        var error = (JSException)await Throws<JSException>(() => OPFSFile.Open(folder, "h"), "opening it a second time");
                        if (error.Name != "NoModificationAllowedError") throw new Exception($"{error.Name}: {error.Message}");
                        await using (var w = await OPFSFileWriter.Create(folder, "w"))
                        {
                            if (!w.UsesWorker) throw new Exception("the writer uses createWritable");
                            await w.Write(all, 0);
                            await w.Write(more, all.Length);
                            await w.CloseAsync();
                        }
                        Same(await OPFSFileWriterTests.Read(folder, "w"), all.Concat(more).ToArray(), "the writer's file");
                        OPFSFileWriter.EndWorker();        // its files are given free, although no worker ends
                        await Throws<IOException>(() => file.Flush(), "a flush after the end");
                        await using (var again = await OpenFreed(folder, "h")) Same(await Read(again, 5000, all.Length), all, "opened again");
                        if (await Names(folder) != "h,w") throw new Exception("left behind: " + await Names(folder));

                        OPFSFileWriter.EndWorker();
                        await Task.Delay(100);
                        JS.CallVoid("__noHandles");
                        await Throws<NotSupportedException>(() => OPFSFile.Open(folder, "h"), "opening a file where there is no way");
                        await using (var w = await OPFSFileWriter.Create(folder, "w"))
                        {
                            if (w.UsesWorker) throw new Exception("the writer uses a worker that cannot be");
                            await w.Write(more, 0);
                            await w.CloseAsync();
                        }
                        Same(await OPFSFileWriterTests.Read(folder, "w"), more, "the writer's file with createWritable");
                    });
                }
                finally { JS.CallVoid("__workerAgain"); OPFSFileWriter.EndWorker(); OPFSFileWriter.InWorker = null; }
                await InFolder(async folder => { await using var file = await OPFSFile.Open(folder, "after"); await file.Write(Bytes(10, 52), 0); Same(await Read(file, 0, 100), Bytes(10, 52), "with a worker again"); });
            });

            foreach (bool worker in new[] { true, false })
            {
                string way = worker ? "with the worker, as in Safari" : "with createWritable";
                // counts the calls of createWritable: with the worker there must be none
                async Task InThisWay(Func<FileSystemDirectoryHandle, Task> body)
                {
                    OPFSFileWriter.InWorker = worker;
                    JS.CallVoid("eval", "(() => { const p = FileSystemFileHandle.prototype, create = p.createWritable; self.__created = 0; p.createWritable = function (...o) { self.__created++; return create.apply(this, o); }; self.__createAsBefore = () => { p.createWritable = create; delete self.__createAsBefore; }; })()");
                    try { await InFolder(body); int created = JS.Get<int>("__created"); if (created > 0 == worker) throw new Exception($"createWritable was called {created} times"); }
                    finally { JS.CallVoid("__createAsBefore"); OPFSFileWriter.InWorker = null; }
                }

                await testAsync($"Write and Append {way}: every kind of data", () => InThisWay(async folder =>
                {
                    var all = Bytes(50_000, 46);
                    using var whole = new Uint8Array(all);
                    using var part = whole.SubArray(1000, 21_000);
                    using var buffer = whole.Buffer;
                    using var view = new DataView(buffer, 2000, 5000);
                    using var shorts = new Int16Array(buffer, 4000, 3000);
                    using var blob = new Blob(new[] { all });
                    const string text = "Zeilen, \u00e4\u00f6\u00fc, \u65e5\u672c, \ud83d\ude80";
                    var kinds = new (string What, byte[] Bytes, Func<FileSystemFileHandle, Task> Write, Func<FileSystemFileHandle, Task> Append)[]
                    {
                        ("byte[]", all, f => f.Write(all), f => f.Append(all)),
                        ("a part of an array", all[1000..21_000], f => f.Write(part), f => f.Append(part)),
                        ("an Int16Array", all[4000..10_000], f => f.Write((TypedArray)shorts), f => f.Append((TypedArray)shorts)),
                        ("a DataView", all[2000..7000], f => f.Write(view), f => f.Append(view)),
                        ("an ArrayBuffer", all, f => f.Write(buffer), f => f.Append(buffer)),
                        ("a Blob", all, f => f.Write(blob), f => f.Append(blob)),
                        ("a string", System.Text.Encoding.UTF8.GetBytes(text), f => f.Write(text), f => f.Append(text)),
                        ("a Stream", all, f => f.Write(new MemoryStream(all)), f => f.Append(new MemoryStream(all))),
                        ("options", all[1000..21_000], f => f.Write(new FileSystemWriteOptions { Type = "write", Data = part }), f => f.Append(new FileSystemWriteOptions { Type = "write", Data = part })),
                    };
                    byte[] before = Bytes(60_000, 47);
                    foreach (var (what, bytes, write, append) in kinds)
                    {
                        using var file = await folder.GetFileHandle("k", true);
                        await file.Write(before);
                        await append(file);
                        Same(await OPFSFileWriterTests.Read(folder, "k"), before.Concat(bytes).ToArray(), $"{what}, appended");
                        await write(file);
                        Same(await OPFSFileWriterTests.Read(folder, "k"), bytes, $"{what}, over a longer file");
                        await append(file);
                        Same(await OPFSFileWriterTests.Read(folder, "k"), bytes.Concat(bytes).ToArray(), $"{what}, appended to itself");
                    }
                    using var last = await folder.GetFileHandle("k");
                    await last.Write(System.Array.Empty<byte>());
                    Same(await OPFSFileWriterTests.Read(folder, "k"), System.Array.Empty<byte>(), "nothing");
                    if (await Names(folder) != "k") throw new Exception("left behind: " + await Names(folder));
                }));

                await testAsync($"FileSystemHandleWritableStream {way}: positions, lengths, going on and giving up", () => InThisWay(async folder =>
                {
                    var all = Bytes(30_000, 48);
                    using var file = await folder.GetFileHandle("s", true);
                    await using (var w = await FileSystemHandleWritableStream.Create(file))
                    {
                        await w.WriteAsync(all.AsMemory(0, 10_000));
                        await w.WriteAsync(new byte[10_000]);
                        using (var part = new Uint8Array(all[20_000..])) await w.WriteAsync(part, default);
                        w.Seek(10_000, SeekOrigin.Begin);
                        await w.WriteAsync(all, 10_000, 10_000);
                        if (w.Length != all.Length || w.Position != 20_000) throw new Exception($"length {w.Length}, position {w.Position}");
                        if (await OPFSFileWriterTests.Read(folder, "s") is { Length: > 0 }) throw new Exception("the name has bytes before the end");
                    }
                    Same(await OPFSFileWriterTests.Read(folder, "s"), all, "written in three parts");
                    await using (var w = await FileSystemHandleWritableStream.Create(file, true))
                    {
                        if (w.Position != all.Length) throw new Exception($"goes on at {w.Position}");
                        await w.WriteAsync(all.AsMemory(0, 50));
                    }
                    Same(await OPFSFileWriterTests.Read(folder, "s"), all.Concat(all[..50]).ToArray(), "continued");
                    using (var w = await FileSystemHandleWritableStream.Create(file)) { await w.WriteAsync(all.AsMemory(0, 100)); await w.AbortAsync(); }
                    Same(await OPFSFileWriterTests.Read(folder, "s"), all.Concat(all[..50]).ToArray(), "after giving up");
                    // Close() did nothing until 3.0.22: what only it closes, as a StreamWriter does, was never written
                    var text = new string('x', 20_000) + "end";
                    var stream = await FileSystemHandleWritableStream.Create(file);
                    await using (var w = new StreamWriter(stream, leaveOpen: false)) await w.WriteAsync(text);
                    await stream.CloseAsync();      // waits for what the StreamWriter's Close() has started
                    Same(await OPFSFileWriterTests.Read(folder, "s"), System.Text.Encoding.UTF8.GetBytes(text), "written by a StreamWriter");
                    // A plain using does not wait for the end, so read until the bytes are there. A read while the new file takes the place of
                    // the old one may be refused: Firefox says AbortError whatever goes wrong while a Blob is read, Chrome NotReadableError
                    int refused = 0;
                    for (int size = 5000; size < 5020; size++)
                    {
                        using (var w = await FileSystemHandleWritableStream.Create(file)) await w.WriteAsync(all.AsMemory(0, size));
                        for (int i = 0; ; i++)
                        {
                            byte[]? now = null;
                            try { now = await OPFSFileWriterTests.Read(folder, "s"); }
                            catch (JSException e) when (i < 200 && (e.Name is "AbortError" or "NotReadableError")) { refused++; }
                            if (now?.Length == size) { Same(now, all[..size], "a plain using"); break; }
                            if (i == 200) throw new Exception($"a plain using: {now?.Length} bytes after two seconds, not {size}");
                            await Task.Delay(i < 20 ? 1 : 10);
                        }
                    }
                    if (refused > 0) Console.WriteLine($"[report] FileSystemHandleWritableStream {way}: {refused} reads refused while the file was being replaced, in 20 files");
                    if (worker)
                    {
                        // the worker has ended in the middle: the page removes the unfinished file itself
                        using var w = await FileSystemHandleWritableStream.Create(file);
                        await w.WriteAsync(all.AsMemory(0, 100));
                        if (!(await Names(folder)).Contains(OPFSFileWriter.Ending)) throw new Exception("no unfinished file: " + await Names(folder));
                        OPFSFileWriter.EndWorker();
                        await w.AbortAsync();
                    }
                    if (await Names(folder) != "s") throw new Exception("left behind: " + await Names(folder));
                }));
            }

            await testAsync("Streams: every way to close one reaches Dispose(bool) of a derived class, once", async () =>
            {
                foreach (var way in new[] { "Dispose", "DisposeAsync", "Close", "all three" })
                {
                    using var blob = new Blob(new[] { new byte[] { 1, 2, 3 } });
                    var one = new CountingBlobStream(blob);
                    using var array = new ArrayBuffer(8);
                    var other = new CountingArrayBufferStream(array);
                    foreach (Stream stream in new Stream[] { one, other })
                    {
                        if (way is "Dispose" or "all three") stream.Dispose();
                        if (way is "DisposeAsync" or "all three") await stream.DisposeAsync();
                        if (way is "Close" or "all three") stream.Close();
                    }
                    if (one.Times != 1 || !one.IsDisposed) throw new Exception($"BlobStream, {way}: cleaned up {one.Times} times, IsDisposed {one.IsDisposed}");
                    if (other.Times != 1 || !other.IsDisposed) throw new Exception($"ArrayBufferStream, {way}: cleaned up {other.Times} times, IsDisposed {other.IsDisposed}");
                }
            });

            // With createWritable every browser has its own way: Chrome creates the file again, Firefox says NotFoundError
            await testAsync("Write and Append with the worker, as in Safari: a file that was removed is not created again", async () =>
            {
                OPFSFileWriter.InWorker = true;
                try
                {
                    await InFolder(async folder =>
                    {
                        using var file = await folder.GetFileHandle("gone", true);
                        await file.Write(Bytes(100, 53));
                        await folder.RemoveEntry("gone");
                        foreach (var (what, run) in new (string, Func<Task>)[] { ("Write", () => file.Write(Bytes(100, 53))), ("Append", () => file.Append(Bytes(100, 53))) })
                        {
                            var error = (JSException)await Throws<JSException>(run, $"{what} to a removed file");
                            if (error.Name != "NotFoundError") throw new Exception($"{what} to a removed file: {error.Name}: {error.Message}");
                        }
                        if (await Names(folder) != "") throw new Exception("there is again: " + await Names(folder));
                    });
                }
                finally { OPFSFileWriter.InWorker = null; }
            });
        }
    }
}
