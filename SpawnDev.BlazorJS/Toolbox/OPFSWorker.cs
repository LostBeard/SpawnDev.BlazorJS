using SpawnDev.BlazorJS.JSObjects;
using System.Runtime.ExceptionServices;

namespace SpawnDev.BlazorJS.Toolbox
{
    /// <summary>
    /// The worker that writes files of the origin private file system through sync access handles, for <see cref="OPFSFileWriter"/> (a new file that gets its name at the end) and <see cref="OPFSFile"/> (in place). One for the page.
    /// </summary>
    internal static class OPFSWorker
    {
        /// <summary>With which bytes a new file begins.</summary>
        internal enum Begin
        {
            Empty = 0,
            /// <summary>What an earlier writer in a worker has left.</summary>
            Left = 1,
            /// <summary>None, but the file has to be there, as <c>createWritable()</c> wants it.</summary>
            EmptyThere = 2,
            /// <summary>A copy of the file.</summary>
            Copy = 3,
        }

        internal readonly record struct Answer(long Size, string? Name, Uint8Array? Bytes);

        // The page's messages, [ what, key of the file, id, ... ]:
        // a new file:  [ 'open', key, id, path of the directory, name, Begin, number ], [ 'close', key, id, bytes ], [ 'abort', key, id ], [ 'sweep', 0, id, path of the directory ]
        // in place:    [ 'place', key, id, path of the directory, name, length or -1 ], [ 'read', key, id, position, length ], [ 'flush', key, id ], [ 'release', key, id ]
        // both:        [ 'write', key, id, position, bytes ], [ 'length', key, id, length ]
        // Answers { id, size, name, bytes } or { id, error, errorName }, one for each message. name: under which it is written. { lost: true }: a message came that could not be read.
        // port: the worker itself, or a MessagePort.
        // What is asked of one open file is done in the order in which it was asked. Files are opened by path, because Safari does not send handles to a worker.
        private const string Script = """
            const files = new Map();
            // A sync handle locks its file, but there are moments when a writer has none: before it has opened its file, and between closing and renaming it. This lock covers them, in all pages of the site: while it is held, a file that
            // can be opened belongs to nobody any more. The browser gives it back when a page or its worker ends
            const alone = (path, name, run) => navigator.locks.request('OPFSFileWriter ' + JSON.stringify([path, name]), run);
            const folder = async path => { let dir = await navigator.storage.getDirectory(); for (const part of path) dir = await dir.getDirectoryHandle(part); return dir; };
            const unfinished = /^([^]*)\.[0-9a-f]{32}\.writing$/;       // name.number.writing, and nothing else: "a" must not take the files of "a.b"
            // The unfinished files of each directory. It is searched once, and not for each file that is written: with a file for each piece of a big torrent that would be thousands of names every time. again: once more
            const known = new Map();
            const search = async (dir, path, again) => {
                const at = JSON.stringify(path);
                let there = known.get(at);
                if (!there || again) { there = new Set(); for await (const key of dir.keys()) if (unfinished.test(key)) there.add(key); known.set(at, there); }
                return there;
            };
            // opens what others have left of a name; a file that is being written is locked and is not among them, but it may be left later
            const openLeft = async (dir, path, name, again) => {
                const there = await search(dir, path, again), open = [];
                for (const key of [...there]) if (unfinished.exec(key)[1] === name) {
                    try { const handle = await (await dir.getFileHandle(key)).createSyncAccessHandle(); open.push({ key, handle, size: await handle.getSize() }); }
                    catch (e) { if (e.name === 'NotFoundError') there.delete(key); }
                }
                return open;
            };
            const drop = async (dir, { key, handle }) => { await handle.close(); try { await dir.removeEntry(key); } catch { /* the next one tries again */ } };
            const put = (handle, bytes, at) => { const wrote = handle.write(bytes, { at }); if (wrote !== bytes.length) throw new Error(`${wrote} of ${bytes.length} bytes were written`); };
            // begin: 0 from nothing, 1 with what is left, 2 from nothing, but the file has to be there, 3 with a copy of the file
            const openFile = (path, name, begin, number) => alone(path, name, async () => {
                const dir = await folder(path), there = begin > 1 ? await dir.getFileHandle(name) : null, old = begin === 3 ? await there.getFile() : null;
                const left = (await openLeft(dir, path, name, begin === 1)).sort((x, y) => y.size - x.size);
                const own = begin === 1 ? left.shift() : null;              // the largest
                for (const other of left) await drop(dir, other);
                if (own) return { path, dir, name, ...own };
                const key = `${name}.${number}.writing`, handle = await (await dir.getFileHandle(key, { create: true })).createSyncAccessHandle();
                let size = 0;
                if (begin === 3) try {
                    while (size < old.size) { const part = new Uint8Array(await old.slice(size, size + 4194304).arrayBuffer()); if (!part.length) throw new Error(`${name} ends after ${size} of ${old.size} bytes`); put(handle, part, size); size += part.length; }
                } catch (e) { await drop(dir, { key, handle }); throw e; }
                return { path, dir, name, key, handle, size };
            });
            const openPlace = async (path, name, length) => {
                const file = await (await folder(path)).getFileHandle(name, { create: true });
                let handle;
                try { handle = await file.createSyncAccessHandle(); }
                catch (e) { throw e.name === 'InvalidStateError' ? new DOMException(e.message, 'NoModificationAllowedError') : e; }      // WebKit's name for a file that is locked
                try {
                    let size = await handle.getSize();
                    if (length >= 0 && size !== length) { await handle.truncate(length); size = length; }
                    return { handle, size, name };
                } catch (e) { await handle.close(); throw e; }
            };
            const finish = file => async bytes => {
                try { await file.handle.flush(); } finally { await file.handle.close(); }
                const written = await file.dir.getFileHandle(file.key), size = (await written.getFile()).size;
                // Safari 26 and iOS let another page remove or rename a file under its handle
                if (size !== bytes) throw new Error(`${file.name} has ${size} bytes after ${bytes} were written: something else has changed it`);
                for (let tries = 0; ; tries++) {
                    // both arguments: Safari has no other form. A file of that name is replaced. A lock can stay for a moment after its handle is closed
                    try { await written.move(file.dir, file.name); return; }
                    catch (e) { if (tries === 20 || e.name !== 'NoModificationAllowedError' && e.name !== 'InvalidStateError') throw e; }
                    await new Promise(r => setTimeout(r, 50));
                }
            };
            // unfinished files of any name in a directory that nobody writes any more; the bytes they had
            const sweep = async path => {
                const dir = await folder(path), names = new Set([...await search(dir, path, true)].map(key => unfinished.exec(key)[1]));
                let bytes = 0;
                for (const name of names) await alone(path, name, async () => { for (const left of await openLeft(dir, path, name, false)) { bytes += left.size; await drop(dir, left); } });
                return bytes;
            };
            port.onmessage = async ({ data: [op, key, id, a, b, c, d] }) => {
                try {
                    if (op === 'end') {         // where the script is not in a worker of its own, which takes its files with it when it ends
                        port.close();
                        for (const opening of files.values()) opening.then(file => file.handle.close()).catch(() => { });
                        files.clear();
                        return;
                    }
                    if (op === 'open' || op === 'place') {
                        const opening = op === 'open' ? openFile(a, b, c, d) : openPlace(a, b, c);
                        files.set(key, opening);
                        opening.catch(() => files.delete(key));
                        const file = await opening;
                        port.postMessage({ id, size: file.size, name: file.key });
                        return;
                    }
                    if (op === 'sweep') { port.postMessage({ id, size: await sweep(a) }); return; }
                    const opening = files.get(key);
                    if (!opening) throw new Error('the file is closed');
                    if (op === 'close' || op === 'abort' || op === 'release') files.delete(key);
                    const file = await opening;
                    if (op === 'write') try { put(file.handle, b, a); } catch (e) { file.failed ??= e; throw e; }
                    else if (op === 'length') await file.handle.truncate(a);
                    else if (op === 'read') {
                        const bytes = new Uint8Array(b), read = file.handle.read(bytes, { at: a }), all = read === b ? bytes : bytes.slice(0, read);
                        port.postMessage({ id, bytes: all }, [all.buffer]);
                        return;
                    } else if (op === 'flush') {
                        const failed = file.failed; file.failed = null;     // a write that nobody waited for must not look as if it were on the disk
                        if (failed) throw failed;
                        await file.handle.flush();
                    } else if (op === 'release') {
                        try { await file.handle.flush(); } finally { await file.handle.close(); }
                    } else if (op === 'close') {
                        await alone(file.path, file.name, async () => {
                            try { await finish(file)(a); } catch (e) { try { await file.dir.removeEntry(file.key); } catch { /* it is gone */ } throw e; }
                        });
                    } else await alone(file.path, file.name, () => drop(file.dir, file));
                    port.postMessage({ id });
                } catch (e) { port.postMessage({ id, error: e.message, errorName: e.name }); }
            };
            port.onmessageerror = () => port.postMessage({ lost: true });
            """;

