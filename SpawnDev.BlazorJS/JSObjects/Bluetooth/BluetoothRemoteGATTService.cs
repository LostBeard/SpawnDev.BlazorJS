using Microsoft.JSInterop;

namespace SpawnDev.BlazorJS.JSObjects
{
    /// <summary>
    /// The BluetoothRemoteGATTService interface of the Web Bluetooth API represents a service provided by a GATT server, including a device, a list of referenced services, and a list of the characteristics of this service.<br/>
    /// https://developer.mozilla.org/en-US/docs/Web/API/BluetoothRemoteGATTService
    /// </summary>
    public class BluetoothRemoteGATTService : EventTarget
    {
        /// <inheritdoc/>
        public BluetoothRemoteGATTService(IJSInProcessObjectReference _ref) : base(_ref) { }
        /// <summary>
        /// Returns information about a Bluetooth device through an instance of BluetoothDevice.
        /// </summary>
        public BluetoothDevice Device => JSRef!.Get<BluetoothDevice>("device");
        /// <summary>
        /// Returns a boolean value indicating whether this is a primary or secondary service.
        /// </summary>
        public bool IsPrimary => JSRef!.Get<bool>("isPrimary");
        /// <summary>
        /// Returns a string representing the UUID of this service.
        /// </summary>
        public string UUID => JSRef!.Get<string>("uuid");
        /// <summary>
        /// Returns a Promise to an instance of BluetoothRemoteGATTCharacteristic for a given universally unique identifier (UUID).
        /// </summary>
        /// <param name="characteristicUUID"></param>
        /// <returns></returns>
        public Task<BluetoothRemoteGATTCharacteristic> GetCharacteristic(string characteristicUUID) => JSRef!.CallAsync<BluetoothRemoteGATTCharacteristic>("getCharacteristic", characteristicUUID);
        /// <summary>
        /// Returns a Promise to the first characteristic of this service for the given numeric characteristic UUID alias.
        /// </summary>
        /// <param name="characteristicUUID">Numeric 16- or 32-bit UUID alias (e.g. 0x180F), passed to JS as a number.</param>
        public Task<BluetoothRemoteGATTCharacteristic> GetCharacteristic(uint characteristicUUID) => JSRef!.CallAsync<BluetoothRemoteGATTCharacteristic>("getCharacteristic", characteristicUUID);
        /// <summary>
        /// Returns a Promise to an Array of ALL characteristics of this service that this origin may access (browser permissions and the
        /// Web Bluetooth blocklist still apply). Calls getCharacteristics() with no argument.
        /// </summary>
        /// <returns>A Promise that resolves to every accessible BluetoothRemoteGATTCharacteristic of this service.</returns>
        public Task<BluetoothRemoteGATTCharacteristic[]> GetCharacteristics() => JSRef!.CallAsync<BluetoothRemoteGATTCharacteristic[]>("getCharacteristics");
        /// <summary>
        /// Returns a Promise to an Array of all characteristics of this service that MATCH the given characteristic UUID.
        /// </summary>
        /// <param name="characteristicUUID">A 128-bit UUID string, a 16- or 32-bit alias as a string, or a GATT assigned characteristic name.</param>
        /// <returns>A Promise that resolves to the matching BluetoothRemoteGATTCharacteristic objects.</returns>
        public Task<BluetoothRemoteGATTCharacteristic[]> GetCharacteristics(string characteristicUUID) => JSRef!.CallAsync<BluetoothRemoteGATTCharacteristic[]>("getCharacteristics", characteristicUUID);
        /// <summary>
        /// Returns a Promise to an Array of all characteristics of this service that MATCH the given numeric characteristic UUID alias.
        /// </summary>
        /// <param name="characteristicUUID">Numeric 16- or 32-bit UUID alias (e.g. 0x180F), passed to JS as a number.</param>
        public Task<BluetoothRemoteGATTCharacteristic[]> GetCharacteristics(uint characteristicUUID) => JSRef!.CallAsync<BluetoothRemoteGATTCharacteristic[]>("getCharacteristics", characteristicUUID);
        /// <summary>
        /// Returns a Promise to the first service included by this service for the given service UUID (getIncludedService; browser support varies).
        /// </summary>
        /// <param name="bluetoothServiceUUID">A 128-bit UUID string, a 16- or 32-bit alias as a string, or a GATT assigned service name.</param>
        public Task<BluetoothRemoteGATTService> GetIncludedService(string bluetoothServiceUUID) => JSRef!.CallAsync<BluetoothRemoteGATTService>("getIncludedService", bluetoothServiceUUID);
        /// <summary>
        /// Returns a Promise to the first service included by this service for the given numeric service UUID alias (browser support varies).
        /// </summary>
        /// <param name="bluetoothServiceUUID">Numeric 16- or 32-bit UUID alias (e.g. 0x180F), passed to JS as a number.</param>
        public Task<BluetoothRemoteGATTService> GetIncludedService(uint bluetoothServiceUUID) => JSRef!.CallAsync<BluetoothRemoteGATTService>("getIncludedService", bluetoothServiceUUID);
        /// <summary>
        /// Returns a Promise to an Array of ALL accessible services included by this service (getIncludedServices() with no argument; browser support varies).
        /// </summary>
        public Task<BluetoothRemoteGATTService[]> GetIncludedServices() => JSRef!.CallAsync<BluetoothRemoteGATTService[]>("getIncludedServices");
        /// <summary>
        /// Returns a Promise to an Array of the services included by this service that MATCH the given service UUID (browser support varies).
        /// </summary>
        /// <param name="bluetoothServiceUUID">A 128-bit UUID string, a 16- or 32-bit alias as a string, or a GATT assigned service name.</param>
        public Task<BluetoothRemoteGATTService[]> GetIncludedServices(string bluetoothServiceUUID) => JSRef!.CallAsync<BluetoothRemoteGATTService[]>("getIncludedServices", bluetoothServiceUUID);
        /// <summary>
        /// Returns a Promise to an Array of the services included by this service that MATCH the given numeric service UUID alias (browser support varies).
        /// </summary>
        /// <param name="bluetoothServiceUUID">Numeric 16- or 32-bit UUID alias (e.g. 0x180F), passed to JS as a number.</param>
        public Task<BluetoothRemoteGATTService[]> GetIncludedServices(uint bluetoothServiceUUID) => JSRef!.CallAsync<BluetoothRemoteGATTService[]>("getIncludedServices", bluetoothServiceUUID);
        /// <summary>
        /// Fired on a new BluetoothRemoteGATTService when it has been discovered on a remote device, just after it is added to the Bluetooth tree.
        /// </summary>
        public ActionEvent<Event> OnServiceAdded { get => new ActionEvent<Event>("serviceadded", AddEventListener, RemoveEventListener); set { } }
        /// <summary>
        /// Fired on a BluetoothRemoteGATTService when its state changes. This involves any characteristics and/or descriptors that get added or removed from the service, as well as Service Changed indications from the remote device.
        /// </summary>
        public ActionEvent<Event> OnServiceChanged { get => new ActionEvent<Event>("servicechanged", AddEventListener, RemoveEventListener); set { } }
        /// <summary>
        /// Fired on a BluetoothRemoteGATTService when it has been removed from its device, just before it is removed from the Bluetooth tree.
        /// </summary>
        public ActionEvent<Event> OnServiceRemoved { get => new ActionEvent<Event>("serviceremoved", AddEventListener, RemoveEventListener); set { } }
    }
}
