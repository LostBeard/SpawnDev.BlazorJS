// `new string(...)` in a method that has run often, on .NET's WebAssembly runtime (Mono's interpreter). Every length below is 20,000.
using System.Runtime.InteropServices;

Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.RuntimeIdentifier}");
int wrong = 0;
Check("1. a throw in a try with a catch, then new string(char, int)", Cases.ThrowBefore);
Check("2. the same without the throw", Cases.NoThrow);
Check("3. the throw after the string", Cases.ThrowAfter);
Check("4. the throw outside of the try", Cases.ThrowOutside);
Check("5. a throw, then new string(char[], int, int)", Cases.FromArray);
Check("6. a throw, then new string(ReadOnlySpan<char>)", Cases.FromSpan);
await CheckAsync("7. an async method with a throw", Cases.InAsync);
return wrong == 0 ? 0 : 1;

void Check(string what, Func<int, int> run)
{
    var seen = new List<string>();
    for (int i = 0; i < 5000; i++) Add(seen, i, run(i));
    Say(what, seen);
}
async Task CheckAsync(string what, Func<int, Task<int>> run)
{
    var seen = new List<string>();
    for (int i = 0; i < 5000; i++) Add(seen, i, await run(i));
    Say(what, seen);
}
void Add(List<string> seen, int i, int length) { if (length != 20_000) { if (seen.Count < 4) seen.Add($"{length} in call {i + 1}"); else if (seen.Count == 4) seen.Add("..."); } }
void Say(string what, List<string> seen) { if (seen.Count > 0) wrong++; Console.WriteLine($"{(seen.Count > 0 ? "WRONG" : "ok   ")} {what}{(seen.Count > 0 ? ": " + string.Join(", ", seen) : "")}"); }

static class Cases
{
    static readonly char[] Buffer = Enumerable.Repeat('x', 20_000).ToArray();

    public static int ThrowBefore(int i)
    {
        try
        {
            if (i < 0) throw new ArgumentException("never");
            return new string('x', 20_000).Length;
        }
        catch (Exception) { return -1; }
    }
    public static int NoThrow(int i)
    {
        try
        {
            if (i < 0) return -2;
            return new string('x', 20_000).Length;
        }
        catch (Exception) { return -1; }
    }
    public static int ThrowAfter(int i)
    {
        try
        {
            int length = new string('x', 20_000).Length;
            if (i < 0) throw new ArgumentException("never");
            return length;
        }
        catch (Exception) { return -1; }
    }
    public static int ThrowOutside(int i)
    {
        if (i < 0) throw new ArgumentException("never");
        try { return new string('x', 20_000).Length; }
        catch (Exception) { return -1; }
    }
    public static int FromArray(int i)
    {
        try
        {
            if (i < 0) throw new ArgumentException("never");
            return new string(Buffer, 0, Buffer.Length).Length;
        }
        catch (Exception) { return -1; }
    }
    public static int FromSpan(int i)
    {
        try
        {
            if (i < 0) throw new ArgumentException("never");
            return new string(Buffer.AsSpan()).Length;
        }
        catch (Exception) { return -1; }
    }
    public static async Task<int> InAsync(int i)
    {
        if (i < 0) throw new ArgumentException("never");
        await Task.Yield();
        return new string('x', 20_000).Length;
    }
}
