using SpawnDev.BlazorJS.JSObjects;

namespace SpawnDev.BlazorJS.Toolbox
{
    /// <summary>
    /// Writes one file of the origin private file system. The bytes count under the file's name only once <see cref="CloseAsync"/> has ended: until then a file that was there before stays as it is, and one that is
    /// new is not there, or is empty.<br/>
    /// Two ways, one class: <c>createWritable()</c>, and a <see cref="FileSystemSyncAccessHandle"/> in a small worker (<see cref="InWorker"/>).
    /// </summary>
    /// <remarks>
    /// WORKAROUND: in Safari <c>createWritable()</c> leaves its temporary file on the disk after every successful <c>close()</c>, also when the file is removed later: https://bugs.webkit.org/show_bug.cgi?id=337393. Everything
    /// that is stored that way takes its space twice, where neither the page nor the user finds it. A sync access handle writes in place and leaves nothing.<br/>
    /// Writing in place means that a page that ends in the middle leaves a part of the file. So the worker writes under a name of its own, <c>name.number.writing</c> (<see cref="Ending"/>), and the file is renamed at the end. What a page
    /// has left that way is removed or continued by the next writer of the same name (<see cref="Create"/>), in this page if it was left before the first file of that directory was written here, else in the next one; who never writes that name
    /// again has to remove it (<see cref="RemoveUnfinished(FileSystemDirectoryHandle)"/>).<br/>
    /// Several writers of one name, in one page or in several, do not touch each other: the one that closes last wins, in both ways. It has to be like that, because Safari does not protect a file that is being written: another page
    /// can rename it (27, measured), where Chrome refuses.
    /// </remarks>
    public sealed class OPFSFileWriter : IAsyncDisposable, IDisposable
    {
        /// <summary>How the name ends under which a file is written in the worker: <c>name.number.writing</c>.</summary>
        public const string Ending = ".writing";

        private readonly FileSystemDirectoryHandle? _directory;     // a reference of its own. Null: only its path is known
        private List<string>? _path;
        private readonly string _name;
        private readonly int _key = OPFSWorker.NewKey();
        private readonly IMessagePort? _worker;                           // null: createWritable
        private FileSystemWritableFileStream? _stream;
        private bool _ended;
        private string? _writing;                                   // the name it is written under, in the worker
        private Exception? _failed;                                 // the first write that failed: the file has a hole then, and must not get its name

        /// <summary>
        /// Whether files are written through a worker. Null (the default) asks the browser once: true where it refuses to clone a file handle, which is WebKit today, else false. Chrome and Firefox lose nothing that way: their
        /// <c>createWritable()</c> cleans up after itself. Set it for tests or to compare.
        /// </summary>
        /// <remarks>
        /// Not cloning a handle and leaving temporary files are two faults that have nothing to do with each other; the first one is only how a browser with the second is recognized, as a page cannot see the second. When WebKit repairs
        /// the first one before https://bugs.webkit.org/show_bug.cgi?id=337393, the files stay again without a word: look at that bug before changing anything here.
        /// </remarks>
        public static bool? InWorker { get; set; }

        /// <summary>
        /// Whether files are written through a worker here, which means that <c>createWritable()</c> would leave its temporary files on the disk. Asks the browser with <paramref name="handle"/> when <see cref="InWorker"/> is not set yet.
        /// </summary>
        public static bool UsesWorkerFor(FileSystemHandle handle)
        {
            ArgumentNullException.ThrowIfNull(handle);
            return InWorker ??= !OPFSWorker.CanClone(handle);
        }

        /// <summary>How many bytes the file has so far: up to the last one written, or found when going on.</summary>
        public long Length { get; private set; }
        /// <summary>Whether this writer goes through the worker.</summary>
        public bool UsesWorker => _worker != null;

        private OPFSFileWriter(FileSystemDirectoryHandle? directory, string name, IMessagePort? worker) { _directory = directory; _name = name; _worker = worker; }

        /// <summary>Begins to write <paramref name="name"/> in <paramref name="directory"/>.</summary>
        /// <param name="directory">The directory. The writer keeps a reference of its own.</param>
        /// <param name="name">The file's name in it.</param>
        /// <param name="goOn">
        /// False: from nothing. True: with the bytes there are, of which <see cref="Length"/> says how many; that is what an earlier writer in a worker left when its page ended, and with <c>createWritable()</c>, which keeps no
        /// unfinished bytes, the file itself (the browser copies it first).
        /// </param>
        /// <remarks>Several writers of the same name, in this page or in others, do not disturb each other. The one that closes last wins.</remarks>
        public static async Task<OPFSFileWriter> Create(FileSystemDirectoryHandle directory, string name, bool goOn = false)
        {
            ArgumentNullException.ThrowIfNull(directory);
            ArgumentException.ThrowIfNullOrEmpty(name);
            var own = directory.JSRefCopy<FileSystemDirectoryHandle>();
            try
            {
                if (UsesWorkerFor(own) && await OPFSWorker.PathOf(own) is { } path && await InTheWorker(own, path, name, goOn ? OPFSWorker.Begin.Left : OPFSWorker.Begin.Empty) is { } writer) return writer;
                using var file = await own.GetFileHandle(name, true);
                var direct = new OPFSFileWriter(own, name, null) { _stream = await file.CreateWritable(new FileSystemCreateWritableOptions { KeepExistingData = goOn }) };
                if (goOn) { using var there = await file.GetFile(); direct.Length = there.Size; }
                return direct;
            }
            catch { own.Dispose(); throw; }
        }

