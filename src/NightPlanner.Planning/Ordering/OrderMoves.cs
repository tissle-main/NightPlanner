namespace NightPlanner.Planning.Ordering;

/// <summary>Small changes of an order that a local search can try.</summary>
internal static class OrderMoves
{
    /// <summary>Largest number of neighbouring items moved together.</summary>
    private const int MaxSegment = 3;

    /// <summary>Moves a segment to another position.</summary>
    /// <param name="order">Positions of the assignments in the order of observation.</param>
    /// <param name="from">Position of the first item of the segment.</param>
    /// <param name="length">Number of items in the segment.</param>
    /// <param name="to">New position of the segment among the remaining items.</param>
    /// <returns>The new order; the given one does not change.</returns>
    private static int[] Relocate(int[] order, int from, int length, int to)
    {
        List<int> rest = [..order[..from], ..order[(from + length)..]];
        rest.InsertRange(to, order[from..(from + length)]);
        return rest.ToArray();
    }

    /// <summary>Exchanges two items.</summary>
    /// <param name="order">Positions of the assignments in the order of observation.</param>
    /// <param name="first">Position of the first item.</param>
    /// <param name="second">Position of the second item.</param>
    /// <returns>The new order; the given one does not change.</returns>
    private static int[] Swap(int[] order, int first, int second)
    {
        int[] swapped = order.ToArray();
        (swapped[first], swapped[second]) = (order[second], order[first]);
        return swapped;
    }

    /// <summary>Reverses the items between two positions, both inclusive.</summary>
    /// <param name="order">Positions of the assignments in the order of observation.</param>
    /// <param name="first">Position of the first item of the segment.</param>
    /// <param name="last">Position of the last item of the segment.</param>
    /// <returns>The new order; the given one does not change.</returns>
    private static int[] Reverse(int[] order, int first, int last)
    {
        int[] reversed = order.ToArray();
        Array.Reverse(reversed, first, last - first + 1);
        return reversed;
    }

    /// <summary>Returns all the orders that differ from the given one by a single move.</summary>
    /// <param name="order">Positions of the assignments in the order of observation.</param>
    /// <returns>All the orders that differ from the given one by a single move.</returns>
    public static IEnumerable<int[]> From(int[] order)
    {
        int longest = Math.Min(MaxSegment, order.Length - 1);
        for(int length = 1; length <= longest; length++)
        {
            int lastStart = order.Length - length;
            for(int from = 0; from <= lastStart; from++)
            {
                for(int to = 0; to <= lastStart; to++)
                {
                    if(to != from)
                    {
                        yield return Relocate(order, from, length, to);
                    }
                }
            }
        }
        for(int first = 0; first < order.Length; first++)
        {
            for(int second = first + 1; second < order.Length; second++)
            {
                yield return Swap(order, first, second);
                yield return Reverse(order, first, second);
            }
        }
    }
}