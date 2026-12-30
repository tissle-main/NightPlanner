namespace NightPlanner.Api.Features.ObservationBlocks;

/// <summary>Error codes of the observation block endpoints.</summary>
internal static class ObservationBlockCodes
{
    /// <summary>The block does not exist.</summary>
    public const string NotFound = "observation_block_not_found";

    /// <summary>The target does not exist.</summary>
    public const string TargetNotFound = "target_not_found";

    /// <summary>The predecessor does not exist.</summary>
    public const string PredecessorNotFound = "dependency_predecessor_not_found";

    /// <summary>The number of blocks in a request is out of range.</summary>
    public const string BatchSizeInvalid = "batch_size_invalid";

    /// <summary>A client key is blank or too long.</summary>
    public const string ClientKeyInvalid = "client_key_invalid";

    /// <summary>A client key is used more than once.</summary>
    public const string ClientKeyDuplicate = "client_key_duplicate";

    /// <summary>A dependency refers to a client key that is not in the request.</summary>
    public const string ClientKeyUnknown = "client_key_unknown";

    /// <summary>A dependency does not name exactly one predecessor.</summary>
    public const string DependencyReferenceInvalid = "dependency_reference_invalid";

    /// <summary>The status in the filter is unknown.</summary>
    public const string StatusFilterInvalid = "status_filter_invalid";

    /// <summary>Sorting by the field is not supported.</summary>
    public const string SortInvalid = "sort_invalid";
}