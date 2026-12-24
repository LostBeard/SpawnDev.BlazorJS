using SpawnDev.Blazor.UnitTesting;
using SpawnDev.BlazorJS.JSObjects;

namespace SpawnDev.BlazorJS.Demo.UnitTests
{
    public class FileSystemAPIService
    {
        BlazorJSRuntime JS;
        public FileSystemAPIService(BlazorJSRuntime js)
        {
            JS = js;
        }

        /// <summary>
        /// Safari 27 writes the whole buffer under a view (found by Lore on real Safari, 2026-12-24, in SpawnJS; the parallel is there). This browser is made to do the same for the test.
        /// </summary>
        [TestMethod]
        public async Task WritingAPartOfABufferWritesThatPartOnlyTest()
        {
            const string likeSafari = "(() => { const all = d => ArrayBuffer.isView(d) ? d.buffer : d && d.type === 'write' && ArrayBuffer.isView(d.data) ? { ...d, data: d.data.buffer } : d;"
                + " const undo = [FileSystemWritableFileStream, WritableStreamDefaultWriter].map(t => { const p = t.prototype, w = p.write; p.write = function (d) { return w.call(this, all(d)); }; return () => { p.write = w; }; });"
                + " self.__asBefore = () => { undo.forEach(u => u()); delete self.__asBefore; }; })()";
            var all = new byte[1000]; for (int i = 0; i < all.Length; i++) all[i] = (byte)(i % 251);
            using var storage = JS.Get<StorageManager>("navigator.storage");
            using var root = await storage.GetDirectory();
            foreach (bool safari in new[] { false, true })
            {
                if (safari) JS.CallVoid("eval", likeSafari);
                try
                {
                    using var whole = new Uint8Array(all);
                    using var part = whole.SubArray(100, 300);
                    using var buffer = whole.Buffer;
                    using var view = new DataView(buffer, 100, 200);
                    async Task Check(string what, byte[] want, Func<FileSystemFileHandle, Task> write)
                    {
                        const string name = "_test_part_of_a_buffer";
                        using var file = await root.GetFileHandle(name, true);
                        try
                        {
                            await write(file);
                            using var stored = await file.GetFile();
                            using var bytes = await stored.ArrayBuffer();
                            var got = bytes.ReadBytes();
                            if (!got.AsSpan().SequenceEqual(want)) throw new Exception($"{what}{(safari ? ", as in Safari" : "")}: {got.Length} bytes in the file, {want.Length} expected");
                        }
                        finally { await root.RemoveEntry(name); }
                    }
                    Func<FileSystemFileHandle, Task> Stream(Func<FileSystemWritableFileStream, Task> write) => async file => { using var w = await file.CreateWritable(); await write(w); await w.Close(); };
                    var want = all[100..300];
                    await Check("a whole array", all, Stream(w => w.Write(whole)));
                    await Check("a part", want, Stream(w => w.Write(part)));
                    await Check("a DataView of a part", want, Stream(w => w.Write(view)));
                    await Check("options with a part", want, Stream(w => w.Write(new FileSystemWriteOptions { Type = "write", Data = part, Position = 0 })));
                    await Check("a byte[]", want, Stream(w => w.Write(want)));
                    await Check("FileSystemHandleWritableStream", all[100..600], async file =>
                    {
                        using var w = await SpawnDev.BlazorJS.Toolbox.FileSystemHandleWritableStream.Create(file);
                        await w.WriteAsync(part, default);
                        using var next = whole.SubArray(300, 600);
                        await w.WriteAsync(next, default);
                        await w.CloseAsync();
                    });
                    await Check("FileSystemHandleWritableStream, .NET bytes", all[100..600], async file =>
                    {
                        using var w = await SpawnDev.BlazorJS.Toolbox.FileSystemHandleWritableStream.Create(file);
                        await w.WriteAsync(all, 100, 200, default);
                        await w.WriteAsync(all, 300, 300, default);
                        await w.CloseAsync();
                    });
                }
                finally { if (safari) JS.CallVoid("__asBefore"); }
            }
        }

        /// <summary>
        /// Renaming and moving a file, with the form that works in every browser and the short ones.
        /// </summary>
        [TestMethod]
        public async Task MovingAFileTest()
        {
            using var storage = JS.Get<StorageManager>("navigator.storage");
            using var root = await storage.GetDirectory();
            using var folder = await root.GetDirectoryHandle("_test_move", true);
            try
            {
                using var file = await folder.GetFileHandle("a", true);
                using (var w = await file.CreateWritable()) { await w.Write("moved"); await w.Close(); }
                using var other = await folder.GetDirectoryHandle("other", true);
                async Task Check(string what, FileSystemDirectoryHandle where, string name)
                {
                    if (file.Name != name) throw new Exception($"{what}: the handle is called {file.Name}, not {name}");
                    using var found = await where.GetFileHandle(name);
                    using var content = await found.GetFile();
                    if (await content.Text() != "moved") throw new Exception($"{what}: another content");
                    int files = (await folder.KeysList()).Count(o => o != "other") + (await other.KeysList()).Count;
                    if (files != 1) throw new Exception($"{what}: {files} files instead of 1");
                }
                await file.Move(folder, "b");
                await Check("its own directory, new name", folder, "b");
                await file.Move(other, "c");
                await Check("another directory, new name", other, "c");
                if (file.JSRef!.Get<int>("move.length") > 1) return;        // Safari: both arguments or none of it
                await file.Move(folder);
                await Check("another directory", folder, "c");
                await file.Move("d");
                await Check("new name", folder, "d");
            }
            finally { await root.RemoveEntry("_test_move", true); }
        }

