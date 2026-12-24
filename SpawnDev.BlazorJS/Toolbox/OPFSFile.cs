using SpawnDev.BlazorJS.JSObjects;

namespace SpawnDev.BlazorJS.Toolbox
{
    /// <summary>
    /// A file of the origin private file system that is read and written in place, at any position, from a page or any worker that can start one: a <see cref="FileSystemSyncAccessHandle"/> in a small worker, in every browser.<br/>
    /// For files that grow or change bit by bit. A file that has to be whole or not there at all is <see cref="OPFSFileWriter"/>'s work.
    /// </summary>
    /// <remarks>
    /// What is asked of one file is done in the order in which it was asked, also when nobody waits in between. It never falls back to <c>createWritable()</c>, which copies the file on every use, and in Safari leaves the copy on the disk
    /// (https://bugs.webkit.org/show_bug.cgi?id=337393).<br/>
    /// An open file is locked: no other page can open or write it, but <c>getFile()</c> works. When the worker ends, because the browser lost a message, every open file fails with an <see cref="IOException"/>; opening it again helps.
    /// </remarks>
    public sealed class OPFSFile : IAsyncDisposable, IDisposable
    {
        private readonly IMessagePort _worker;
        private readonly string _name;
        private readonly int _key = OPFSWorker.NewKey();
        private bool _closed;

        /// <summary>How many bytes the file has.</summary>
        public long Length { get; private set; }

        private OPFSFile(IMessagePort worker, string name) { _worker = worker; _name = name; }

        /// <summary>Opens <paramref name="name"/> in <paramref name="directory"/>, and creates it if it is not there.</summary>
        /// <param name="directory">The directory. It stays the caller's.</param>
        /// <param name="name">The file's name in it.</param>
        /// <param name="length">Null: the file stays as long as it is. Else it gets this length: what is behind it is cut off, what is missing is zeros.</param>
        /// <exception cref="JSException">With <see cref="JSException.Name"/> "NoModificationAllowedError", in every browser: the file is locked, for example by another tab.</exception>
        /// <exception cref="NotSupportedException">No worker can be started here, or the directory is not in the origin private file system. Known: a shared worker in Chrome.</exception>
        public static async Task<OPFSFile> Open(FileSystemDirectoryHandle directory, string name, long? length = null)
        {
            ArgumentNullException.ThrowIfNull(directory);
            ArgumentException.ThrowIfNullOrEmpty(name);
            if (length != null) ArgumentOutOfRangeException.ThrowIfNegative(length.Value, nameof(length));
            var path = await OPFSWorker.PathOf(directory) ?? throw new NotSupportedException("The directory is not in the origin private file system");
            var file = new OPFSFile(OPFSWorker.Get() ?? throw new NotSupportedException("No worker can be started here"), name);
            file.Length = (await file.Ask("place", path.ToArray(), name, length ?? -1L)).Size;
            return file;
        }

        /// <summary>Writes <paramref name="data"/> at <paramref name="position"/>. Calls may overlap. The array stays the caller's and is not changed; a view is written as the bytes it covers.</summary>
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

        private async Task Write(Uint8Array data, long position, bool own)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(position);
            ObjectDisposedException.ThrowIf(_closed, this);
            long length = data.Length;
            if (length == 0) return;
            await OPFSWorker.AsJSException(() => OPFSWorker.Write(_worker, _key, _name, data, position, own));
            Length = Math.Max(Length, position + length);
        }

        /// <summary>Reads up to <paramref name="length"/> bytes from <paramref name="position"/> on; fewer where the file ends. The array is the caller's to dispose.</summary>
        public async Task<Uint8Array> Read(long position, long length)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(position);
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            return (await Ask("read", position, length)).Bytes!;
        }

        /// <summary>Makes the file as long as this: what is behind it is cut off, what is missing is zeros.</summary>
        public async Task SetLength(long length)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            await Ask("length", length);
            Length = length;
        }

        /// <summary>
        /// When it ends, every byte of every <see cref="Write(Uint8Array, long)"/> that was called before it is on the disk, also of those that nobody has waited for. Fails when one of them has failed since the last call.
        /// </summary>
        public Task Flush() => Ask("flush");

        /// <summary>Ends what was asked before, brings it to the disk and gives the file free. A second call does nothing.</summary>
        public async Task CloseAsync()
        {
            if (_closed) return;
            var closing = Ask("release");
            _closed = true;
            await closing;
        }

        /// <summary><see cref="CloseAsync"/>, not waited for.</summary>
        public async void Dispose() { try { await CloseAsync(); } catch { /* nobody waits for it */ } }
        /// <summary><see cref="CloseAsync"/></summary>
        public async ValueTask DisposeAsync() => await CloseAsync();

        private async Task<OPFSWorker.Answer> Ask(string op, params object[] rest)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
            return await OPFSWorker.AsJSException(() => OPFSWorker.Ask(_worker, _key, _name, op, null, rest));
        }
    }
}
