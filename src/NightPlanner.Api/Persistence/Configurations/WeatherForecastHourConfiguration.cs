using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class WeatherForecastHourConfiguration : IEntityTypeConfiguration<WeatherForecastHour>
{
    #region IEntityTypeConfiguration<WeatherForecastHour>
    public void Configure(EntityTypeBuilder<WeatherForecastHour> builder)
    {
        builder.ToTable("weather_forecast_hours", table =>
        {
            table.HasCheckConstraint(
                name: "ck_weather_forecast_hours_cloud_cover",
                sql: FormattableString.Invariant($"cloud_cover BETWEEN {Limits.PercentMin} AND {Limits.PercentMax}")
            );
            table.HasCheckConstraint(
                name: "ck_weather_forecast_hours_humidity",
                sql: FormattableString.Invariant($"humidity BETWEEN {Limits.PercentMin} AND {Limits.PercentMax}")
            );
            table.HasCheckConstraint("ck_weather_forecast_hours_seeing", "seeing > 0");
            table.HasCheckConstraint("ck_weather_forecast_hours_wind_speed", "wind_speed >= 0");
        });
        builder.HasKey(f => f.Id);
        builder.Ignore(f => f.Interval);
        builder.Property(f => f.CloudCover).HasPrecision(5, 2);
        builder.Property(f => f.Seeing).HasPrecision(5, 2);
        builder.Property(f => f.Humidity).HasPrecision(5, 2);
        builder.Property(f => f.WindSpeed).HasPrecision(5, 2);
        builder.HasIndex(f => new { f.SiteId, f.Start }).IsUnique();
        builder.HasOne<Site>().WithMany().HasForeignKey(f => f.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}