        [TestMethod]
        public async Task FileSystemDirectoryHandleEntriesListTest()
        {
            // 1. Get OPFS root
            var storage = JS.Get<StorageManager>("navigator.storage");
            using var root = await storage.GetDirectory();
            // 2. Create a test file and a test directory
            using var testFile = await root.GetFileHandle("_test_entries_file.txt", true);
            using var testDir = await root.GetDirectoryHandle("_test_entries_dir", true);
            // 3. Use EntriesList() — this is the buggy path
            var entries = await root.EntriesList();
            Console.WriteLine($"EntriesList returned {entries.Count} entries");
            foreach (var (name, handle) in entries)
            {
                Console.WriteLine($"  Entry: '{name}'");
                Console.WriteLine($"  Kind: '{handle.Kind}'");
                // Also test type resolution
                Console.WriteLine($"    C# type: {handle.GetType().FullName}");
                Console.WriteLine($"    is FileSystemFileHandle: {handle is FileSystemFileHandle}");
                Console.WriteLine($"    is FileSystemDirectoryHandle: {handle is FileSystemDirectoryHandle}");
                handle?.Dispose();
            }
            // 4. Contrast with KeysList() — this works fine
            var keys = await root.KeysList();
            Console.WriteLine($"\nKeysList returned {keys.Count} keys");
            foreach (var key in keys)
            {
                Console.WriteLine($"  Key: '{key}'");
                // These calls work correctly:
                try
                {
                    using var fh = await root.GetFileHandle(key);
                    Console.WriteLine($"    → file handle OK, Kind={fh.Kind}");
                    continue;
                }
                catch { }
                try
                {
                    using var dh = await root.GetDirectoryHandle(key);
                    Console.WriteLine($"    → dir handle OK, Kind={dh.Kind}");
                }
                catch { }
            }
            // 5. Cleanup
            await root.RemoveEntry("_test_entries_file.txt");
            await root.RemoveEntry("_test_entries_dir");
        }

        [TestMethod]
        public async Task FileReadWriteTest()
        {
            if (!StorageManager.Supported) return;
            using var storage = JS.Get<StorageManager>("navigator.storage");
            using var root = await storage.GetDirectory();

            var fileName = "test_" + Guid.NewGuid().ToString() + ".txt";
            var content = "Hello File System API! " + Guid.NewGuid().ToString();

            // Write
            using var fileHandle = await root.GetFileHandle(fileName, true);
            if (fileHandle.JSRef!.IsUndefined("createWritable")) return; // Browser limitation check

            using var writable = await fileHandle.CreateWritable();
            await writable.Write(content);
            await writable.Close();

            // Read back
            using var file = await fileHandle.GetFile();
            var readContent = await file.Text();

            if (readContent != content) throw new Exception("Read content does not match written content");

            // Cleanup
            await root.RemoveEntry(fileName);
        }

        [TestMethod]
        public async Task DirectoryManipulationTest()
        {
            if (!StorageManager.Supported) return;
            using var storage = JS.Get<StorageManager>("navigator.storage");
            using var root = await storage.GetDirectory();

            var dirName = "dir_" + Guid.NewGuid().ToString().Substring(0, 8);
            var fileName = "file_in_dir.txt";

            // Create dir
            using var dirHandle = await root.GetDirectoryHandle(dirName, true);

            // Create file in dir
            using var fileHandle = await dirHandle.GetFileHandle(fileName, true);

            // Verify file exists in dir listing
            var keys = await dirHandle.KeysList();
            if (!keys.Contains(fileName)) throw new Exception("File not found in directory listing");

            // Cleanup dir recursively
            await root.RemoveEntry(dirName, true);

            // Verify dir is gone
            keys = await root.KeysList();
            if (keys.Contains(dirName)) throw new Exception("Directory was not removed");
        }

        [TestMethod]
        public async Task ResolvePathTest()
        {
            if (!StorageManager.Supported) return;
            using var storage = JS.Get<StorageManager>("navigator.storage");
            using var root = await storage.GetDirectory();

            var dirName = "parent_" + Guid.NewGuid().ToString().Substring(0, 8);
            var subDirName = "child";
            var fileName = "target.txt";

            using var parent = await root.GetDirectoryHandle(dirName, true);
            using var child = await parent.GetDirectoryHandle(subDirName, true);
            using var file = await child.GetFileHandle(fileName, true);

            var path = await root.Resolve(file);
            if (path == null) throw new Exception("Resolve returned null");

            List<string> expectedPath = [dirName, subDirName, fileName];
            if (!path.SequenceEqual(expectedPath)) throw new Exception($"Path mismatch. Expected: {string.Join("/", expectedPath)}, Got: {string.Join("/", path)}");

            // Cleanup
            await root.RemoveEntry(dirName, true);
        }
    }
}
