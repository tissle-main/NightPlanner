using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Targets;

public sealed class Target(string name, double rightAscensionDeg, double declinationDeg)
{
    #region Static
    private static double RequireRightAscension(double value)
    {
        if(!IsFullCircleAngle(value))
        {
            throw new DomainException("target_right_ascension_invalid", "Right ascension must be in [0, 360) degrees.");
        }
        return value;

        static bool IsFullCircleAngle(double value)
        {
            return value >= 0d && value < 360d;
        }
    }
    #endregion

    #region Instance
    public int Id { get; private set; }
    public string Name { get; private set; } = Guard.NotBlank(name, "target_name_required", "Target name");
    public double RightAscensionDeg { get; private set; } = RequireRightAscension(rightAscensionDeg);
    public double DeclinationDeg { get; private set; } = Guard.InRange(declinationDeg, -90d, 90d, "target_declination_invalid", "Declination");
    #endregion
}