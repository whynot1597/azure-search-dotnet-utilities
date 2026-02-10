using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using AzureSearchBackupRestoreIndex.Models;

namespace AzureSearchBackupRestoreIndex.Services
{
    /// <summary>
    /// Service for comparing Azure Blob Storage metadata with Azure Search index documents.
    /// Processes documents in batches to handle large datasets efficiently without loading all data into memory.
    /// </summary>
    public class MetadataComparatorService
    {
        private readonly BlobStorageService _blobStorageService;
        private readonly SearchClient _searchClient;
        private const int DefaultBatchSize = 100;

        public MetadataComparatorService(BlobStorageService blobStorageService, SearchClient searchClient)
        {
            _blobStorageService = blobStorageService ?? throw new ArgumentNullException(nameof(blobStorageService));
            _searchClient = searchClient ?? throw new ArgumentNullException(nameof(searchClient));
        }

        /// <summary>
        /// Compares blob metadata from a container with documents in the search index.
        /// Processes documents in batches to avoid loading all data into memory at once.
        /// </summary>
        /// <param name="identifierFieldName">The field name in the index that corresponds to blob name</param>
        /// <param name="batchSize">Number of blobs to process per batch (default: 100)</param>
        /// <param name="fieldsToCompare">Optional list of specific fields to compare. If null, compares all available fields.</param>
        public async Task<ComparisonSummary> CompareMetadataWithIndexAsync(
            string identifierFieldName, 
            int batchSize = DefaultBatchSize,
            List<string>? fieldsToCompare = null)
        {
            var summary = new ComparisonSummary();
            var comparisonTimer = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                Console.WriteLine("\n[MetadataComparatorService] → Starting batched metadata comparison");
                Console.WriteLine("  Identifier field: {0}", identifierFieldName);
                Console.WriteLine("  Batch size: {0:N0} blobs per batch", batchSize);

                Console.WriteLine("\n  [1] Counting total blobs in storage...");
                int totalBlobCount = await _blobStorageService.GetBlobCountAsync();
                summary.TotalBlobs = totalBlobCount;
                Console.WriteLine("  ✓ Total blobs: {0:N0}", totalBlobCount);

                if (totalBlobCount == 0)
                {
                    Console.WriteLine("\n  ⚠ No blobs found in container");
                    comparisonTimer.Stop();
                    summary.Duration = comparisonTimer.Elapsed;
                    return summary;
                }

                Console.WriteLine("\n  [2] Counting total documents in index...");
                int totalDocCount = GetTotalDocumentCount();
                summary.TotalDocuments = totalDocCount;
                Console.WriteLine("  ✓ Total documents: {0:N0}", totalDocCount);

                Console.WriteLine("\n  [3] Starting batched comparison...");
                Console.WriteLine("  Processing {0:N0} blobs in batches of {1:N0}", totalBlobCount, batchSize);

                int processedBlobs = 0;
                int batchNumber = 1;

                // Process blobs in batches
                var batchEnumerator = GetBlobBatchesAsync(batchSize).GetAsyncEnumerator();
                
                while (true)
                {
                    // Start timer BEFORE fetching next batch
                    var batchTimer = System.Diagnostics.Stopwatch.StartNew();
                    
                    // Fetch next batch (timer includes this retrieval time)
                    bool hasMore = await batchEnumerator.MoveNextAsync();
                    if (!hasMore)
                        break;
                    
                    var blobBatch = batchEnumerator.Current;
                    
                    Console.WriteLine("\n   Batch {0}: Processing {1:N0} blobs (overall progress: {2:N0}/{3:N0})", 
                        batchNumber, blobBatch.Count, processedBlobs + blobBatch.Count, totalBlobCount);

                    // Get index documents for this batch
                    var indexDocuments = GetIndexDocumentsForBatch(blobBatch.Select(b => b.Name).ToList(), identifierFieldName);

                    // Compare each blob in this batch
                    foreach (var blob in blobBatch)
                    {
                        var result = CompareBlob(blob, indexDocuments, identifierFieldName, fieldsToCompare);
                        summary.Results.Add(result);

                        switch (result.Status)
                        {
                            case ComparisonStatus.FullMatch:
                                summary.FullMatches++;
                                break;
                            case ComparisonStatus.PartialMatch:
                                summary.PartialMatches++;
                                break;
                            case ComparisonStatus.MissingInIndex:
                                summary.MissingInIndex++;
                                break;
                            case ComparisonStatus.Error:
                                summary.Errors++;
                                break;
                        }
                    }

                    processedBlobs += blobBatch.Count;
                    batchTimer.Stop();

                    Console.WriteLine("     • Batch completed in {0:F2}s", batchTimer.Elapsed.TotalSeconds);
                    Console.WriteLine("     • Progress: {0:P1} complete", (double)processedBlobs / totalBlobCount);

                    // Clear batch data from memory
                    blobBatch.Clear();
                    indexDocuments.Clear();

                    batchNumber++;
                }
                
                await batchEnumerator.DisposeAsync();
                
                comparisonTimer.Stop();
                summary.Duration = comparisonTimer.Elapsed;

                Console.WriteLine("\n  [3] Comparison complete");
            }
            catch (Exception ex)
            {
                Console.WriteLine("\n  ✗ Comparison failed: {0}", ex.Message);
                comparisonTimer.Stop();
                summary.Duration = comparisonTimer.Elapsed;
            }

