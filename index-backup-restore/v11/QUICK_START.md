# Quick Start - Batched Metadata Comparison

## 30-Second Setup

### 1. Configure appsettings.json
```json
{
  "BlobStorageConnectionString": "your-connection-string",
  "BlobContainerName": "your-container",
  "ComparisonIndexName": "your-index",
  "ComparisonIndexIdentifierField": "file_name_field",
  "ComparisonBatchSize": 100
}
```

### 2. Run the Tool
```bash
dotnet run
```

### 3. Select Option 2
```
Select option (1-3): 2
```

## What Happens

The tool will:

1. **Count** total blobs in your container (lightweight)
2. **Count** total documents in your index (lightweight)
3. **Process in batches**:
   - Load 100 blobs (configurable)
   - Get matching documents from index
   - Compare them
   - Clear memory
   - Report progress
   - Repeat
4. **Generate report** showing:
   - Full matches
   - Partial matches  
   - Missing from index
   - Errors (if any)

## Configuration Options

### Required
- `BlobStorageConnectionString`: Connection string to blob storage
- `BlobContainerName`: Container name with blobs
- `ComparisonIndexName`: Search index name
- `ComparisonIndexIdentifierField`: Field in index that matches blob names

### Optional
- `ComparisonBatchSize`: (default: 100) - Blobs per batch
- `ComparisonReportPath`: Path to save detailed report

## Batch Size Recommendations

| Your Situation | Batch Size |
|---|---|
| 2GB RAM available | 25-50 |
| 4GB RAM available | 50-100 |
| 8GB RAM available | 100-150 |
| 16GB+ RAM available | 200+ |

## Expected Output

```
════════════════════════════════════════════════════════════════
║ BATCHED BLOB METADATA vs SEARCH INDEX COMPARISON              
║ (Memory-efficient processing for millions of documents)   
════════════════════════════════════════════════════════════════

[1/3] Initializing blob storage service...
  ✓ Blob storage service initialized

[2/3] Initializing metadata comparator...
  ✓ Metadata comparator initialized
      Batch size: 100 blobs per batch

[3/3] Starting batched metadata comparison...
  Identifier field: file_name
  Batch size: 100 blobs per batch

  [1] Counting total blobs in storage...
  ✓ Total blobs: 1,500,000

  [2] Counting total documents in index...
  ✓ Total documents: 1,500,000

  [3] Starting batched comparison...
  Processing 1,500,000 blobs in batches of 100

   Batch 1: Processing 100 blobs (overall progress: 100/1,500,000)
     • Batch completed in 12.34s
     • Progress: 0.0% complete

   Batch 2: Processing 100 blobs (overall progress: 200/1,500,000)
     • Batch completed in 11.87s
     • Progress: 0.0% complete

[RESULTS SECTION]
════════════════════════════════════════════════════════════════
║ METADATA COMPARISON RESULTS                                
════════════════════════════════════════════════════════════════

  OVERVIEW:
  • Total blobs:        1,500,000
  • Total documents:    1,500,000
  • Comparison time:    02:34:15

  RESULTS:
  • Full matches:       1,485,000 (99.0%)
  • Partial matches:    10,000 (0.7%)
  • Missing in index:   5,000 (0.3%)
  • Errors:             0
```

## Understanding Results

- **Full Matches**: Blobs where all metadata fields match the index document
- **Partial Matches**: Blobs where some fields differ from the index
- **Missing in Index**: Blobs that have no corresponding document in the index
- **Errors**: Blobs that couldn't be compared (permission issues, etc.)

## Detailed Report

If you configured `ComparisonReportPath`, a detailed text file is generated showing:
- Each blob's status
- Specific field mismatches
- Before/after values
- Any error messages

## Performance Tips

1. **First run**: Use small batch size (50-100) to establish baseline
2. **Monitor memory**: Task Manager should show stable memory usage
3. **Adjust upward**: If memory stable, increase batch size
4. **Watch network**: Comparison speed depends on Azure latency
5. **Off-peak times**: Run during low-traffic periods for faster results

## Common Issues

### "Missing in Index" results are high
- Check that `ComparisonIndexIdentifierField` matches blob names exactly
- Verify documents have been indexed
- Check for case sensitivity issues

### Slow processing
- Reduce batch size (slower but more stable)
- Check network connectivity to Azure
- Run during off-peak hours
- Verify search index performance

### Out of memory
- Reduce `ComparisonBatchSize` significantly
- Close other applications
- Run on a machine with more RAM

## What Gets Compared

All available blob metadata:
- Blob name
- Container name
- File size
- Created date
- Last modified date
- Content type
- ETag
- Custom metadata properties

Each is matched against the corresponding field in the search index document.

## Next Steps

1. Update configuration
2. Run comparison
3. Review results
4. Fix any identified issues:
   - Re-index missing documents
   - Update blob metadata
   - Synchronize dates
5. Run comparison again to validate

## Need More Info?

- **Full documentation**: See `README.md`
- **Batching details**: See `BATCHING_GUIDE.md`  
- **Implementation details**: See `BATCH_IMPLEMENTATION_SUMMARY.md`
- **Feature overview**: See `FEATURE_SUMMARY.md`
