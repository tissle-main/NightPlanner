using System.Runtime.CompilerServices;
using System.Text.Json;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports.Run;

/// <summary>Reads records from a JSON array or from NDJSON.</summary>
internal static class ImportFileReader
{
    /// <summary>Returns the first significant byte of the file, or null when there is none.</summary>
    /// <param name="file">Content of the file.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The first significant byte of the file, or null when there is none.</returns>
    private static async Task<byte?> FindFirstByteAsync(Stream file, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[4096];
        int read = 0;
        while(await ReadNextAsync())
        {
            foreach(byte value in buffer.AsSpan(0, read))
            {
                //White space of JSON and the bytes of the UTF-8 byte order mark.
                if(IsContent(value))
                {
                    return value;
                }
            }
        }
        return null;

        async Task<bool> ReadNextAsync()
        {
            read = await file.ReadAsync(buffer, cancellationToken);
            return read > 0;
        }

        static bool IsContent(byte value)
        {
            return value is not ((byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or 0xEF or 0xBB or 0xBF);
        }
    }

    /// <summary>Reads the records one by one without loading the whole file.</summary>
    /// <param name="file">Content of the file.</param>
    /// <param name="options">Settings for reading JSON.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The records in the order of the file.</returns>
    public static async IAsyncEnumerable<ImportRecord> ReadAsync(
        Stream file,
        JsonSerializerOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        //The first character tells an array from NDJSON more reliably than the content type, which clients often leave at its default.
        byte? first = await FindFirstByteAsync(file, cancellationToken);
        if(first is null)
        {
            yield break;
        }
        file.Position = 0;
        int index = 0;
        IAsyncEnumerable<ImportedRecord?> items = JsonSerializer.DeserializeAsyncEnumerable<ImportedRecord>(
            utf8Json: file,
            topLevelValues: first != (byte)'[',
            options: options,
            cancellationToken: cancellationToken
        );
        await foreach(ImportedRecord? item in items)
        {
            yield return ImportedRecord.ToRecord(item, index++);
        }
    }
}