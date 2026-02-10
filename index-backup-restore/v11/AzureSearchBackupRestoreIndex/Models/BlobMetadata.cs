using System;
using System.Collections.Generic;

namespace AzureSearchBackupRestoreIndex.Models
{
    /// <summary>
    /// Represents metadata from an Azure Blob Storage blob.
    /// </summary>
    public class BlobMetadata
    {
        public string Name { get; set; } = string.Empty;
        public string ContainerName { get; set; } = string.Empty;
        public long Size { get; set; }
        public DateTimeOffset CreatedOn { get; set; }
        public DateTimeOffset LastModified { get; set; }
        public string? ContentType { get; set; }
        public string ETag { get; set; } = string.Empty;
        public Dictionary<string, string> CustomMetadata { get; set; }

        public BlobMetadata()
        {
            CustomMetadata = new Dictionary<string, string>();
        }

        /// <summary>
        /// Gets all metadata as a flattened dictionary for comparison.
        /// </summary>
        public Dictionary<string, object?> GetAllMetadataAsObject()
        {
            var result = new Dictionary<string, object?>();

            foreach (var kvp in CustomMetadata)
            {
                result[kvp.Key] = kvp.Value;
            }

            return result;
        }
    }
}
