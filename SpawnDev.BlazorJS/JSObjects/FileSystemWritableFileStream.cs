using Microsoft.JSInterop;

namespace SpawnDev.BlazorJS.JSObjects
{
    /// <summary>
    /// The FileSystemWritableFileStream interface of the File System API is a WritableStream object with additional convenience methods, which operates on a single file on disk. The interface is accessed through the FileSystemFileHandle.createWritable() method.<br/>
    /// https://developer.mozilla.org/en-US/docs/Web/API/FileSystemWritableFileStream
    /// </summary>
    public class FileSystemWritableFileStream : WritableStream
    {
        /// <summary>
        /// Deserialization constructor
        /// </summary>
        /// <param name="_ref"></param>
        public FileSystemWritableFileStream(IJSInProcessObjectReference _ref) : base(_ref) { }
        /// <summary>
        /// A copy of the bytes <paramref name="view"/> (a typed array or a DataView) covers, or null when it covers its whole buffer. Safari (27 on macOS, 26 on iPadOS and iOS)
        /// writes the WHOLE buffer under a view into the file: 1,000 bytes for a view of 200 of them. So a view of a part is written as a copy of its own bytes, in every browser.
        /// </summary>
        internal static ArrayBuffer? OwnBytes(JSObject view)
        {
            // WORKAROUND: https://bugs.webkit.org/show_bug.cgi?id=302733, test page and list of the affected writes: https://github.com/LostBeard/safari-opfs-view-write
            // Can go when no Safari in use has the fault any more.
            using var buffer = view.JSRef!.Get<ArrayBuffer>("buffer");
            long offset = view.JSRef!.Get<long>("byteOffset"), length = view.JSRef!.Get<long>("byteLength");
            return length == buffer.ByteLength ? null : buffer.Slice(offset, offset + length);
        }
        private async Task WriteView(JSObject view)
        {
            using var own = OwnBytes(view);
            if (own != null) await JSRef!.CallVoidAsync("write", own); else await JSRef!.CallVoidAsync("write", view);
        }
        /// <summary>
        /// The write() method of the FileSystemWritableFileStream interface writes content into the file the method is called on, at the current file cursor offset.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public Task Write(ArrayBuffer data) => JSRef!.CallVoidAsync("write", data);
        /// <summary>
        /// The write() method of the FileSystemWritableFileStream interface writes content into the file the method is called on, at the current file cursor offset.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public Task Write(Blob data) => JSRef!.CallVoidAsync("write", data);
        /// <summary>
        /// The write() method of the FileSystemWritableFileStream interface writes content into the file the method is called on, at the current file cursor offset.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public Task Write(TypedArray data) => WriteView(data);
        /// <summary>
        /// The write() method of the FileSystemWritableFileStream interface writes content into the file the method is called on, at the current file cursor offset.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public Task Write(byte[] data) => JSRef!.CallVoidAsync("write", data);
        /// <summary>
        /// The write() method of the FileSystemWritableFileStream interface writes content into the file the method is called on, at the current file cursor offset.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public Task Write(DataView data) => WriteView(data);
        /// <summary>
        /// The write() method of the FileSystemWritableFileStream interface writes content into the file the method is called on, at the current file cursor offset.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public Task Write(string data) => JSRef!.CallVoidAsync("write", data);
        /// <summary>
        /// The write() method of the FileSystemWritableFileStream interface writes content into the file the method is called on, at the current file cursor offset.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public async Task Write(FileSystemWriteOptions data)
        {
            using var own = data.Data?.Value is JSObject view and (TypedArray or DataView) ? OwnBytes(view) : null;
            if (own != null) data = new FileSystemWriteOptions { Type = data.Type, Data = own, Position = data.Position, Size = data.Size };
            await JSRef!.CallVoidAsync("write", data);
        }
        /// <summary>
        /// Resizes the file associated with the stream to be the specified size in bytes.
        /// </summary>
        /// <param name="size"></param>
        /// <returns></returns>
        public Task Truncate(ulong size) => JSRef!.CallVoidAsync("truncate", size);
        /// <summary>
        /// Updates the current file cursor offset to the position (in bytes) specified.
        /// </summary>
        /// <param name="position"></param>
        /// <returns></returns>
        public Task Seek(ulong position) => JSRef!.CallVoidAsync("seek", position);
    }
}