        private static IMessagePort? s_worker;
        private static int s_ids;
        private static readonly Dictionary<int, TaskCompletionSource<Answer>> s_pending = new();

        /// <summary>It did not start, for example because of a content security policy without <c>blob:</c> workers. It is not tried again.</summary>
        internal static bool Failed { get; private set; }

        internal static int NewKey() => ++s_ids;

        internal static bool CanClone(FileSystemHandle handle)
        {
            try { using var copy = BlazorJSRuntime.JS.Call<FileSystemHandle>("structuredClone", handle); return true; }
            catch (Microsoft.JSInterop.JSException) { return false; }
        }

        internal static async Task<FileSystemDirectoryHandle> Root()
        {
            using var navigator = BlazorJSRuntime.JS.Get<Navigator>("navigator");
            using var storage = navigator.Storage;
            return await storage.GetDirectory();
        }

        /// <summary>Null: outside the page's own file system.</summary>
        internal static async Task<List<string>?> PathOf(FileSystemHandle handle)
        {
            using var root = await Root();
            return await root.Resolve(handle);
        }

        /// <summary>
        /// Null: there is no way here, or it did not start. Else a worker, or a port to the same script right here: a shared worker in Safari can start no worker, but it has sync access handles itself (measured by Lore, 27 and 26.4, macOS and
        /// iOS). In Chrome it has neither.
        /// </summary>
        internal static IMessagePort? Get()
        {
            if (s_worker != null || Failed) return s_worker;
            var js = BlazorJSRuntime.JS;
            try
            {
                if (!js.IsUndefined("Worker"))
                {
                    var worker = QuickWorker.CreateWorkersFromJS("const port = self;" + Script, 1)[0];
                    worker.OnError += OnError;
                    s_worker = worker;
                }
                else if (!js.IsUndefined("FileSystemFileHandle?.prototype.createSyncAccessHandle"))
                {
                    using var channel = new MessageChannel();
                    using var there = channel.Port2;
                    using var run = js.Call<Function>("eval", "(port => {" + Script + "})");
                    run.CallVoid(null, there);
                    var here = channel.Port1;
                    s_worker = here;
                    here.Start();
                }
                else return null;
                s_worker.OnMessage += OnMessage;
                s_worker.OnMessageError += OnMessageError;
            }
            catch { Stop("The writer's worker could not start", true); }
            return s_worker;
        }

