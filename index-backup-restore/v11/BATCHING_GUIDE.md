# Batched Metadata Comparison - Implementation Guide

## Overview

The metadata comparison feature now supports **batched processing** to efficiently handle millions of blobs and documents without overwhelming your local machine's memory. Data is processed in configurable batches, with automatic cleanup after each batch.

## Key Improvements for Large Datasets

### 1. **Memory-Efficient Processing**
- Blobs are retrieved and processed in batches (default: 100 per batch)
- Documents from the search index are fetched only for the current batch
- Previous batch data is explicitly garbage collected between iterations
- No need to load entire datasets into memory

### 2. **Automatic Cleanup**
After processing each batch:
- Blob metadata for the batch is cleared from memory
- Cached index documents are cleared from memory
- Garbage collection is triggered (`GC.Collect()`)
- Progress is displayed before moving to the next batch

### 3. **Scalability**
- Designed for millions of documents
- Stream-based blob enumeration
- Batch-aware index document retrieval
- Minimal memory footprint regardless of total data size

## Configuration

### appsettings.json

```json
{
  "ComparisonBatchSize": 100
}
```

**ComparisonBatchSize** (optional, default: 100)
- Number of blobs to process per batch
- Adjust based on your available memory:
  - **Smaller batches** (25-50): Lower memory usage, more batches
  - **Medium batches** (75-150): Balanced approach
  - **Larger batches** (200+): Faster processing, higher memory usage

### Recommended Batch Sizes

| Available Memory | Batch Size | Notes |
|---|---|---|
| 2GB | 25-50 | Small batches, frequent cleanup |
| 4GB | 50-100 | Moderate batches, good balance |
| 8GB+ | 100-200 | Larger batches, faster processing |
| 16GB+ | 200-500 | Very large batches, optimal speed |

## How Batching Works

```
Start Comparison
    ↓
Get total blob count (lightweight)
Get total document count
    ↓
Loop: Process Batches
    ├─ Load Batch N blobs (with metadata)
    │   └─ Retrieve blob metadata from Azure Storage
    ├─ Load matching documents from Search Index
    │   └─ Query index for documents matching blob names
    ├─ Compare each blob ↔ document
    │   └─ Record matches, mismatches, missing docs
    ├─ Clear batch from memory
    │   ├─ Clear blob list
    │   ├─ Clear document list
    │   └─ Force garbage collection
    ├─ Display progress and batch statistics
    └─ Repeat with next batch
        ↓
Finalize and Report Results
```

## Processing Details

### Blob Retrieval (Stream-based)
```csharp
await foreach (var blobBatch in GetBlobBatchesAsync(batchSize))
{
    // Process batch
    // Clear from memory
}
```

### Document Retrieval (Batch-aware Filtering)
For each batch of blobs:
1. Extract blob names from current batch
2. Build OData filter with blob names (split into sub-batches of 50)
3. Query index: `(name eq 'blob1') or (name eq 'blob2') or ...`
4. Return only matching documents
5. Compare with blobs from current batch

### Memory Cleanup
```csharp
blobBatch.Clear();
indexDocuments.Clear();
GC.Collect();
GC.WaitForPendingFinalizers();
```

This ensures previous batch data is completely removed before loading the next batch.

## Performance Metrics

For each batch, the tool displays:
- Batch number
- Number of blobs in current batch
- Overall progress percentage
- Processing time for the batch
- Throughput (blobs per second)

Example output:
```
Batch 1: Processing 100 blobs (overall progress: 100/1,000,000)
  • Batch completed in 12.34s
  • Progress: 0.0% complete

Batch 2: Processing 100 blobs (overall progress: 200/1,000,000)
  • Batch completed in 11.87s
  • Progress: 0.0% complete
```

## Handling Very Large Datasets

### For 10M+ Blobs

1. **Reduce batch size** to 50-75
2. **Increase available memory** or use 64-bit system
3. **Schedule during off-peak hours**
4. **Monitor memory usage** while running

### Estimated Processing Times

