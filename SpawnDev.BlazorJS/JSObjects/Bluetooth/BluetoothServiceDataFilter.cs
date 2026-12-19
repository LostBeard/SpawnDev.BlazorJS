using System.Text.Json.Serialization;

namespace SpawnDev.BlazorJS.JSObjects
{
    /// <summary>
    /// Matches the service data of a device's advertisements (a member of <see cref="BluetoothDeviceFilter.ServiceData"/>): the data the
    /// advertisement carries for <see cref="Service"/> must start with <see cref="DataPrefix"/>, compared under <see cref="Mask"/>.<br/>
    /// https://webbluetoothcg.github.io/web-bluetooth/#dictdef-bluetoothservicedatafilterinit
    /// </summary>
    public class BluetoothServiceDataFilter
    {
        /// <summary>
        /// The service UUID (required): a 128-bit UUID string, or a GATT assigned service name such as 'battery_service'. A numeric 16- or 32-bit alias (0x180F) must be given as its full UUID string: BluetoothUUID.GetService(0x180Fu) (the browser does not accept "0x180F").
        /// </summary>
        public string Service { get; set; } = "";
        /// <summary>
        /// The bytes the service data must start with (passed to JS as a BufferSource).
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public byte[]? DataPrefix { get; set; }
        /// <summary>
        /// A mask of the same length as <see cref="DataPrefix"/>: only the bits set here are compared.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public byte[]? Mask { get; set; }
    }
}