        // null: there is no worker
        private static async Task<OPFSFileWriter?> InTheWorker(FileSystemDirectoryHandle? own, List<string> path, string name, OPFSWorker.Begin begin)
        {
            var worker = OPFSWorker.Get();
            if (worker == null) return null;
            var writer = new OPFSFileWriter(own, name, worker) { _path = path };
            try
            {
                var opened = await writer.Ask("open", path.ToArray(), name, (int)begin, Guid.NewGuid().ToString("N"));
                writer.Length = opened.Size; writer._writing = opened.Name;
                return writer;
            }
            catch (NotSupportedException) when (OPFSWorker.Failed) { return null; }     // it did not start (a content security policy without blob: workers)
        }

        /// <summary>
        /// The writer that takes the place of <c>file.createWritable({ keepExistingData: keep })</c> where that leaves its temporary file. Null where it does not, or there is no worker. As there, the file has to exist.
        /// </summary>
        internal static async Task<OPFSFileWriter?> For(FileSystemFileHandle file, bool keep)
        {
            if (!UsesWorkerFor(file) || await OPFSWorker.PathOf(file) is not { Count: > 0 } path) return null;
            var name = path[^1];
            path.RemoveAt(path.Count - 1);
            // the worker opens the directory by its path; here it is needed only when something fails. Opening it in both places was a good part of the time of a small file
            return await InTheWorker(null, path, name, keep ? OPFSWorker.Begin.Copy : OPFSWorker.Begin.EmptyThere);
        }

        /// <summary>
        /// Writes <paramref name="data"/> at <paramref name="position"/>. Calls may overlap. The array stays the caller's and is not changed; a view is written as the bytes it covers.<br/>
        /// When a write fails, a full disk for example, the file cannot be closed any more.
        /// </summary>
        public Task Write(Uint8Array data, long position)
        {
            ArgumentNullException.ThrowIfNull(data);
            return Write(data, position, false);
        }

        /// <summary>Writes bytes of .NET's memory at <paramref name="position"/>.</summary>
        public async Task Write(ReadOnlyMemory<byte> data, long position)
        {
            using var bytes = new Uint8Array(data.ToArray());
            await Write(bytes, position, true);
        }

        // own: the array is this writer's, so it can be handed to the worker as it is
        private async Task Write(Uint8Array data, long position, bool own)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(position);
            ObjectDisposedException.ThrowIf(_ended, this);
            long length = data.Length;
            if (length == 0) return;
            try
            {
                if (_worker == null) await _stream!.Write(new FileSystemWriteOptions { Type = "write", Data = data, Position = (ulong)position });
                else await OPFSWorker.Write(_worker, _key, _name, data, position, own);
            }
            catch (Exception e) { _failed ??= e; throw; }
            Length = Math.Max(Length, position + length);
        }

