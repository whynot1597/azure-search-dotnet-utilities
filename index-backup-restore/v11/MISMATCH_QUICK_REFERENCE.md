# Mismatch Categories - Quick Reference Card

## The Three Mismatch Types

```
┌─────────────────────────────────────────────────────────────┐
│  ⚠️  METADATA FIELDS NOT IN INDEX                           │
├─────────────────────────────────────────────────────────────┤
│  What: Blob has property that index document doesn't have   │
│  Why:  Field exists in blob but isn't indexed               │
│  Sign: Underindexing, missing search capabilities           │
│                                                              │
│  Note: Only reported if blob value is NOT null              │
│        (Null values don't need to exist in index)            │
│                                                              │
│  Action: Add field to index schema → Re-index → Verify      │
│  Example: author="John Doe" in blob but not in index        │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│  ⚠️  INDEX FIELDS NOT IN METADATA                           │
├─────────────────────────────────────────────────────────────┤
│  What: Index has property that blob metadata doesn't have   │
│  Why:  Enrichment fields, computed fields, or new fields    │
│  Sign: Enriched index, metadata doesn't reflect indexing    │
│                                                              │
│  Note: Only reported if index value is NOT null             │
│        (Null values don't need to exist in metadata)         │
│                                                              │
│  Action: Document enrichment → Or add to blob metadata      │
│  Example: sentiment=positive in index but not in blob       │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│  ⚠️  FIELD VALUE MISMATCHES                                 │
├─────────────────────────────────────────────────────────────┤
│  What: Field exists in both but has different values        │
│  Why:  Data out of sync, stale data, race conditions        │
│  Sign: Sync issues, need data reconciliation                │
│                                                              │
│  Note: Only reported when BOTH values are non-null          │
│        (If either is null, no comparison is made)           │
│                                                              │
│  Action: Determine authoritative source → Sync → Verify     │
│  Example: Size blob=1000 index=1500 (which is correct?)     │
└─────────────────────────────────────────────────────────────┘
```

## Null Value Handling

```
┌─────────────────────────────────────────────────────────────┐
│  Null Values Are NOT Mismatches                             │
├─────────────────────────────────────────────────────────────┤
│                                                              │
│  Blob has value, Index is null        → ✅ OK               │
│  Blob is null, Index has value        → ✅ OK               │
│  Both are null                        → ✅ OK               │
│  Both have values and match           → ✅ OK               │
│  Both have values but differ          → ❌ MISMATCH         │
│                                                              │
│  Logic: Null means "not present"                            │
│         If either side is null, no comparison needed        │
│                                                              │
└─────────────────────────────────────────────────────────────┘
```

## Automatically Excluded Fields

These fields are **never compared** (system-managed by Azure Storage):

| Field | Reason |
|-------|--------|
| `metadata_storage_last_modified` | Auto-updated, not app-controlled |
| `metadata_storage_content_type` | Auto-detected from file type |
| `metadata_storage_size` | Reflects actual file size |

These are excluded because they change automatically and create false positives.

## Decision Tree

```
Seeing mismatches?

├─ Null values involved?
│  └─ Ignore them - nulls don't need to exist in other system
│
├─ System field involved?
│  ├─ metadata_storage_* fields?
│  └─ Already excluded, not reported
│
├─ Mostly "Metadata NOT in Index"?
│  └─ Index isn't capturing all blob properties
│     └─ Action: Add to schema, re-index
│
├─ Mostly "Index NOT in Metadata"?
│  └─ Index has been enriched (AI, computed)
│     └─ Action: Document enrichments, verify freshness
│
└─ Many "Value Mismatches"?
   └─ Data is out of sync
      └─ Action: Sync data, check sync mechanism
```

## Common Patterns

| Pattern | Meaning | Action |
|---------|---------|--------|
| All full matches | Perfect sync | ✅ Monitor |
| High metadata missing | Underindexing | 📋 Add to schema |
| High index missing | Enriched data | 📋 Document enrichments |
| High value mismatch | Data drift | 🔄 Sync data |
| Mix of all three | Data issues | 🔧 Comprehensive review |

