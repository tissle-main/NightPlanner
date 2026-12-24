namespace NightPlanner.Api.Jobs;

internal sealed class JobCancelledException() : Exception("The job was cancelled at the request of a user.");