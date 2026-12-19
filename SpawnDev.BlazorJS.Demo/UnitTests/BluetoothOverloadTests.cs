using SpawnDev.Blazor.UnitTesting;
using SpawnDev.BlazorJS.JSObjects;

namespace SpawnDev.BlazorJS.Demo.UnitTests
{
    /// <summary>
    /// The Web Bluetooth discovery overloads against a JS stub (no adapter needed): each plural method with no UUID passes ZERO JS arguments (all
    /// accessible entries), with a UUID exactly one unchanged argument (string as a string, a numeric alias as a number); several results come
    /// back as typed wrappers; a rejected promise reaches the caller. The stub stands in for the server, the service and the characteristic.
    /// Parallel of SpawnDev.SpawnJS (BluetoothOverloadTests).
    /// </summary>
    public class BluetoothOverloadTests(BlazorJSRuntime JS)
    {
        const string Stub = @"(() => {
            const s = { calls: [] };
            const rec = (name) => function () { s.calls.push({ name, n: arguments.length, a0: arguments[0], t0: typeof arguments[0] }); return Promise.resolve([{ uuid: 'a' }, { uuid: 'b' }]); };
            const one = (name) => function () { s.calls.push({ name, n: arguments.length, a0: arguments[0], t0: typeof arguments[0] }); return Promise.resolve({ uuid: 'one' }); };
            for (const m of ['getPrimaryServices', 'getCharacteristics', 'getDescriptors', 'getIncludedServices']) s[m] = rec(m);
            for (const m of ['getPrimaryService', 'getCharacteristic', 'getIncludedService']) s[m] = one(m);
            s.getDescriptor = function () { return Promise.reject(new Error('stub rejected')); };
            globalThis.__blazorBtStub = s;
            return 1;
        })()";

        T Stubbed<T>() where T : JSObject
        {
            JS.Call<int>("eval", Stub);
            return JS.Get<T>("__blazorBtStub");
        }

        void Expect(string name, int n, string? a0Json, string t0)
        {
            var got = JS.Call<string>("eval", "JSON.stringify(__blazorBtStub.calls[__blazorBtStub.calls.length - 1])");
            var want = a0Json == null ? $"{{\"name\":\"{name}\",\"n\":{n},\"t0\":\"{t0}\"}}" : $"{{\"name\":\"{name}\",\"n\":{n},\"a0\":{a0Json},\"t0\":\"{t0}\"}}";
            if (got != want) throw new Exception($"call recorded as {got}, expected {want}");
        }

        static void TwoUuids<T>(T[] got, Func<T, string> uuid) where T : IDisposable
        {
            try
            {
                if (got.Length != 2 || uuid(got[0]) != "a" || uuid(got[1]) != "b") throw new Exception($"got {got.Length} results");
            }
            finally { foreach (var o in got) o.Dispose(); }
        }

        [TestMethod]
        public async Task GetPrimaryServices_AllAndFiltered()
        {
            using var server = Stubbed<BluetoothRemoteGATTServer>();
            TwoUuids(await server.GetPrimaryServices(), o => o.UUID); Expect("getPrimaryServices", 0, null, "undefined");
            TwoUuids(await server.GetPrimaryServices("battery_service"), o => o.UUID); Expect("getPrimaryServices", 1, "\"battery_service\"", "string");
            TwoUuids(await server.GetPrimaryServices(0x180Fu), o => o.UUID); Expect("getPrimaryServices", 1, "6159", "number");
            using var one = await server.GetPrimaryService(0x180Fu); Expect("getPrimaryService", 1, "6159", "number");
        }

        [TestMethod]
        public async Task GetCharacteristics_AllAndFiltered()
        {
            using var service = Stubbed<BluetoothRemoteGATTService>();
            TwoUuids(await service.GetCharacteristics(), o => o.UUID); Expect("getCharacteristics", 0, null, "undefined");
            TwoUuids(await service.GetCharacteristics("battery_level"), o => o.UUID); Expect("getCharacteristics", 1, "\"battery_level\"", "string");
            TwoUuids(await service.GetCharacteristics(0x2A19u), o => o.UUID); Expect("getCharacteristics", 1, "10777", "number");
            using var one = await service.GetCharacteristic(0x2A19u); Expect("getCharacteristic", 1, "10777", "number");
        }

        [TestMethod]
        public async Task GetDescriptors_AllAndFiltered()
        {
            using var characteristic = Stubbed<BluetoothRemoteGATTCharacteristic>();
            TwoUuids(await characteristic.GetDescriptors(), o => o.UUID); Expect("getDescriptors", 0, null, "undefined");
            TwoUuids(await characteristic.GetDescriptors("gatt.client_characteristic_configuration"), o => o.UUID);
            Expect("getDescriptors", 1, "\"gatt.client_characteristic_configuration\"", "string");
            TwoUuids(await characteristic.GetDescriptors(0x2902u), o => o.UUID); Expect("getDescriptors", 1, "10498", "number");
        }

        [TestMethod]
        public async Task GetIncludedServices_AllAndFiltered()
        {
            using var service = Stubbed<BluetoothRemoteGATTService>();
            TwoUuids(await service.GetIncludedServices(), o => o.UUID); Expect("getIncludedServices", 0, null, "undefined");
            TwoUuids(await service.GetIncludedServices("battery_service"), o => o.UUID); Expect("getIncludedServices", 1, "\"battery_service\"", "string");
            TwoUuids(await service.GetIncludedServices(0x180Fu), o => o.UUID); Expect("getIncludedServices", 1, "6159", "number");
            using var one = await service.GetIncludedService("battery_service"); Expect("getIncludedService", 1, "\"battery_service\"", "string");
        }

        [TestMethod]
        public async Task RejectedPromiseReachesTheCaller()
        {
            using var characteristic = Stubbed<BluetoothRemoteGATTCharacteristic>();
            bool threw = false;
            try { using var d = await characteristic.GetDescriptor("x"); } catch { threw = true; }
            if (!threw) throw new Exception("GetDescriptor did not throw for a rejected promise");
        }
    }
}