            return summary;
        }

        /// <summary>
        /// Retrieves blobs in batches from storage.
        /// </summary>
        private async IAsyncEnumerable<List<BlobMetadata>> GetBlobBatchesAsync(int batchSize)
        {
            var batch = new List<BlobMetadata>();

            await foreach (var blob in _blobStorageService.GetBlobsAsStreamAsync())
            {
                batch.Add(blob);

                if (batch.Count >= batchSize)
                {
                    yield return batch;
                    batch = new List<BlobMetadata>();
                }
            }

            // Return remaining blobs
            if (batch.Count > 0)
            {
                yield return batch;
            }
        }

        /// <summary>
        /// Retrieves index documents that match the blob names in the current batch.
        /// </summary>
        private List<SearchDocument> GetIndexDocumentsForBatch(List<string> blobNames, string identifierFieldName)
        {
            var documents = new List<SearchDocument>();

            // Build a filter to get only documents matching blob names in this batch
            // For very large batches, split into sub-batches to avoid filter length limits
            int subBatchSize = 50; // 50 blobs per filter query

            for (int i = 0; i < blobNames.Count; i += subBatchSize)
            {
                var subBatch = blobNames.Skip(i).Take(subBatchSize).ToList();
                var filterParts = subBatch.Select(name => $"{identifierFieldName} eq '{EscapeFilterValue(name)}'").ToList();
                string filter = string.Join(" or ", filterParts);

                try
                {
                    var searchOptions = new SearchOptions
                    {
                        Filter = filter,
                        Size = 1000,
                        IncludeTotalCount = false
                    };

                    SearchResults<SearchDocument> response = _searchClient.Search<SearchDocument>("*", searchOptions);
                    documents.AddRange(response.GetResults().Select(r => r.Document));
                }
                catch (Exception ex)
                {
                    Console.WriteLine("     ⚠ Warning: Could not retrieve documents for batch: {0}", ex.Message);
                }
            }

            return documents;
        }

        /// <summary>
        /// Gets the total count of documents in the index.
        /// </summary>
        private int GetTotalDocumentCount()
        {
            try
            {
                var searchOptions = new SearchOptions
                {
                    SearchMode = SearchMode.All,
                    IncludeTotalCount = true,
                    Size = 1
                };

                SearchResults<SearchDocument> response = _searchClient.Search<SearchDocument>("*", searchOptions);
                return Convert.ToInt32(response.TotalCount ?? 0);
            }
            catch (Exception ex)
            {
                Console.WriteLine("  Warning: Could not retrieve document count: {0}", ex.Message);
                return -1;
            }
        }