## Sample Output Interpretation

```
Metadata fields NOT in index: 5
Index fields NOT in metadata: 3
Field value mismatches: 2

Interpretation:
└─ 5 blob properties aren't indexed (actual mismatch)
└─ 3 index fields are enrichments (normal)
└─ 2 fields are out of sync (real issue)

Action:
1. Review 5 metadata fields - add to index?
2. Document 3 enrichment fields
3. Sync 2 mismatched fields, verify source
```

## Mismatch Indicators

| Issue | Metadata Missing | Index Missing | Value Mismatch |
|-------|:----------------:|:-------------:|:---------------:|
| **Underindexing** | ✓ (Many) | | |
| **Over-enrichment** | | ✓ (Many) | |
| **Data drift** | | | ✓ (Many) |
| **Normal state** | ✓ (Few) | ✓ (Few) | ✓ (Few) |
| **No issues** | 0 | 0 | 0 |

## Taking Action

### For "Metadata NOT in Index"
```
1. Identify the fields (with non-null values)
2. Decide: Should they be indexed?
   └─ Yes → Add to index schema
   └─ No → Document why not indexed
3. If added:
   └─ Re-index documents
   └─ Re-run comparison to verify
```

### For "Index NOT in Metadata"
```
1. Identify the fields (with non-null values)
2. Determine: Are these enrichments?
   └─ Yes → Document the enrichment pipeline
   └─ No → Add to blob metadata
3. If added:
   └─ Update blobs
   └─ Re-run comparison to verify
```

### For "Value Mismatches"
```
1. Identify mismatched fields (both have values)
2. Determine: Which source is authoritative?
   └─ Blob is correct → Update index (re-index)
   └─ Index is correct → Update blob
   └─ Complex → Investigate further
3. Update the wrong source
4. Re-run comparison to verify
```

## Red Flags

🚨 **High number of metadata fields missing from index**
→ Index schema not capturing blob properties
→ Search capabilities limited by underindexing

🚨 **High number of value mismatches**
→ Sync mechanism broken or missing
→ Data reliability issues

🚨 **Many fields in both categories**
→ Comprehensive data quality issue
→ Needs full review and synchronization

✅ **Low numbers across all categories**
→ System is well-maintained
→ Continue monitoring

## Quick Checks

| Question | Look For |
|----------|----------|
| Is indexing complete? | Low "metadata missing" count |
| Is index enriched? | Some "index missing" (enrichments) |
| Is data synchronized? | Low "value mismatch" count |
| Overall health? | All three categories low |

## File Organization in Reports

**Console Output:**
```
Blob: filename.pdf
  ⚠ Metadata fields NOT in index:
    - field1: value
  ⚠ Index fields NOT in metadata:
    - field3: value
  ⚠ Field value mismatches:
    - field4: blob_value vs index_value
```

**Detailed Report:**
```
Blob: filename.pdf
  Status: PartialMatch
  Metadata fields NOT in index:
    - field1: value
  Index fields NOT in metadata:
    - field3: value
  Field value mismatches:
    - field4:
        Metadata: blob_value
        Index:    index_value
```

## Remember

1. **Metadata Missing** = Underindexing issue (actual mismatch)
2. **Index Missing** = Enrichment field (usually OK)
3. **Value Mismatch** = Data sync issue (actual mismatch)
4. **Null Values** = Not mismatches (nulls acceptable)
5. **System Fields** = Already excluded from comparison
6. **All Clean** = Perfect system health

For detailed interpretation, see:
- **[MISMATCH_CATEGORIES.md](MISMATCH_CATEGORIES.md)** - Full guide
- **[COMPARISON_LOGIC_UPDATE.md](COMPARISON_LOGIC_UPDATE.md)** - How null handling works
