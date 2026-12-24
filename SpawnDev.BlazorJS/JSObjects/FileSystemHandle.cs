using Microsoft.JSInterop;

namespace SpawnDev.BlazorJS.JSObjects
{
    /// <summary>
    /// The FileSystemHandle interface of the File System API is an object which represents a file or directory entry. Multiple handles can represent the same entry. For the most part you do not work with FileSystemHandle directly but rather its child interfaces FileSystemFileHandle and FileSystemDirectoryHandle.<br/>
    /// https://developer.mozilla.org/en-US/docs/Web/API/FileSystemHandle
    /// </summary>
    public class FileSystemHandle : JSObject
    {
        /// <summary>
        /// Deserialization constructor
        /// </summary>
        /// <param name="_ref"></param>
        public FileSystemHandle(IJSInProcessObjectReference _ref) : base(_ref) { }
        /// <summary>
        /// Returns the name of the associated entry.
        /// </summary>
        public string Name => JSRef!.Get<string>("name");
        /// <summary>
        /// Returns the type of entry. This is 'file' if the associated entry is a file or 'directory'.
        /// </summary>
        public string Kind => JSRef!.Get<string>("kind");
        /// <summary>
        /// Compares two handles to see if the associated entries (either a file or directory) match.
        /// </summary>
        /// <param name="fsHandle"></param>
        /// <returns></returns>
        public Task<bool> IsSameEntry(FileSystemHandle fsHandle) => JSRef!.CallAsync<bool>("isSameEntry", fsHandle);
        /// <summary>
        /// Renames the entry within its directory. An existing entry of that name may be replaced.<br/>
        /// move() is not in the File System standard yet, but Chrome, Firefox and Safari have it for files of the origin private file system. Safari (27) knows only the form with a directory:
        /// use <see cref="Move(FileSystemDirectoryHandle, string)"/> there.
        /// </summary>
        /// <param name="newName">The new name</param>
        public Task Move(string newName) => JSRef!.CallVoidAsync("move", newName);
        /// <summary>
        /// Moves the entry to another directory, under its name. In Chrome, Firefox and Safari: the name is handed over with the directory, as Safari (27) knows no other form.
        /// </summary>
        /// <param name="destination">The directory to move it to</param>
        public Task Move(FileSystemDirectoryHandle destination) => Move(destination, Name);
        /// <summary>
        /// Moves the entry to a directory (its own one, or another) under a new name. The form that works in Chrome, Firefox and Safari.<br/>
        /// The file must not be open: a sync access handle or an unfinished writable stream locks it.
        /// </summary>
        /// <param name="destination">The directory to move it to</param>
        /// <param name="newName">The new name</param>
        public Task Move(FileSystemDirectoryHandle destination, string newName) => JSRef!.CallVoidAsync("move", destination, newName);
        /// <summary>
        /// Returns a FileSystemDirectoryHandle or FileSystemFileHandle based on the FileSystemHandle.Kind
        /// </summary>
        /// <param name="moveJSRef">If true, the IJSInProcessReference from this JSObject is moved to the new type instead of copied</param>
        /// <returns></returns>
        public FileSystemHandle ResolveType(bool moveJSRef = false)
        {
            if (Kind == "directory")
            {
                return moveJSRef ? JSRefMove<FileSystemDirectoryHandle>() : JSRefCopy<FileSystemDirectoryHandle>();
            }
            else
            {
                return moveJSRef ? JSRefMove<FileSystemFileHandle>() : JSRefCopy<FileSystemFileHandle>();
            }
        }
        /// <summary>
        /// Returns a FileSystemDirectoryHandle JSObject for this entry if this entry Kind is directory
        /// </summary>
        /// <returns></returns>
        public FileSystemDirectoryHandle? ToFileSystemDirectoryHandle(bool moveJSRef = false) => Kind == "directory" ? (moveJSRef ? JSRefMove<FileSystemDirectoryHandle>() : JSRefCopy<FileSystemDirectoryHandle>()) : null;
        /// <summary>
        /// Returns a FileSystemFileHandle JSObject for this entry if this entry Kind is file
        /// </summary>
        /// <param name="moveJSRef"></param>
        /// <returns></returns>
        public FileSystemFileHandle? ToFileSystemFileHandle(bool moveJSRef = false) => Kind == "file" ? (moveJSRef ? JSRefMove<FileSystemFileHandle>() : JSRefCopy<FileSystemFileHandle>()) : null;
        /// <summary>
        /// Returns a string with "r", "rw", or "" indicating read, write permissions
        /// </summary>
        /// <returns></returns>
        public async Task<string> GetReadWritePermissions()
        {
            if (await IsWritable()) return "rw";
            if (await IsReadable()) return "r";
            return "";
        }
        /// <summary>
        /// Returns true if the FileSystemHandle is writable
        /// </summary>
        /// <returns></returns>
        public async Task<bool> IsWritable()
        {
            try
            {
                return await VerifyPermission(true, false);
            }
            catch { }
            return false;
        }
        /// <summary>
        /// Returns true if the FileSystemHandle is readable
        /// </summary>
        /// <returns></returns>
        public async Task<bool> IsReadable()
        {
            try
            {
                return await VerifyPermission(false, false);
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Options for requesting file permissions
        /// </summary>
        public class FilePermissionsOptions
        {
            /// <summary>
            /// "read" or "readwrite"
            /// </summary>
            public string Mode { get; set; } = "";
            /// <summary>
            /// Creates a new FilePermissionsOptions instance
            /// </summary>
            public FilePermissionsOptions(bool readWriteMode = false)
            {
                Mode = readWriteMode ? MODE_READ_WRITE : MODE_READ;
            }
        }

        // Experimental
        // Compatibility:
        // Firefox  unsupported
        // Chrome   supported
        // non-standard implementation to prevent need to polyfill when used
        /// <summary>
        /// Queries the current permission state of the file or directory handle.
        /// </summary>
        /// <param name="writePermission">If true, queries for write permission; otherwise, queries for read permission.</param>
        /// <returns>A string representing the permission state (e.g., "granted", "denied", "prompt").</returns>
        public async Task<string> QueryPermission(bool writePermission = false)
        {
            if (JSRef!.IsUndefined("queryPermission"))
            {
                return PERMISSION_GRANTED;
            }
            return await JSRef!.CallAsync<string>("queryPermission", new FilePermissionsOptions(writePermission));
        }

        /// <summary>
        /// Requests permission to read or write to the file or directory handle.
        /// </summary>
        /// <param name="writePermission">If true, requests write permission; otherwise, requests read permission.</param>
        /// <returns>A string representing the new permission state (e.g., "granted", "denied", "prompt").</returns>
        public async Task<string> RequestPermission(bool writePermission = false)
        {
            if (JSRef!.IsUndefined("requestPermission"))
            {
                return PERMISSION_GRANTED;
            }
            return await JSRef!.CallAsync<string>("requestPermission", new FilePermissionsOptions(writePermission));
        }
        /// <summary>
        /// "granted"
        /// </summary>
        public static string PERMISSION_GRANTED = "granted";
        /// <summary>
        /// "denied"
        /// </summary>
        public static string PERMISSION_DENIED = "denied";
        /// <summary>
        /// "prompt"
        /// </summary>
        public static string PERMISSION_PROMPT = "prompt";
        /// <summary>
        /// "read"
        /// </summary>
        public static string MODE_READ = "read";
        /// <summary>
        /// "readwrite"
        /// </summary>
        public static string MODE_READ_WRITE = "readwrite";

        /// <summary>
        /// Verifies if the user has granted the specified permission (read or read/write).
        /// Optionally requests permission if it hasn't been granted yet.
        /// </summary>
        /// <param name="readWrite">If true,ifies write permission; otherwise, verifies read permission.</param>
        /// <param name="askIfNeeded">If true, requests permission if the current state is "prompt".</param>
        /// <returns>True if permission is granted, otherwise false.</returns>
        public async Task<bool> VerifyPermission(bool readWrite = true, bool askIfNeeded = true)
        {
            var permState = await QueryPermission(readWrite);
            if (!askIfNeeded || permState == PERMISSION_DENIED)
            {
                return permState == PERMISSION_GRANTED;
            }
            //if ((await QueryPermission(readWrite)) == PERMISSION_GRANTED) return true;
            if (askIfNeeded && (await RequestPermission(readWrite)) == PERMISSION_GRANTED) return true;
            return false;
        }
    }
}
