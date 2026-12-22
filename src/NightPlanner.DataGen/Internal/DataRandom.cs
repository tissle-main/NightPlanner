namespace NightPlanner.DataGen.Internal;

internal sealed class DataRandom(ulong seed, string stream)
{
    #region Static
    private static ulong Hash(string value)
    {
        //FNV-1a: string.GetHashCode differs between processes.
        ulong hash = 14695981039346656037UL;
        foreach(char character in value)
        {
            hash = unchecked((hash ^ character) * 1099511628211UL);
        }
        return hash;
    }
    #endregion

    #region Instance
    private ulong state = unchecked(seed * 0x9E3779B97F4A7C15UL) ^ Hash(stream);

    private ulong NextValue()
    {
        unchecked
        {
            this.state += 0x9E3779B97F4A7C15UL;
            ulong value = this.state;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }
    public int Next(int count)
    {
        return (int)(NextValue() % (ulong)count);
    }
    public int Between(int min, int max)
    {
        return min + Next(max - min + 1);
    }
    public bool Chance(int percent)
    {
        return Next(100) < percent;
    }
    public T Pick<T>(IReadOnlyList<T> items)
    {
        return items[Next(items.Count)];
    }
    public Guid NextGuid()
    {
        Span<byte> bytes = stackalloc byte[16];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(bytes, NextValue());
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(bytes[8..], NextValue());
        return new Guid(bytes);
    }
    #endregion
}