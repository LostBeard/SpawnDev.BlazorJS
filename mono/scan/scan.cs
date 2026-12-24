// dotnet run scan.cs -- <folder or dll>...   Methods in which `new string(...)` comes after a `throw` that is inside a try with a catch
#:property TargetFramework=net10.0
#:property PublishAot=false
using System.Reflection.Emit; using System.Reflection.Metadata; using System.Reflection.Metadata.Ecma335; using System.Reflection.PortableExecutable;
var ops = typeof(OpCodes).GetFields().Select(f => f.GetValue(null)).OfType<OpCode>().ToDictionary(o => (ushort)o.Value);
var seen = new HashSet<string>(); int all = 0, methods = 0, dlls = 0;
foreach (var file in args.SelectMany(a => File.Exists(a) ? [a] : Directory.GetFiles(a, "*.dll", SearchOption.AllDirectories)).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
{
    using var pe = new PEReader(File.OpenRead(file)); if (!pe.HasMetadata || !seen.Add(Path.GetFileName(file))) continue;
    var md = pe.GetMetadataReader(); var hits = new List<string>(); dlls++;
    bool IsString(EntityHandle type) => type.Kind == HandleKind.TypeReference && md.GetTypeReference((TypeReferenceHandle)type) is var r && md.GetString(r.Name) == "String" && md.GetString(r.Namespace) == "System"
        || type.Kind == HandleKind.TypeDefinition && md.GetTypeDefinition((TypeDefinitionHandle)type) is var d && md.GetString(d.Name) == "String" && md.GetString(d.Namespace) == "System";
    foreach (var h in md.MethodDefinitions)
    {
        var m = md.GetMethodDefinition(h); if (m.RelativeVirtualAddress == 0) continue;
        MethodBodyBlock body; try { body = pe.GetMethodBody(m.RelativeVirtualAddress); } catch (BadImageFormatException) { continue; }
        methods++;
        var tries = body.ExceptionRegions.Where(r => r.Kind == ExceptionRegionKind.Catch).ToArray(); if (tries.Length == 0) continue;
        var il = body.GetILBytes()!; bool thrown = false; int count = 0;
        for (int at = 0; at < il.Length;)
        {
            int start = at; ushort code = il[at++]; if (code == 0xFE) code = (ushort)(0xFE00 | il[at++]); var op = ops[code];
            if (code == 0x7A && tries.Any(t => t.TryOffset <= start && start < t.TryOffset + t.TryLength)) thrown = true;
            if (code == 0x73 && thrown)
            {
                var c = MetadataTokens.EntityHandle(BitConverter.ToInt32(il, at));
                if (c.Kind == HandleKind.MemberReference ? IsString(md.GetMemberReference((MemberReferenceHandle)c).Parent) : c.Kind == HandleKind.MethodDefinition && IsString(md.GetMethodDefinition((MethodDefinitionHandle)c).GetDeclaringType())) count++;
            }
            at += op.OperandType switch { OperandType.InlineNone => 0, OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1, OperandType.InlineVar => 2, OperandType.InlineI8 or OperandType.InlineR => 8, OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, at), _ => 4 };
        }
        if (count > 0)
        {
            string Name(TypeDefinitionHandle t) { var d = md.GetTypeDefinition(t); var o = d.GetDeclaringType(); return (o.IsNil ? md.GetString(d.Namespace) + "." : Name(o) + "+") + md.GetString(d.Name); }
            hits.Add($"{Name(m.GetDeclaringType())}.{md.GetString(m.Name)}{(count > 1 ? $" ({count} times)" : "")}");
        }
    }
    all += hits.Count; if (hits.Count > 0) { Console.WriteLine($"{Path.GetFileName(file)}: {hits.Count}"); foreach (var x in hits.Take(40)) Console.WriteLine("    " + x); }
}
Console.WriteLine($"{all} methods with the pattern among {methods:N0} in {dlls} assemblies");