| Total Blobs | Batch Size | Est. Time | Notes |
|---|---|---|---|
| 1M | 100 | 2-4 hours | ~250-500 blobs/sec |
| 10M | 75 | 6-12 hours | Network latency included |
| 100M | 50 | 2-3 days | May need to split |

Times are estimates and depend on:
- Network latency to Azure
- Blob metadata complexity
- Search index response time
- Local machine performance

## Example: Processing 1 Million Blobs

### Configuration
```json
{
  "ComparisonBatchSize": 100,
  "BlobStorageConnectionString": "...",
  "BlobContainerName": "my-container",
  "ComparisonIndexName": "my-index",
  "ComparisonIndexIdentifierField": "file_name"
}
```

### Execution
```
Batched Blob Metadata vs Search Index Comparison
(Memory-efficient processing for millions of documents)

[1/3] Initializing blob storage service...
  ✓ Blob storage service initialized

[2/3] Initializing metadata comparator...
  ✓ Metadata comparator initialized
      Batch size: 100 blobs per batch

[3/3] Starting batched metadata comparison...
  Identifier field: file_name
  Batch size: 100 blobs per batch

  [1] Counting total blobs in storage...
  ✓ Total blobs: 1,000,000

  [2] Counting total documents in index...
  ✓ Total documents: 1,000,000

  [3] Starting batched comparison...
  Processing 1,000,000 blobs in batches of 100
  
   Batch 1: Processing 100 blobs (overall progress: 100/1,000,000)
     • Batch completed in 12.34s
     • Progress: 0.0% complete
   
   Batch 2: Processing 100 blobs (overall progress: 200/1,000,000)
     • Batch completed in 11.87s
     • Progress: 0.0% complete

   ...

  [3] Comparison complete
```

## Advanced Usage

### Custom Batch Processing

To integrate batching into your code:

```csharp
var blobStorageService = new BlobStorageService(connectionString, containerName);
var comparator = new MetadataComparatorService(blobStorageService, searchClient);

// Process with custom batch size
var summary = await comparator.CompareMetadataWithIndexAsync(
    identifierFieldName: "file_name",
    batchSize: 50,                  // Process 50 blobs per batch
    fieldsToCompare: new List<string> { "Size", "LastModified" }
);
```

### Monitoring During Processing

The comparison service provides:
- **Total blobs**: Number of files in the container
- **Total documents**: Number of documents in the index
- **Batch progress**: Current batch number and overall percentage
- **Performance metrics**: Time per batch and estimated total time
- **Memory management**: Automatic cleanup between batches

## Troubleshooting

### OutOfMemoryException
**Problem**: Tool crashes with memory error

**Solution**:
- Reduce `ComparisonBatchSize` (e.g., 50 → 25)
- Close other applications
- Increase available memory
- Process dataset in multiple runs with filters

### Slow Processing
**Problem**: Very slow progress, takes too long

**Solution**:
- Increase `ComparisonBatchSize` (if memory allows)
- Check network connectivity to Azure
- Verify index query performance
- Run during off-peak hours for Azure services

### Missing Blobs in Report
**Problem**: Some blobs aren't being compared

**Solution**:
- Verify `ComparisonIndexIdentifierField` matches blob names
- Check if documents exist in the index
- Ensure blob names don't contain special characters
- Verify index query filter syntax

### Index Query Failures
**Problem**: "Could not retrieve documents for batch"

**Solution**:
- Check index name configuration
- Verify credentials have read access
- Ensure identifier field exists in index
- Reduce batch size to reduce filter size

## Best Practices

1. **Start with test data**: Run comparison on small dataset first
2. **Monitor progress**: Watch console output for issues
3. **Adjust batch size**: Start with 100, adjust based on performance
4. **Schedule runs**: Process large datasets during off-peak hours
5. **Backup configuration**: Keep appsettings.json backed up
6. **Capture output**: Redirect console output to file for logging

## Next Steps

- **Run first comparison**: Start with small dataset (1,000-10,000 blobs)
- **Monitor metrics**: Check batch processing time
- **Optimize batch size**: Adjust for your environment
- **Automate**: Schedule regular comparison runs
- **Act on results**: Use mismatch reports to fix data issues
