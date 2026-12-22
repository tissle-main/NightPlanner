namespace NightPlanner.Api.Features.ObservationBlocks;

internal static class ObservationBlockCodes
{
    public const string NotFound = "observation_block_not_found";
    public const string TargetNotFound = "target_not_found";
    public const string PredecessorNotFound = "dependency_predecessor_not_found";
    public const string BatchSizeInvalid = "batch_size_invalid";
    public const string ClientKeyInvalid = "client_key_invalid";
    public const string ClientKeyDuplicate = "client_key_duplicate";
    public const string ClientKeyUnknown = "client_key_unknown";
    public const string DependencyReferenceInvalid = "dependency_reference_invalid";
    public const string StatusFilterInvalid = "status_filter_invalid";
    public const string SortInvalid = "sort_invalid";
}