        internal static void Stop(string why, bool failed)
        {
            Failed |= failed;
            var worker = s_worker;
            s_worker = null;
            if (worker != null)
            {
                worker.OnMessage -= OnMessage; worker.OnMessageError -= OnMessageError;
                if (worker is Worker own) { own.OnError -= OnError; own.Terminate(); } else worker.PostMessage(new object[] { "end" });
                worker.Dispose();
            }
            foreach (var done in new List<TaskCompletionSource<Answer>>(s_pending.Values)) done.TrySetException(failed ? new NotSupportedException(why) : new IOException(why));
        }

        /// <summary>The message is on its way when this returns, before anything is awaited: what is asked first is done first.</summary>
        /// <exception cref="IOException">The worker has ended, or something failed in it; then the <see cref="Exception.InnerException"/> is a <see cref="JSException"/> with the error's name.</exception>
        internal static async Task<Answer> Ask(IMessagePort worker, int key, string name, string op, object[]? transfer, params object[] rest)
        {
            if (!ReferenceEquals(worker, s_worker)) throw new IOException($"{name}: the worker that wrote it has ended");
            int id = ++s_ids;
            var done = new TaskCompletionSource<Answer>();
            s_pending[id] = done;
            try
            {
                var message = new object[3 + rest.Length];
                message[0] = op; message[1] = key; message[2] = id;
                rest.CopyTo(message, 3);
                if (transfer == null) worker.PostMessage(message); else worker.PostMessage(message, transfer);
                return await done.Task;
            }
            finally { s_pending.Remove(id); }
        }

