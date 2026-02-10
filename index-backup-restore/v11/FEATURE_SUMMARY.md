# Metadata Comparison Feature - Implementation Summary

## Overview

A comprehensive metadata comparison feature has been added to the Azure Search Backup & Restore Tool. This feature allows you to extract metadata from all files in an Azure Blob Storage container and compare it against documents in an Azure Search index to validate data consistency.

## What Was Added

### New Files Created

1. **Models/** directory
   - `BlobMetadata.cs` - Represents blob file metadata
   - `ComparisonResult.cs` - Contains comparison results and summary models

2. **Services/** directory
   - `BlobStorageService.cs` - Handles Azure Blob Storage operations
   - `MetadataComparatorService.cs` - Core comparison logic
   - `ComparisonReportService.cs` - Report generation and display

3. **Documentation**
   - `README.md` - Comprehensive documentation
   - This file (`FEATURE_SUMMARY.md`)

### Modified Files

1. **Program.cs**
   - Added main menu system with three options (Backup, Compare, Exit)
   - Added `RunBackupAndRestore()` method (refactored from main)
   - Added `RunMetadataComparison()` async method
   - Added new configuration variables and clients for blob storage
   - Updated `ConfigurationSetup()` to initialize blob storage client

2. **appsettings.json**
   - Added blob storage connection string
   - Added blob container name
   - Added comparison index name
   - Added comparison identifier field
   - Added optional detailed report path

3. **AzureSearchBackupRestoreIndex.csproj**
   - Updated packages to modern Azure SDK:
     - `Azure.Search.Documents` (11.5.1)
     - `Azure.Storage.Blobs` (12.18.0)
     - `Microsoft.Extensions.Configuration` (8.0.0)
   - Removed old packages (`Microsoft.Azure.Search`)

4. **AzureSearchHelper.cs**
   - Updated namespace to match project namespace
   - No functional changes (kept for backward compatibility)

## How It Works

### Metadata Extraction Flow

```
1. User selects "Compare Blob Metadata with Search Index"
   ↓
2. BlobStorageService retrieves all blobs from the container
   - Fetches blob properties (name, size, dates, content type, ETag)
   - Retrieves custom metadata properties
   ↓
3. MetadataComparatorService fetches all documents from the index
   - Uses pagination to handle large indexes
   - Retrieves all available fields
   ↓
4. Comparison algorithm:
   - For each blob, finds matching document by identifier field
   - Compares all available metadata fields
   - Records mismatches with before/after values
   - Categorizes results (Full Match, Partial Match, Missing, Error)
   ↓
5. ComparisonReportService generates reports
   - Console summary with statistics
   - Optional detailed text report file
```

### Comparison Categories

- **Full Match**: All compared fields match between blob and index
- **Partial Match**: Some fields match, but differences exist
- **Missing in Index**: Blob found in storage but no matching document in index
- **Error**: Comparison failed (e.g., document access error)

### Field Matching

The comparator is type-aware and handles:
- **Strings**: Case-insensitive comparison
- **Numbers**: Numeric comparison (handles long, int, decimal)
- **Dates**: DateTimeOffset comparison with 1-second tolerance
- **Null values**: Properly handles null/empty values

## Key Features

### 1. Metadata Extraction
All available blob metadata is extracted:
- System properties: Name, Container, Size, Created Date, Last Modified Date
- Content properties: Content Type, ETag
- Custom metadata: Any user-defined metadata properties

### 2. Flexible Matching
- Specify which field in the index corresponds to blob names
- Optionally specify which fields to compare (defaults to all available)
- Handles missing fields gracefully

### 3. Comprehensive Reporting
- **Summary Report**: High-level statistics and counts
  - Total blobs processed
  - Match statistics with percentages
  - Error count
- **Detailed Report**: Full field-by-field analysis
  - Per-blob comparison status
  - Specific field mismatches with values
  - Error messages

### 4. Performance Optimized
- Async/await for I/O operations
- Batch retrieval of documents (pagination)
- Efficient blob enumeration
- Progress reporting for long operations

## Configuration Example

```json
{
  "BlobStorageConnectionString": "DefaultEndpointsProtocol=https;AccountName=mystorageaccount;AccountKey=...;EndpointSuffix=core.windows.net",
  "BlobContainerName": "documents",
  "ComparisonIndexName": "my-search-index",
  "ComparisonIndexIdentifierField": "file_name",
  "ComparisonReportPath": "C:\\Reports\\metadata-comparison.txt"
}
```

## Usage Workflow

### Step 1: Configure Settings
Update `appsettings.json` with your Azure credentials and container/index names.

### Step 2: Run the Tool
```bash
dotnet run
```

### Step 3: Select Option 2
```
Select option (1-3): 2
```

### Step 4: Confirm and Review Results
- Tool confirms configuration
- Initiates comparison
- Displays summary on console
- Generates detailed report if configured

### Step 5: Analyze Results
- Review summary statistics
- Check detailed report for specific mismatches
- Take corrective action as needed

## Use Cases

1. **Data Validation**: Ensure blobs in storage have corresponding indexed documents
2. **Migration Verification**: After migrating data, verify metadata consistency
3. **Data Quality Checks**: Identify documents that are incomplete or out of sync
4. **Compliance Audits**: Verify all storage files are properly indexed
5. **Debugging**: Find which specific fields don't match between systems

## Architecture Benefits

### Separation of Concerns
- **BlobStorageService**: Only handles blob storage operations
- **MetadataComparatorService**: Handles comparison logic
- **ComparisonReportService**: Handles reporting
- Clean, testable design

### Extensibility
- Easy to add new comparison algorithms
- Can extend report formats (JSON, CSV, etc.)
- Can add field-level custom comparison logic

### Error Resilience
- Graceful handling of missing indexes/containers
- Detailed error messages for debugging
- Continues processing on individual document errors

## Dependencies

### Azure SDK
- Modern Azure SDK v11+ (compatible with .NET 8)
- Async-first design patterns
- Rich metadata models

### Configuration
- Flexible configuration via appsettings.json
- Environment variable support (via Microsoft.Extensions.Configuration)
- Startup validation

## Testing Recommendations

1. **Small dataset test**
   - Create test container with 10-20 blobs
   - Create test index with matching documents
   - Run comparison to verify basic functionality

2. **Mismatch testing**
   - Intentionally modify blob metadata
   - Remove some documents from index
   - Add new blobs without index documents
   - Verify correct categorization

3. **Large dataset testing**
   - Test with production-scale data
   - Monitor performance and memory usage
   - Verify report generation

4. **Edge cases**
   - Null/empty metadata values
   - Special characters in field names
   - Very large blob metadata values

## Future Enhancement Ideas

- JSON/CSV export of comparison results
- Batch repair actions (e.g., update index from blob metadata)
- Field-level filtering for comparisons
- Delta comparisons (only changed fields)
- Scheduled comparison jobs
- Webhook notifications on mismatches
- Custom comparison logic per field
