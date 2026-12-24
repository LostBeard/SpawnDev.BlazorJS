int wrong = 0;
for (int call = 1; call <= 1100; call++)
{
    int length = Make(call);
    if (length != 5 && wrong++ < 3) Console.WriteLine($"call {call}: {length} characters");
}
Console.WriteLine($"{wrong} of 1100 strings have the wrong length");

static int Make(int n)
{
    try
    {
        if (n < 0) throw new ArgumentException();   // never runs
        return new string('x', 5).Length;
    }
    catch (Exception) { return -1; }
}
