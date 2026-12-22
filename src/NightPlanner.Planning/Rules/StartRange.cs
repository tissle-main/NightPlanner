namespace NightPlanner.Planning.Rules;

internal readonly record struct StartRange(int First, int Last)
{
    public bool Contains(int start)
    {
        return First <= start && start <= Last;
    }
}