        /// <summary>
        /// Compares a single blob's metadata with its corresponding index document.
        /// </summary>
        private ComparisonResult CompareBlob(BlobMetadata blob, List<SearchDocument> indexDocuments, 
            string identifierFieldName, List<string>? fieldsToCompare)
        {
            var result = new ComparisonResult
            {
                BlobName = blob.Name
            };

            try
            {
                // Try to find matching document in index by identifier field
                var matchingDoc = indexDocuments.FirstOrDefault(doc =>
                    doc.ContainsKey(identifierFieldName) &&
                    doc[identifierFieldName]?.ToString() == blob.Name);

                if (matchingDoc == null)
                {
                    result.Status = ComparisonStatus.MissingInIndex;
                    result.ErrorMessage = $"No matching document found in index for blob '{blob.Name}'";
                    return result;
                }

                result.IndexDocumentId = matchingDoc.ContainsKey("@search.score") ? 
                    matchingDoc["@search.score"]?.ToString() : "Unknown";

                var blobMetadataDict = blob.GetAllMetadataAsObject();
                var fieldsToCheck = fieldsToCompare ?? blobMetadataDict.Keys.ToList();

                bool hasMismatches = false;

                // Fields to exclude from comparison
                var excludedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "metadata_storage_last_modified",
                    "metadata_storage_content_type",
                    "metadata_storage_size"
                };

                // Track which fields we've already compared
                var comparedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // Phase 1: Check blob metadata fields against index
                foreach (var fieldName in fieldsToCheck)
                {
                    // Skip excluded fields
                    if (excludedFields.Contains(fieldName))
                        continue;

                    if (!blobMetadataDict.ContainsKey(fieldName))
                        continue;

                    comparedFields.Add(fieldName);
                    var blobValue = blobMetadataDict[fieldName];

                    if (!matchingDoc.ContainsKey(fieldName))
                    {
                        // If blob value is null, don't report as mismatch
                        // (null values don't need to exist in the other system)
                        if (blobValue == null)
                            continue;

                        // Metadata field missing from index
                        hasMismatches = true;
                        result.Mismatches.Add(new FieldMismatch
                        {
                            FieldName = fieldName,
                            BlobValue = blobValue,
                            IndexValue = null
                        });
                        continue;
                    }

                    var indexValue = matchingDoc[fieldName];

                    // If both values are null, don't compare
                    if (blobValue == null && indexValue == null)
                        continue;
                    
                    if (!ValuesMatch(blobValue, indexValue))
                    {
                        // Field value mismatch
                        hasMismatches = true;
                        result.Mismatches.Add(new FieldMismatch
                        {
                            FieldName = fieldName,
                            BlobValue = blobValue,
                            IndexValue = indexValue
                        });
                    }
                }

                // Phase 2: Check index fields that don't exist in blob metadata
                // Exclude system fields (starting with @) and the identifier field
                var systemFieldPattern = new[] { "@search", "@odata", "id" };
                
                foreach (var kvp in matchingDoc)
                {
                    var fieldName = kvp.Key;
                    var indexValue = kvp.Value;

                    // Skip system fields, already compared fields, identifier field, and excluded fields
                    if (systemFieldPattern.Any(pattern => fieldName.StartsWith(pattern)) ||
                        comparedFields.Contains(fieldName) ||
                        excludedFields.Contains(fieldName) ||
                        fieldName.Equals(identifierFieldName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // If this index field wasn't in our fieldsToCheck list, check it
                    if (!blobMetadataDict.ContainsKey(fieldName))
                    {
                        // If index value is null, don't report as mismatch
                        // (null values don't need to exist in the other system)
                        if (indexValue == null)
                            continue;

                        // Index field missing from metadata
                        hasMismatches = true;
                        result.Mismatches.Add(new FieldMismatch
                        {
                            FieldName = fieldName,
                            BlobValue = null,
                            IndexValue = indexValue
                        });
                    }
                }

                result.Status = hasMismatches ? ComparisonStatus.PartialMatch : ComparisonStatus.FullMatch;
            }
            catch (Exception ex)
            {
                result.Status = ComparisonStatus.Error;
                result.ErrorMessage = ex.Message;
            }

            return result;
        }

        /// <summary>
        /// Determines if two values should be considered equal for comparison.
        /// Handles type conversions and formatting differences.
        /// </summary>
        private bool ValuesMatch(object? blobValue, object? indexValue)
        {
            if (blobValue == null && indexValue == null)
                return true;

            if (blobValue == null || indexValue == null)
                return false;

            // Try direct equality
            if (blobValue.Equals(indexValue))
                return true;

            // Try string comparison
            var blobStr = blobValue.ToString();
            var indexStr = indexValue.ToString();

            if (blobStr != null && indexStr != null && 
                blobStr.Equals(indexStr, StringComparison.OrdinalIgnoreCase))
                return true;

            // Try numeric comparison
            if (blobStr != null && indexStr != null &&
                long.TryParse(blobStr, out var blobLong) && 
                long.TryParse(indexStr, out var indexLong))
            {
                return blobLong == indexLong;
            }

            // Try date comparison (with tolerance for timestamp differences)
            if (blobStr != null && indexStr != null &&
                DateTimeOffset.TryParse(blobStr, out var blobDate) &&
                DateTimeOffset.TryParse(indexStr, out var indexDate))
            {
                var timeDifference = Math.Abs((blobDate - indexDate).TotalSeconds);
                return timeDifference < 1; // Allow 1 second tolerance
            }

            return false;
        }

        private static string EscapeFilterValue(string value)
        {
            return value.Replace("'", "''");
        }
    }
}
