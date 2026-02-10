# Azure Search Backup & Restore Tool - Complete Documentation

> **📌 Quick Navigation:** [Quick Start](#quick-start) • [Configuration](#configuration) • [Batching](#batching) • [Comparison Logic](#comparison-logic) • [Understanding Results](#understanding-results)

---

## Overview

This is a comprehensive .NET tool for Azure Search that provides:
1. **Backup & Restore**: Cursor-based pagination for indexes with 7M+ documents
2. **Metadata Comparison**: Compare blob metadata with search index documents using batched processing

---

## Quick Start

### 30-Second Setup

1. **Configure** `appsettings.json`:
   ```json
   {
     "BlobStorageConnectionString": "your-connection-string",
     "BlobContainerName": "your-container",
     "ComparisonIndexName": "your-index",
     "ComparisonIndexIdentifierField": "file_name_field",
     "ComparisonBatchSize": 100
   }
   ```

2. **Run** the tool:
   ```bash
   dotnet run
   ```

3. **Select** option `2` for metadata comparison

### What Happens

```
Count blobs → Count documents → Process in batches → Report results
```

Each batch:
- Loads blobs from storage
- Retrieves matching index documents
- Compares metadata
- Clears memory
- Reports progress

---

## Configuration

### Backup & Restore Settings

| Setting | Required | Description |
|---------|----------|-------------|
| `SourceSearchServiceName` | Yes | Source Azure Search service name |
| `SourceAdminKey` | Yes | Source service admin key |
| `SourceIndexName` | Yes | Index to back up |
| `TargetSearchServiceName` | Yes | Target Azure Search service name |
| `TargetAdminKey` | Yes | Target service admin key |
| `TargetIndexName` | Yes | Index to restore to |
| `BackupDirectory` | Yes | Local directory for backup files |

### Metadata Comparison Settings

| Setting | Required | Default | Description |
|---------|----------|---------|-------------|
| `BlobStorageConnectionString` | Yes | — | Blob storage connection string |
| `BlobContainerName` | Yes | — | Container with blobs |
| `ComparisonIndexName` | Yes | — | Search index to compare with |
| `ComparisonIndexIdentifierField` | Yes | — | Field in index matching blob names |
| `ComparisonBatchSize` | No | 100 | Blobs to process per batch |
| `ComparisonReportPath` | No | — | Path for detailed report output |

### Batch Size Recommendations

Choose based on available memory:

| RAM | Batch Size | Notes |
|-----|-----------|-------|
| 2GB | 25-50 | Small batches, frequent cleanup |
| 4GB | 50-100 | Balanced approach ✓ recommended |
| 8GB | 100-150 | Good performance |
| 16GB+ | 200-500 | Maximum throughput |

---

## Batching

### Why Batching Matters

**Without batching:** Loading millions of blobs/documents into memory causes:
- Memory exhaustion and crashes
- Slow performance
- Unable to process large datasets

**With batching:** Processing in chunks allows:
- Constant memory footprint (regardless of dataset size)
- Automatic cleanup between batches
- Handling millions of documents

### How It Works

```
Start Comparison
    ↓
Get total blob count (lightweight)
Get total document count
    ↓
Loop: Process Batches
    ├─ [Timer starts]
    ├─ Load Batch N blobs from storage
    ├─ Retrieve matching documents from index
    ├─ Compare each blob ↔ document
    ├─ Record matches, mismatches, errors
    ├─ Clear batch from memory
    │  ├─ Clear blob list
    │  ├─ Clear document list
    │  └─ Force garbage collection
    ├─ [Timer stops] ← Includes retrieval time
    └─ Repeat with next batch
        ↓
Display final results
```

### Memory Lifecycle

Each batch operates in isolation:

1. **Load Phase**: Current batch blobs + matching index documents loaded
2. **Process Phase**: Comparisons performed, results recorded
3. **Cleanup Phase**: Lists cleared, garbage collection triggered
4. **Memory Released**: Previous batch data is gone

**Result:** Memory usage stays constant regardless of total dataset size

### Performance Metrics

The batch timer measures:
- ✅ Blob retrieval from storage (network latency included)
- ✅ Index document retrieval and filtering
- ✅ Metadata comparison for all blobs
- ✅ Field mismatch analysis
- ✅ Results recording
- ✅ Memory cleanup

**Example output:**
```
Batch 1: Processing 100 blobs (overall progress: 100/1,500,000)
  • Batch completed in 12.34s  ← Includes all operations above
  • Progress: 0.0% complete
```

---

## Comparison Logic

### Intelligent Field Comparison

The comparison engine handles:
- **Null values**: Intelligently ignored (don't require matching)
- **Type conversions**: String, numeric, date comparisons
- **System fields**: Automatically excluded (`@search.*`, `@odata.*`, system metadata)
- **Timestamp tolerance**: 1-second tolerance for date fields

### Null Value Handling

| Blob Value | Index Value | Result | Reason |
|-----------|-------------|--------|--------|
| `null` | `null` | ✅ OK | Both empty |
| `null` | `"value"` | ✅ OK | Null = optional field |
| `"value"` | `null` | ✅ OK | Null = optional field |
| `"val1"` | `"val2"` | ❌ Mismatch | Different values |
| `"value"` | `"value"` | ✅ OK | Match |

**Why?** Optional fields may not always have values. A null is a legitimate "no value" state and doesn't represent a sync issue.

### Excluded Fields

These system-managed fields are automatically excluded from comparison:
- `metadata_storage_last_modified` - Azure Storage managed
- `metadata_storage_content_type` - Azure Storage managed
- `metadata_storage_size` - Azure Storage managed

**Why?** These change automatically and aren't application-controlled data.

### Comparison Phases

```
Phase 1: Check blob metadata against index
├─ For each blob field:
│  ├─ Skip if in excluded list
│  ├─ Skip if value is null
│  ├─ If missing from index → Record as "metadata field not in index"
│  └─ If value differs → Record as "value mismatch"

Phase 2: Check index fields against blob metadata
├─ Skip system fields (@search.*, @odata.*, id)
├─ Skip fields already compared in Phase 1
├─ For remaining index fields:
│  ├─ Skip if value is null
│  ├─ If missing from metadata → Record as "index field not in metadata"
│  └─ Continue
```

---

## Understanding Results

### Three Categories of Mismatches

#### 1. **Metadata Fields NOT in Index** ⚠️

Fields exist in blob metadata but **missing entirely from the index document**.

**Example:**
```
Blob metadata has: Custom_Author = "John Doe"
Index document: No Custom_Author field
```

**What it means:** Blob has metadata the index doesn't capture.

**Actions:**
- Add field to index schema
- Re-index documents
- Or ignore if field isn't needed for search

#### 2. **Index Fields NOT in Metadata** ⚠️

Fields exist in the index document but **missing from blob metadata**.

**Example:**
```
Index document has: Sentiment = "positive"
Blob metadata: No Sentiment field
```

**What it means:** Index has enriched/computed fields not in blob storage.

**Actions:**
- Update blob metadata to match indexed fields
- Document which fields are enrichments
- Verify enrichment pipeline is up-to-date

#### 3. **Field Value Mismatches** ⚠️

Fields exist in **both systems** but have **different values**.

**Example:**
```
LastModified field in both:
  Blob:  2024-01-15T10:30:00Z
  Index: 2024-01-15T10:31:00Z
```

**What it means:** Data is out of sync.

**Actions:**
- Determine which is correct
- Update the outdated source
- Check for synchronization issues

### Result Status Codes

| Status | Meaning | Action |
|--------|---------|--------|
| **Full Match** | All fields match perfectly | ✅ No action needed |
| **Partial Match** | Some fields differ | ⚠️ Review specific mismatches |
| **Missing in Index** | No matching document in index | 🔍 Verify identifier field mapping |
| **Error** | Could not compare | ❌ Check permissions/connectivity |

### Console Output Example

```
Blob: document_001.pdf
  ⚠ Metadata fields NOT in index:
    • Custom_Author: John Doe
    • Custom_Department: Engineering
  ⚠ Index fields NOT in metadata:
    • Sentiment: positive
    • KeyPhrases: ["document", "report"]
  ⚠ Field value mismatches:
    • LastModified:
      Metadata: 2024-01-15T10:30:00Z
      Index:    2024-01-15T10:31:00Z
    • Size:
      Metadata: 1024000
      Index:    1024512
```

### Final Summary Report

```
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

---

## Interpreting Common Scenarios

### Scenario 1: Enriched Index (Many Index-Only Fields)

```
Metadata fields NOT in index: Few or none
Index fields NOT in metadata: Many
```

**Cause:** Index has been enriched with AI fields (sentiment, key phrases, etc.)

**Action:** Normal and expected. Document which fields are enrichments.

### Scenario 2: Metadata Drift (Many Metadata-Only Fields)

```
Metadata fields NOT in index: Many
Index fields NOT in metadata: Few
```

**Cause:** Blob metadata updated but index not re-indexed

**Action:** 
- Add these fields to index schema, OR
- Remove metadata fields if not needed

### Scenario 3: Synchronization Issues (Many Value Mismatches)

```
Field value mismatches: Many across multiple fields
```

**Cause:** Index is stale or blob metadata recently changed

**Action:** Determine which source is authoritative and resync.

### Scenario 4: Perfect Sync (No Mismatches)

```
Status: FullMatch for all blobs
```

**Cause:** Everything is in sync

**Action:** Continue monitoring.

---

## Performance Tips

1. **First Run**: Use batch size 50-100 to establish baseline
2. **Monitor Memory**: Check Task Manager during processing
3. **Adjust Upward**: If memory stable after 10 batches, increase batch size
4. **Watch Network**: Speed depends on Azure latency
5. **Off-Peak Times**: Run during low-traffic periods for faster results

### Performance Expectations

- **Small datasets** (< 100K blobs): 5-15 minutes
- **Medium datasets** (100K - 1M blobs): 30 minutes - 2 hours
- **Large datasets** (1M+ blobs): 2 hours - several hours
- **Factors**: Batch size, blob count, document count, network latency, index complexity

---

## Backup & Restore Features

### Backup Process

1. Exports index schema to JSON
2. Exports all documents using cursor-based pagination
3. Saves documents in batches to local files
4. Validates document count

**Advantages:**
- Handles 7M+ document indexes (skip limitations overcome)
- Cursor-based pagination for reliability
- Schema and data separation

### Restore Process

1. Reads backed-up schema
2. Creates target index with schema
3. Imports documents from backup files
4. Validates count matches source

**Validation:**
- Compares document counts
- Reports any discrepancies
- Ensures complete restoration

---

## Troubleshooting

### "Missing in Index" count is high

**Cause:** Identifier field mismatch

**Solution:**
1. Verify `ComparisonIndexIdentifierField` matches blob names exactly
2. Check for case sensitivity issues
3. Verify documents have been indexed
4. Sample a blob name and search for it manually

### Slow processing

**Cause:** Batch size too large for available memory

**Solution:**
1. Reduce `ComparisonBatchSize` (50 → 25)
2. Monitor Task Manager RAM usage
3. Increase gradually once stable

### Memory usage growing

**Cause:** Garbage collection not running

**Solution:**
1. Reduce batch size (forces more cleanup cycles)
2. Close other applications
3. Restart the tool between test runs

### Permission errors

**Cause:** Invalid credentials or insufficient permissions

**Solution:**
1. Verify connection strings in `appsettings.json`
2. Verify admin keys are correct
3. Verify blob storage connection string format
4. Check that service principal has required permissions

---

## Project Structure

```
AzureSearchBackupRestoreIndex/
├── Program.cs                          # Main entry point with menu
├── AzureSearchHelper.cs               # Azure Search REST API helper
├── appsettings.json                  # Configuration
│
├── Models/
│   ├── BlobMetadata.cs               # Blob metadata model
│   └── ComparisonResult.cs           # Comparison result models
│
└── Services/
    ├── BlobStorageService.cs         # Azure Blob Storage operations
    ├── MetadataComparatorService.cs  # Comparison logic
    └── ComparisonReportService.cs    # Report generation
```

---

## Requirements

- **.NET 8** or later
- **Azure Blob Storage** account
- **Azure Search** service (2 instances for backup/restore)
- **Appropriate permissions** for both services

---

## Usage Workflows

### Workflow 1: Verify Synchronization

```
1. Run metadata comparison (Option 2)
2. Check results for mismatches
3. If high "Missing in Index" → Check identifier field
4. If high "Value Mismatches" → Determine authoritative source
5. If high "Index-Only Fields" → Expected if index is enriched
6. If high "Metadata-Only Fields" → Add to index or remove from metadata
```

### Workflow 2: Backup for Disaster Recovery

```
1. Configure backup settings
2. Run backup (Option 1)
3. Verify backup files created locally
4. Move backup files to safe storage location
5. Test restore to staging index
```

### Workflow 3: Clone Index

```
1. Backup source index (Option 1)
2. Restore to new target index (Option 1)
3. Run metadata comparison to verify
4. Validate in staging before production
```

### Workflow 4: Continuous Monitoring

```
1. Run metadata comparison regularly (daily/weekly)
2. Alert if "Missing in Index" count increases
3. Alert if value mismatches appear
4. Document expected mismatches (enrichments, etc.)
5. Investigate unexpected changes
```

---

## Additional Resources

- [Azure Search Documentation](https://docs.microsoft.com/azure/search/)
- [Azure Blob Storage Documentation](https://docs.microsoft.com/azure/storage/blobs/)
- [Azure Search REST API](https://docs.microsoft.com/rest/api/searchservice/)

