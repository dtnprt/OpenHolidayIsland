// Disassembles 16-bit code of a Win16 NE executable, with segment selectors as Ghidra numbers them
// (segment n = 0x1000 + 8*(n-1)) and relocated far calls resolved.
//
//   dotnet run --project tools/NeDisasm -- <exe> dis 1008:0f37 [bytes]   disassemble up to the end of a function
//   dotnet run --project tools/NeDisasm -- <exe> xref 1008:0f37          callers of an address
//   dotnet run --project tools/NeDisasm -- <exe> data 4c6e [bytes]       instructions using a data offset
//   dotnet run --project tools/NeDisasm -- <exe> dump 1110:02e3 [bytes]  raw bytes of a segment
using System.Globalization;
using Iced.Intel;

var image = NeImage.Load(File.ReadAllBytes(args[0]));
var command = args[1];
var number = args.Length > 3 ? int.Parse(args[3], CultureInfo.InvariantCulture) : 0;
switch (command)
{
    case "dis":
        {
            var (selector, offset) = Address(args[2]);
            var segment = image.Segment(selector);
            foreach (var line in NeImage.Disassemble(segment, offset, number > 0 ? offset + number : segment.Data.Length))
            {
                Console.WriteLine(line.Text);

                // A function ends with a return that is followed by the next prologue.
                if (number == 0 && line.Return && StartsFunction(segment.Data, line.End))
                {
                    break;
                }
            }

            break;
        }

    case "xref":
        {
            var target = Address(args[2]);
            foreach (var (function, segment, line) in All())
            {
                if (line.Target == target)
                {
                    Console.WriteLine($"{segment.Selector:x4}:{line.Offset:x4} in {segment.Selector:x4}:{function:x4}");
                }
            }

            break;
        }

    case "data":
        {
            var wanted = int.Parse(args[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var width = number > 0 ? number : 2;
            foreach (var (function, segment, line) in All())
            {
                if (line.Memory >= wanted && line.Memory < wanted + width)
                {
                    Console.WriteLine($"[{segment.Selector:x4}:{function:x4}] {line.Text}");
                }
            }

            break;
        }

    case "dump":
        {
            var (selector, offset) = Address(args[2]);
            var data = image.Segment(selector).Data;
            var count = Math.Min(number > 0 ? number : 64, data.Length - offset);
            for (var row = 0; row < count; row += 16)
            {
                var slice = data.AsSpan(offset + row, Math.Min(16, count - row)).ToArray();
                Console.WriteLine($"{offset + row:x4}  {Convert.ToHexString(slice),-32}  {new string(slice.Select(b => b is >= 32 and < 127 ? (char)b : '.').ToArray())}");
            }

            break;
        }

    default:
        Console.Error.WriteLine("commands: dis, xref, data, dump");
        break;
}

IEnumerable<(int Function, NeSegment Segment, Line Line)> All()
{
    foreach (var segment in image.Segments.Where(s => s.IsCode))
    {
        var function = 0;
        var afterReturn = true;
        foreach (var line in NeImage.Disassemble(segment, 0, segment.Data.Length))
        {
            if (afterReturn && StartsFunction(segment.Data, line.Offset))
            {
                function = line.Offset;
            }

            afterReturn = line.Return;
            yield return (function, segment, line);
        }
    }
}

static bool StartsFunction(byte[] data, int offset) =>
    offset >= data.Length ||
    (offset + 2 < data.Length && data[offset] == 0x55 && data[offset + 1] == 0x8b) || // push bp; mov bp,sp
    data[offset] == 0xc8 ||                                                           // enter
    (offset + 3 < data.Length && data[offset] == 0x8c && data[offset + 1] == 0xd8);   // mov ax,ds (export stub)

static (int Selector, int Offset) Address(string text)
{
    var parts = text.Split(':');
    return (int.Parse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture), int.Parse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
}

internal sealed record NeSegment(int Selector, byte[] Data, bool IsCode, Dictionary<int, string> Fixups, Dictionary<int, (int, int)> Targets);

internal sealed record Line(int Offset, int End, string Text, (int, int)? Target, int Memory, bool Return);

internal sealed class NeImage
{
    public required List<NeSegment> Segments { get; init; }

    public NeSegment Segment(int selector) => Segments.First(s => s.Selector == selector);

    private static byte[] Expand(byte[] packed)
    {
        var result = new List<byte>();
        for (var at = 0; at + 4 <= packed.Length;)
        {
            int repeat = BitConverter.ToUInt16(packed, at), length = BitConverter.ToUInt16(packed, at + 2);
            for (var i = 0; i < repeat; i++)
            {
                result.AddRange(packed.AsSpan(at + 4, length));
            }

            at += 4 + length;
        }

        return [.. result];
    }

    public static NeImage Load(byte[] file)
    {
        // The game's NE header sits at 0x100.
        int ne = BitConverter.ToUInt16(file, 0x3c);
        if (ne <= 0 || ne + 2 > file.Length || file[ne] != (byte)'N' || file[ne + 1] != (byte)'E')
        {
            ne = 0x100;
        }

        int U16(int o) => BitConverter.ToUInt16(file, o);
        int count = U16(ne + 0x1c), table = ne + U16(ne + 0x22), shift = U16(ne + 0x32);
        int moduleTable = ne + U16(ne + 0x28), importNames = ne + U16(ne + 0x2a), modules = U16(ne + 0x1e);
        string Name(int o) => System.Text.Encoding.ASCII.GetString(file, o + 1, file[o]);
        var names = Enumerable.Range(0, modules).Select(i => Name(importNames + U16(moduleTable + (2 * i)))).ToList();

        var segments = new List<NeSegment>();
        for (var i = 0; i < count; i++)
        {
            var entry = table + (8 * i);
            int offset = U16(entry) << shift, length = U16(entry + 2), flags = U16(entry + 4);
            if (offset != 0 && length == 0)
            {
                length = 0x10000;
            }

            var data = offset == 0 ? [] : file.AsSpan(offset, length).ToArray();
            var records = offset + length;
            if ((flags & 0x08) != 0)
            {
                // Iterated segment: the file holds (repeat count, length, bytes) records. Ghidra shows the packed
                // bytes, so initial values of the data segment can only be read after expanding them here.
                data = Expand(data);
            }

            var fixups = new Dictionary<int, string>();
            var targets = new Dictionary<int, (int, int)>();
            if ((flags & 0x100) != 0 && offset != 0)
            {
                for (var r = 0; r < U16(records); r++)
                {
                    var rec = records + 2 + (8 * r);
                    int sourceType = file[rec], kind = file[rec + 1], source = U16(rec + 2), a = U16(rec + 4), b = U16(rec + 6);
                    for (var guard = 0; source != 0xffff && source + 1 < data.Length && guard < 4000; guard++)
                    {
                        var next = BitConverter.ToUInt16(data, source);
                        if ((kind & 3) == 0 && (a & 0xff) != 0xff)
                        {
                            var selector = 0x1000 + (8 * ((a & 0xff) - 1));
                            if (sourceType == 3)
                            {
                                fixups[source] = $"{selector:x4}:{b:x4}";
                                targets[source] = (selector, b);
                            }
                            else
                            {
                                fixups[source] = $"seg {selector:x4}";
                            }
                        }
                        else if ((kind & 3) == 1)
                        {
                            fixups[source] = $"{names[a - 1]}.{b}";
                        }
                        else if ((kind & 3) == 2)
                        {
                            fixups[source] = $"{names[a - 1]}.{Name(importNames + b)}";
                        }

                        if ((kind & 4) != 0)
                        {
                            break;
                        }

                        source = next;
                    }
                }
            }

            segments.Add(new NeSegment(0x1000 + (8 * i), data, (flags & 1) == 0, fixups, targets));
        }

        return new NeImage { Segments = segments };
    }

    public static IEnumerable<Line> Disassemble(NeSegment segment, int start, int end)
    {
        var reader = new ByteArrayCodeReader(segment.Data, start, segment.Data.Length - start);
        var decoder = Decoder.Create(16, reader);
        decoder.IP = (ulong)start;
        var formatter = new NasmFormatter();
        var output = new StringOutput();
        var position = start;
        while (position < end && reader.CanReadByte)
        {
            decoder.Decode(out var instruction);
            formatter.Format(instruction, output);
            var text = output.ToStringAndReset();
            (int, int)? target = null;
            for (var i = position; i < position + instruction.Length; i++)
            {
                if (segment.Fixups.TryGetValue(i, out var fix))
                {
                    text += $"    ; -> {fix}";
                    if (segment.Targets.TryGetValue(i, out var t))
                    {
                        target = t;
                    }
                }
            }

            if (instruction.FlowControl == FlowControl.Call && instruction.Op0Kind == OpKind.NearBranch16)
            {
                target = (segment.Selector, instruction.NearBranch16);
            }

            var memory = -1;
            for (var i = 0; i < instruction.OpCount; i++)
            {
                if (instruction.GetOpKind(i) == OpKind.Memory && instruction.MemoryDisplSize == 2 && instruction.MemoryBase != Register.BP)
                {
                    memory = (int)(instruction.MemoryDisplacement32 & 0xffff);
                }
            }

            var next = position + instruction.Length;
            yield return new Line(position, next, $"{segment.Selector:x4}:{position:x4}  {text}", target, memory, instruction.Mnemonic is Mnemonic.Retf or Mnemonic.Ret);
            position = next;
        }
    }
}
