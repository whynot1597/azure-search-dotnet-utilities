# Quick Reference Card

## Configuration Checklist

- [ ] `BlobStorageConnectionString` - Connection to blob storage
- [ ] `BlobContainerName` - Container with blobs  
- [ ] `ComparisonIndexName` - Search index name
- [ ] `ComparisonIndexIdentifierField` - Field in index matching blob names
- [ ] `ComparisonBatchSize` - (Optional, default 100)
- [ ] `ComparisonReportPath` - (Optional, for detailed report)

## Run Tool

```bash
dotnet run
```

Select: `2` for metadata comparison

## Expected Phases

```
[1] Count blobs in storage
[2] Count documents in index
[3] Process in batches (shows progress per batch)
[Results] Summary of full/partial/missing/errors
[Report] Optional detailed file with per-blob analysis
```

## Understanding Results

| Result | Meaning |
|--------|---------|
| Full Match | ✅ Perfect sync |
| Partial Match | ⚠️ Some fields differ (review mismatches) |
| Missing in Index | 🔍 No matching document (check identifier field) |
| Error | ❌ Could not compare (check permissions) |

## Three Mismatch Types

### 1️⃣ Metadata fields NOT in index
- Blob has metadata field that index doesn't have
- Action: Add field to index or remove from metadata

### 2️⃣ Index fields NOT in metadata  
- Index has field that blob metadata doesn't have
- Action: Expected if index is enriched; document it

### 3️⃣ Field value mismatches
- Both have field but values differ
- Action: Determine which is correct, resync if needed

## Batch Size Tuning

| RAM | Batch Size |
|-----|-----------|
| 2GB | 25-50 |
| 4GB | 50-100 ✓ |
| 8GB | 100-150 |
| 16GB+ | 200+ |

## Performance Expectations

- 100K blobs: 5-15 min
- 1M blobs: 30 min - 2 hours
- 10M+ blobs: Several hours

## Troubleshooting

| Issue | Cause | Fix |
|-------|-------|-----|
| High "Missing in Index" | Identifier field wrong | Verify field name matches blob names |
| Slow processing | Batch size too large | Reduce `ComparisonBatchSize` to 25-50 |
| Memory growing | GC not running | Reduce batch size |
| Permission errors | Invalid creds | Check appsettings.json values |

## Key Files

- **Configuration**: `appsettings.json`
- **Main reference**: `CONSOLIDATED_DOCUMENTATION.md`
- **Index & navigation**: `DOCUMENTATION_INDEX.md`
- **Deep dives**: See DOCUMENTATION_INDEX.md for topic-specific files
- **Code**: `Services/MetadataComparatorService.cs`

## Key Concepts

🔑 **Batching** = Process data in chunks to stay memory-efficient
🔑 **Null Handling** = Null ≠ mismatch (null = optional field)
🔑 **Identifier Field** = The field in the index that matches blob names
🔑 **Enrichment** = Fields added to index by AI/pipeline (expected)
🔑 **System Fields** = Azure-managed fields (excluded from comparison)

## Workflows

**Verify Sync:**
```
Run comparison → Check results → Identify mismatch types → Take action
```

**Continuous Monitoring:**
```
Run weekly → Alert if "Missing in Index" increases → Investigate
```

**Backup:**
```
Run backup → Store safely → Test restore on staging → Deploy
```

## Documentation Files

📚 **Main Reference:**
- `CONSOLIDATED_DOCUMENTATION.md` - Everything you need (start here)

📖 **Navigation:**
- `DOCUMENTATION_INDEX.md` - Find what you need

🔍 **Deep Dives:**
- `BATCHING_GUIDE.md` - Batching details
- `COMPARISON_LOGIC_UPDATE.md` - Null handling details  
- `MISMATCH_CATEGORIES.md` - Mismatch type details
- `BATCH_TIMER_ENHANCEMENT.md` - Timing implementation

## Common Tasks

### Get started
1. Configure appsettings.json
2. Run tool, select option 2
3. Check results

### Add field to index
1. Update index schema in Azure Portal
2. Run comparison again
3. Verify field now appears

### Investigate high mismatches
1. Check console output for mismatch categories
2. Review detailed report file (if configured)
3. Use DOCUMENTATION_INDEX.md to find relevant deep-dive

### Tune performance
1. Monitor memory during first run
2. If memory stable: increase batch size
3. If memory growing: decrease batch size

## Contact & Support

For detailed help:
- Check `CONSOLIDATED_DOCUMENTATION.md` - Understanding Results
- Check `DOCUMENTATION_INDEX.md` for topic-specific references
- Review troubleshooting section in consolidated docs

