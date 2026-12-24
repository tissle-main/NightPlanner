namespace NightPlanner.Domain.Nights;

public sealed record NightRange(DateOnly First, DateOnly Last)
{
    public bool Contains(DateOnly night)
    {
        return First <= night && night <= Last;
    }
}