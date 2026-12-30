namespace NightPlanner.Api.Jobs;

/// <summary>Stops a running job whose cancellation was requested.</summary>
internal sealed class JobCancelledException() : Exception("The job was cancelled at the request of a user.");