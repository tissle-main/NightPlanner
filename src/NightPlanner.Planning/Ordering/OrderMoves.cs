namespace NightPlanner.Planning.Ordering;

internal static class OrderMoves
{
    private const int MaxSegment = 3;

    private static int[] Relocate(int[] order, int from, int length, int to)
    {
        List<int> rest = [..order[..from], ..order[(from + length)..]];
        rest.InsertRange(to, order[from..(from + length)]);
        return rest.ToArray();
    }
    private static int[] Swap(int[] order, int first, int second)
    {
        int[] swapped = order.ToArray();
        (swapped[first], swapped[second]) = (order[second], order[first]);
        return swapped;
    }
    private static int[] Reverse(int[] order, int first, int last)
    {
        int[] reversed = order.ToArray();
        Array.Reverse(reversed, first, last - first + 1);
        return reversed;
    }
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