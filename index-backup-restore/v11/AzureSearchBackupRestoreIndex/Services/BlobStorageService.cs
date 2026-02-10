using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using AzureSearchBackupRestoreIndex.Models;

namespace AzureSearchBackupRestoreIndex.Services
{
    /// <summary>
    /// Service for interacting with Azure Blob Storage containers.
    /// Supports streaming and batching for efficient memory usage with large datasets.
    /// </summary>
    public class BlobStorageService
    {
        private readonly BlobContainerClient _containerClient;

        public BlobStorageService(string connectionString, string containerName)
        {
            var blobServiceClient = new BlobServiceClient(connectionString);
            _containerClient = blobServiceClient.GetBlobContainerClient(containerName);
        }

        /// <summary>
        /// Retrieves all blobs from the container with their metadata.
        /// </summary>
        [Obsolete("Use GetBlobsAsStreamAsync instead for memory-efficient processing of large datasets")]
        public async Task<List<BlobMetadata>> GetAllBlobMetadataAsync()
        {
            var blobs = new List<BlobMetadata>();

            try
            {
                await foreach (BlobItem blobItem in _containerClient.GetBlobsAsync())
                {
                    var blob = await GetBlobMetadataAsync(blobItem.Name);
                    blobs.Add(blob);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to retrieve blob metadata from container '{_containerClient.Name}'", ex);
            }

            return blobs;
        }

        /// <summary>
        /// Retrieves blobs as a stream, allowing batched processing without loading all data into memory.
        /// This is the recommended approach for large datasets (millions of files).
        /// </summary>
        public async IAsyncEnumerable<BlobMetadata> GetBlobsAsStreamAsync()
        {
            await foreach (BlobItem blobItem in _containerClient.GetBlobsAsync())
            {
                BlobMetadata? blob = null;
                try
                {
                    blob = await GetBlobMetadataAsync(blobItem.Name);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Warning: Failed to retrieve metadata for blob '{blobItem.Name}': {ex.Message}");
                    continue;
                }

                if (blob != null)
                {
                    yield return blob;
                }
            }
        }

        /// <summary>
        /// Gets metadata for a specific blob.
        /// </summary>
        public async Task<BlobMetadata> GetBlobMetadataAsync(string blobName)
        {
            try
            {
                var blobClient = _containerClient.GetBlobClient(blobName);
                var properties = await blobClient.GetPropertiesAsync();

                var metadata = new BlobMetadata
                {
                    Name = blobName,
                    ContainerName = _containerClient.Name,
                    Size = properties.Value.ContentLength,
                    CreatedOn = properties.Value.CreatedOn,
                    LastModified = properties.Value.LastModified,
                    ContentType = properties.Value.ContentType,
                    ETag = properties.Value.ETag.ToString()
                };

                if (properties.Value.Metadata != null)
                {
                    foreach (var kvp in properties.Value.Metadata)
                    {
                        metadata.CustomMetadata[kvp.Key] = kvp.Value;
                    }
                }

                return metadata;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to retrieve metadata for blob '{blobName}'", ex);
            }
        }

        /// <summary>
        /// Gets the count of blobs in the container.
        /// </summary>
        public async Task<int> GetBlobCountAsync()
        {
            try
            {
                int count = 0;
                await foreach (BlobItem _ in _containerClient.GetBlobsAsync())
                {
                    count++;
                }
                return count;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to count blobs in container '{_containerClient.Name}'", ex);
            }
        }
    }
}
