namespace NightPlanner.DataGen.Internal;

/// <summary>Random numbers that are the same on every platform and runtime version.</summary>
/// <param name="seed">Number that determines the generated values.</param>
/// <param name="stream">Name of the sequence; different names give independent values for the same seed.</param>
/// <remarks>Every kind of data has a stream of its own, so a change of one does not affect the others.</remarks>
internal sealed class DataRandom(ulong seed, string stream)
{
    #region Static
    /// <summary>Returns a hash of the stream name that is the same in every process.</summary>
    /// <param name="value">Text to hash.</param>
    /// <returns>A hash of the stream name that is the same in every process.</returns>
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
    /// <summary>Current state of the generator.</summary>
    private ulong state = unchecked(seed * 0x9E3779B97F4A7C15UL) ^ Hash(stream);

    /// <summary>Returns the next 64 random bits.</summary>
    /// <returns>The next 64 random bits.</returns>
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

    /// <summary>Returns a number from zero up to the count, exclusive.</summary>
    /// <param name="count">Number of possible values.</param>
    /// <returns>A number from zero up to the count, exclusive.</returns>
    public int Next(int count)
    {
        return (int)(NextValue() % (ulong)count);
    }

    /// <summary>Returns a number between the bounds, both inclusive.</summary>
    /// <param name="min">Smallest value, inclusive.</param>
    /// <param name="max">Largest value, inclusive.</param>
    /// <returns>A number between the bounds, both inclusive.</returns>
    public int Between(int min, int max)
    {
        return min + Next(max - min + 1);
    }

    /// <summary>Returns true with the given probability, in percent.</summary>
    /// <param name="percent">Probability, in percent.</param>
    /// <returns><c>true</c> with the given probability; otherwise, <c>false</c>.</returns>
    public bool Chance(int percent)
    {
        return Next(100) < percent;
    }

    /// <summary>Returns a random item of the list.</summary>
    /// <typeparam name="T">Type of the items.</typeparam>
    /// <param name="items">Items to choose from.</param>
    /// <returns>A random item of the list.</returns>
    public T Pick<T>(IReadOnlyList<T> items)
    {
        return items[Next(items.Count)];
    }

    /// <summary>Returns a random identifier.</summary>
    /// <returns>A random identifier.</returns>
    public Guid NextGuid()
    {
        Span<byte> bytes = stackalloc byte[16];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(bytes, NextValue());
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(bytes[8..], NextValue());
        return new Guid(bytes);
    }
    #endregion
}