        /// <summary>Makes the file as long as this: what is behind it is cut off, what is missing is zeros.</summary>
        public async Task SetLength(long length)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            ObjectDisposedException.ThrowIf(_ended, this);
            try { if (_worker == null) await _stream!.Truncate((ulong)length); else await Ask("length", length); }
            catch (Exception e) { _failed ??= e; throw; }
            Length = length;
        }

        // Any of the kinds of data that the browser's write() takes, in pieces if it is a big blob
        internal async Task WriteAny(object? data, long position)
        {
            switch (data)
            {
                case byte[] bytes: await Write(bytes.AsMemory(), position); return;
                case string text: await Write(System.Text.Encoding.UTF8.GetBytes(text).AsMemory(), position); return;
                case Uint8Array array: await Write(array, position); return;
                case TypedArray array: { using var buffer = array.Buffer; using var all = new Uint8Array(buffer, array.ByteOffset, array.ByteLength); await Write(all, position); return; }
                case DataView view: { using var buffer = view.Buffer; using var all = new Uint8Array(buffer, view.ByteOffset, view.ByteLength); await Write(all, position); return; }
                case ArrayBuffer buffer: { using var all = new Uint8Array(buffer); await Write(all, position); return; }
                case Blob blob:
                    const long Piece = 8 << 20;
                    for (long at = 0, size = blob.Size; at < size; at += Piece)
                    {
                        using var part = blob.Slice(at, Math.Min(size, at + Piece));
                        using var buffer = await part.ArrayBuffer();
                        using var all = new Uint8Array(buffer);
                        await Write(all, position + at, true);
                    }
                    return;
                default: throw new ArgumentException($"{data?.GetType().Name ?? "null"} cannot be written to a file", nameof(data));
            }
        }

        /// <summary>Ends the file: from now on its name has these bytes. Writes that still run have to be awaited before.</summary>
        /// <exception cref="IOException">A write has failed, or the bytes could not be committed. The name has what it had before, and nothing of the new file stays.</exception>
        public async Task CloseAsync()
        {
            ObjectDisposedException.ThrowIf(_ended, this);
            if (_failed != null)
            {
                await AbortAsync();
                throw new IOException($"{_name} was given up, because a write had failed: {_failed.Message}", _failed);
            }
            _ended = true;
            try
            {
                if (_worker == null)
                {
                    try { await _stream!.Close(); }
                    catch (Exception e) { throw new IOException($"{_name} could not be committed: {e.Message}", e); }
                    return;
                }
                // the worker compares the size and gives the file its name
                try { await Ask("close", Length); }
                catch { await RemoveUnfinished(); throw; }
            }
            finally { _stream?.Dispose(); _directory?.Dispose(); }
        }

        /// <summary>Gives the file up: nothing of what was written stays. Does nothing after <see cref="CloseAsync"/>.</summary>
        public async Task AbortAsync()
        {
            if (_ended) return;
            _ended = true;
            try
            {
                if (_worker == null) await _stream!.Abort();
                else try { await Ask("abort"); } catch { await RemoveUnfinished(); }
            }
            catch { /* it is given up */ }
            finally { _stream?.Dispose(); _directory?.Dispose(); }
        }

        // A lock can stay for a moment after its handle is closed, or its worker has ended
        private static async Task Unlocked(Func<Task> run)
        {
            for (int tries = 0; ; tries++)
            {
                try { await run(); return; }
                catch (JSException e) when (e.Name is "NoModificationAllowedError" or "InvalidStateError" /* Safari */ && tries < 20) { await Task.Delay(50); }
            }
        }
        // the worker did not do it
        private async Task RemoveUnfinished()
        {
            if (_writing == null) return;
            FileSystemDirectoryHandle? opened = null;
            try
            {
                if (_directory == null)
                {
                    opened = await OPFSWorker.Root();
                    foreach (var part in _path!) { var next = await opened.GetDirectoryHandle(part); opened.Dispose(); opened = next; }
                }
                // through a Promise object: its error has a name
                await Unlocked(async () => { using var removed = (_directory ?? opened!).JSRef!.Call<Promise>("removeEntry", _writing); await removed.ThenAsync(); });
            }
            catch { /* not there any more */ }
            finally { opened?.Dispose(); }
        }

        /// <summary><see cref="AbortAsync"/>, not waited for, when <see cref="CloseAsync"/> was not called.</summary>
        public void Dispose() => _ = AbortAsync();
        /// <summary><see cref="AbortAsync"/> when <see cref="CloseAsync"/> was not called.</summary>
        public async ValueTask DisposeAsync() => await AbortAsync();

        /// <summary>
        /// Removes what pages that ended have left unfinished in <paramref name="directory"/>, of whatever name, and never what is being written, in this page or another one. Returns the bytes that were freed. Only writers in a worker leave
        /// such files; <c>createWritable()</c> does not.
        /// </summary>
        public static async Task<long> RemoveUnfinished(FileSystemDirectoryHandle directory)
        {
            ArgumentNullException.ThrowIfNull(directory);
            var path = await OPFSWorker.PathOf(directory);
            var worker = path == null ? null : OPFSWorker.Get();
            if (worker == null) return 0;
            using var sweeper = new OPFSFileWriter(directory.JSRefCopy<FileSystemDirectoryHandle>(), "unfinished files", worker) { _ended = true };
            // an array alone would be taken for the arguments
            try { return (await sweeper.Ask("sweep", new object[] { path!.ToArray() })).Size; }
            finally { sweeper._directory!.Dispose(); }
        }

        /// <summary>For tests: ends the worker in the middle of whatever it does, as a page that is closed does. Writers that use it fail; the next one starts another.</summary>
        public static void EndWorker() => OPFSWorker.Stop("The writer's worker was ended", false);

        private Task<OPFSWorker.Answer> Ask(string op, params object[] rest) => OPFSWorker.Ask(_worker!, _key, _name, op, null, rest);
    }
}
