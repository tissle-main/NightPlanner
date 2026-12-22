using Microsoft.Extensions.Logging;

namespace NightPlanner.Api.IntegrationTests.Fakes;

internal sealed record LogEntry(LogLevel Level, string Message, string? TraceId);