# Quick Reference: Azure Search Backup Tool

## One-Minute Overview

**Problem:** Need to backup 7M+ documents but skip limit is 100k  
**Solution:** Cursor-based pagination using key field filtering  
**Result:** Works for any size index, fully automatic  

---

## Setup

### 1. Configure appsettings.json
```json
{
  "SourceSearchServiceName": "your-source-service",
  "SourceAdminKey": "your-source-admin-key",
  "SourceIndexName": "your-source-index",
  "TargetSearchServiceName": "your-target-service",
  "TargetAdminKey": "your-target-admin-key",
  "TargetIndexName": "your-target-index",
  "BackupDirectory": "C:\\backups"
}
```

### 2. Run the Tool
```bash
dotnet run
```

### 3. Confirm Configuration
```
CONFIGURATION:
  Source: sch-tst-wus2, my-index
  Target: sch-dpf-scus, my-index-copy
  Backup: C:\backups

Does this look correct? Press any key...
```

### 4. Wait for Completion
The tool will automatically:
- Backup schema
- Export all documents
- Create target index
- Import all documents
- Validate counts match

---

## What Happens

```
START ↓
├─ Backup index schema
├─ Find key field (automatically)
├─ Export with cursor-based pagination
│  ├─ Batch 1: Get 1,000 docs
│  ├─ Batch 2: Get next 1,000 docs
│  └─ ... repeat until done
├─ Delete target index
├─ Create new target index
├─ Import all JSON files
├─ Wait 10 seconds for indexing
├─ Verify document counts
└─ Show SUCCESS ✓
```

---

## Timeline

| Phase | Time |
|-------|------|
| Configuration | 2 min |
| Schema backup | 1 min |
| Export all docs | 2-4 hours |
| Index recreation | 5 min |
| Import all docs | 2-4 hours |
| Validation | 1 min |
| **TOTAL** | 4-8 hours |

---

## Key Points

✓ **No facetable fields needed** - Uses any key field  
✓ **No discovery phase** - Works automatically  
✓ **No special configuration** - Just credentials  
✓ **No skip limit** - Cursor approach is unlimited  
✓ **All documents** - Gets every single document  
✓ **Validation** - Verifies counts match  

---

## Success Looks Like

```
START INDEX BACKUP
  ✓ Schema retrieved successfully
  Using cursor-based pagination with key field: id
  Total documents to backup: 7,000,000
  
  Batch 1: ✓ Exported 1000 (total: 1,000)
  Batch 2: ✓ Exported 1000 (total: 2,000)
  ...
  Total documents exported: 7,000,000
  ✓ Backup complete!

START INDEX RESTORE
  ✓ Index deleted
  ✓ Target index created successfully
  Found 7000 JSON files to import
  [1/7000] ✓
  [2/7000] ✓
  ...
  ✓ All files imported successfully

SAFEGUARD CHECK:
 Source: 7,000,000 docs
 Target: 7,000,000 docs
 
 ✓ SUCCESS!
```

---

## If Something Goes Wrong

| Error | What To Do |
|-------|-----------|
| Config error | Check appsettings.json syntax |
| Connection error | Verify credentials and service names |
| Directory error | Ensure backup dir exists, has write permissions |
| Count mismatch | Verify all JSON files exist in backup dir |
| Slow | Run during off-peak hours, check network |

---

## File Output

After running:
```
BackupDirectory/
├── IndexName.schema      (schema definition)
├── IndexName_1.json      (1,000 docs)
├── IndexName_2.json      (1,000 docs)
├── IndexName_3.json      (1,000 docs)
│   ...
└── IndexName_7000.json   (last batch)
```

---

## How Cursor Works

```
Traditional (Limited):
  Skip=0:      Get docs 1-1,000    ← Works
  Skip=1,000:  Get docs 1,001-2,000 ← Works
  ...
  Skip=100,000: Get docs 100,001-... ← MAX LIMIT ✗

Cursor (Unlimited):
  Filter: null        → Get docs 1-1,000       → Last: doc_1000
  Filter: ID > doc_1000 → Get docs 1,001-2,000 → Last: doc_2000
  Filter: ID > doc_2000 → Get docs 2,001-3,000 → Last: doc_3000
  ...
  Filter: ID > docX   → Get no results         → DONE ✓
```

---

## Requirements

- .NET 8+
- Azure Search services (source and target)
- Service admin keys
- Backup directory with write access
- ~1-2x index size disk space

---

## Command Cheat Sheet

```bash
# Build the project
dotnet build

# Run the tool
dotnet run

# Check .NET version
dotnet --version

# Clean build
dotnet clean
dotnet build
```

---

## Documentation

- **README.md** - Overview and features
- **CURSOR_PAGINATION.md** - How cursor pagination works
- **REFACTORING_SUMMARY.md** - What changed from old version

---

## Summary

1. Update appsettings.json with credentials
2. Run: `dotnet run`
3. Confirm configuration
4. Wait 4-8 hours
5. See "SUCCESS! All documents transferred"
6. Done! 🎉

---

**That's it! The tool handles everything automatically.** ✓
