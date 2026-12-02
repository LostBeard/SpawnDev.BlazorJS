using SpawnDev.Blazor.UnitTesting;
using SpawnDev.BlazorJS.JSObjects;
using System.Diagnostics;

namespace SpawnDev.BlazorJS.Demo.UnitTests
{
    /// <summary>
    /// Array&lt;T&gt;: foreach and the ranged ToArray/ToList each read the array in ONE interop call (a snapshot / a JS
    /// slice) instead of one call per element. Parallel of SpawnDev.SpawnJS 3.0.13 (ArrayGeneric.* cases).
    /// </summary>
    public class ArrayGenericTests(BlazorJSRuntime JS)
    {
        const string Key = "__arrayGenericTests";

        static string Show<T>(IEnumerable<T> items) => string.Join(",", items);

        static void AssertEqual(string actual, string expected, string what)
        {
            if (actual != expected) throw new Exception($"{what}: got [{actual}], expected [{expected}]");
        }

        [TestMethod]
        public async Task ForeachEnumeratesASnapshot()
        {
            try
            {
                JS.Set(Key, new[] { 10, 20, 30, 40 });
                using var arr = JS.Get<Array<int>>(Key);
                var seen = new List<int>();
                foreach (var v in arr) seen.Add(v);
                AssertEqual(Show(seen), "10,20,30,40", "foreach over Array<int>");
                AssertEqual(Show(arr.Where(v => v > 15)), "20,30,40", "LINQ over Array<int>");
            }
            finally { JS.Delete(Key); }
            await Task.CompletedTask;
        }

        [TestMethod]
        public async Task RangedToArrayIsASlice()
        {
            try
            {
                JS.Set(Key, new[] { 10, 20, 30, 40 });
                using var arr = JS.Get<Array<int>>(Key);
                AssertEqual(Show(arr.ToArray(1, 2)), "20,30", "ToArray(start, count)");
                AssertEqual(Show(arr.ToList(1, 2)), "20,30", "ToList(start, count)");
                AssertEqual(arr.ToArray(1, 0).Length.ToString(), "0", "count 0");
                AssertEqual(Show(arr.ToArray(2, 10)), "30,40", "a range past the end returns only the elements that exist");
                AssertEqual(Show(arr.ToArray(1, int.MaxValue)), "20,30,40", "start + count past int.MaxValue");
                AssertEqual(Show(((JSObjects.Array)arr).ToArray<int>(1, 2)), "20,30", "non-generic Array.ToArray<T>(start, count)");
                try { arr.ToArray(-1, 2); throw new Exception("a negative start must throw (JS slice would read it from the end)"); }
                catch (ArgumentOutOfRangeException) { }
                try { arr.ToList(0, -1); throw new Exception("a negative count must throw"); }
                catch (ArgumentOutOfRangeException) { }
            }
            finally { JS.Delete(Key); }
            await Task.CompletedTask;
        }

        /// <summary>
        /// Timing, not a pass/fail gate: per-element At(i) (the old ranged path) vs one slice call.
        /// </summary>
        [TestMethod]
        public async Task RangedReadTiming()
        {
            const int n = 2000;
            try
            {
                JS.Set(Key, Enumerable.Range(0, n).ToArray());
                using var arr = JS.Get<Array<int>>(Key);
                var sw = Stopwatch.StartNew();
                var perElement = Enumerable.Range(0, n).Select(i => arr.At(i)).ToArray();
                var perElementMs = sw.Elapsed.TotalMilliseconds;
                sw.Restart();
                var sliced = arr.ToArray(0, n);
                var sliceMs = sw.Elapsed.TotalMilliseconds;
                AssertEqual(Show(sliced), Show(perElement), "the slice reads the same values");
                JS.Log($"TIMING: BlazorJS Array<int> {n} items: per-element At(i) {perElementMs:F2} ms, one slice {sliceMs:F2} ms ({perElementMs / Math.Max(sliceMs, 0.001):F0}x)");
            }
            finally { JS.Delete(Key); }
            await Task.CompletedTask;
        }
    }
}
