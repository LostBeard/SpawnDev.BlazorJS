using SpawnDev.Blazor.UnitTesting;

namespace SpawnDev.BlazorJS.Demo.UnitTests
{
    /// <summary>
    /// Files of the origin private file system: <see cref="Toolbox.OPFSFileWriter"/>, <see cref="Toolbox.OPFSFile"/>, and Write, Append and FileSystemHandleWritableStream, which use the writer's worker in Safari.
    /// </summary>
    public class OPFSTests
    {
        // every case is run, and the failures are reported together
        static async Task All(Func<Func<string, Func<Task>, Task>, Task> run)
        {
            var failed = new List<string>();
            int cases = 0;
            await run(async (name, body) =>
            {
                cases++;
                try { await body(); } catch (Exception e) { failed.Add($"{name}: {e.GetType().Name}: {e.Message}"); }
            });
            if (cases == 0 || failed.Count > 0) throw new Exception($"{failed.Count} of {cases} cases failed: {string.Join(" | ", failed)}");
        }

        [TestMethod]
        public Task OPFSFileWriterTest() => All(OPFSFileWriterTests.Run);

        [TestMethod]
        public Task OPFSFileTest() => All(OPFSFileTests.Run);
    }
}