        /// <param name="own">The array is ours, so it can be handed to the worker as it is.</param>
        internal static async Task Write(IMessagePort worker, int key, string name, Uint8Array data, long position, bool own)
        {
            using var copy = own ? null : data.Slice();              // sending a view would copy the whole buffer under it
            using var buffer = (copy ?? data).Buffer;
            await Ask(worker, key, name, "write", new object[] { buffer }, position, copy ?? data);
        }

        /// <summary>Runs something that asks the worker; an error in it comes out as the <see cref="JSException"/> that the same call to the browser would have thrown.</summary>
        internal static async Task<T> AsJSException<T>(Func<Task<T>> run)
        {
            try { return await run(); }
            catch (IOException e) when (e.InnerException is JSException) { ExceptionDispatchInfo.Throw(e.InnerException); throw; }
        }
        internal static Task AsJSException(Func<Task> run) => AsJSException(async () => { await run(); return true; });

        /// <summary>As <see cref="AsJSException(Func{Task})"/>, with the exception that a failed call to the browser throws in BlazorJS, for what called the browser itself before.</summary>
        internal static async Task<T> AsInteropException<T>(Func<Task<T>> run)
        {
            try { return await run(); }
            catch (IOException e) when (e.InnerException is JSException inner) { throw new Microsoft.JSInterop.JSException($"{inner.Name}: {inner.Message}", inner); }
        }
        internal static Task AsInteropException(Func<Task> run) => AsInteropException(async () => { await run(); return true; });

        private static void OnMessage(MessageEvent message)
        {
            using var _ = message;
            var answer = message.JSRef!;
            if (answer.Get<bool?>("data.lost") == true) { Stop("A message to the writer's worker was lost", false); return; }
            if (!s_pending.TryGetValue(answer.Get<int>("data.id"), out var done)) return;
            var error = answer.Get<string?>("data.error");
            if (error == null) done.TrySetResult(new Answer(answer.Get<long?>("data.size") ?? 0, answer.Get<string?>("data.name"), answer.Get<Uint8Array?>("data.bytes")));
            else { var name = answer.Get<string?>("data.errorName"); done.TrySetException(new IOException($"{name}: {error}", new JSException(error, name))); }
        }
        // Nobody knows whose message it was, and after a lost "close" the worker would hold its file until the page ends. So it ends, its locks go with it, and the next writer starts another
        private static void OnMessageError(MessageEvent message) { using var _ = message; Stop("An answer of the writer's worker was lost", false); }
        // the script catches what an operation throws, so this is a worker that did not start
        private static void OnError(Event error) { using var _ = error; Stop("The writer's worker could not start", true); }
    }
}
