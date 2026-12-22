using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Targets;

public sealed class Target(string name, double rightAscensionDeg, double declinationDeg)
{
    #region Static
    public const double FullCircleDeg = 360d;
    public const double MinDeclinationDeg = -90d;
    public const double MaxDeclinationDeg = 90d;

    private static double RequireRightAscension(double value)
    {
        if(!IsFullCircleAngle(value))
        {
            throw new DomainException(ErrorCodes.TargetRightAscensionInvalid, "Right ascension must be in [0, 360) degrees.");
        }
        return value;

        static bool IsFullCircleAngle(double value)
        {
            return value >= 0d && value < FullCircleDeg;
        }
    }
    #endregion

    #region Instance
    public int Id { get; internal init; }
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.TargetNameInvalid, "Target name");
    public double RightAscensionDeg { get; private set; } = RequireRightAscension(rightAscensionDeg);
    public double DeclinationDeg { get; private set; } = Guard.InRange(
        value: declinationDeg,
        min: MinDeclinationDeg,
        max: MaxDeclinationDeg,
        code: ErrorCodes.TargetDeclinationInvalid,
        name: "Declination"
    );
    #endregion
}