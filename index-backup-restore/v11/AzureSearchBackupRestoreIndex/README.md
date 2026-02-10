# Azure Search Backup & Restore with Cursor-Based Pagination

A tool to backup and restore Azure Search indexes of any size using cursor-based pagination to bypass the 100k skip limit.

## Features

✅ **No Skip Limit** - Backs up all 7M+ documents without hitting Azure Search's skip limit  
✅ **Zero Configuration** - Works automatically with just your service credentials  
✅ **No Special Fields** - Works with any key field, no facetable fields required  
✅ **Automatic Batching** - Intelligently batches documents at 1,000 per file  
✅ **Validation** - Verifies document counts match between source and target  
✅ **Restores Automatically** - Deletes old index, creates new one, imports all documents  

## How It Works

The tool uses **cursor-based pagination** to fetch documents by filtering on the document key field instead of using the `Skip` parameter:

```
Batch 1: Get docs where ID > null          (first 1,000)
Batch 2: Get docs where ID > doc_1000      (next 1,000)
Batch 3: Get docs where ID > doc_2000      (next 1,000)
... repeat until no more documents
```

This approach has **no limit** and works for any size index.

## Quick Start

### 1. Configure appsettings.json

```json
{
  "SourceSearchServiceName": "your-source-service",
  "SourceAdminKey": "your-source-admin-key",
  "SourceIndexName": "your-source-index",
  "TargetSearchServiceName": "your-target-service",
  "TargetAdminKey": "your-target-admin-key",
  "TargetIndexName": "your-target-index",
  "BackupDirectory": "C:\\path\\to\\backup"
}
```

### 2. Run the Tool

```bash
dotnet run
```

### 3. Wait for Completion

The tool will:
1. ✓ Backup your index schema
2. ✓ Export all documents using cursor-based pagination (~4-8 hours for 7M docs)
3. ✓ Create backup JSON files (one per 1,000 documents)
4. ✓ Delete the target index
5. ✓ Create new target index with same schema
6. ✓ Import all documents
7. ✓ Validate document counts match

Example output:
```
CONFIGURATION:
  Source service and index: sch-tst-wus2, document-index
  Target service and index: sch-dpf-scus, document-index
  Backup directory: C:\backups

Does this look correct? Press any key to continue...

START INDEX BACKUP
  Backing up source index schema...
  ✓ Schema retrieved successfully
  
  Using cursor-based pagination with key field: id
  Total documents to backup: 7,000,000
  
  Starting cursor-based export...
  
  Batch 1: Exporting 1000 documents
  ✓ Exported 1000 documents (total so far: 1,000)
  
  ... (continues for all batches) ...
  
  Total documents exported: 7,000,000
  ✓ Backup complete!

START INDEX RESTORE
  Delete target index...
  ✓ Index deleted
  
  Creating target index...
  ✓ Target index created successfully
  
  Uploading documents from JSON files
  Found 7000 JSON files to import
  [1/7000] IndexName_1.json
  [2/7000] IndexName_2.json
  ... (continues) ...
  ✓ All files imported successfully

SAFEGUARD CHECK: Source and target index counts should match
 Source index contains 7,000,000 docs
 Target index contains 7,000,000 docs

 ✓ SUCCESS! All documents transferred correctly.
```

## Why Cursor-Based Pagination?

### The Problem with Skip

Azure Search's `Skip` parameter has a maximum value of 100,000:

```
Skip max: 100,000
Batch size: 1,000 docs
Maximum documents: 100,000 ❌
```

This makes it impossible to backup indexes with more than 100k documents.

### The Solution: Cursor-Based Pagination

Instead of using `Skip`, filter on the key field:

```
No skip limit
Unlimited batches
All documents ✓
```

This works for indexes of any size.

## How Cursor-Based Pagination Works

1. **Find the key field** - Every index has a key field (unique identifier)
2. **Start with no filter** - Get the first batch of documents
3. **Note the last ID** - Store the ID of the last document
4. **Filter for next batch** - `ID > lastID` to get the next set
5. **Repeat** - Continue until no results returned

Example:

**Batch 1:**
```
Filter: (none)
OrderBy: id ASC
Size: 1,000
Result: IDs 1-1000
Last ID: 1000
```

**Batch 2:**
```
Filter: id > '1000'
OrderBy: id ASC
Size: 1,000
Result: IDs 1001-2000
Last ID: 2000
```

**Batch N:**
```
Filter: id > 'X'
OrderBy: id ASC
Size: 1,000
Result: (no results = we're done)
```

## Output

After running, your backup directory contains:

```
BackupDirectory/
├── IndexName.schema              (index schema)
├── IndexName_1.json              (batch 1: 1,000 docs)
├── IndexName_2.json              (batch 2: 1,000 docs)
│   ...
└── IndexName_7000.json           (batch 7000: final docs)
```

These files are automatically imported during the restore phase.

## Requirements

- .NET 8 or later
- Azure Search instance(s)
- Sufficient disk space for backup files (~1-2x index size)
- Write permissions to backup directory

## Performance

| Phase | Time |
|-------|------|
| Schema export | 1 min |
| Document export | 2-4 hours (for 7M docs) |
| Index creation | 5 min |
| Document import | 2-4 hours |
| Indexing | Varies |
| **Total** | 4-8 hours |

Time depends on:
- Network latency
- Document size
- Azure Search instance capacity
- Backup directory performance

## Troubleshooting

| Issue | Solution |
|-------|----------|
| "Could not find key field" | Your index schema is invalid (every index must have a key field) |
| Document counts don't match | Check backup directory for all JSON files. Retry the tool. |
| Tool is slow | Run during off-peak hours. Check network connectivity. |
| Backup directory error | Ensure directory exists and you have write permissions |

## Documentation

- **CURSOR_PAGINATION.md** - Detailed explanation of how cursor-based pagination works

## License

Based on Azure Samples repository.

## Support

For issues:
1. Check the output messages for specific errors
2. Verify your appsettings.json credentials are correct
3. Ensure backup directory has sufficient space
4. Check Azure Search service status

---

**Ready to backup your 7M+ documents?** Just run `dotnet run` and let the tool handle the rest! 🚀
