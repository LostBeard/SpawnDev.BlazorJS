using SpawnDev.Blazor.UnitTesting;
using SpawnDev.BlazorJS.JSObjects;

namespace SpawnDev.BlazorJS.Demo.UnitTests
{
    [TestClass]
    public class TypedArrayTests
    {
        BlazorJSRuntime JS;
        public TypedArrayTests(BlazorJSRuntime js)
        {
            JS = js;
        }

        static void ThrowsIndexOutOfRange(Action body, string what)
        {
            try { body(); }
            catch (IndexOutOfRangeException) { return; }
            throw new Exception($"{what} did not throw IndexOutOfRangeException");
        }

        /// <summary>
        /// A range outside the .NET array or before the typed array throws IndexOutOfRangeException. The exceptions were created but not
        /// thrown, so the call failed later with another one.
        /// </summary>
        [TestMethod]
        public void TypedArrayRangesOutsideThrowTest()
        {
            using var typedArray = new Uint8Array(16);
            ThrowsIndexOutOfRange(() => typedArray.Write(new byte[4], 0, 2, 4), "write of 4 elements from element 2 of 4");
            ThrowsIndexOutOfRange(() => typedArray.Write(new byte[4], 0, -1, 2), "write from element -1");
            ThrowsIndexOutOfRange(() => typedArray.Write(new byte[4], -1, 0, 4), "write to byte -1");
            ThrowsIndexOutOfRange(() => typedArray.Read(-1, new byte[4], 0, 4), "read from byte -1");
            ThrowsIndexOutOfRange(() => typedArray.Read<byte>(-1, 4), "read of a new array from byte -1");
            if (typedArray.ToArray().Any(b => b != 0)) throw new Exception("a refused write changed the typed array");

            // ranges that end exactly at the end still work
            typedArray.Write(new byte[] { 1, 2, 3, 4 }, 14, 2, 2);
            var tail = new byte[4];
            if (typedArray.Read(14, tail, 2, 2) != 2 || !tail.SequenceEqual(new byte[] { 0, 0, 3, 4 })) throw new Exception("range up to the end");
        }

        /// <summary>
        /// A callable object that is no Function: its prototype was replaced, as Transformers.js does for its pipelines. It has no apply.
        /// </summary>
        [TestMethod]
        public void CallableObjectWithReplacedPrototypeTest()
        {
            JS.CallVoid("eval", "globalThis.__callable = { greeter: Object.setPrototypeOf(function (what) { return what + '!'; }, (class { hi() { return 'hi'; } }).prototype) }");
            try
            {
                var called = JS.Call<string>("__callable.greeter", "hello");
                if (called != "hello!") throw new Exception($"calling the object: {called}");
                var member = JS.Call<string>("__callable.greeter.hi");
                if (member != "hi") throw new Exception($"calling its member: {member}");
            }
            finally
            {
                JS.Delete("__callable");
            }
        }

        [TestMethod]
        public void Int8ArrayTest()
        {
            sbyte[] testData = [1, -2, 3, -4, 5];
            using var typedArray = new Int8Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");

            typedArray[0] = 10;
            if (typedArray[0] != 10) throw new Exception("Indexer set/get failed");
        }

        [TestMethod]
        public void Uint8ArrayTest()
        {
            byte[] testData = [1, 2, 3, 4, 5];
            using var typedArray = new Uint8Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");

            typedArray[0] = 10;
            if (typedArray[0] != 10) throw new Exception("Indexer set/get failed");
        }

        [TestMethod]
        public void Uint8ClampedArrayTest()
        {
            byte[] testData = [1, 2, 3, 4, 255];
            using var typedArray = new Uint8ClampedArray(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");

            typedArray[0] = 10;
            if (typedArray[0] != 10) throw new Exception("Indexer set/get failed");

            // Test clamping
            JS.Set("_clamped", typedArray);
            JS.CallVoid("eval", "_clamped[1] = 300"); // Should clamp to 255
            if (typedArray[1] != 255) throw new Exception("Clamping failed");
        }

        [TestMethod]
        public void Int16ArrayTest()
        {
            short[] testData = [1, -2, 3, -4, 32767];
            using var typedArray = new Int16Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");
        }

        [TestMethod]
        public void Uint16ArrayTest()
        {
            ushort[] testData = [1, 2, 3, 4, 65535];
            using var typedArray = new Uint16Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");
        }

        [TestMethod]
        public void Int32ArrayTest()
        {
            int[] testData = [1, -2, 3, -4, 2147483647];
            using var typedArray = new Int32Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");
        }

        [TestMethod]
        public void Uint32ArrayTest()
        {
            uint[] testData = [1, 2, 3, 4, 4294967295];
            using var typedArray = new Uint32Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");
        }

        [TestMethod]
        public void Float16ArrayTest()
        {
            // Float16Array might not be supported in all browsers yet
            if (JS.Get<int>("typeof Float16Array") == 0) return;

            Half[] testData = [(Half)1.1, (Half)(-2.2), (Half)3.3];
            using var typedArray = new Float16Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            // SequenceEqual for floats can be tricky, but Half should be exact enough for small values
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");
        }

        [TestMethod]
        public void Float32ArrayTest()
        {
            float[] testData = [1.1f, -2.2f, 3.3f];
            using var typedArray = new Float32Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");
        }

        [TestMethod]
        public void Float64ArrayTest()
        {
            double[] testData = [1.1, -2.2, 3.3];
            using var typedArray = new Float64Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");
        }

        [TestMethod]
        public void BigInt64ArrayTest()
        {
            if (!BigInt64Array.Supported) return;

            long[] testData = [1, -2, 3, -4, 9223372036854775807];
            using var typedArray = new BigInt64Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = typedArray.ToArray();
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");

            typedArray[0] = 10;
            if (typedArray[0] != 10) throw new Exception("Indexer set/get failed");
        }

        [TestMethod]
        public void BigUint64ArrayTest()
        {
            if (!BigUint64Array.Supported) return;

            ulong[] testData = [1, 2, 3, 4, 18446744073709551615];
            using var typedArray = new BigUint64Array(testData);
            if (typedArray.Length != testData.Length) throw new Exception("Length mismatch");
            var readBack = (ulong[])typedArray; // Test explicit operator
            if (!readBack.SequenceEqual(testData)) throw new Exception("Data mismatch");

            typedArray[0] = 10;
            if (typedArray[0] != 10) throw new Exception("Indexer set/get failed");
        }
    }
}
