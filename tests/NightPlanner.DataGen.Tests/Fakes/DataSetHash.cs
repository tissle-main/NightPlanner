using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Tests.Fakes;

internal static class DataSetHash
{
    public static string Of(DataSet data)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(Site site in data.Sites)
        {
            Add($"site|{site.Id}|{site.Name}|{site.TimeZoneId}");
        }
        foreach(Telescope t in data.Telescopes)
        {
            Add($"telescope|{t.Id}|{t.SiteId}|{t.Name}|{t.ChangeOverMinutes}|{t.SlewRateDegPerMin}|{t.SettleMinutes}|{t.Ports}");
        }
        foreach(Instrument i in data.Instruments)
        {
            string telescopes = string.Join(',', i.Compatibilities.Select(c => c.TelescopeId));
            Add($"instrument|{i.Id}|{i.SiteId}|{i.Name}|{string.Join(',', i.Capabilities)}|{telescopes}");
        }
        foreach(Target t in data.Targets)
        {
            Add($"target|{t.Id}|{t.Name}|{t.RightAscensionDeg}|{t.DeclinationDeg}");
        }
        foreach(ScienceProgram p in data.Programs)
        {
            Add($"program|{p.Id}|{p.Name}|{p.Category}|{p.PrincipalInvestigatorId}|{p.AllocatedMinutes}|{p.UsedMinutes}|{p.ReservedMinutes}");
        }
        foreach(Night n in data.Nights)
        {
            string installations = string.Join(',', n.Installations.Select(x => $"{x.TelescopeId}:{x.InstrumentId}"));
            Add($"night|{n.Id}|{n.SiteId}|{n.Date:O}|{n.Start:O}|{n.End:O}|{installations}");
        }
        foreach(VisibilityWindow w in data.VisibilityWindows)
        {
            Add($"window|{w.TargetId}|{w.NightId}|{w.Start:O}|{w.End:O}");
        }
        foreach(WeatherForecastHour w in data.WeatherForecastHours)
        {
            Add($"weather|{w.SiteId}|{w.Start:O}|{w.CloudCover}|{w.Seeing}|{w.Humidity}|{w.WindSpeed}");
        }
        foreach(MoonHour m in data.MoonHours)
        {
            Add($"moon|{m.SiteId}|{m.Start:O}|{m.IsUp}|{m.Illumination}|{m.RightAscensionDeg}|{m.DeclinationDeg}");
        }
        foreach(MaintenanceWindow w in data.MaintenanceWindows)
        {
            Add($"maintenance|{w.TelescopeId}|{w.Start:O}|{w.End:O}");
        }
        foreach(CadenceSeries s in data.Series)
        {
            Add($"series|{s.Id}|{s.ProgramId}|{s.InstanceCount}|{s.PeriodNights}|{s.ToleranceNights}|{s.AnchorNight:O}|{s.Status}");
        }
        foreach(ObservationBlock o in data.ObservationBlocks)
        {
            string capabilities = string.Join(',', o.RequiredCapabilities);
            string limits = FormattableString.Invariant($"{o.MaxCloudCover}|{o.MaxSeeing}|{o.EarliestStart:O}|{o.LatestStart:O}");
            string progress = FormattableString.Invariant($"{o.SubmittedAt:O}|{o.Status}|{o.StartedAt:O}|{o.CompletedAt:O}");
            string dependencies = string.Join(',', o.Dependencies.Select(d => $"{d.PredecessorId}:{d.LagMinutes}"));
            Add($"block|{o.Id}|{o.ProgramId}|{o.TargetId}|{o.DurationMinutes}|{capabilities}|{limits}|{progress}|{dependencies}");
            if(HasMoonLimits(o))
            {
                Add($"moon-limits|{o.Id}|{o.MaxMoonIllumination}|{o.MinMoonDistanceDeg}");
            }
            if(o.SeriesId is not null)
            {
                Add($"instance|{o.Id}|{o.SeriesId}|{o.SeriesIndex}|{o.FirstNight:O}|{o.LastNight:O}");
            }
        }
        foreach(NightPlan plan in data.Plans)
        {
            IEnumerable<string> assignments = plan.Assignments.Select(
                a => $"{a.ObservationBlockId}:{a.TelescopeId}:{a.InstrumentId}:{a.Start:O}:{a.End:O}"
            );
            Add($"plan|{plan.Id}|{plan.NightId}|{plan.Status}|{plan.CreatedAt:O}|{string.Join(',', assignments)}");
        }
        foreach(PlanVersion version in data.PlanVersions)
        {
            IEnumerable<string> assignments = version.Assignments.Select(
                a => $"{a.ObservationBlockId}:{a.TelescopeId}:{a.InstrumentId}:{a.Start:O}:{a.End:O}"
            );
            Add($"version|{version.PlanId}|{version.Number}|{version.Cause}|{version.CreatedAt:O}|{string.Join(',', assignments)}");
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());

        void Add(FormattableString line)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(line.ToString(CultureInfo.InvariantCulture) + "\n"));
        }

        static bool HasMoonLimits(ObservationBlock block)
        {
            return block.MaxMoonIllumination is not null || block.MinMoonDistanceDeg is not null;
        }
    }
}